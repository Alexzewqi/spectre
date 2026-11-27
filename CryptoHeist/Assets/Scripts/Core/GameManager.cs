using System.Collections;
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
        public enum State { Menu, Playing, Over }

        public const float MatchLength = 720f, LockdownAt = 240f;
        public const int TeamSize = 6;

        public State state = State.Menu;
        public Actor player;
        public Camera cam;
        public StormZone storm;
        public bool paused;
        public float timeLeft;
        public int difficulty = 1;
        public float botDamageMult = 0.65f;

        float salaryTimer, menuAngle;
        int seed = 1337;

        static readonly string[] CopNames = { "Sgt. Vega", "Ofc. Kane", "Det. Moss", "Ofc. Rook", "Lt. Hale", "Ofc. Dunn", "Cpl. Frost" };
        static readonly string[] RobberNames = { "Ghost", "Cipher", "Nyx", "Rekt", "Zero-Day", "Glitch", "Mule" };

        public bool Playing { get { return state == State.Playing; } }

        void Awake()
        {
            I = this;
            gameObject.AddComponent<HUD>();

            var cg = new GameObject("Main Camera");
            cg.tag = "MainCamera";
            cg.transform.SetParent(transform, false);
            cam = cg.AddComponent<Camera>();
            cam.nearClipPlane = 0.15f;
            cam.farClipPlane = 700f;
            cam.fieldOfView = 72f;
            cam.backgroundColor = new Color(0.45f, 0.62f, 0.85f);
            cam.clearFlags = RenderSettings.skybox != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            cg.AddComponent<AudioListener>();

            var sg = new GameObject("Sun");
            sg.transform.SetParent(transform, false);
            sg.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
            var sun = sg.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.95f, 0.86f);
            sun.intensity = 1.15f;
            sun.shadows = LightShadows.Soft;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.46f, 0.49f, 0.58f);
            QualitySettings.shadowDistance = 130f;

            BuildWorld();
        }

        void BuildWorld()
        {
            World.Clear();
            Loot.All.Clear();
            HUD.ResetStatic();
            Economy.Reset();

            World.Root = new GameObject("World").transform;
            var cityGo = Art.Empty("City", World.Root, Vector3.zero).gameObject;
            var city = cityGo.AddComponent<City>();
            city.Build(seed);
            cityGo.AddComponent<Raids>().Setup();
            storm = StormZone.Create();

            Color[] paint = { new Color(0.75f, 0.12f, 0.1f), new Color(0.95f, 0.75f, 0.1f), new Color(0.15f, 0.5f, 0.25f), new Color(0.2f, 0.2f, 0.22f), new Color(0.85f, 0.4f, 0.1f), new Color(0.3f, 0.35f, 0.75f) };
            for (int i = 0; i < city.carSpots.Count; i++)
            {
                Vector4 s = city.carSpots[i];
                bool police = i >= city.carSpots.Count - 2;
                Vehicle.Create(new Vector3(s.x, s.y, s.z), s.w, police, paint[i % paint.Length]);
            }
        }

        // ------------------------------------------------------------------ match flow

        public void StartMatch(Team playerTeam)
        {
            if (state != State.Menu) return;
            botDamageMult = difficulty == 0 ? 0.4f : (difficulty == 1 ? 0.65f : 1f);
            for (int t = 0; t < 2; t++)
                for (int i = 0; i < TeamSize; i++)
                    SpawnActor((Team)t, i, (Team)t == playerTeam && i == 0);
            timeLeft = MatchLength;
            salaryTimer = 0;
            state = State.Playing;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            HUD.Banner(playerTeam == Team.Cops ? "PROTECT THE CITY'S CRYPTO" : "GET RICH. DON'T GET CAUGHT.", World.TeamColor(playerTeam));
        }

        void SpawnActor(Team team, int i, bool isPlayer)
        {
            var city = City.I;
            var spawns = team == Team.Cops ? city.copSpawns : city.robberSpawns;
            Vector3 pos = spawns[i % spawns.Count] + Vector3.up * 0.15f;
            Vector3 toCenter = city.bankCenter - pos;
            float yaw = Mathf.Atan2(toCenter.x, toCenter.z) * Mathf.Rad2Deg;

            var g = new GameObject(isPlayer ? "Player" : "Bot");
            g.transform.SetParent(World.Root, false);
            g.transform.position = pos;
            var cc = g.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.35f;
            cc.center = new Vector3(0, 0.9f, 0);
            cc.stepOffset = 0.4f;
            cc.slopeLimit = 50f;

            var a = g.AddComponent<Actor>();
            a.team = team;
            a.index = i;
            a.isPlayer = isPlayer;
            a.cc = cc;
            a.displayName = isPlayer ? "YOU" : (team == Team.Cops ? CopNames[i % CopNames.Length] : RobberNames[i % RobberNames.Length]);
            a.model = CharacterModel.Create(g.transform, team, i);
            a.yaw = yaw;
            g.transform.rotation = Quaternion.Euler(0, yaw, 0);

            a.GiveWeapon(Weapons.Pistol, 0);
            if (team == Team.Cops) a.GiveWeapon(Weapons.Taser, 0);
            if (isPlayer)
            {
                a.spc = 10f;
                player = a;
                var pc = g.AddComponent<PlayerController>();
                pc.actor = a;
                pc.cam = cam;
                pc.SnapCamera(yaw);
            }
            else
            {
                a.spc = 4f;
                a.GiveWeapon(i % 3 == 1 ? Weapons.Shotgun : Weapons.Smg, 0);
                a.Select(a.weapons.Count - 1);
                var bot = g.AddComponent<BotController>();
                bot.a = a;
                bot.hacker = i % 2 == 1 || difficulty == 2;
            }
            a.invulnTimer = 3f;
            a.RefreshGunModel();
        }

        public void Respawn(Actor a)
        {
            var city = City.I;
            var spawns = a.jailed ? city.jailSpawns : (a.team == Team.Cops ? city.copSpawns : city.robberSpawns);
            Vector3 pos = spawns[Random.Range(0, spawns.Count)];
            if (storm != null && storm.Active && !storm.Inside(pos, 6f))
            {
                // Bases outside the lockdown zone are unusable; drop back in inside the circle.
                Vector3 p = storm.RandomPointInside();
                int x, z;
                city.ToCell(p, out x, out z);
                if (Pathfinder.NearestFree(city, ref x, ref z)) pos = city.CellCenter(x, z);
            }
            Vector3 toCenter = city.bankCenter - pos;
            a.Revive(pos + Vector3.up * 0.15f, Mathf.Atan2(toCenter.x, toCenter.z) * Mathf.Rad2Deg);
            if (a.isPlayer && PlayerController.I != null) PlayerController.I.SnapCamera(a.yaw);
        }

        public void SetPaused(bool on)
        {
            paused = on;
            Time.timeScale = on ? 0f : 1f;
        }

        public void Restart()
        {
            SetPaused(false);
            state = State.Menu;
            player = null;
            if (World.Root != null) Destroy(World.Root.gameObject);
            World.Root = null;
            seed++;
            StartCoroutine(RebuildNextFrame());
        }

        IEnumerator RebuildNextFrame()
        {
            yield return null;
            BuildWorld();
        }

        void Update()
        {
            if (state == State.Menu || state == State.Over)
            {
                if (state == State.Menu || player == null)
                {
                    // Slow fly-around of the city behind the menu.
                    menuAngle += Time.unscaledDeltaTime * 6f;
                    float r = 170f;
                    cam.transform.position = new Vector3(Mathf.Cos(menuAngle * Mathf.Deg2Rad) * r, 95f, Mathf.Sin(menuAngle * Mathf.Deg2Rad) * r);
                    cam.transform.LookAt(new Vector3(0, 10f, 0));
                    cam.fieldOfView = 60f;
                }
                return;
            }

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

            if (!storm.Active && timeLeft <= LockdownAt)
            {
                Vector3 c = City.I.bankCenter + new Vector3(Random.Range(-45f, 45f), 0, Random.Range(-45f, 45f));
                storm.Begin(c, 190f, 26f, LockdownAt - 40f);
                HUD.Banner("CITY LOCKDOWN - the safe zone is shrinking", new Color(0.8f, 0.4f, 1f));
                Sfx.Play2D("alarm", 0.5f);
            }

            if (timeLeft <= 0)
            {
                state = State.Over;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                HUD.shopOpen = HUD.ledgerOpen = false;
            }
        }
    }
}
