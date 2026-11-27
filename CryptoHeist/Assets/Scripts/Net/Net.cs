using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using UnityEngine;

namespace CryptoHeist
{
    /// <summary>Anything whose state the host replicates to clients.</summary>
    public interface INetObj
    {
        int NetId { get; set; }
        /// <summary>True when the object has state that belongs in every snapshot.</summary>
        bool NetSync { get; }
        void NetWrite(BinaryWriter w);
        void NetRead(BinaryReader r);
    }

    /// <summary>Length-framed TCP connection, polled from the main thread (no worker threads).</summary>
    public class NetPeer
    {
        readonly TcpClient tcp;
        readonly NetworkStream stream;
        byte[] buf = new byte[1 << 16];
        int have;
        public bool Dead;

        public NetPeer(TcpClient client)
        {
            tcp = client;
            tcp.NoDelay = true;
            tcp.SendTimeout = 1500;
            tcp.SendBufferSize = 1 << 18;
            stream = tcp.GetStream();
        }

        /// <summary>Sends a complete frame (4-byte length header already at the front of data).</summary>
        public void Send(byte[] data, int len)
        {
            if (Dead) return;
            try { stream.Write(data, 0, len); }
            catch { Dead = true; }
        }

        public void Poll(Action<BinaryReader> onFrame)
        {
            if (Dead) return;
            try
            {
                while (tcp.Available > 0)
                {
                    if (have == buf.Length) Array.Resize(ref buf, buf.Length * 2);
                    int n = stream.Read(buf, have, buf.Length - have);
                    if (n <= 0) { Dead = true; break; }
                    have += n;
                }
                if (!Dead && tcp.Client.Poll(0, SelectMode.SelectRead) && tcp.Available == 0) Dead = true;   // remote closed
            }
            catch { Dead = true; }

            int off = 0;
            while (have - off >= 4)
            {
                int len = BitConverter.ToInt32(buf, off);
                if (len <= 0 || len > (8 << 20)) { Dead = true; break; }
                if (have - off - 4 < len) break;
                try
                {
                    using (var ms = new MemoryStream(buf, off + 4, len, false))
                    using (var r = new BinaryReader(ms))
                        onFrame(r);
                }
                catch (Exception e) { Debug.LogWarning("Net: bad frame - " + e.Message); }
                off += 4 + len;
            }
            if (off > 0)
            {
                Buffer.BlockCopy(buf, off, buf, 0, have - off);
                have -= off;
            }
        }

        public void Close()
        {
            Dead = true;
            try { tcp.Close(); } catch { }
        }
    }

    /// <summary>
    /// Host-authoritative multiplayer over plain TCP. The host runs the whole
    /// simulation (bots, economy, raids); clients move their own character,
    /// send commands for everything else, and mirror the snapshots they receive.
    /// A joining player takes over one of the 12 actor slots from a bot.
    /// </summary>
    public static class Net
    {
        public enum Mode { Offline, Host, Client }
        public const int Port = 7777;
        public const int Version = 3;
        const float SnapshotRate = 1f / 15f, InputRate = 1f / 30f;

        enum Msg : byte { Hello = 1, Input = 2, Cmd = 3, Welcome = 10, Roster = 11, Snapshot = 12, Spawn = 13, Despawn = 14, Fx = 15, Text = 16, Block = 17, Personal = 18, Reject = 19 }
        enum Cmd : byte { Fire, Reload, Select, Medkit, Interact, Arrest, Hack, Build, Buy, ExitVehicle }
        enum Fx : byte { Tracer, Spark, Sound, Explosion, Rocket, C4 }
        enum Txt : byte { Feed, Banner, News }
        public enum Pm : byte { Toast, Sound, HitMarker, Glitch, Banner }

        public class Conn
        {
            public NetPeer peer;
            public Actor actor;
            public string name = "?";
            public bool ready;
        }

