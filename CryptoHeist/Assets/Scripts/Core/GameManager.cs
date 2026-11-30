using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CryptoHeist
{
    /// <summary>
    /// Entry point. Press Play in any scene (even an empty one) and this builds the
    /// camera, lighting, city, teams and UI from code.
    /// </summary>
    public static class Bootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (GameManager.I != null) return;
            // The game brings its own camera and sun; switch off whatever the open scene had.
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
            {
                // A root object called "Environment" is yours: its camera, sun, sky and post-processing are kept and used.
                if (go.name == "Environment") { GameManager.UserEnvironment = go; continue; }
                if (go.GetComponentInChildren<Camera>() != null || go.GetComponentInChildren<Light>() != null || go.GetComponentInChildren<AudioListener>() != null)
                    go.SetActive(false);
            }
            var g = new GameObject("CryptoHeist");
            Object.DontDestroyOnLoad(g);
            g.AddComponent<GameManager>();
        }
    }

    public class GameManager : MonoBehaviour
    {
        public static GameManager I;
        /// <summary>Optional scene object named "Environment" holding your own camera and lighting.</summary>
        public static GameObject UserEnvironment;
        public enum State { Menu, Playing, Over }

        public const float MatchLength = 1200f;
        public const int TeamSize = 6, Slots = 12;

        public State state = State.Menu;
        public Actor player;
        public Camera cam;
        public bool paused;
        public float timeLeft;
        public int difficulty = 1;
        public float botDamageMult = 0.65f;
        public int seed = 1337;

        readonly Actor[] actors = new Actor[Slots];
        float salaryTimer, menuAngle;

        static readonly string[] CopNames = { "Sgt. Vega", "Ofc. Kane", "Det. Moss", "Ofc. Rook", "Lt. Hale", "Ofc. Dunn" };
        static readonly string[] RobberNames = { "Ghost", "Cipher", "Nyx", "Rekt", "Zero-Day", "Glitch" };

        public bool Playing { get { return state == State.Playing; } }

        /// <summary>Actor in slot 0-11 (0-5 cops, 6-11 robbers), or null.</summary>
        public Actor ActorAt(int i)
        {
            if (i < 0 || i >= Slots) return null;
            var a = actors[i];
            return a == null ? null : a;
        }

        static string BotName(int slot) { return slot < TeamSize ? CopNames[slot % TeamSize] : RobberNames[slot % TeamSize]; }

        void Awake()
        {
            I = this;
            Application.runInBackground = true;     // a host must keep simulating when its window loses focus
            gameObject.AddComponent<HUD>();

            // Camera: yours if the scene has an Environment with one, otherwise a plain one.
            if (UserEnvironment != null) cam = UserEnvironment.GetComponentInChildren<Camera>();
            if (cam == null)
            {
                var cg = new GameObject("Main Camera");
                cg.tag = "MainCamera";
                cg.transform.SetParent(transform, false);
                cam = cg.AddComponent<Camera>();
                cam.backgroundColor = new Color(0.45f, 0.62f, 0.85f);
            }
            cam.nearClipPlane = 0.15f;
            cam.farClipPlane = 700f;
            cam.fieldOfView = 72f;
            if (cam.GetComponent<AudioListener>() == null) cam.gameObject.AddComponent<AudioListener>();
            EnablePostProcessing(cam);

            bool ownLighting = UserEnvironment == null || UserEnvironment.GetComponentInChildren<Light>() == null;
            if (ownLighting)
            {
                var sg = new GameObject("Sun");
                sg.transform.SetParent(transform, false);
                sg.transform.rotation = Quaternion.Euler(42f, -35f, 0f);
                var sun = sg.AddComponent<Light>();
                sun.type = LightType.Directional;
                sun.color = new Color(1f, 0.94f, 0.84f);
                sun.intensity = 1.1f;
                sun.shadows = LightShadows.Soft;
                sun.shadowStrength = 0.85f;
                RenderSettings.sun = sun;

                // Sky, sky-driven ambient light and distance haze. All built in, no packages needed.
                var skyShader = Shader.Find("Skybox/Procedural");
                if (skyShader != null)
                {
                    var sky = new Material(skyShader);
                    // Clear, saturated blue: reads well behind low-poly clouds.
                    if (sky.HasProperty("_AtmosphereThickness")) sky.SetFloat("_AtmosphereThickness", 0.85f);
                    if (sky.HasProperty("_Exposure")) sky.SetFloat("_Exposure", 1.4f);
                    if (sky.HasProperty("_SkyTint")) sky.SetColor("_SkyTint", new Color(0.36f, 0.55f, 0.95f));
                    if (sky.HasProperty("_SunSize")) sky.SetFloat("_SunSize", 0.06f);
                    if (sky.HasProperty("_GroundColor")) sky.SetColor("_GroundColor", new Color(0.36f, 0.38f, 0.42f));
                    RenderSettings.skybox = sky;
                    RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Skybox;
                    RenderSettings.ambientIntensity = 1.15f;
                    DynamicGI.UpdateEnvironment();
                    cam.clearFlags = CameraClearFlags.Skybox;
                }
                else
                {
                    RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                    RenderSettings.ambientLight = new Color(0.6f, 0.63f, 0.72f);
                    cam.clearFlags = RenderSettings.skybox != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
                }
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.ExponentialSquared;
                RenderSettings.fogDensity = 0.0024f;
                RenderSettings.fogColor = new Color(0.66f, 0.78f, 0.95f);
            }
            QualitySettings.shadowDistance = 150f;
            QualitySettings.shadowResolution = ShadowResolution.VeryHigh;
            QualitySettings.shadowCascades = 4;
            QualitySettings.antiAliasing = 4;
            QualitySettings.pixelLightCount = Mathf.Max(QualitySettings.pixelLightCount, 6);

            BuildWorld();
        }

        /// <summary>
        /// On URP / HDRP the camera only shows a Volume's bloom, tonemapping and so on when
        /// post-processing is switched on in its pipeline camera data. Done by reflection so
        /// the project still compiles when no render-pipeline package is installed.
        /// </summary>
        static void EnablePostProcessing(Camera camera)
        {
            try
            {
                foreach (var c in camera.GetComponents<Component>())
                {
                    if (c == null || c.GetType().Name != "UniversalAdditionalCameraData") continue;
                    var prop = c.GetType().GetProperty("renderPostProcessing");
                    if (prop != null && prop.CanWrite) prop.SetValue(c, true, null);
                }
            }
            catch (System.Exception) { }
        }

        void OnApplicationQuit() { Net.Stop(); }

        /// <summary>Tear down the current world and generate a fresh one from the seed.</summary>
        void BuildWorld()
        {
            if (World.Root != null)
            {
                // Deactivate first so nothing from the old world runs another Update this frame.
                World.Root.gameObject.SetActive(false);
                Destroy(World.Root.gameObject);
            }
            World.Clear();
            Loot.All.Clear();
            Net.ResetWorld();
            HUD.ResetStatic();
            Economy.Reset();
            player = null;
            for (int i = 0; i < Slots; i++) actors[i] = null;

            World.Root = new GameObject("World").transform;
            var cityGo = Art.Empty("City", World.Root, Vector3.zero).gameObject;
            var city = cityGo.AddComponent<City>();
            city.Build(seed);
            cityGo.AddComponent<Raids>().Setup();

            Color[] paint = { new Color(0.75f, 0.12f, 0.1f), new Color(0.95f, 0.75f, 0.1f), new Color(0.15f, 0.5f, 0.25f), new Color(0.2f, 0.2f, 0.22f), new Color(0.85f, 0.4f, 0.1f), new Color(0.3f, 0.35f, 0.75f) };
            for (int i = 0; i < city.carSpots.Count; i++)
            {
                Vector4 s = city.carSpots[i];
                bool police = i >= city.carSpots.Count - 2;
                Vehicle.Create(new Vector3(s.x, s.y, s.z), s.w, police, paint[i % paint.Length]);
            }
        }

        // ------------------------------------------------------------------ actors

        Actor CreateActor(int slot)
        {
            var city = City.I;
            Team team = slot < TeamSize ? Team.Cops : Team.Robbers;
            int i = slot % TeamSize;
            var spawns = team == Team.Cops ? city.copSpawns : city.robberSpawns;
            Vector3 pos = spawns[i % spawns.Count] + Vector3.up * 0.15f;
            Vector3 toCenter = city.bankCenter - pos;
            float yaw = Mathf.Atan2(toCenter.x, toCenter.z) * Mathf.Rad2Deg;

            var g = new GameObject(BotName(slot));
            g.transform.SetParent(World.Root, false);
            g.transform.position = pos;
            g.transform.rotation = Quaternion.Euler(0, yaw, 0);
            var cc = g.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.35f;
            cc.center = new Vector3(0, 0.9f, 0);
            cc.stepOffset = 0.4f;
            cc.slopeLimit = 50f;

            var a = g.AddComponent<Actor>();
            a.team = team;
            a.index = i;
            a.cc = cc;
            a.displayName = BotName(slot);
            a.model = CharacterModel.Create(g.transform, team, i);
            a.yaw = yaw;
            a.invulnTimer = 3f;
            actors[slot] = a;
            Net.RegisterFixed(a, slot);
            return a;
        }

        void GiveLoadout(Actor a)
        {
            a.GiveWeapon(Weapons.Pistol, 0);
            if (a.team == Team.Cops) a.GiveWeapon(Weapons.Taser, 0);
            a.GiveWeapon(Weapons.HackTool, 0);
            a.spc = 4f;
        }

        void StarterKit(Actor a)
        {
            // Enough to start a tiny base: one rig, one GPU, some walls.
            a.spc = Mathf.Max(a.spc, 10f);
            a.rigKits = Mathf.Max(a.rigKits, 1);
            a.gpus = Mathf.Max(a.gpus, 1);
            a.mats = Mathf.Max(a.mats, 12);
        }

        void MakeBot(Actor a)
        {
            if (a.GetComponent<BotController>() != null) return;
            if (a.Find(Weapons.Smg) == null && a.Find(Weapons.Shotgun) == null && a.Find(Weapons.Rifle) == null)
                a.GiveWeapon(a.index % 3 == 1 ? Weapons.Shotgun : Weapons.Smg, 0);
            var bot = a.gameObject.AddComponent<BotController>();
            bot.a = a;
            bot.hacker = a.index % 2 == 1 || difficulty == 2;
        }

        void MakeLocal(Actor a, string name)
        {
            var bot = a.GetComponent<BotController>();
            if (bot != null) Destroy(bot);
            a.isPlayer = true;
            a.displayName = name;
            player = a;
            var pc = a.gameObject.AddComponent<PlayerController>();
            pc.actor = a;
            pc.cam = cam;
            pc.SnapCamera(a.yaw);
        }

        /// <summary>Host: hand a bot's slot to a joining player. Prefers the team they asked for.</summary>
        public Actor AssignRemote(Team want, Net.Conn conn)
        {
            for (int pass = 0; pass < 2; pass++)
            {
                Team t = pass == 0 ? want : World.Other(want);
                for (int i = 0; i < Slots; i++)
                {
                    var a = actors[i];
                    if (a == null || a.team != t || a.isPlayer || a.remote != null) continue;
                    var bot = a.GetComponent<BotController>();
                    if (bot != null) Destroy(bot);
                    a.remote = conn;
                    StarterKit(a);
                    return a;
                }
            }
            return null;
        }

        /// <summary>Host: a player left, so a bot takes the slot back.</summary>
        public void ReleaseRemote(Actor a)
        {
            if (a == null) return;
            a.remote = null;
            a.hackTargetId = -1;
            a.displayName = BotName(a.NetId);
            if (a.vehicle != null) a.vehicle.Exit();
            MakeBot(a);
        }

        // ------------------------------------------------------------------ match flow

        void BeginHostedMatch(Team playerTeam)
        {
            seed = Random.Range(1, 1000000);
            BuildWorld();
            botDamageMult = difficulty == 0 ? 0.4f : (difficulty == 1 ? 0.65f : 1f);
            for (int i = 0; i < Slots; i++)
            {
                var a = CreateActor(i);
                GiveLoadout(a);
            }
            var me = actors[playerTeam == Team.Cops ? 0 : TeamSize];
            MakeLocal(me, HUD.CleanName());
            StarterKit(me);
            for (int i = 0; i < Slots; i++) if (actors[i] != me) MakeBot(actors[i]);
            foreach (var a in actors) a.Select(a.weapons.Count - 1 >= 0 && !a.isPlayer ? a.weapons.Count - 1 : 0);
            timeLeft = MatchLength;
            salaryTimer = 0;
            state = State.Playing;
            SetPaused(false);
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            HUD.BannerLocal(playerTeam == Team.Cops ? "PROTECT THE CITY'S CRYPTO" : "GET RICH. DON'T GET CAUGHT.", World.TeamColor(playerTeam));
        }

        /// <summary>Start a match from the menu. The game always listens for friends; it just plays offline if the port is taken.</summary>
        public void StartMatch(Team playerTeam)
        {
            if (state != State.Menu) return;
            HUD.menuError = "";
            Net.StartHost();
            BeginHostedMatch(playerTeam);
        }

        /// <summary>Host / offline: new city, new match, same players.</summary>
        public void PlayAgain()
        {
            if (Net.IsClient) return;
            Team t = player != null ? player.team : Team.Cops;
            BeginHostedMatch(t);
            Net.RewelcomeAll();
        }

        public void QuitToMenu()
        {
            Net.Stop();
            Net.status = "";
            SetPaused(false);
            state = State.Menu;
            HUD.shopOpen = HUD.ledgerOpen = false;
            BuildWorld();
        }

        /// <summary>Client: the host told us the map seed and which slot is ours.</summary>
        public void ClientBuild(int hostSeed, int slot)
        {
            seed = hostSeed;
            BuildWorld();
            for (int i = 0; i < Slots; i++) CreateActor(i);
            MakeLocal(actors[Mathf.Clamp(slot, 0, Slots - 1)], HUD.CleanName());
            timeLeft = MatchLength;
            state = State.Playing;
            SetPaused(false);
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            HUD.BannerLocal("JOINED AS " + (player.team == Team.Cops ? "A COP" : "A ROBBER"), World.TeamColor(player.team));
        }

        public void OnDisconnected(string why)
        {
            QuitToMenu();
            HUD.menuError = why;
        }

        public void Respawn(Actor a)
        {
            var city = City.I;
            var spawns = a.jailed ? city.jailSpawns : (a.team == Team.Cops ? city.copSpawns : city.robberSpawns);
            Vector3 pos = spawns[Random.Range(0, spawns.Count)];
            Vector3 toCenter = city.bankCenter - pos;
            a.Revive(pos + Vector3.up * 0.15f, Mathf.Atan2(toCenter.x, toCenter.z) * Mathf.Rad2Deg);
            if (a.isPlayer && PlayerController.I != null) PlayerController.I.SnapCamera(a.yaw);
        }

        public void SetPaused(bool on)
        {
            paused = on;
            // Time only stops when nobody else is in the match.
            bool alone = Net.mode == Net.Mode.Offline || (Net.IsHost && Net.RemotePlayers == 0);
            Time.timeScale = on && alone ? 0f : 1f;
        }

        // ------------------------------------------------------------------ replication of match-wide state

        public void NetWriteGlobals(BinaryWriter w)
        {
            var r = Raids.I;
            w.Write((byte)state);
            w.Write(timeLeft);
            w.Write(Economy.Price);
            w.Write(Economy.TeamScore[0]);
            w.Write(Economy.TeamScore[1]);
            w.Write((short)Economy.Pending.Count);
            w.Write((byte)r.heist);
            w.Write(r.heistTimer);
            w.Write(r.warrant);
            w.Write(r.hideoutRaid);
            w.Write(r.raidTimer);
            w.Write(r.stashHacked);
        }

        public void NetReadGlobals(BinaryReader rd)
        {
            var st = (State)rd.ReadByte();
            timeLeft = rd.ReadSingle();
            Economy.ClientPrice(rd.ReadSingle());
            Economy.TeamScore[0] = rd.ReadSingle();
            Economy.TeamScore[1] = rd.ReadSingle();
            Economy.NetPending = rd.ReadInt16();
            var heist = (Raids.HeistState)rd.ReadByte();
            float heistTimer = rd.ReadSingle(), warrant = rd.ReadSingle();
            bool raid = rd.ReadBoolean();
            float raidTimer = rd.ReadSingle();
            bool stash = rd.ReadBoolean();
            var r = Raids.I;
            if (r != null)
            {
                r.heist = heist; r.heistTimer = heistTimer; r.warrant = warrant;
                r.hideoutRaid = raid; r.raidTimer = raidTimer; r.stashHacked = stash;
            }
            if (st == State.Over && state == State.Playing)
            {
                state = State.Over;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                HUD.shopOpen = HUD.ledgerOpen = false;
            }
        }

        // ------------------------------------------------------------------ frame

        void Update()
        {
            Net.Tick();

            if (state == State.Menu || (state == State.Over && player == null))
            {
                // Slow fly-around of the city behind the menu.
                menuAngle += Time.unscaledDeltaTime * 6f;
                const float r = 170f;
                cam.transform.position = new Vector3(Mathf.Cos(menuAngle * Mathf.Deg2Rad) * r, 95f, Mathf.Sin(menuAngle * Mathf.Deg2Rad) * r);
                cam.transform.LookAt(new Vector3(0, 10f, 0));
                cam.fieldOfView = 60f;
            }
            if (state != State.Playing || !Net.Authority) return;

            float dt = Time.deltaTime;
            timeLeft -= dt;
            Economy.Tick(dt);

            salaryTimer += dt;
            if (salaryTimer >= 12f)
            {
                salaryTimer = 0;
                foreach (var a in World.Actors)
                    if (a.team == Team.Cops && !a.dead) Economy.Pay(a, 0.55f, "Police salary", "CITY");
            }

            if (timeLeft <= 0)
            {
                state = State.Over;
                SetPaused(false);
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                HUD.shopOpen = HUD.ledgerOpen = false;
            }
        }
    }
}
