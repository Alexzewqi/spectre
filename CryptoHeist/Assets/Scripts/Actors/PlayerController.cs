using UnityEngine;

namespace CryptoHeist
{
    /// <summary>The breach minigame: enter the arrow-key sequence before the timer runs out.</summary>
    public class HackSession
    {
        public IHackable target;
        public int[] seq;      // 0 up, 1 right, 2 down, 3 left
        public int index;
        public float timeLeft, total;
    }

    /// <summary>Human input: third-person camera, shooting, the hacking device, building, driving and interaction.</summary>
    public class PlayerController : MonoBehaviour
    {
        public static PlayerController I;

        public Actor actor;
        public Camera cam;
        public float sensitivity = 2.2f;

        public HackSession hack;
        public IHackable hackCandidate;
        public bool buildMode;
        public int buildKind;
        public IInteractable focus;
        public float holdProgress;      // 0..1 for hold-to-use
        public float hitMarker;
        public bool aiming;

        float camYaw, camPitch, scanTimer, camDist = 3.4f;
        GameObject ghost;
        int ghostKind = -1;
        Vector3 aimPoint;

        static readonly KeyCode[] ArrowKeys = { KeyCode.UpArrow, KeyCode.RightArrow, KeyCode.DownArrow, KeyCode.LeftArrow };

        void Awake() { I = this; }
        void OnDestroy() { if (I == this) I = null; if (ghost != null) Destroy(ghost); }

        public void SnapCamera(float yaw) { camYaw = yaw; camPitch = 8f; }

        void Update()
        {
            var gm = GameManager.I;
            if (gm == null || !gm.Playing || actor == null) return;
            if (hitMarker > 0) hitMarker -= Time.deltaTime;
            HUD.prompt = null;

            // Windows.
            if (Input.GetKeyDown(KeyCode.B)) { HUD.shopOpen = !HUD.shopOpen; HUD.ledgerOpen = false; }
            if (Input.GetKeyDown(KeyCode.L)) { HUD.ledgerOpen = !HUD.ledgerOpen; HUD.shopOpen = false; }
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (HUD.shopOpen || HUD.ledgerOpen) { HUD.shopOpen = false; HUD.ledgerOpen = false; }
                else gm.SetPaused(!gm.paused);
            }
            bool ui = HUD.shopOpen || HUD.ledgerOpen || gm.paused;
            Cursor.lockState = ui ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = ui;
            if (gm.paused) return;

            if (!ui)
            {
                camYaw += Input.GetAxisRaw("Mouse X") * sensitivity;
                camPitch = Mathf.Clamp(camPitch + Input.GetAxisRaw("Mouse Y") * sensitivity, -70f, 75f);
            }

            if (actor.dead) { CancelHack(false); SetBuild(false); focus = null; return; }

            if (actor.vehicle != null) { UpdateDriving(ui); return; }

            // Movement relative to the camera.
            Vector3 fwd = Quaternion.Euler(0, camYaw, 0) * Vector3.forward;
            Vector3 right = Quaternion.Euler(0, camYaw, 0) * Vector3.right;
            Vector3 wish = Vector3.zero;
            if (!ui)
            {
                if (Input.GetKey(KeyCode.W)) wish += fwd;
                if (Input.GetKey(KeyCode.S)) wish -= fwd;
                if (Input.GetKey(KeyCode.D)) wish += right;
                if (Input.GetKey(KeyCode.A)) wish -= right;
            }
            actor.yaw = camYaw;
            actor.pitch = camPitch;
            actor.Move(wish, Input.GetKey(KeyCode.LeftShift) && !ui, Input.GetKeyDown(KeyCode.Space) && !ui);
            if (ui) { focus = null; return; }

            UpdateAimPoint();
            aiming = Input.GetMouseButton(1) && !buildMode;

            // Weapon selection.
            for (int i = 0; i < 6; i++)
                if (Input.GetKeyDown(KeyCode.Alpha1 + i)) actor.Select(i);
            float scroll = Input.GetAxisRaw("Mouse ScrollWheel");
            if (scroll != 0 && actor.weapons.Count > 0)
                actor.Select((actor.cur + (scroll < 0 ? 1 : actor.weapons.Count - 1)) % actor.weapons.Count);

