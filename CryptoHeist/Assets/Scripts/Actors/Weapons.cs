using UnityEngine;

namespace CryptoHeist
{
    public class WeaponDef
    {
        public int id;
        /// <summary>Which procedural model to build: pistol, revolver, smg, shotgun, rifle, lmg, sniper, rocket, taser, hack, c4.</summary>
        public string model = "pistol";
        public string name, sfx;
        public float damage, interval, reload, spread, range, priceUsd, modelLength = 0.4f;
        public int mag, pellets = 1;
        public bool auto, taser, hack, c4, rocket;
        public Color tracer = new Color(1f, 0.9f, 0.5f);
    }

    public class WeaponInstance
    {
        public WeaponDef def;
        public int rarity, mag, reserve;
        public float nextFire, reloadEnd = -1f;
        public bool Reloading { get { return reloadEnd > 0f; } }

        public WeaponInstance(WeaponDef d, int rarity)
        {
            def = d;
            this.rarity = rarity;
            mag = d.mag;
            reserve = d.mag * 4;
        }
    }

    public static class Weapons
    {
        public static readonly WeaponDef Pistol = new WeaponDef { id = 0, model = "pistol", name = "P9 Pistol", sfx = "pistol", damage = 22, interval = 0.2f, reload = 1.2f, spread = 1.1f, range = 90, mag = 12, modelLength = 0.3f };
        public static readonly WeaponDef Revolver = new WeaponDef { id = 1, model = "revolver", name = "Judge Revolver", sfx = "sniper", damage = 58, interval = 0.55f, reload = 2.2f, spread = 0.7f, range = 110, mag = 6, priceUsd = 700, modelLength = 0.36f };
        public static readonly WeaponDef Smg = new WeaponDef { id = 2, model = "smg", name = "Viper SMG", sfx = "smg", damage = 13, interval = 0.085f, reload = 1.8f, spread = 2.6f, range = 70, mag = 30, auto = true, priceUsd = 900, modelLength = 0.5f };
        public static readonly WeaponDef Shotgun = new WeaponDef { id = 3, model = "shotgun", name = "Breacher Shotgun", sfx = "shotgun", damage = 11, interval = 0.85f, reload = 2.4f, spread = 6f, range = 35, mag = 6, pellets = 8, priceUsd = 1100, modelLength = 0.75f };
        public static readonly WeaponDef Rifle = new WeaponDef { id = 4, model = "rifle", name = "AR-7 Rifle", sfx = "rifle", damage = 23, interval = 0.13f, reload = 2f, spread = 1.4f, range = 140, mag = 30, auto = true, priceUsd = 1800, modelLength = 0.8f };
        public static readonly WeaponDef Lmg = new WeaponDef { id = 5, model = "lmg", name = "Hammer LMG", sfx = "rifle", damage = 19, interval = 0.1f, reload = 4.2f, spread = 2.9f, range = 120, mag = 100, auto = true, priceUsd = 2400, modelLength = 0.95f };
        public static readonly WeaponDef Sniper = new WeaponDef { id = 6, model = "sniper", name = "Longshot Sniper", sfx = "sniper", damage = 95, interval = 1.3f, reload = 2.8f, spread = 0.12f, range = 300, mag = 5, priceUsd = 2600, modelLength = 1.05f };
        public static readonly WeaponDef Rocket = new WeaponDef { id = 7, model = "rocket", name = "Raider RPG", sfx = "shotgun", damage = 110, interval = 1.2f, reload = 3.2f, spread = 0.3f, range = 200, mag = 1, rocket = true, priceUsd = 3500, modelLength = 1.1f };
        public static readonly WeaponDef Taser = new WeaponDef { id = 8, model = "taser", name = "Taser", sfx = "taser", damage = 5, interval = 1f, reload = 2.5f, spread = 0.8f, range = 14, mag = 2, taser = true, modelLength = 0.25f, tracer = new Color(0.4f, 0.8f, 1f) };
        public static readonly WeaponDef HackTool = new WeaponDef { id = 9, model = "hack", name = "Hacking Device", sfx = "beep", interval = 0.1f, range = 10, mag = 1, hack = true, modelLength = 0.22f };
        public static readonly WeaponDef C4 = new WeaponDef { id = 10, model = "c4", name = "C4 Charge", sfx = "build", damage = 130, interval = 0.8f, range = 4.5f, mag = 0, c4 = true, priceUsd = 800, modelLength = 0.2f };

