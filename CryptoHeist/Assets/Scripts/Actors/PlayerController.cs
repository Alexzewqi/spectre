using UnityEngine;

namespace CryptoHeist
{
    /// <summary>
    /// Human input: third-person camera, shooting, the hacking device, base building,
    /// driving and interaction. Movement is simulated locally; everything else goes
    /// through Net.Do* so it works the same offline, as host, and as a client.
    /// </summary>
    public class PlayerController : MonoBehaviour
    {
        public static PlayerController I;

        public Actor actor;
        public Camera cam;
        public float sensitivity = 2.2f;

        // Hacking device state (read by the HUD).
        public IHackable hackCandidate, linkTarget;
        public float linkProgress;

        public bool buildMode;
        public int buildKind;
        public IInteractable focus;
        public float holdProgress;      // 0..1 for hold-to-use
        public float hitMarker;
        public bool aiming;

        // Driving input, also sent to the host when we are a client.
        public float driveThrottle, driveSteer;
        public bool driveBrake;

        float camYaw, camPitch, scanTimer, camDist = 3.4f, localNextFire;
        int lastGun;
        GameObject ghost;
        int ghostKind = -1;
        Vector3 aimPoint;
        LineRenderer beam;

        void Awake() { I = this; }
        void OnDestroy()
        {
            if (I == this) I = null;
            if (ghost != null) Destroy(ghost);
            if (beam != null) Destroy(beam.gameObject);
        }

        public void SnapCamera(float yaw) { camYaw = yaw; camPitch = 8f; }

        void Update()
        {
            var gm = GameManager.I;
            if (gm == null || !gm.Playing || actor == null) return;
            if (hitMarker > 0) hitMarker -= Time.deltaTime;
            HUD.prompt = null;
            driveThrottle = driveSteer = 0;
            driveBrake = false;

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

            if (!ui)
            {
                camYaw += Input.GetAxisRaw("Mouse X") * sensitivity;
                camPitch = Mathf.Clamp(camPitch + Input.GetAxisRaw("Mouse Y") * sensitivity, -70f, 75f);
            }

            if (actor.dead) { ClearLink(); SetBuild(false); focus = null; return; }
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
            if (ui) { focus = null; ClearLink(); return; }

            UpdateAimPoint();
            aiming = Input.GetMouseButton(1) && !buildMode;

            // Weapon selection (the mouse wheel cycles build pieces while building).
            for (int i = 0; i < 9; i++)
                if (Input.GetKeyDown(KeyCode.Alpha1 + i)) Net.DoSelect(actor, i);
            float scroll = Input.GetAxisRaw("Mouse ScrollWheel");
            if (scroll != 0)
            {
                if (buildMode) buildKind = (buildKind + (scroll < 0 ? 1 : BuildPiece.Kinds - 1)) % BuildPiece.Kinds;
                else if (actor.weapons.Count > 0) Net.DoSelect(actor, (actor.cur + (scroll < 0 ? 1 : actor.weapons.Count - 1)) % actor.weapons.Count);
            }
            if (Input.GetKeyDown(KeyCode.Q)) ToggleHackTool();
            if (Input.GetKeyDown(KeyCode.G)) SetBuild(!buildMode);
            if (Input.GetKeyDown(KeyCode.H)) Net.DoMedkit(actor);

            var w = actor.Weapon;
            bool holdingDevice = w != null && w.def.hack && !buildMode;
            if (buildMode) UpdateBuild();
            else if (w != null && !w.def.hack)
            {
                bool trigger = w.def.auto ? Input.GetMouseButton(0) : Input.GetMouseButtonDown(0);
                if (trigger && Time.time >= localNextFire)
                {
                    Vector3 eye = actor.EyePos;
                    Vector3 dir = (aimPoint - eye).normalized;
                    // Hip fire is looser than aiming down sights.
                    if (!aiming && !w.def.c4 && !w.def.rocket) dir = Combat.Spread(dir, 1.2f + actor.moveSpeed * 0.15f);
                    if (Net.IsClient) localNextFire = Time.time + w.def.interval * 0.9f;
                    Net.DoFire(actor, dir);
                }
                if (Input.GetKeyDown(KeyCode.R)) Net.DoReload(actor);
            }

            UpdateHackTool(holdingDevice);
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

            if (beam != null && beam.enabled && linkTarget != null && actor.model != null)
            {
                beam.SetPosition(0, actor.model.MuzzlePos);
                beam.SetPosition(1, linkTarget.HackPoint);
            }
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
            ClearLink();
            SetBuild(false);
            focus = null;
            aiming = false;
            if (!ui)
            {
                driveThrottle = (Input.GetKey(KeyCode.W) ? 1f : 0f) - (Input.GetKey(KeyCode.S) ? 1f : 0f);
                driveSteer = (Input.GetKey(KeyCode.D) ? 1f : 0f) - (Input.GetKey(KeyCode.A) ? 1f : 0f);
                driveBrake = Input.GetKey(KeyCode.Space);
                if (Input.GetKeyDown(KeyCode.E)) { Net.DoExitVehicle(actor); return; }
            }
            else driveBrake = true;
            if (Net.Authority) v.Drive(driveThrottle, driveSteer, driveBrake);
        }

