using System.IO;
using UnityEngine;

namespace CryptoHeist
{
    /// <summary>Creates runtime-spawned objects identically on the host and on every client.</summary>
    public static class Spawner
    {
        public const byte Piece = 0, Rig = 1, TurretKit = 2, Crate = 3, Drop = 4;

        public static INetObj Create(byte type, int id, Vector3 pos, float yaw, Team team, int extra, float f, string s)
        {
            if (World.Root == null) return null;
            INetObj o = null;
            switch (type)
            {
                case Piece: o = BuildPiece.Create(pos, yaw, extra, team); break;
                case Rig: o = PlayerRig.Create(pos, yaw, team, s); break;
                case TurretKit:
                    o = Turret.Create(World.Root, pos, team, World.TeamName(team) + " auto-turret", true);
                    break;
                case Crate:
                {
                    var c = SupplyCrate.Create(pos);
                    if (Raids.I != null) Raids.I.crate = c;
                    o = c;
                    break;
                }
                case Drop: o = WalletDrop.Create(pos, f, s); break;
            }
            if (o != null) o.NetId = id;
            return o;
        }
    }

    /// <summary>
    /// Base building, Rust style: wood and metal walls, team-locked doors, roofs and ramps.
    /// Bullets barely scratch metal - bring C4 or rockets, or hack the door lock.
    /// </summary>
    public class BuildPiece : MonoBehaviour, IDamageable, IStructure, IHackable, INetObj
    {
        public const int Wall = 0, MetalWall = 1, Door = 2, Roof = 3, Ramp = 4, RigKit = 5, TurretKit = 6, Kinds = 7;
        public static readonly string[] Names = { "WOOD WALL", "METAL WALL", "LOCKED DOOR", "ROOF", "RAMP", "MINING RIG", "AUTO-TURRET" };
        public static readonly int[] Cost = { 1, 3, 3, 1, 1, 0, 0 };
        static readonly float[] MaxHp = { 220f, 900f, 600f, 300f, 220f };
        static readonly float[] BulletFactor = { 0.5f, 0.08f, 0.15f, 0.4f, 0.5f };

        public float hp;
        public Team team;
        public int kind;
        Transform slab;
        float hackedUntil, openAmount;
        bool netHackedOpen;

        static Material Mat(int kind, Team team)
        {
            if (kind == MetalWall || kind == Door) return Art.Lit(team == Team.Cops ? new Color(0.42f, 0.47f, 0.56f) : new Color(0.5f, 0.45f, 0.42f));
            return Art.Lit(team == Team.Cops ? new Color(0.5f, 0.42f, 0.3f) : new Color(0.56f, 0.38f, 0.24f));
        }

        /// <summary>A textured box when a library material name is given, otherwise a plain coloured one.</summary>
        static GameObject Part(Transform t, string tex, Vector3 pos, Vector3 size, Material mat, bool collider)
        {
            return tex != null ? Art.BoxUV(t, pos, size, tex, collider) : Art.Box(t, pos, size, mat, collider);
        }

        /// <summary>Builds the shape. Pass tex for a real piece; without it this is the translucent placement ghost.</summary>
        public static GameObject MakeVisual(Transform parent, int kind, Material mat, bool collider, out Transform doorSlab, string tex = null)
        {
            doorSlab = null;
            var t = Art.Empty("Build", parent, Vector3.zero);
            switch (kind)
            {
                case Wall:
                    Part(t, tex, new Vector3(0, 1.5f, 0), new Vector3(4f, 3f, 0.3f), mat, collider);
                    break;
                case MetalWall:
                    Part(t, tex, new Vector3(0, 1.5f, 0), new Vector3(4f, 3f, 0.34f), mat, collider);
                    for (int i = -1; i <= 1; i++) Part(t, tex, new Vector3(i * 1.6f, 1.5f, 0), new Vector3(0.18f, 3f, 0.42f), mat, false);
                    break;
                case Door:
                    Part(t, tex, new Vector3(-1.45f, 1.5f, 0), new Vector3(1.1f, 3f, 0.34f), mat, collider);
                    Part(t, tex, new Vector3(1.45f, 1.5f, 0), new Vector3(1.1f, 3f, 0.34f), mat, collider);
                    Part(t, tex, new Vector3(0, 2.7f, 0), new Vector3(1.8f, 0.6f, 0.34f), mat, collider);
                    doorSlab = Part(t, tex, new Vector3(0, 1.2f, 0), new Vector3(1.8f, 2.4f, 0.2f), mat, collider).transform;
                    break;
                case Roof:
                    Part(t, tex, new Vector3(0, 3.1f, 0), new Vector3(4f, 0.25f, 4f), mat, collider);
                    break;
                case Ramp:
                {
                    var ramp = Part(t, tex, new Vector3(0, 1.45f, 0), new Vector3(3.8f, 0.3f, 5.1f), mat, collider);
                    ramp.transform.localRotation = Quaternion.Euler(-35f, 0, 0);
                    break;
                }
                case RigKit:
                    Part(t, tex, new Vector3(0, 0.75f, 0), new Vector3(1.4f, 1.5f, 1.1f), mat, false);
                    break;
                default:
                    Part(t, tex, new Vector3(0, 0.95f, 0), new Vector3(0.95f, 1.9f, 0.95f), mat, false);
                    break;
            }
            return t.gameObject;
        }

