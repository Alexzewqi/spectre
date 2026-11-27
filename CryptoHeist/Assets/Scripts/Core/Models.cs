using UnityEngine;

namespace CryptoHeist
{
    /// <summary>
    /// Visual-only prop builders (no colliders). Everything is built in the local
    /// space of the transform passed in; callers add colliders and behaviour.
    /// </summary>
    public static class Models
    {
        /// <summary>Weapon model. Grip at the origin, barrel pointing along local +Z, about def.modelLength long.</summary>
        public static void Gun(Transform parent, WeaponDef def, int rarity)
        {
            Color c = rarity > 0 ? Weapons.RarityColors[rarity] * 0.6f : new Color(0.12f, 0.12f, 0.13f);
            Art.Box(parent, new Vector3(0, 0, def.modelLength / 2f), new Vector3(0.07f, 0.11f, def.modelLength), Art.Lit(c), false);
        }

        /// <summary>Car body about 1.9 wide, 1.45 tall, 4.3 long, nose toward +Z. wheels[i] spin around their local X axis. Light renderers (police only) use unique materials.</summary>
        public static void Car(Transform t, bool police, Color paint, out Transform[] wheels, out Renderer lightL, out Renderer lightR)
        {
            lightL = lightR = null;
            Material body = Art.Lit(police ? new Color(0.9f, 0.9f, 0.93f) : paint);
            Art.Box(t, new Vector3(0, 0.62f, 0), new Vector3(1.9f, 0.6f, 4.3f), body, false);
            Art.Box(t, new Vector3(0, 1.15f, -0.2f), new Vector3(1.7f, 0.55f, 2.2f), Art.Lit(new Color(0.12f, 0.16f, 0.22f)), false);
            if (police)
            {
                lightL = Art.Box(t, new Vector3(-0.4f, 1.55f, -0.2f), new Vector3(0.6f, 0.16f, 0.3f), Art.UnlitUnique(Color.red), false).GetComponent<Renderer>();
                lightR = Art.Box(t, new Vector3(0.4f, 1.55f, -0.2f), new Vector3(0.6f, 0.16f, 0.3f), Art.UnlitUnique(Color.blue), false).GetComponent<Renderer>();
            }
            wheels = new Transform[4];
            int k = 0;
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Transform pivot = Art.Empty("Wheel", t, new Vector3(sx * 0.95f, 0.36f, sz * 1.35f));
                    var w = Art.Cyl(pivot, Vector3.zero, new Vector3(0.72f, 0.14f, 0.72f), Art.Lit(new Color(0.07f, 0.07f, 0.08f)));
                    w.transform.localRotation = Quaternion.Euler(0, 0, 90);
                    wheels[k++] = pivot;
                }
        }

        /// <summary>Street ATM about 1 x 2.2 x 0.8, screen facing +Z.</summary>
        public static void Atm(Transform t, out Renderer screen)
        {
            Art.Box(t, new Vector3(0, 1f, 0), new Vector3(1f, 2f, 0.8f), Art.Lit(new Color(0.16f, 0.17f, 0.2f)), false);
            screen = Art.Box(t, new Vector3(0, 1.35f, 0.41f), new Vector3(0.7f, 0.5f, 0.03f), Art.Unlit(World.HackColor), false).GetComponent<Renderer>();
            Art.Box(t, new Vector3(0, 2.1f, 0), new Vector3(1.1f, 0.25f, 0.9f), Art.Unlit(World.CoinColor), false);
        }

        /// <summary>Open-frame mining rig about 1.4 x 1.5 x 1.1 with six empty GPU slots and a status LED.</summary>
        public static void Rig(Transform t, out Transform[] gpuSlots, out Renderer led)
        {
            Art.Box(t, new Vector3(0, 0.2f, 0), new Vector3(1.4f, 0.4f, 1.1f), Art.Lit(new Color(0.14f, 0.15f, 0.18f)), false);
            Art.Box(t, new Vector3(0, 1.45f, 0), new Vector3(1.4f, 0.08f, 1.1f), Art.Lit(new Color(0.14f, 0.15f, 0.18f)), false);
            gpuSlots = new Transform[6];
            for (int i = 0; i < 6; i++)
                gpuSlots[i] = Art.Empty("Slot", t, new Vector3(-0.5f + i * 0.2f, 0.9f, 0));
            led = Art.Box(t, new Vector3(0, 1.52f, 0), new Vector3(1.2f, 0.06f, 0.9f), Art.Unlit(Color.green), false).GetComponent<Renderer>();
        }

        /// <summary>One graphics card standing in a rig slot (about 0.12 x 0.7 x 0.9).</summary>
        public static GameObject Gpu(Transform slot)
        {
            var g = Art.Box(slot, Vector3.zero, new Vector3(0.12f, 0.7f, 0.9f), Art.Lit(new Color(0.2f, 0.25f, 0.3f)), false);
            Art.Box(g.transform, new Vector3(0.6f, 0, 0), new Vector3(0.2f, 0.4f, 0.4f), Art.Unlit(World.HackColor), false);
            return g;
        }

        /// <summary>Turret: static pedestal plus a head pivot at about y = 1.55 whose barrel points along +Z.</summary>
        public static void Turret(Transform t, out Transform head, out Renderer led)
        {
            Art.Box(t, new Vector3(0, 0.6f, 0), new Vector3(0.9f, 1.2f, 0.9f), Art.Lit(new Color(0.2f, 0.2f, 0.23f)), false);
            head = Art.Empty("Head", t, new Vector3(0, 1.55f, 0));
            Art.Box(head, Vector3.zero, new Vector3(0.7f, 0.5f, 0.8f), Art.Lit(new Color(0.3f, 0.3f, 0.34f)), false);
            var barrel = Art.Cyl(head, new Vector3(0, 0, 0.7f), new Vector3(0.12f, 0.4f, 0.12f), Art.Lit(new Color(0.1f, 0.1f, 0.1f)));
            barrel.transform.localRotation = Quaternion.Euler(90, 0, 0);
            led = Art.Box(head, new Vector3(0, 0.3f, 0), new Vector3(0.3f, 0.1f, 0.3f), Art.Unlit(Color.gray), false).GetComponent<Renderer>();
        }

        /// <summary>Extra facade detail for a generic tower whose footprint is w x d, height h, centred on baseCenter (ground level).</summary>
        public static void Tower(Transform parent, Vector3 baseCenter, float w, float d, float h, System.Random rng)
        {
        }

        /// <summary>Arms-dealer kiosk about 2 x 2.6 x 1.6, counter facing +Z.</summary>
        public static void Dealer(Transform t)
        {
            Art.Box(t, new Vector3(0, 0.6f, 0), new Vector3(2f, 1.2f, 1.2f), Art.Lit(new Color(0.18f, 0.18f, 0.2f)), false);
            Art.Box(t, new Vector3(0, 2.5f, 0), new Vector3(2.2f, 0.2f, 1.6f), Art.Unlit(new Color(1f, 0.3f, 0.2f)), false);
        }
    }
}