        public static Mode mode = Mode.Offline;
        public static string status = "";
        public static string hostAddresses = "";
        public static readonly List<Conn> conns = new List<Conn>();

        public static bool IsClient { get { return mode == Mode.Client; } }
        public static bool IsHost { get { return mode == Mode.Host; } }
        /// <summary>True on the machine that runs the simulation (host or single player).</summary>
        public static bool Authority { get { return mode != Mode.Client; } }
        public static bool Connecting { get { return pending != null; } }
        public static int RemotePlayers { get { int n = 0; foreach (var c in conns) if (c.ready) n++; return n; } }

        static TcpListener listener;
        static NetPeer server;
        static TcpClient pending;
        static IAsyncResult pendingResult;
        static float connectDeadline, snapTimer, inputTimer;
        static string joinName;
        static Team joinTeam;

        static readonly Dictionary<int, INetObj> objs = new Dictionary<int, INetObj>();
        static readonly Dictionary<int, byte[]> spawnData = new Dictionary<int, byte[]>();
        static readonly List<int> scratchIds = new List<int>();
        static int nextStatic = 100, nextDynamic = 10000;

        static readonly MemoryStream ms = new MemoryStream(1 << 14);
        static readonly BinaryWriter w = new BinaryWriter(ms);

        // ------------------------------------------------------------------ registry

        /// <summary>Call when a world is torn down, before the next one is built.</summary>
        public static void ResetWorld()
        {
            objs.Clear();
            spawnData.Clear();
            nextStatic = 100;
            nextDynamic = 10000;
        }

        /// <summary>Objects created in the same order on every machine (anything built by City or at match start).</summary>
        public static void Register(INetObj o)
        {
            o.NetId = nextStatic++;
            objs[o.NetId] = o;
        }

        public static void RegisterFixed(INetObj o, int id)
        {
            o.NetId = id;
            objs[id] = o;
        }

        public static INetObj Find(int id)
        {
            INetObj o;
            if (!objs.TryGetValue(id, out o)) return null;
            var uo = o as UnityEngine.Object;
            return uo == null ? null : o;
        }

        /// <summary>Create a runtime object (build piece, rig, turret, crate, wallet drop) on every machine.</summary>
        public static INetObj Spawn(byte type, Vector3 pos, float yaw, Team team, int extra, float f, string s)
        {
            if (IsClient) return null;
            int id = nextDynamic++;
            var o = Spawner.Create(type, id, pos, yaw, team, extra, f, s ?? "");
            if (o == null) return null;
            objs[id] = o;
            if (IsHost)
            {
                Begin(Msg.Spawn);
                WriteSpawn(type, id, pos, yaw, team, extra, f, s ?? "");
                // Keep the payload so late joiners can be sent every live object.
                w.Flush();
                var copy = new byte[ms.Length - 5];
                Buffer.BlockCopy(ms.GetBuffer(), 5, copy, 0, copy.Length);
                spawnData[id] = copy;
                SendAll();
            }
            return o;
        }

        static void WriteSpawn(byte type, int id, Vector3 pos, float yaw, Team team, int extra, float f, string s)
        {
            w.Write(type); w.Write(id); W(pos); w.Write(yaw); w.Write((byte)team); w.Write(extra); w.Write(f); w.Write(s);
        }

        static void ReadSpawn(BinaryReader r)
        {
            byte type = r.ReadByte();
            int id = r.ReadInt32();
            Vector3 pos = RV(r);
            float yaw = r.ReadSingle();
            Team team = (Team)r.ReadByte();
            int extra = r.ReadInt32();
            float f = r.ReadSingle();
            string s = r.ReadString();
            if (objs.ContainsKey(id)) return;
            var o = Spawner.Create(type, id, pos, yaw, team, extra, f, s);
            if (o != null) objs[id] = o;
        }