        public static BuildPiece Create(Vector3 pos, float yaw, int kind, Team team)
        {
            kind = Mathf.Clamp(kind, 0, Ramp);
            Transform slab;
            var g = MakeVisual(World.Root, kind, Mat(kind, team), true, out slab, kind == MetalWall || kind == Door ? "wall_steel" : "wall_wood");
            g.transform.position = pos;
            g.transform.rotation = Quaternion.Euler(0, yaw, 0);
            var b = g.AddComponent<BuildPiece>();
            b.team = team;
            b.kind = kind;
            b.hp = MaxHp[kind];
            b.slab = slab;
            // Team stripe so you can tell whose base it is.
            if (kind != Ramp && kind != Roof)
                Art.Box(g.transform, new Vector3(0, 2.92f, 0), new Vector3(kind == Door ? 1.8f : 4.02f, 0.14f, 0.4f), Art.Unlit(World.TeamColor(team)), false);
            if (kind == Door)
            {
                Art.Box(slab, new Vector3(0.36f, 0, 0.6f), new Vector3(0.12f, 0.1f, 0.5f), Art.Unlit(World.HackColor), false);   // keypad
                Art.Box(slab, new Vector3(0.36f, 0, -0.6f), new Vector3(0.12f, 0.1f, 0.5f), Art.Unlit(World.HackColor), false);
                World.Hackables.Add(b);
            }
            Sfx.PlayLocal("build", pos, 0.9f);
            return b;
        }

        void OnDisable() { if (kind == Door) World.Hackables.Remove(this); }

        /// <summary>Host-side placement with resource and range checks.</summary>
        public static bool TryPlace(Actor a, int kind, Vector3 pos, float yaw)
        {
            if (a == null || a.dead || a.vehicle != null || kind < 0 || kind >= Kinds) return false;
            if ((pos - a.transform.position).magnitude > 10f || !City.InBounds(pos)) return false;
            if (kind == RigKit)
            {
                if (a.rigKits <= 0) { a.Toast("No mining rig kits - buy one in the shop (B)", Color.gray); return false; }
                a.rigKits--;
                Net.Spawn(Spawner.Rig, pos, yaw, a.team, 0, 0, a.displayName);
                a.Toast("Rig placed. Slot GPUs into it with E", World.CoinColor);
            }
            else if (kind == TurretKit)
            {
                if (a.turretKits <= 0) { a.Toast("No turret kits - buy one in the shop (B)", Color.gray); return false; }
                a.turretKits--;
                Net.Spawn(Spawner.TurretKit, pos, yaw, a.team, 0, 0, "");
            }
            else
            {
                if (a.mats < Cost[kind]) { a.Toast("Not enough build materials - buy more in the shop (B)", Color.gray); return false; }
                a.mats -= Cost[kind];
                Net.Spawn(Spawner.Piece, pos, yaw, a.team, kind, 0, "");
            }
            return true;
        }

