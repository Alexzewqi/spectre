using UnityEngine;

namespace CryptoHeist
{
    /// <summary>Arcade car. Drivable, destructible, can run people over, and can be remotely killed with the hacking device.</summary>
    public class Vehicle : MonoBehaviour, IDamageable, IHackable, IInteractable
    {
        public Actor driver;
        public float hp = 300f;
        public float speed;
        public bool police;
        float lockTimer, vy;
        CharacterController cc;
        Transform[] wheels;
        Renderer lightL, lightR;
        float throttle, steer;
        bool brake;

        public static Vehicle Create(Vector3 pos, float yaw, bool police, Color color)
        {
            var t = Art.Empty(police ? "Patrol car" : "Car", World.Root, pos);
            t.rotation = Quaternion.Euler(0, yaw, 0);
            var v = t.gameObject.AddComponent<Vehicle>();
            v.police = police;
            v.cc = t.gameObject.AddComponent<CharacterController>();
            v.cc.radius = 1.05f;
            v.cc.height = 2.1f;
            v.cc.center = new Vector3(0, 1.05f, 0);
            v.cc.stepOffset = 0.3f;

            Material body = Art.Lit(police ? new Color(0.9f, 0.9f, 0.93f) : color);
            Material dark = Art.Lit(new Color(0.07f, 0.07f, 0.08f));
            Art.Box(t, new Vector3(0, 0.62f, 0), new Vector3(1.9f, 0.6f, 4.3f), body, false);
            Art.Box(t, new Vector3(0, 1.15f, -0.2f), new Vector3(1.7f, 0.55f, 2.2f), Art.Lit(new Color(0.12f, 0.16f, 0.22f)), false);
            Art.Box(t, new Vector3(0, 1.44f, -0.2f), new Vector3(1.72f, 0.06f, 2.24f), body, false);
            Art.Box(t, new Vector3(0, 0.5f, 2.17f), new Vector3(1.6f, 0.2f, 0.06f), Art.Unlit(new Color(1f, 0.95f, 0.8f)), false);
            Art.Box(t, new Vector3(0, 0.6f, -2.17f), new Vector3(1.6f, 0.15f, 0.06f), Art.Unlit(new Color(0.8f, 0.05f, 0.05f)), false);
            if (police)
            {
                Art.Box(t, new Vector3(0, 0.62f, 0), new Vector3(1.92f, 0.2f, 4.32f), Art.Lit(new Color(0.1f, 0.2f, 0.6f)), false);
                v.lightL = Art.Box(t, new Vector3(-0.4f, 1.55f, -0.2f), new Vector3(0.6f, 0.16f, 0.3f), Art.UnlitUnique(Color.red), false).GetComponent<Renderer>();
                v.lightR = Art.Box(t, new Vector3(0.4f, 1.55f, -0.2f), new Vector3(0.6f, 0.16f, 0.3f), Art.UnlitUnique(Color.blue), false).GetComponent<Renderer>();
            }
            v.wheels = new Transform[4];
            int k = 0;
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    var w = Art.Cyl(t, new Vector3(sx * 0.95f, 0.36f, sz * 1.35f), new Vector3(0.72f, 0.14f, 0.72f), dark);
                    w.transform.localRotation = Quaternion.Euler(0, 0, 90);
                    v.wheels[k++] = w.transform;
                }
            return v;
        }

        void OnEnable() { World.Hackables.Add(this); World.Interactables.Add(this); World.Vehicles.Add(this); }
        void OnDisable() { World.Hackables.Remove(this); World.Interactables.Remove(this); World.Vehicles.Remove(this); }