        /// <summary>Remove a replicated object everywhere.</summary>
        public static void Despawn(INetObj o)
        {
            if (o == null) return;
            objs.Remove(o.NetId);
            spawnData.Remove(o.NetId);
            if (IsHost)
            {
                Begin(Msg.Despawn);
                w.Write(o.NetId);
                SendAll();
            }
            var c = o as Component;
            if (c != null) UnityEngine.Object.Destroy(c.gameObject);
        }

        // ------------------------------------------------------------------ message plumbing

        static BinaryWriter Begin(Msg m)
        {
            ms.SetLength(0);
            ms.Position = 0;
            w.Write(0);           // frame length, patched in Finish
            w.Write((byte)m);
            return w;
        }

        static int Finish()
        {
            w.Flush();
            int total = (int)ms.Length;
            int len = total - 4;
            var b = ms.GetBuffer();
            b[0] = (byte)len; b[1] = (byte)(len >> 8); b[2] = (byte)(len >> 16); b[3] = (byte)(len >> 24);
            return total;
        }

        static void SendAll()
        {
            int total = Finish();
            for (int i = 0; i < conns.Count; i++)
                if (conns[i].ready) conns[i].peer.Send(ms.GetBuffer(), total);
        }

        static void SendTo(Conn c)
        {
            int total = Finish();
            c.peer.Send(ms.GetBuffer(), total);
        }

        static void SendServer()
        {
            int total = Finish();
            if (server != null) server.Send(ms.GetBuffer(), total);
        }

        public static void W(Vector3 v) { w.Write(v.x); w.Write(v.y); w.Write(v.z); }
        public static Vector3 RV(BinaryReader r) { return new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); }
        static void W(Color c) { Color32 k = c; w.Write(k.r); w.Write(k.g); w.Write(k.b); w.Write(k.a); }
        static Color RC(BinaryReader r) { return new Color32(r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadByte()); }

        // ------------------------------------------------------------------ session control

        public static bool StartHost()
        {
            Stop();
            try
            {
                listener = new TcpListener(IPAddress.Any, Port);
                listener.Start();
                mode = Mode.Host;
                status = "Hosting on port " + Port;
                hostAddresses = "";
                try
                {
                    foreach (var ip in Dns.GetHostAddresses(Dns.GetHostName()))
                        if (ip.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(ip))
                            hostAddresses += (hostAddresses.Length > 0 ? "  " : "") + ip;
                }
                catch { }
                return true;
            }
            catch (Exception e)
            {
                listener = null;
                mode = Mode.Offline;
                status = "Could not open port " + Port + " (" + e.Message + ") - playing offline";
                return false;
            }
        }

        public static void Connect(string address, string name, Team team)
        {
            Stop();
            joinName = name;
            joinTeam = team;
            try
            {
                pending = new TcpClient();
                pendingResult = pending.BeginConnect(address.Trim(), Port, null, null);
                connectDeadline = Time.unscaledTime + 6f;
                status = "Connecting to " + address + "...";
            }
            catch (Exception e)
            {
                pending = null;
                status = "Connect failed: " + e.Message;
            }
        }

        public static void Stop()
        {
            foreach (var c in conns) c.peer.Close();
            conns.Clear();
            if (listener != null) { try { listener.Stop(); } catch { } listener = null; }
            if (server != null) { server.Close(); server = null; }
            if (pending != null) { try { pending.Close(); } catch { } pending = null; }
            mode = Mode.Offline;
        }

        /// <summary>Pump the network. Called every frame by the GameManager.</summary>
        public static void Tick()
        {
            float dt = Time.unscaledDeltaTime;
            if (pending != null) TickConnecting();
            if (mode == Mode.Host) TickHost(dt);
            else if (mode == Mode.Client) TickClient(dt);
        }