        // ------------------------------------------------------------------ hacking device

        void ToggleHackTool()
        {
            int tool = -1;
            for (int i = 0; i < actor.weapons.Count; i++) if (actor.weapons[i].def.hack) tool = i;
            if (tool < 0) return;
            if (actor.cur == tool) Net.DoSelect(actor, Mathf.Clamp(lastGun, 0, actor.weapons.Count - 1));
            else { lastGun = actor.cur; Net.DoSelect(actor, tool); }
            SetBuild(false);
        }

        public float ChannelTime(IHackable h)
        {
            return h.HackDifficulty * 0.6f * (1f - 0.2f * actor.hackSpeedLvl);
        }

        bool Hackable(IHackable h, bool needAim)
        {
            var comp = h as Component;
            if (comp == null || ReferenceEquals(h, actor) || !h.CanHack(actor)) return false;
            Vector3 eye = actor.EyePos;
            if ((h.HackPoint - eye).magnitude > actor.HackRange) return false;
            if (needAim && Vector3.Angle(cam.transform.forward, h.HackPoint - cam.transform.position) > 28f) return false;
            Transform ignore = comp.transform;
            var victim = h as Actor;
            if (victim != null) ignore = victim.HitRoot;
            return Combat.HasLOS(eye, h.HackPoint, actor.HitRoot, ignore);
        }

        IHackable FindHackTarget()
        {
            IHackable best = null;
            float bestScore = float.MaxValue;
            var list = World.Hackables;
            for (int i = 0; i < list.Count; i++)
            {
                var h = list[i];
                if (!Hackable(h, true)) continue;
                float score = Vector3.Angle(cam.transform.forward, h.HackPoint - cam.transform.position) + (h.HackPoint - actor.EyePos).magnitude * 0.3f;
                if (h is Actor) score -= 12f;      // wallets first
                if (score < bestScore) { bestScore = score; best = h; }
            }
            return best;
        }

        void ClearLink()
        {
            linkTarget = null;
            linkProgress = 0;
            actor.hackTargetId = -1;
            actor.hackProgress = 0;
            if (beam != null) beam.enabled = false;
        }