        public static readonly WeaponDef[] All = { Pistol, Revolver, Smg, Shotgun, Rifle, Lmg, Sniper, Rocket, Taser, HackTool, C4 };
        public static readonly WeaponDef[] Lootable = { Smg, Shotgun, Rifle, Lmg, Sniper, Revolver };

        public static readonly string[] RarityNames = { "Common", "Rare", "Epic", "Legendary" };
        public static readonly Color[] RarityColors =
        {
            new Color(0.75f, 0.75f, 0.78f), new Color(0.3f, 0.6f, 1f), new Color(0.75f, 0.35f, 1f), new Color(1f, 0.75f, 0.15f)
        };

        public static float RarityMult(int rarity) { return 1f + 0.15f * rarity; }
    }

    /// <summary>Hitscan helpers and combat effects shared by actors, turrets and vehicles.</summary>
    public static class Combat
    {
        static readonly RaycastHit[] buffer = new RaycastHit[48];

        /// <summary>Nearest solid hit along a ray, skipping anything under <paramref name="ignore"/>.</summary>
        public static bool Raycast(Vector3 origin, Vector3 dir, float range, Transform ignore, out RaycastHit best)
        {
            best = new RaycastHit();
            int n = Physics.RaycastNonAlloc(origin, dir, buffer, range, ~0, QueryTriggerInteraction.Ignore);
            float bestD = float.MaxValue;
            bool any = false;
            for (int i = 0; i < n; i++)
            {
                var h = buffer[i];
                if (ignore != null && h.collider.transform.IsChildOf(ignore)) continue;
                if (h.distance < bestD) { bestD = h.distance; best = h; any = true; }
            }
            return any;
        }

        /// <summary>Line of sight from a to b; hits on either party's own colliders don't count.</summary>
        public static bool HasLOS(Vector3 a, Vector3 b, Transform ignoreA, Transform ignoreB)
        {
            Vector3 d = b - a;
            float len = d.magnitude;
            if (len < 0.05f) return true;
            RaycastHit hit;
            if (!Raycast(a, d / len, len, ignoreA, out hit)) return true;
            return ignoreB != null && hit.collider.transform.IsChildOf(ignoreB);
        }

        public static Vector3 Spread(Vector3 dir, float degrees)
        {
            if (degrees <= 0) return dir;
            Vector2 r = Random.insideUnitCircle * Mathf.Tan(degrees * Mathf.Deg2Rad);
            Quaternion q = Quaternion.LookRotation(dir);
            return (q * new Vector3(r.x, r.y, 1f)).normalized;
        }

        public static void Tracer(Vector3 from, Vector3 to, Color c, float width = 0.045f)
        {
            var g = new GameObject("Tracer");
            g.transform.SetParent(World.Root, false);
            var lr = g.AddComponent<LineRenderer>();
            lr.sharedMaterial = Art.Unlit(new Color(1, 1, 1, 0.9f));
            lr.positionCount = 2;
            lr.SetPosition(0, from);
            lr.SetPosition(1, to);
            lr.startWidth = width;
            lr.endWidth = width * 0.6f;
            lr.startColor = new Color(c.r, c.g, c.b, 0.25f);
            lr.endColor = c;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Object.Destroy(g, 0.06f);
        }

        public static void Spark(Vector3 at, Color c, float size = 0.18f, float life = 0.12f)
        {
            var g = Art.Ball(World.Root, at, Vector3.one * size, Art.Unlit(c));
            Object.Destroy(g, life);
        }

        public static void Explosion(Vector3 at, float radius, float damage, Actor attacker)
        {
            Sfx.Play("explode", at, 1f);
            var fx = Art.Ball(World.Root, at, Vector3.one * radius * 1.2f, Art.Unlit(new Color(1f, 0.6f, 0.15f, 0.55f)));
            Object.Destroy(fx, 0.25f);
            var cols = Physics.OverlapSphere(at, radius);
            var done = new System.Collections.Generic.HashSet<IDamageable>();
            foreach (var col in cols)
            {
                var d = col.GetComponentInParent<IDamageable>();
                if (d == null || !done.Add(d)) continue;
                float dist = Vector3.Distance(at, col.bounds.ClosestPoint(at));
                d.TakeDamage(damage * Mathf.Clamp01(1.1f - dist / radius), attacker, at);
            }
        }
    }
}