        static void TickConnecting()
        {
            if (pendingResult.IsCompleted)
            {
                try
                {
                    pending.EndConnect(pendingResult);
                    server = new NetPeer(pending);
                    pending = null;
                    mode = Mode.Client;
                    status = "Connected - waiting for the host";
                    Begin(Msg.Hello);
                    w.Write(Version);
                    w.Write(joinName ?? "Player");
                    w.Write((byte)joinTeam);
                    SendServer();
                }
                catch (Exception e)
                {
                    pending = null;
                    status = "Connect failed: " + e.Message;
                }
            }
            else if (Time.unscaledTime > connectDeadline)
            {
                try { pending.Close(); } catch { }
                pending = null;
                status = "Connect failed: no answer (check the IP, port " + Port + " and the host's firewall)";
            }
        }

        // ------------------------------------------------------------------ host

        static void TickHost(float dt)
        {
            try
            {
                while (listener != null && listener.Pending())
                    conns.Add(new Conn { peer = new NetPeer(listener.AcceptTcpClient()) });
            }
            catch { }

            for (int i = conns.Count - 1; i >= 0; i--)
            {
                var c = conns[i];
                c.peer.Poll(r => HostHandle(c, r));
                if (c.peer.Dead) Drop(c);
            }

            var gm = GameManager.I;
            snapTimer += dt;
            if (snapTimer >= SnapshotRate && gm != null && gm.state != GameManager.State.Menu)
            {
                snapTimer = 0;
                if (RemotePlayers > 0) SendSnapshot(gm);
            }
        }

        static void Drop(Conn c)
        {
            conns.Remove(c);
            c.peer.Close();
            if (c.actor != null)
            {
                HUD.Feed(c.name + " left the game", Color.gray);
                if (GameManager.I != null) GameManager.I.ReleaseRemote(c.actor);
                SendRoster();
            }
        }

        static void HostHandle(Conn c, BinaryReader r)
        {
            var gm = GameManager.I;
            Msg m = (Msg)r.ReadByte();
            if (m == Msg.Hello)
            {
                int ver = r.ReadInt32();
                string name = r.ReadString();
                Team team = (Team)r.ReadByte();
                if (name.Length > 16) name = name.Substring(0, 16);
                if (name.Trim().Length == 0) name = "Player";
                Actor a = ver == Version && gm != null && gm.Playing ? gm.AssignRemote(team, c) : null;
                if (a == null)
                {
                    Begin(Msg.Reject);
                    w.Write(ver != Version ? "Version mismatch - host and client need the same build" : "Server is full or not in a match");
                    SendTo(c);
                    return;
                }
                c.actor = a;
                c.name = name;
                a.displayName = name;
                c.ready = true;
                SendWelcome(c);
                SendRoster();
                HUD.Feed(name + " joined the " + World.TeamName(a.team), World.TeamColor(a.team));
                return;
            }
            var actor = c.actor;
            if (actor == null || gm == null) return;

            if (m == Msg.Input)
            {
                Vector3 pos = RV(r);
                float yaw = r.ReadSingle(), pitch = r.ReadSingle();
                byte ack = r.ReadByte();
                float throttle = r.ReadSByte(), steer = r.ReadSByte();
                bool brake = r.ReadBoolean();
                actor.hackTargetId = r.ReadInt32();
                actor.hackProgress = r.ReadSingle();
                if (actor.vehicle != null) actor.vehicle.Drive(throttle, steer, brake);
                else if (!actor.dead && ack == actor.teleportSeq)
                {
                    actor.transform.position = pos;
                    actor.yaw = yaw;
                    actor.transform.rotation = Quaternion.Euler(0, yaw, 0);
                }
                actor.pitch = pitch;
                return;
            }
            if (m != Msg.Cmd || !gm.Playing) return;

            switch ((Cmd)r.ReadByte())
            {
                case Cmd.Fire:
                {
                    Vector3 dir = RV(r);
                    if (dir.sqrMagnitude > 0.01f) actor.Fire(actor.EyePos, dir.normalized);
                    break;
                }
                case Cmd.Reload: actor.StartReload(); break;
                case Cmd.Select: actor.Select(r.ReadByte()); break;
                case Cmd.Medkit: actor.UseMedkit(); break;
                case Cmd.Interact:
                {
                    var it = Find(r.ReadInt32()) as IInteractable;
                    if (it != null && it.Prompt(actor) != null && (it.InteractPoint - actor.Chest).magnitude < it.InteractRange + 3f) it.Interact(actor);
                    break;
                }
                case Cmd.Arrest:
                {
                    var t = gm.ActorAt(r.ReadByte());
                    if (t != null && actor.team == Team.Cops && t.stunTimer > 0 && (t.transform.position - actor.transform.position).sqrMagnitude < 20f) t.Arrest(actor);
                    break;
                }
                case Cmd.Hack:
                {
                    var h = Find(r.ReadInt32()) as IHackable;
                    if (h != null) actor.CompleteHack(h, 5f);
                    break;
                }
                case Cmd.Build:
                {
                    int kind = r.ReadByte();
                    Vector3 pos = RV(r);
                    float yaw = r.ReadSingle();
                    BuildPiece.TryPlace(actor, kind, pos, yaw);
                    break;
                }
                case Cmd.Buy: Shop.Buy(actor, r.ReadByte()); break;
                case Cmd.ExitVehicle: if (actor.vehicle != null) actor.vehicle.Exit(); break;
            }
        }