            if (Input.GetKeyDown(KeyCode.G)) SetBuild(!buildMode);
            if (Input.GetKeyDown(KeyCode.H) && actor.UseMedkit()) HUD.Toast("Medkit used", Color.green);

            if (buildMode) UpdateBuild();
            else if (hack == null)
            {
                var w = actor.Weapon;
                if (w != null)
                {
                    bool trigger = w.def.auto ? Input.GetMouseButton(0) : Input.GetMouseButtonDown(0);
                    if (trigger)
                    {
                        Vector3 eye = actor.EyePos;
                        Vector3 dir = (aimPoint - eye).normalized;
                        // Hip fire is looser than aiming down sights.
                        if (!aiming) dir = Combat.Spread(dir, 1.2f + actor.moveSpeed * 0.15f);
                        actor.Fire(eye, dir);
                    }
                    if (Input.GetKeyDown(KeyCode.R)) actor.StartReload();
                }
            }

            UpdateHack();
            UpdateInteract();
        }

        // ------------------------------------------------------------------ camera

        void LateUpdate()
        {
            var gm = GameManager.I;
            if (gm == null || !gm.Playing || actor == null || cam == null) return;
            bool driving = actor.vehicle != null;
            Vector3 pivot = driving ? actor.vehicle.transform.position + Vector3.up * 2.2f : actor.transform.position + Vector3.up * 1.65f;
            Quaternion rot = Quaternion.Euler(-camPitch, camYaw, 0);
            float sniper = actor.Weapon != null && actor.Weapon.def == Weapons.Sniper ? 1f : 0f;
            float wantDist = driving ? 8f : (actor.dead ? 6f : (aiming ? 1.9f : 3.4f));
            Vector3 shoulder = driving || actor.dead ? Vector3.zero : rot * Vector3.right * 0.65f;
            Vector3 origin = pivot + shoulder;
            Vector3 back = rot * Vector3.back;

            // Pull the camera in when a wall is behind us.
            RaycastHit hit;
            float dist = wantDist;
            if (Physics.SphereCast(pivot, 0.25f, (origin + back * wantDist - pivot).normalized, out hit, wantDist + 0.7f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (!hit.collider.transform.IsChildOf(actor.HitRoot)) dist = Mathf.Clamp(hit.distance - 0.2f, 0.6f, wantDist);
            }
            camDist = Mathf.Lerp(camDist, dist, dist < camDist ? 1f : 10f * Time.deltaTime);
            cam.transform.position = origin + back * camDist;
            cam.transform.rotation = rot;
            float fov = aiming && !driving ? Mathf.Lerp(48f, 20f, sniper) : 72f;
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, fov, 14f * Time.deltaTime);
        }

        void UpdateAimPoint()
        {
            Vector3 dir = Quaternion.Euler(-camPitch, camYaw, 0) * Vector3.forward;
            Vector3 camPos = cam.transform.position;
            // Start the ray level with the player so cover between camera and character is ignored.
            float skip = Mathf.Max(0f, Vector3.Dot(actor.EyePos - camPos, dir));
            Vector3 start = camPos + dir * skip;
            RaycastHit hit;
            if (Combat.Raycast(start, dir, 400f, actor.HitRoot, out hit)) aimPoint = hit.point;
            else aimPoint = start + dir * 400f;
        }

        // ------------------------------------------------------------------ driving

        void UpdateDriving(bool ui)
        {
            var v = actor.vehicle;
            CancelHack(false);
            SetBuild(false);
            focus = null;
            aiming = false;
            if (ui) { v.Drive(0, 0, true); return; }
            float throttle = (Input.GetKey(KeyCode.W) ? 1f : 0f) - (Input.GetKey(KeyCode.S) ? 1f : 0f);
            float steer = (Input.GetKey(KeyCode.D) ? 1f : 0f) - (Input.GetKey(KeyCode.A) ? 1f : 0f);
            v.Drive(throttle, steer, Input.GetKey(KeyCode.Space));
            if (Input.GetKeyDown(KeyCode.E)) v.Exit();
        }