        public void Drive(float throttleIn, float steerIn, bool brakeIn)
        {
            throttle = throttleIn; steer = steerIn; brake = brakeIn;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (lockTimer > 0) lockTimer -= dt;
            if (driver == null || lockTimer > 0) { throttle = 0; steer = 0; brake = driver == null; }

            const float maxSpeed = 24f;
            if (throttle > 0.01f) speed += (speed < 0 ? 26f : 13f) * dt;
            else if (throttle < -0.01f) speed -= (speed > 0 ? 26f : 8f) * dt;
            else speed = Mathf.MoveTowards(speed, 0, 5f * dt);
            if (brake) speed = Mathf.MoveTowards(speed, 0, 30f * dt);
            speed = Mathf.Clamp(speed, -8f, maxSpeed);

            // Steering authority scales with speed so the car can't spin on the spot.
            float turn = steer * 95f * Mathf.Clamp(speed / 7f, -1f, 1f);
            transform.Rotate(0, turn * dt, 0);

            if (cc.isGrounded && vy < 0) vy = -2f;
            vy -= 20f * dt;
            Vector3 before = transform.position;
            cc.Move((transform.forward * speed + Vector3.up * vy) * dt);
            Vector3 moved = transform.position - before;
            moved.y = 0;
            float actual = dt > 0 ? moved.magnitude / dt : 0;
            if (Mathf.Abs(speed) > 4f && actual < Mathf.Abs(speed) * 0.45f) speed *= 0.3f;   // hit something solid

            foreach (var w in wheels) w.Rotate(0, speed * dt * 160f, 0, Space.Self);
            if (police && lightL != null)
            {
                bool flash = driver != null && Mathf.Repeat(Time.time * 3f, 1f) < 0.5f;
                lightL.sharedMaterial.color = flash ? Color.red : new Color(0.3f, 0, 0);
                lightR.sharedMaterial.color = (driver != null && !flash) ? Color.blue : new Color(0, 0, 0.3f);
            }

            // Running people over.
            if (driver != null && Mathf.Abs(speed) > 7f)
            {
                Vector3 nose = transform.position + transform.forward * Mathf.Sign(speed) * 2f + Vector3.up * 0.8f;
                var actors = World.Actors;
                for (int i = 0; i < actors.Count; i++)
                {
                    var a = actors[i];
                    if (a == driver || a.dead || a.vehicle != null || a.team == driver.team) continue;
                    if ((a.Chest - nose).sqrMagnitude < 3.6f)
                    {
                        a.TakeDamage(Mathf.Abs(speed) * 5f, driver, nose);
                        speed *= 0.7f;
                    }
                }
            }
        }

        public void Enter(Actor a)
        {
            if (driver != null || a.vehicle != null || a.dead) return;
            driver = a;
            a.vehicle = this;
            a.cc.enabled = false;
            a.transform.SetParent(transform, false);
            a.transform.localPosition = new Vector3(0, 0.3f, 0);
            a.transform.localRotation = Quaternion.identity;
            if (a.model != null) a.model.gameObject.SetActive(false);
        }

        public void Exit()
        {
            if (driver == null) return;
            var a = driver;
            driver = null;
            a.vehicle = null;
            a.transform.SetParent(World.Root, true);
            Vector3 side = transform.position - transform.right * 2.2f;
            if (City.I != null && City.I.IsBlockedAt(side)) side = transform.position + transform.right * 2.2f;
            side.y = transform.position.y + 0.2f;
            a.transform.position = side;
            a.yaw = transform.eulerAngles.y;
            a.transform.rotation = Quaternion.Euler(0, a.yaw, 0);
            if (a.model != null) a.model.gameObject.SetActive(true);
            if (!a.dead) a.cc.enabled = true;
        }

        public void TakeDamage(float amount, Actor attacker, Vector3 point)
        {
            if (hp <= 0) return;
            if (attacker != null && driver != null && attacker.team == driver.team) return;
            hp -= amount;
            if (hp > 0) return;
            var d = driver;
            Exit();
            Vector3 at = transform.position + Vector3.up;
            Destroy(gameObject);
            Combat.Explosion(at, 7f, 90f, attacker);
            HUD.Feed((police ? "A patrol car" : "A car") + " exploded", new Color(1f, 0.6f, 0.2f));
            if (d != null && d.isPlayer) HUD.Toast("Your ride blew up!", Color.red);
        }

        // Hack: kill the engine and throw the driver out.
        public string HackName { get { return police ? "Patrol car ECU" : "Car ECU"; } }
        public int HackDifficulty { get { return 4; } }
        public Vector3 HackPoint { get { return transform.position + Vector3.up * 1.2f; } }
        public bool CanHack(Actor hacker) { return driver != null && driver.team != hacker.team && hp > 0; }
        public void OnHacked(Actor hacker)
        {
            var d = driver;
            lockTimer = 8f;
            speed = 0;
            Exit();
            hacker.hacks++;
            if (d != null)
            {
                d.Stun(1.5f, hacker);
                HUD.Feed(hacker.displayName + " bricked " + d.displayName + "'s car", World.HackColor);
            }
            Sfx.Play("hack", transform.position, 0.8f);
        }

        public Vector3 InteractPoint { get { return transform.position + Vector3.up; } }
        public float InteractRange { get { return 3.6f; } }
        public float HoldTime { get { return 0f; } }
        public string Prompt(Actor a)
        {
            if (driver != null || a.vehicle != null || hp <= 0) return null;
            return lockTimer > 0 ? "Engine bricked by a hack..." : "E - drive";
        }
        public void Interact(Actor a) { if (lockTimer <= 0) Enter(a); }
    }
}