        static void SendWelcome(Conn c)
        {
            var gm = GameManager.I;
            Begin(Msg.Welcome);
            w.Write(gm.seed);
            w.Write((byte)c.actor.NetId);
            WriteRoster(gm);
            w.Write(spawnData.Count);
            foreach (var kv in spawnData) w.Write(kv.Value);
            SendTo(c);
        }

        static void WriteRoster(GameManager gm)
        {
            for (int i = 0; i < GameManager.Slots; i++)
            {
                var a = gm.ActorAt(i);
                w.Write(a != null ? a.displayName : "?");
                w.Write(a != null && a.IsHuman);
            }
        }

        public static void SendRoster()
        {
            var gm = GameManager.I;
            if (!IsHost || gm == null || !gm.Playing && gm.state != GameManager.State.Over) return;
            Begin(Msg.Roster);
            WriteRoster(gm);
            SendAll();
        }

        /// <summary>After the host rebuilds the world for a new match, hand every client their slot again.</summary>
        public static void RewelcomeAll()
        {
            if (!IsHost) return;
            var gm = GameManager.I;
            foreach (var c in conns)
            {
                if (!c.ready) continue;
                c.actor = gm.AssignRemote(c.actor != null ? c.actor.team : Team.Cops, c);
                if (c.actor == null) { c.peer.Close(); continue; }
                c.actor.displayName = c.name;
                SendWelcome(c);
            }
            SendRoster();
        }

        static void SendSnapshot(GameManager gm)
        {
            Begin(Msg.Snapshot);
            gm.NetWriteGlobals(w);
            w.Flush();
            long countPos = ms.Position;
            w.Write((ushort)0);
            int count = 0;
            scratchIds.Clear();
            foreach (var kv in objs)
            {
                var o = kv.Value;
                if ((o as UnityEngine.Object) == null) { scratchIds.Add(kv.Key); continue; }
                if (!o.NetSync) continue;
                w.Write(kv.Key);
                w.Flush();
                long lenPos = ms.Position;
                w.Write((ushort)0);
                o.NetWrite(w);
                w.Flush();
                long end = ms.Position;
                ms.Position = lenPos;
                w.Write((ushort)(end - lenPos - 2));
                w.Flush();
                ms.Position = end;
                count++;
            }
            long tail = ms.Position;
            ms.Position = countPos;
            w.Write((ushort)count);
            w.Flush();
            ms.Position = tail;
            SendAll();
            for (int i = 0; i < scratchIds.Count; i++) { objs.Remove(scratchIds[i]); spawnData.Remove(scratchIds[i]); }
        }

        // ------------------------------------------------------------------ client