        void UpdateHackTool(bool holdingDevice)
        {
            if (!holdingDevice) { hackCandidate = null; ClearLink(); return; }
            scanTimer -= Time.deltaTime;
            if (scanTimer <= 0)
            {
                scanTimer = 0.1f;
                hackCandidate = actor.hackCooldown <= 0 ? FindHackTarget() : null;
            }

            bool held = Input.GetMouseButton(0) && actor.hackCooldown <= 0;
            if (!held) { ClearLink(); return; }

            // Hold the trigger near a target: the link builds while it stays in range and in sight.
            if (linkTarget == null)
            {
                linkTarget = hackCandidate;
                linkProgress = 0;
                if (linkTarget != null) Sfx.Play2D("beep", 0.6f);
            }
            if (linkTarget == null) return;
            if (!Hackable(linkTarget, false))
            {
                ClearLink();
                HUD.Toast("Link lost - stay close and keep them in sight", Color.red);
                Sfx.Play2D("error", 0.5f);
                return;
            }

            linkProgress += Time.deltaTime / ChannelTime(linkTarget);
            var net = linkTarget as INetObj;
            actor.hackTargetId = net != null ? net.NetId : -1;
            actor.hackProgress = linkProgress;
            if (beam == null)
            {
                var g = new GameObject("HackBeam");
                g.transform.SetParent(World.Root, false);
                beam = g.AddComponent<LineRenderer>();
                beam.sharedMaterial = Art.Unlit(new Color(World.HackColor.r, World.HackColor.g, World.HackColor.b, 0.8f));
                beam.positionCount = 2;
                beam.startWidth = 0.05f;
                beam.endWidth = 0.02f;
                beam.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            beam.enabled = true;

            if (linkProgress >= 1f)
            {
                var t = linkTarget;
                ClearLink();
                Net.DoHack(actor, t);
                if (Net.IsClient) actor.hackCooldown = Mathf.Max(actor.hackCooldown, 1f);   // placeholder until the host's cooldown arrives
            }
        }

        // ------------------------------------------------------------------ building

        void SetBuild(bool on)
        {
            buildMode = on;
            if (!on && ghost != null) { Destroy(ghost); ghost = null; ghostKind = -1; }
        }

        void UpdateBuild()
        {
            if (Input.GetKeyDown(KeyCode.R)) buildKind = (buildKind + 1) % BuildPiece.Kinds;
            if (Input.GetMouseButtonDown(1)) { SetBuild(false); return; }
            if (ghost == null || ghostKind != buildKind)
            {
                if (ghost != null) Destroy(ghost);
                Transform unused;
                ghost = BuildPiece.MakeVisual(World.Root, buildKind, Art.Unlit(new Color(0.3f, 0.8f, 1f, 0.35f)), false, out unused);
                ghostKind = buildKind;
            }
            bool equipment = buildKind >= BuildPiece.RigKit;
            float yaw = Mathf.Round(camYaw / 90f) * 90f;
            float reach = equipment ? 2.4f : (buildKind == BuildPiece.Ramp ? 3.6f : 3f);
            float snap = equipment ? 1f : City.Cell;
            Vector3 p = actor.transform.position + Quaternion.Euler(0, camYaw, 0) * Vector3.forward * reach;
            p.x = Mathf.Round(p.x / snap) * snap;
            p.z = Mathf.Round(p.z / snap) * snap;
            // Storeys are 3 m, so pieces stack into multi-floor bases.
            p.y = Mathf.Round(actor.transform.position.y / 3f) * 3f;
            ghost.transform.position = p;
            ghost.transform.rotation = Quaternion.Euler(0, yaw, 0);

            if (Input.GetMouseButtonDown(0))
            {
                int have = buildKind == BuildPiece.RigKit ? actor.rigKits : (buildKind == BuildPiece.TurretKit ? actor.turretKits : actor.mats);
                int need = equipment ? 1 : BuildPiece.Cost[buildKind];
                if (have < need)
                {
                    HUD.Toast(equipment ? "You don't own one - buy it in the shop (B)" : "Not enough build materials - buy more in the shop (B)", Color.gray);
                    Sfx.Play2D("error", 0.5f);
                }
                else Net.DoBuild(actor, buildKind, p, yaw);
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
                    if (Input.GetKeyDown(KeyCode.E)) Net.DoArrest(actor, o);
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
                if (Input.GetKeyDown(KeyCode.E)) Net.DoInteract(actor, focus);
                return;
            }
            if (Input.GetKey(KeyCode.E))
            {
                holdProgress += Time.deltaTime / focus.HoldTime;
                if (holdProgress >= 1f)
                {
                    holdProgress = 0;
                    Net.DoInteract(actor, focus);
                }
            }
            else holdProgress = 0;
        }
    }
}
