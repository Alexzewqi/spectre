using UnityEngine;

namespace CryptoHeist
{
    public class WeaponDef
    {
        public string name, sfx;
        public float damage, interval, reload, spread, range, priceUsd, modelLength;
        public int mag, pellets = 1;
        public bool auto, taser;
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
        public static readonly WeaponDef Pistol = new WeaponDef { name = "P9 Pistol", sfx = "pistol", damage = 22, interval = 0.2f, reload = 1.2f, spread = 1.1f, range = 90, mag = 12, modelLength = 0.3f };
        public static readonly WeaponDef Smg = new WeaponDef { name = "Viper SMG", sfx = "smg", damage = 13, interval = 0.085f, reload = 1.8f, spread = 2.6f, range = 70, mag = 30, auto = true, priceUsd = 900, modelLength = 0.45f };
        public static readonly WeaponDef Shotgun = new WeaponDef { name = "Breacher Shotgun", sfx = "shotgun", damage = 11, interval = 0.85f, reload = 2.4f, spread = 6f, range = 35, mag = 6, pellets = 8, priceUsd = 1100, modelLength = 0.6f };
        public static readonly WeaponDef Rifle = new WeaponDef { name = "AR-7 Rifle", sfx = "rifle", damage = 23, interval = 0.13f, reload = 2f, spread = 1.4f, range = 140, mag = 30, auto = true, priceUsd = 1800, modelLength = 0.65f };
        public static readonly WeaponDef Sniper = new WeaponDef { name = "Longshot Sniper", sfx = "sniper", damage = 95, interval = 1.3f, reload = 2.8f, spread = 0.12f, range = 300, mag = 5, priceUsd = 2600, modelLength = 0.85f };
        public static readonly WeaponDef Taser = new WeaponDef { name = "Taser", sfx = "taser", damage = 5, interval = 1f, reload = 2.5f, spread = 0.8f, range = 14, mag = 2, taser = true, modelLength = 0.25f, tracer = new Color(0.4f, 0.8f, 1f) };

        public static readonly WeaponDef[] Lootable = { Smg, Shotgun, Rifle, Sniper };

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