        static void TickClient(float dt)
        {
            var gm = GameManager.I;
            if (server == null) return;
            server.Poll(ClientHandle);
            if (server == null) return;          // a handler disconnected us
            if (server.Dead)
            {
                Stop();
                if (gm != null) gm.OnDisconnected("Lost connection to the host");
                return;
            }
            inputTimer += dt;
            if (inputTimer >= InputRate && gm != null && gm.player != null && gm.state != GameManager.State.Menu)
            {
                inputTimer = 0;
                var p = gm.player;
                var pc = PlayerController.I;
                Begin(Msg.Input);
                W(p.transform.position);
                w.Write(p.yaw);
                w.Write(p.pitch);
                w.Write(p.teleportSeq);
                w.Write((sbyte)(pc != null ? pc.driveThrottle : 0));
                w.Write((sbyte)(pc != null ? pc.driveSteer : 0));
                w.Write(pc != null && pc.driveBrake);
                w.Write(p.hackTargetId);
                w.Write(p.hackProgress);
                SendServer();
            }
        }

        static void ClientHandle(BinaryReader r)
        {
            var gm = GameManager.I;
            if (gm == null) return;
            switch ((Msg)r.ReadByte())
            {
                case Msg.Welcome:
                {
                    int seed = r.ReadInt32();
                    int index = r.ReadByte();
                    gm.ClientBuild(seed, index);
                    ReadRoster(gm, r);
                    int n = r.ReadInt32();
                    for (int i = 0; i < n; i++) ReadSpawn(r);
                    status = "Connected";
                    break;
                }
                case Msg.Reject:
                {
                    string why = r.ReadString();
                    Stop();
                    gm.OnDisconnected(why);
                    break;
                }
                case Msg.Roster: ReadRoster(gm, r); break;
                case Msg.Snapshot:
                {
                    if (gm.state == GameManager.State.Menu) break;
                    gm.NetReadGlobals(r);
                    int count = r.ReadUInt16();
                    var stream = r.BaseStream;
                    for (int i = 0; i < count; i++)
                    {
                        int id = r.ReadInt32();
                        int len = r.ReadUInt16();
                        long start = stream.Position;
                        var o = Find(id);
                        if (o != null)
                        {
                            try { o.NetRead(r); }
                            catch (Exception e) { Debug.LogWarning("Net: snapshot read failed for " + id + " - " + e.Message); }
                        }
                        stream.Position = start + len;
                    }
                    break;
                }
                case Msg.Spawn: ReadSpawn(r); break;
                case Msg.Despawn:
                {
                    int id = r.ReadInt32();
                    var o = Find(id);
                    objs.Remove(id);
                    var c = o as Component;
                    if (c != null) UnityEngine.Object.Destroy(c.gameObject);
                    break;
                }
                case Msg.Fx:
                    switch ((Fx)r.ReadByte())
                    {
                        case Fx.Tracer: { Vector3 a = RV(r), b = RV(r); Combat.TracerLocal(a, b, RC(r)); break; }
                        case Fx.Spark: { Vector3 a = RV(r); Color c = RC(r); Combat.SparkLocal(a, c, r.ReadSingle(), r.ReadSingle()); break; }
                        case Fx.Sound: { string n = r.ReadString(); Vector3 a = RV(r); Sfx.PlayLocal(n, a, r.ReadSingle()); break; }
                        case Fx.Explosion: { Vector3 a = RV(r); Combat.ExplosionFx(a, r.ReadSingle()); break; }
                        case Fx.Rocket: { Vector3 a = RV(r), v = RV(r); Projectile.Launch(a, v, null, true); break; }
                        case Fx.C4: { Vector3 a = RV(r); C4Charge.Place(a, null, true); break; }
                    }
                    break;
                case Msg.Text:
                {
                    Txt t = (Txt)r.ReadByte();
                    string s = r.ReadString();
                    Color c = RC(r);
                    if (t == Txt.Feed) HUD.FeedLocal(s, c);
                    else if (t == Txt.Banner) HUD.BannerLocal(s, c);
                    else { Economy.News = s; Economy.NewsUntil = Time.time + 9f; }
                    break;
                }
                case Msg.Personal:
                {
                    Pm t = (Pm)r.ReadByte();
                    string s = r.ReadString();
                    Color c = RC(r);
                    float f = r.ReadSingle();
                    ShowPersonal(t, s, c, f);
                    break;
                }
                case Msg.Block:
                {
                    var b = new Block { index = r.ReadInt32(), nonce = r.ReadInt32(), hash = r.ReadString(), prev = r.ReadString(), miner = r.ReadString(), time = Time.time, txs = new List<Tx>() };
                    int n = r.ReadByte();
                    for (int i = 0; i < n; i++)
                        b.txs.Add(new Tx { from = r.ReadString(), to = r.ReadString(), amount = r.ReadSingle(), memo = r.ReadString() });
                    Economy.Chain.Add(b);
                    if (Economy.Chain.Count > 40) Economy.Chain.RemoveAt(0);
                    break;
                }
            }
        }