        // ------------------------------------------------------------------ hacking device

        bool Hackable(IHackable h, out float score)
        {
            score = 0;
            var comp = h as Component;
            if (comp == null || ReferenceEquals(h, actor) || !h.CanHack(actor)) return false;
            Vector3 eye = actor.EyePos;
            Vector3 to = h.HackPoint - eye;
            float d = to.magnitude;
            if (d > actor.HackRange) return false;
            float angle = Vector3.Angle(cam.transform.forward, h.HackPoint - cam.transform.position);
            if (angle > 24f) return false;
            Transform ignore = comp.transform;
            var victim = h as Actor;
            if (victim != null) ignore = victim.HitRoot;
            if (!Combat.HasLOS(eye, h.HackPoint, actor.HitRoot, ignore)) return false;
            score = angle + d * 0.2f;
            return true;
        }

        IHackable FindHackTarget()
        {
            IHackable best = null;
            float bestScore = float.MaxValue;
            var list = World.Hackables;
            for (int i = 0; i < list.Count; i++)
            {
                float s;
                if (Hackable(list[i], out s) && s < bestScore) { bestScore = s; best = list[i]; }
            }
            return best;
        }

        void UpdateHack()
        {
            scanTimer -= Time.deltaTime;
            if (scanTimer <= 0)
            {
                scanTimer = 0.15f;
                hackCandidate = hack == null && actor.hackCooldown <= 0 ? FindHackTarget() : null;
            }

            if (Input.GetKeyDown(KeyCode.Q))
            {
                if (hack != null) CancelHack(true);
                else if (actor.hackCooldown > 0) { HUD.Toast("Hacking device recharging " + actor.hackCooldown.ToString("0.0") + "s", Color.gray); Sfx.Play2D("error", 0.5f); }
                else
                {
                    var t = FindHackTarget();
                    if (t == null) { HUD.Toast("No hackable target in range - aim at an enemy, ATM, turret or door", Color.gray); Sfx.Play2D("error", 0.5f); }
                    else StartHack(t);
                }
            }
            if (hack == null) return;

            // The link needs range and line of sight for the whole breach.
            var comp = hack.target as Component;
            bool linked = comp != null && hack.target.CanHack(actor)
                && Vector3.Distance(hack.target.HackPoint, actor.EyePos) <= actor.HackRange + 3f;
            if (linked)
            {
                var asActor = hack.target as Actor;
                linked = Combat.HasLOS(actor.EyePos, hack.target.HackPoint, actor.HitRoot, asActor != null ? asActor.HitRoot : comp.transform);
            }
            if (!linked)
            {
                CancelHack(true);
                HUD.Toast("Link lost - keep the target in range and in sight", Color.red);
                return;
            }
            var victim = hack.target as Actor;
            if (victim != null) { victim.hackedBy = actor; victim.hackedProgress = hack.index / (float)hack.seq.Length; }

            hack.timeLeft -= Time.deltaTime;
            if (hack.timeLeft <= 0)
            {
                CancelHack(true);
                HUD.Toast("Breach timed out", Color.red);
                return;
            }
            for (int k = 0; k < 4; k++)
            {
                if (!Input.GetKeyDown(ArrowKeys[k])) continue;
                if (hack.seq[hack.index] == k)
                {
                    hack.index++;
                    Sfx.Play2D("key");
                    if (hack.index >= hack.seq.Length)
                    {
                        var t = hack.target;
                        hack = null;
                        actor.hackCooldown = 5f;
                        Sfx.Play2D("hack");
                        t.OnHacked(actor);
                        HUD.Toast("BREACH COMPLETE: " + t.HackName, World.HackColor);
                        return;
                    }
                }
                else
                {
                    // Wrong key: lose progress and time.
                    hack.index = Mathf.Max(0, hack.index - 2);
                    hack.timeLeft -= 0.6f;
                    Sfx.Play2D("error", 0.5f);
                }
                break;
            }
        }