        void Update()
        {
            if (kind != Door) return;
            // The lock opens for the owning team, or for anyone while it is hacked.
            bool open = Net.IsClient ? netHackedOpen : Time.time < hackedUntil;
            if (!open)
            {
                var actors = World.Actors;
                for (int i = 0; i < actors.Count; i++)
                {
                    var a = actors[i];
                    if (a.dead || a.team != team) continue;
                    Vector3 d = a.transform.position - transform.position;
                    if (Mathf.Abs(d.y) < 2.5f && d.x * d.x + d.z * d.z < 7.5f) { open = true; break; }
                }
            }
            openAmount = Mathf.MoveTowards(openAmount, open ? 1f : 0f, Time.deltaTime * 3f);
            slab.localPosition = new Vector3(0, 1.2f + openAmount * 2.3f, 0);
        }

        public void TakeDamage(float amount, Actor attacker, Vector3 point)
        {
            if (!Net.Authority) return;
            if (!Combat.InExplosion) amount *= BulletFactor[kind];
            hp -= amount;
            if (hp > 0) return;
            Combat.Spark(transform.position + Vector3.up * 1.5f, new Color(0.8f, 0.7f, 0.5f), 1.6f, 0.15f);
            Sfx.Play("build", transform.position, 1f);
            Net.Despawn(this);
        }

        // Only doors are hackable: breach the lock and it stands open for 25 seconds.
        public string HackName { get { return "door lock"; } }
        public int HackDifficulty { get { return 6; } }
        public Vector3 HackPoint { get { return transform.position + Vector3.up * 1.3f; } }
        public bool CanHack(Actor hacker) { return kind == Door && hacker.team != team && Time.time >= hackedUntil; }
        public void OnHacked(Actor hacker)
        {
            hackedUntil = Time.time + 25f;
            hacker.hacks++;
            HUD.Feed(hacker.displayName + " hacked a base door", World.HackColor);
            Sfx.Play("hack", transform.position, 0.8f);
        }

        public int NetId { get; set; }
        public bool NetSync { get { return kind == Door; } }
        public void NetWrite(BinaryWriter w) { w.Write(Time.time < hackedUntil); }
        public void NetRead(BinaryReader r) { netHackedOpen = r.ReadBoolean(); }
    }

    /// <summary>
    /// A player-owned mining rig. Slot up to six GPUs into it and it mines SPC into
    /// its own wallet; teammates collect it, enemies can drain it with the hacking
    /// device, rip the GPUs out, or just blow it up. Protect it.
    /// </summary>
    public class PlayerRig : MonoBehaviour, IDamageable, IStructure, IHackable, IInteractable, INetObj
    {
        public const int MaxGpus = 6;
        public const float PerGpuPerSecond = 0.025f, Capacity = 60f;

        public Team team;
        public string owner;
        public int gpus;
        public float stored, hp = 260f;
        Transform[] slots;
        GameObject[] cards = new GameObject[MaxGpus];
        Renderer led;
        int shownGpus = -1;

        public static PlayerRig Create(Vector3 pos, float yaw, Team team, string owner)
        {
            var t = Art.Empty(owner + "'s rig", World.Root, pos);
            t.rotation = Quaternion.Euler(0, yaw, 0);
            var r = t.gameObject.AddComponent<PlayerRig>();
            r.team = team;
            r.owner = owner;
            Models.Rig(t, out r.slots, out r.led);
            Art.Collider(t, new Vector3(0, 0.75f, 0), new Vector3(1.4f, 1.5f, 1.1f));
            Art.Box(t, new Vector3(0, 0.05f, 0), new Vector3(1.7f, 0.1f, 1.4f), Art.Unlit(World.TeamColor(team)), false);
            Sfx.PlayLocal("build", pos, 0.9f);
            return r;
        }

        void OnEnable() { World.Hackables.Add(this); World.Interactables.Add(this); World.Rigs.Add(this); }
        void OnDisable() { World.Hackables.Remove(this); World.Interactables.Remove(this); World.Rigs.Remove(this); }

        void Update()
        {
            if (gpus != shownGpus)
            {
                shownGpus = gpus;
                for (int i = 0; i < MaxGpus && i < slots.Length; i++)
                {
                    bool want = i < gpus;
                    if (want && cards[i] == null) cards[i] = Models.Gpu(slots[i]);
                    else if (!want && cards[i] != null) { Destroy(cards[i]); cards[i] = null; }
                }
                led.sharedMaterial = Art.Unlit(gpus > 0 ? Color.green : new Color(0.5f, 0.4f, 0.1f));
            }
            if (!Net.Authority || GameManager.I == null || !GameManager.I.Playing) return;
            if (gpus > 0 && stored < Capacity)
            {
                float mined = gpus * PerGpuPerSecond * Time.deltaTime;
                stored += mined;
                Economy.TeamScore[(int)team] += mined;      // mined coin counts for the team as soon as it exists
            }
        }