        static void ReadRoster(GameManager gm, BinaryReader r)
        {
            for (int i = 0; i < GameManager.Slots; i++)
            {
                string name = r.ReadString();
                bool human = r.ReadBoolean();
                var a = gm.ActorAt(i);
                if (a == null) continue;
                a.displayName = name;
                a.remoteHuman = human;
            }
        }

        // ------------------------------------------------------------------ player commands (client sends, host/offline executes)

        static BinaryWriter BeginCmd(Cmd c)
        {
            Begin(Msg.Cmd);
            w.Write((byte)c);
            return w;
        }

        public static void DoFire(Actor a, Vector3 dir)
        {
            if (IsClient) { BeginCmd(Cmd.Fire); W(dir); SendServer(); }
            else a.Fire(a.EyePos, dir);
        }

        public static void DoReload(Actor a)
        {
            if (IsClient) { BeginCmd(Cmd.Reload); SendServer(); }
            else a.StartReload();
        }

        public static void DoSelect(Actor a, int i)
        {
            if (i < 0 || i >= a.weapons.Count) return;
            a.Select(i);     // predicted locally; the next snapshot confirms it
            if (IsClient) { BeginCmd(Cmd.Select); w.Write((byte)i); SendServer(); }
        }

        public static void DoMedkit(Actor a)
        {
            if (IsClient) { BeginCmd(Cmd.Medkit); SendServer(); }
            else a.UseMedkit();
        }

        public static void DoInteract(Actor a, IInteractable it)
        {
            if (it is ShopTerminal) { it.Interact(a); return; }
            if (IsClient)
            {
                var n = it as INetObj;
                if (n == null) return;
                BeginCmd(Cmd.Interact); w.Write(n.NetId); SendServer();
            }
            else it.Interact(a);
        }

        public static void DoArrest(Actor cop, Actor target)
        {
            if (IsClient) { BeginCmd(Cmd.Arrest); w.Write((byte)target.NetId); SendServer(); }
            else target.Arrest(cop);
        }

        public static void DoHack(Actor a, IHackable h)
        {
            if (IsClient)
            {
                var n = h as INetObj;
                if (n == null) return;
                BeginCmd(Cmd.Hack); w.Write(n.NetId); SendServer();
            }
            else a.CompleteHack(h, 2f);
        }

        public static void DoBuild(Actor a, int kind, Vector3 pos, float yaw)
        {
            if (IsClient) { BeginCmd(Cmd.Build); w.Write((byte)kind); W(pos); w.Write(yaw); SendServer(); }
            else BuildPiece.TryPlace(a, kind, pos, yaw);
        }

        public static void DoBuy(Actor a, int item)
        {
            if (IsClient) { BeginCmd(Cmd.Buy); w.Write((byte)item); SendServer(); }
            else Shop.Buy(a, item);
        }