        void StartHack(IHackable t)
        {
            int len = Mathf.Clamp(t.HackDifficulty - actor.hackSpeedLvl, 3, 9);
            hack = new HackSession { target = t, seq = new int[len], index = 0 };
            for (int i = 0; i < len; i++) hack.seq[i] = Random.Range(0, 4);
            hack.total = hack.timeLeft = 2.5f + len * 1.1f;
            actor.revealTimer = Mathf.Max(actor.revealTimer, 4f);
            Sfx.Play2D("beep");
        }

        void CancelHack(bool penalty)
        {
            if (hack == null) return;
            var victim = hack.target as Actor;
            if (victim != null && victim.hackedBy == actor) { victim.hackedBy = null; victim.hackedProgress = 0; }
            hack = null;
            if (penalty) { actor.hackCooldown = 3f; Sfx.Play2D("error", 0.5f); }
        }

        // ------------------------------------------------------------------ building

        void SetBuild(bool on)
        {
            buildMode = on;
            if (!on && ghost != null) { Destroy(ghost); ghost = null; ghostKind = -1; }
        }

        void UpdateBuild()
        {
            if (Input.GetKeyDown(KeyCode.R)) buildKind = 1 - buildKind;
            if (Input.GetMouseButtonDown(1)) { SetBuild(false); return; }
            if (ghost == null || ghostKind != buildKind)
            {
                if (ghost != null) Destroy(ghost);
                ghost = BuildPiece.MakeVisual(World.Root, buildKind, Art.Unlit(new Color(0.3f, 0.8f, 1f, 0.35f)), false);
                ghostKind = buildKind;
            }
            float yaw = Mathf.Round(camYaw / 90f) * 90f;
            Vector3 p = actor.transform.position + Quaternion.Euler(0, camYaw, 0) * Vector3.forward * (buildKind == 0 ? 3f : 3.6f);
            p.x = Mathf.Round(p.x / City.Cell) * City.Cell;
            p.z = Mathf.Round(p.z / City.Cell) * City.Cell;
            p.y = actor.transform.position.y;
            ghost.transform.position = p;
            ghost.transform.rotation = Quaternion.Euler(0, yaw, 0);

            if (Input.GetMouseButtonDown(0))
            {
                if (actor.mats <= 0) { HUD.Toast("Out of build materials - buy more in the shop (B)", Color.gray); Sfx.Play2D("error", 0.5f); }
                else
                {
                    actor.mats--;
                    BuildPiece.Place(p, yaw, buildKind, actor);
                }
            }
        }

        // ------------------------------------------------------------------ interaction

        void UpdateInteract()
        {
            // A cop next to a stunned robber gets the arrest prompt first.
            if (actor.team == Team.Cops)
            {
                foreach (var o in World.Actors)
                {
                    if (o.team != Team.Robbers || o.dead || o.stunTimer <= 0) continue;
                    if ((o.transform.position - actor.transform.position).sqrMagnitude > 9f) continue;
                    focus = null;
                    HUD.prompt = "E - ARREST " + o.displayName;
                    if (Input.GetKeyDown(KeyCode.E)) o.Arrest(actor);
                    return;
                }
            }

            IInteractable best = null;
            float bd = float.MaxValue;
            var list = World.Interactables;
            for (int i = 0; i < list.Count; i++)
            {
                var it = list[i];
                float d = (it.InteractPoint - actor.Chest).magnitude;
                if (d > it.InteractRange || d >= bd) continue;
                if (it.Prompt(actor) == null) continue;
                best = it; bd = d;
            }
            if (best != focus) { focus = best; holdProgress = 0; }
            if (focus == null) return;

            HUD.prompt = focus.Prompt(actor);
            if (focus.HoldTime <= 0)
            {
                if (Input.GetKeyDown(KeyCode.E)) focus.Interact(actor);
                return;
            }
            if (Input.GetKey(KeyCode.E))
            {
                holdProgress += Time.deltaTime / focus.HoldTime;
                if (holdProgress >= 1f)
                {
                    holdProgress = 0;
                    var f = focus;
                    focus = null;
                    f.Interact(actor);
                }
            }
            else holdProgress = 0;
        }
    }
}