        public void TakeDamage(float amount, Actor attacker, Vector3 point)
        {
            if (!Net.Authority || hp <= 0) return;
            if (!Combat.InExplosion) amount *= 0.35f;
            hp -= amount;
            if (hp > 0) return;
            HUD.Feed(owner + "'s mining rig was destroyed" + (attacker != null ? " by " + attacker.displayName : ""), new Color(1f, 0.6f, 0.2f));
            if (stored > 0.1f)
            {
                Economy.TeamScore[(int)team] -= stored;
                Net.Spawn(Spawner.Drop, transform.position + Vector3.up * 0.6f, 0, team, 0, stored, owner + "'s rig");
            }
            Combat.ExplosionFx(transform.position + Vector3.up, 2.5f);
            Net.FxExplosion(transform.position + Vector3.up, 2.5f);
            Net.Despawn(this);
        }

        // Hacking device: drain whatever the rig has mined.
        public string HackName { get { return owner + "'s rig wallet (" + stored.ToString("0.0") + " SPC)"; } }
        public int HackDifficulty { get { return 4; } }
        public Vector3 HackPoint { get { return transform.position + Vector3.up * 1.2f; } }
        public bool CanHack(Actor hacker) { return hacker.team != team && stored > 0.2f; }
        public void OnHacked(Actor hacker)
        {
            float amt = stored;
            stored = 0;
            Economy.TeamScore[(int)team] -= amt;
            Economy.Pay(hacker, amt, "Rig wallet drained: " + owner, owner + "-RIG");
            hacker.hacks++;
            if (hacker.team == Team.Robbers && Raids.I != null) Raids.I.AddHeat(6f);
            HUD.Feed(hacker.displayName + " drained " + owner + "'s rig (" + amt.ToString("0.0") + " SPC)", World.HackColor);
        }

        public Vector3 InteractPoint { get { return transform.position + Vector3.up; } }
        public float InteractRange { get { return 3f; } }
        public float HoldTime { get { return 0.7f; } }

        public string Prompt(Actor a)
        {
            if (a.team == team)
            {
                if (stored >= 0.5f) return "Hold E - collect " + stored.ToString("0.00") + " SPC  (" + gpus + "/" + MaxGpus + " GPUs)";
                if (a.gpus > 0 && gpus < MaxGpus) return "Hold E - install GPU  (" + gpus + "/" + MaxGpus + ")";
                return null;
            }
            return gpus > 0 ? "Hold E - rip out a GPU  (" + gpus + " left)" : null;
        }

        public void Interact(Actor a)
        {
            if (a.team == team)
            {
                if (stored >= 0.5f)
                {
                    float amt = stored;
                    stored = 0;
                    Economy.TeamScore[(int)team] -= amt;       // Pay adds it back as wallet coin
                    Economy.Pay(a, amt, "Mined SPC collected", owner + "-RIG");
                }
                else if (a.gpus > 0 && gpus < MaxGpus)
                {
                    a.gpus--;
                    gpus++;
                    Sfx.Play("build", transform.position, 0.6f);
                    a.Toast("GPU installed: " + gpus + "/" + MaxGpus + "  (" + (gpus * PerGpuPerSecond * 60f).ToString("0.0") + " SPC/min)", World.CoinColor);
                }
            }
            else if (gpus > 0)
            {
                gpus--;
                a.gpus++;
                a.revealTimer = Mathf.Max(a.revealTimer, 8f);
                a.AddWanted(1);
                Sfx.Play("build", transform.position, 0.6f);
                a.Toast("GPU stolen - slot it into your own rig", World.CoinColor);
                HUD.Feed(a.displayName + " stole a GPU from " + owner + "'s rig", World.HackColor);
            }
        }

        public int NetId { get; set; }
        public bool NetSync { get { return true; } }
        public void NetWrite(BinaryWriter w) { w.Write((byte)gpus); w.Write(stored); }
        public void NetRead(BinaryReader r) { gpus = r.ReadByte(); stored = r.ReadSingle(); }
    }
}