        public static void DoExitVehicle(Actor a)
        {
            if (IsClient) { BeginCmd(Cmd.ExitVehicle); SendServer(); }
            else if (a.vehicle != null) a.vehicle.Exit();
        }

        // ------------------------------------------------------------------ host -> everyone effects

        public static void FxTracer(Vector3 a, Vector3 b, Color c)
        {
            if (!IsHost || RemotePlayers == 0) return;
            Begin(Msg.Fx); w.Write((byte)Fx.Tracer); W(a); W(b); W(c); SendAll();
        }

        public static void FxSpark(Vector3 a, Color c, float size, float life)
        {
            if (!IsHost || RemotePlayers == 0) return;
            Begin(Msg.Fx); w.Write((byte)Fx.Spark); W(a); W(c); w.Write(size); w.Write(life); SendAll();
        }

        public static void FxSound(string name, Vector3 at, float vol)
        {
            if (!IsHost || RemotePlayers == 0) return;
            Begin(Msg.Fx); w.Write((byte)Fx.Sound); w.Write(name); W(at); w.Write(vol); SendAll();
        }

        public static void FxExplosion(Vector3 at, float radius)
        {
            if (!IsHost || RemotePlayers == 0) return;
            Begin(Msg.Fx); w.Write((byte)Fx.Explosion); W(at); w.Write(radius); SendAll();
        }

        public static void FxRocket(Vector3 from, Vector3 velocity)
        {
            if (!IsHost || RemotePlayers == 0) return;
            Begin(Msg.Fx); w.Write((byte)Fx.Rocket); W(from); W(velocity); SendAll();
        }

        public static void FxC4(Vector3 at)
        {
            if (!IsHost || RemotePlayers == 0) return;
            Begin(Msg.Fx); w.Write((byte)Fx.C4); W(at); SendAll();
        }

        public static void TextFeed(string s, Color c) { Text(Txt.Feed, s, c); }
        public static void TextBanner(string s, Color c) { Text(Txt.Banner, s, c); }
        public static void TextNews(string s) { Text(Txt.News, s, Color.white); }

        static void Text(Txt t, string s, Color c)
        {
            if (!IsHost || RemotePlayers == 0) return;
            Begin(Msg.Text); w.Write((byte)t); w.Write(s); W(c); SendAll();
        }

        public static void SendBlock(Block b)
        {
            if (!IsHost || RemotePlayers == 0) return;
            Begin(Msg.Block);
            w.Write(b.index); w.Write(b.nonce); w.Write(b.hash); w.Write(b.prev); w.Write(b.miner);
            int n = Mathf.Min(12, b.txs.Count);
            w.Write((byte)n);
            for (int i = b.txs.Count - n; i < b.txs.Count; i++)
            {
                var t = b.txs[i];
                w.Write(t.from); w.Write(t.to); w.Write(t.amount); w.Write(t.memo);
            }
            SendAll();
        }

        /// <summary>A message for one human only: shown here if it's the local player, sent if it's a remote one.</summary>
        public static void Personal(Actor a, Pm kind, string text, Color color, float f = 1f)
        {
            if (a == null) return;
            if (a.isPlayer) { ShowPersonal(kind, text, color, f); return; }
            var c = a.remote;
            if (c == null || !IsHost) return;
            Begin(Msg.Personal); w.Write((byte)kind); w.Write(text ?? ""); W(color); w.Write(f); SendTo(c);
        }

        static void ShowPersonal(Pm kind, string text, Color color, float f)
        {
            switch (kind)
            {
                case Pm.Toast: HUD.Toast(text, color); break;
                case Pm.Sound: Sfx.Play2D(text, f); break;
                case Pm.HitMarker: if (PlayerController.I != null) PlayerController.I.hitMarker = 0.18f; break;
                case Pm.Glitch: HUD.glitch = f; break;
                case Pm.Banner: HUD.BannerLocal(text, color); break;
            }
        }
    }
}
