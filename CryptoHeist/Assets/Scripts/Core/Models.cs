using UnityEngine;

namespace CryptoHeist
{
    /// <summary>
    /// Visual-only prop builders (no colliders). Everything is built in the local
    /// space of the transform passed in; callers add colliders and behaviour.
    /// Nothing here uses UnityEngine.Random, so every machine builds identical props.
    /// </summary>
    public static class Models
    {
        static readonly Color Metal = new Color(0.09f, 0.09f, 0.1f);
        static readonly Color Poly = new Color(0.15f, 0.15f, 0.17f);
        static readonly Color Wood = new Color(0.42f, 0.27f, 0.14f);
        static readonly Color Steel = new Color(0.5f, 0.51f, 0.55f);
        static readonly Color Olive = new Color(0.26f, 0.31f, 0.18f);
        static readonly Color Glass = new Color(0.08f, 0.12f, 0.18f);

        static GameObject B(Transform p, float x, float y, float z, float sx, float sy, float sz, Material m, float bevel = 0.008f)
        {
            return Meshes.RBox(p, new Vector3(x, y, z), new Vector3(sx, sy, sz), m, bevel);
        }

        static GameObject BR(Transform p, float x, float y, float z, float rx, float ry, float rz, float sx, float sy, float sz, Material m, float bevel = 0.008f)
        {
            return Meshes.RBox(p, new Vector3(x, y, z), Quaternion.Euler(rx, ry, rz), new Vector3(sx, sy, sz), m, bevel);
        }

        static GameObject Z(Transform p, float x, float y, float z, float diameter, float length, Material m, float topRatio = 1f)
        {
            return Meshes.CylZ(p, new Vector3(x, y, z), diameter, length, m, topRatio);
        }

        // ------------------------------------------------------------------ weapons

        /// <summary>Local Z of the barrel tip for a weapon built by <see cref="Gun"/> (the grip is at the origin).</summary>
        public static float MuzzleZ(WeaponDef def)
        {
            string kit = KitGun(def.model);
            if (kit != null && Kit.Has(kit)) return Kit.Authored(kit, 5, def.modelLength * 0.7f);      // furthest point forward of the grip
            switch (def.model)
            {
                case "rocket": return def.modelLength * 0.65f;
                case "hack":
                case "c4": return def.modelLength * 0.85f;
                default: return def.modelLength * (def.modelLength > 0.45f ? 0.72f : 0.68f);
            }
        }

        static void Grip(Transform p, Material m, float z = -0.025f)
        {
            BR(p, 0, -0.05f, z, 15, 0, 0, 0.032f, 0.11f, 0.048f, m, 0.012f);
        }

        /// <summary>Weapon model. Grip at the origin, barrel pointing along local +Z, about def.modelLength long.</summary>
        static string KitGun(string model)
        {
            switch (model)
            {
                case "pistol": return "Wpn_Pistol";
                case "revolver": return "Wpn_Revolver";
                case "smg": return "Wpn_SMG";
                case "shotgun": return "Wpn_Shotgun";
                case "rifle": return "Wpn_Rifle";
                case "lmg": return "Wpn_LMG";
                case "sniper": return "Wpn_Sniper";
                case "rocket": return "Wpn_Rocket";
                case "taser": return "Wpn_Taser";
                case "hack": return "Wpn_Hack";
                case "c4": return "Wpn_C4";
            }
            return null;
        }

        public static void Gun(Transform parent, WeaponDef def, int rarity)
        {
            string kit = KitGun(def.model);
            if (kit != null && Kit.Has(kit))
            {
                // Blender-made weapon: grip at the origin, barrel along +Z. The accent takes the rarity colour.
                var holder = Kit.SpawnNatural(kit, parent, Vector3.zero, 0, true);
                if (rarity > 0)
                {
                    Color c = Weapons.RarityColors[Mathf.Clamp(rarity, 0, Weapons.RarityColors.Length - 1)];
                    Kit.Recolor(holder, new System.Collections.Generic.Dictionary<string, Material> { { "gun_accent", Mats.Flat(c, 0.6f, 0.3f) } });
                }
                return;
            }
            rarity = Mathf.Clamp(rarity, 0, Weapons.RarityColors.Length - 1);
            Material metal = Art.Lit(Metal), poly = Art.Lit(Poly), wood = Art.Lit(Wood), steel = Art.Lit(Steel);
            Material acc = Art.Lit(rarity > 0 ? Weapons.RarityColors[rarity] : new Color(0.34f, 0.35f, 0.39f));
            Transform p = parent;

            switch (def.model)
            {
                case "revolver":
                    B(p, 0, 0.03f, 0.03f, 0.03f, 0.05f, 0.12f, steel);
                    Z(p, 0, 0.03f, 0.05f, 0.064f, 0.07f, metal);                         // cylinder
                    Z(p, 0, 0.045f, 0.165f, 0.026f, 0.17f, steel);                       // barrel
                    B(p, 0, 0.022f, 0.15f, 0.018f, 0.02f, 0.14f, steel, 0.004f);         // under-lug
                    BR(p, 0, -0.05f, -0.035f, 20, 0, 0, 0.034f, 0.11f, 0.05f, wood, 0.014f);
                    B(p, 0, 0.066f, -0.03f, 0.012f, 0.025f, 0.02f, metal, 0.004f);       // hammer
                    Z(p, 0, 0.045f, 0.238f, 0.034f, 0.016f, acc);
                    B(p, 0, 0.064f, 0.23f, 0.008f, 0.014f, 0.014f, metal, 0.003f);
                    break;

                case "smg":
                    B(p, 0, 0.035f, 0.1f, 0.045f, 0.07f, 0.34f, poly, 0.012f);
                    Z(p, 0, 0.04f, 0.315f, 0.03f, 0.1f, metal);
                    B(p, 0, -0.09f, 0.1f, 0.03f, 0.18f, 0.045f, metal);                  // stick magazine
                    Grip(p, poly);
                    B(p, 0, 0.04f, -0.15f, 0.018f, 0.025f, 0.17f, metal, 0.005f);        // wire stock
                    B(p, 0, 0.025f, -0.235f, 0.035f, 0.09f, 0.02f, poly);
                    B(p, 0, 0.076f, 0.1f, 0.02f, 0.012f, 0.22f, acc, 0.004f);            // top rail
                    B(p, 0, 0.092f, 0.2f, 0.01f, 0.02f, 0.014f, metal, 0.003f);
                    break;

                case "shotgun":
                    B(p, 0, 0.035f, 0.06f, 0.05f, 0.075f, 0.26f, metal, 0.012f);
                    Z(p, 0, 0.055f, 0.36f, 0.036f, 0.36f, metal);                        // barrel
                    Z(p, 0, 0.02f, 0.33f, 0.03f, 0.3f, steel);                           // magazine tube
                    B(p, 0, 0.022f, 0.3f, 0.056f, 0.052f, 0.14f, wood, 0.016f);          // pump
                    BR(p, 0, 0.012f, -0.175f, -7, 0, 0, 0.04f, 0.085f, 0.25f, wood, 0.016f);
                    Grip(p, wood, -0.03f);
                    B(p, 0, 0.076f, 0.06f, 0.03f, 0.01f, 0.14f, acc, 0.003f);
                    B(p, 0, 0.078f, 0.53f, 0.008f, 0.012f, 0.012f, steel, 0.003f);
                    break;

                case "rifle":
                    B(p, 0, 0.04f, 0.06f, 0.05f, 0.08f, 0.3f, poly, 0.012f);
                    B(p, 0, 0.04f, 0.33f, 0.056f, 0.066f, 0.24f, metal, 0.014f);         // handguard
                    Z(p, 0, 0.045f, 0.5f, 0.026f, 0.12f, steel);
                    Z(p, 0, 0.045f, 0.565f, 0.036f, 0.04f, metal);                       // flash hider
                    BR(p, 0, -0.07f, 0.095f, -12, 0, 0, 0.03f, 0.16f, 0.06f, metal);     // curved mag
                    Grip(p, poly, -0.03f);
                    B(p, 0, 0.045f, -0.12f, 0.028f, 0.03f, 0.1f, metal, 0.006f);         // buffer tube
                    B(p, 0, 0.03f, -0.22f, 0.04f, 0.095f, 0.14f, poly, 0.014f);          // stock
                    B(p, 0, 0.105f, 0.08f, 0.036f, 0.042f, 0.09f, metal, 0.008f);        // red dot housing
                    B(p, 0, 0.107f, 0.127f, 0.022f, 0.022f, 0.005f, Art.Unlit(rarity > 0 ? Weapons.RarityColors[rarity] : new Color(1f, 0.25f, 0.2f)), 0.002f);
                    B(p, 0, 0.083f, 0.3f, 0.02f, 0.01f, 0.18f, acc, 0.003f);
                    break;

                case "lmg":
                    B(p, 0, 0.045f, 0.08f, 0.065f, 0.1f, 0.38f, poly, 0.014f);
                    B(p, 0, 0.1f, 0.08f, 0.05f, 0.016f, 0.26f, acc, 0.005f);             // feed cover
                    Z(p, 0, 0.05f, 0.48f, 0.04f, 0.4f, metal);                           // heavy barrel
                    B(p, 0, 0.05f, 0.38f, 0.062f, 0.07f, 0.2f, metal, 0.012f);           // heat shield
                    B(p, 0, -0.085f, 0.12f, 0.11f, 0.13f, 0.14f, Art.Lit(Olive), 0.012f);   // ammo box
                    Grip(p, poly, -0.04f);
                    B(p, 0, 0.035f, -0.21f, 0.045f, 0.1f, 0.2f, poly, 0.014f);
                    BR(p, -0.045f, -0.055f, 0.6f, 0, 0, -16, 0.012f, 0.2f, 0.012f, steel, 0.003f);   // bipod
                    BR(p, 0.045f, -0.055f, 0.6f, 0, 0, 16, 0.012f, 0.2f, 0.012f, steel, 0.003f);
                    B(p, 0, 0.13f, 0.22f, 0.014f, 0.02f, 0.12f, metal, 0.004f);          // carry handle
                    break;

                case "sniper":
                    B(p, 0, 0.04f, 0.08f, 0.05f, 0.075f, 0.34f, poly, 0.012f);
                    Z(p, 0, 0.05f, 0.5f, 0.028f, 0.46f, metal);
                    B(p, 0, 0.05f, 0.745f, 0.046f, 0.04f, 0.05f, steel, 0.008f);         // muzzle brake
                    B(p, 0, 0.022f, -0.2f, 0.045f, 0.11f, 0.24f, wood, 0.016f);
                    B(p, 0, 0.09f, -0.16f, 0.036f, 0.026f, 0.14f, acc, 0.008f);          // cheek rest
                    Z(p, 0, 0.125f, 0.1f, 0.05f, 0.3f, metal);                           // scope tube
                    Z(p, 0, 0.125f, 0.27f, 0.066f, 0.05f, metal);
                    Z(p, 0, 0.125f, 0.297f, 0.054f, 0.005f, Art.Unlit(new Color(0.4f, 0.7f, 1f)));
                    B(p, 0, 0.092f, 0.02f, 0.02f, 0.03f, 0.02f, steel, 0.004f);
                    B(p, 0, 0.092f, 0.18f, 0.02f, 0.03f, 0.02f, steel, 0.004f);
                    B(p, 0, -0.04f, 0.1f, 0.03f, 0.07f, 0.08f, metal);
                    Grip(p, wood, -0.03f);
                    break;

                case "rocket":
                    Z(p, 0, 0.07f, 0.04f, 0.11f, 0.92f, Art.Lit(Olive));                 // launch tube
                    Z(p, 0, 0.07f, -0.47f, 0.17f, 0.1f, metal, 0.65f);                   // rear venturi
                    Z(p, 0, 0.07f, 0.56f, 0.13f, 0.12f, Art.Lit(new Color(0.2f, 0.24f, 0.15f)));
                    Z(p, 0, 0.07f, 0.67f, 0.13f, 0.1f, acc, 0.12f);                      // warhead cone
                    Z(p, 0, 0.07f, 0.3f, 0.118f, 0.03f, acc);
                    Z(p, 0, 0.07f, -0.2f, 0.118f, 0.03f, metal);
                    Grip(p, poly, 0f);
                    B(p, 0, -0.04f, 0.2f, 0.03f, 0.1f, 0.04f, poly, 0.01f);
                    B(p, -0.065f, 0.15f, 0.1f, 0.02f, 0.07f, 0.06f, metal, 0.005f);      // sight
                    B(p, 0, 0.005f, -0.25f, 0.06f, 0.05f, 0.13f, poly, 0.012f);          // shoulder rest
                    break;

                case "taser":
                    B(p, 0, 0.03f, 0.06f, 0.045f, 0.06f, 0.2f, Art.Lit(new Color(0.95f, 0.8f, 0.1f)), 0.012f);
                    B(p, 0, 0.03f, 0.165f, 0.047f, 0.052f, 0.03f, metal);
                    Grip(p, metal);
                    B(p, -0.012f, 0.03f, 0.184f, 0.008f, 0.008f, 0.012f, Art.Unlit(new Color(0.4f, 0.85f, 1f)), 0.002f);
                    B(p, 0.012f, 0.03f, 0.184f, 0.008f, 0.008f, 0.012f, Art.Unlit(new Color(0.4f, 0.85f, 1f)), 0.002f);
                    B(p, 0, 0.062f, 0.04f, 0.03f, 0.008f, 0.08f, acc, 0.003f);
                    break;

                case "hack":
                {
                    Material glow = Art.Unlit(World.HackColor);
                    B(p, 0, 0.02f, 0.07f, 0.09f, 0.03f, 0.2f, metal, 0.012f);            // handheld body
                    B(p, 0, 0.037f, 0.055f, 0.072f, 0.005f, 0.11f, glow, 0.002f);        // screen
                    B(p, 0, 0.037f, 0.135f, 0.06f, 0.005f, 0.03f, steel, 0.002f);        // keypad
                    B(p, -0.047f, 0.02f, 0.07f, 0.006f, 0.02f, 0.16f, acc, 0.002f);
                    B(p, 0.047f, 0.02f, 0.07f, 0.006f, 0.02f, 0.16f, acc, 0.002f);
                    Meshes.Cyl(p, new Vector3(0.032f, 0.065f, 0.185f), Quaternion.Euler(35, 0, 0), 0.008f, 0.11f, steel);   // antenna
                    Meshes.Ball(p, new Vector3(0.032f, 0.112f, 0.217f), Vector3.one * 0.02f, glow);
                    Z(p, 0, 0.02f, 0.175f, 0.03f, 0.02f, glow);                          // emitter
                    B(p, 0, -0.035f, 0f, 0.035f, 0.085f, 0.04f, poly, 0.012f);           // handle
                    break;
                }

                case "c4":
                    B(p, 0, 0f, 0.08f, 0.15f, 0.06f, 0.2f, Art.Lit(new Color(0.72f, 0.66f, 0.5f)), 0.012f);
                    B(p, 0, 0f, 0.03f, 0.154f, 0.064f, 0.025f, metal, 0.004f);           // tape
                    B(p, 0, 0f, 0.13f, 0.154f, 0.064f, 0.025f, metal, 0.004f);
                    B(p, 0, 0.04f, 0.08f, 0.06f, 0.025f, 0.07f, poly, 0.006f);           // detonator
                    B(p, 0, 0.055f, 0.08f, 0.016f, 0.008f, 0.016f, Art.Unlit(Color.red), 0.002f);
                    B(p, 0.045f, 0.034f, 0.08f, 0.006f, 0.006f, 0.16f, Art.Lit(new Color(0.8f, 0.1f, 0.1f)), 0.002f);
                    B(p, -0.045f, 0.034f, 0.08f, 0.006f, 0.006f, 0.16f, Art.Lit(new Color(0.15f, 0.3f, 0.9f)), 0.002f);
                    break;

                default:    // "pistol" and anything unknown
                    B(p, 0, 0.035f, 0.07f, 0.034f, 0.045f, 0.26f, metal, 0.01f);         // slide
                    B(p, 0, 0.005f, 0.05f, 0.03f, 0.026f, 0.2f, poly, 0.008f);           // frame
                    Grip(p, poly);
                    B(p, 0, -0.022f, 0.04f, 0.012f, 0.035f, 0.06f, poly, 0.004f);        // trigger guard
                    B(p, 0, 0.05f, -0.03f, 0.036f, 0.014f, 0.05f, acc, 0.004f);
                    B(p, 0, 0.062f, 0.185f, 0.008f, 0.012f, 0.012f, steel, 0.003f);
                    break;
            }
        }

        // ------------------------------------------------------------------ vehicles

        /// <summary>Car body about 1.9 wide, 1.45 tall, 4.3 long, nose toward +Z. wheels[i] spin around their local X axis. Light renderers (police only) use unique materials.</summary>
        static readonly string[] KitCars = { "Car_NormalCar1", "Car_SportsCar", "Car_NormalCar2", "Car_SUV", "Car_Taxi", "Car_SportsCar2" };

        public static void Car(Transform t, bool police, Color paint, out Transform[] wheels, out Renderer lightL, out Renderer lightR)
        {
            lightL = lightR = null;
            // Imported cars: pick a model from the paint colour so every machine in a match picks the same one.
            Color32 key = paint;
            string kit = police ? "Car_Cop" : KitCars[(key.r * 3 + key.g * 5 + key.b * 7) % KitCars.Length];
            if (Kit.Has(kit))
            {
                Kit.Spawn(kit, t, Vector3.zero, 0, Kit.ScaleToFit(kit, 2, kit == "Car_NormalCar2" ? 3.9f : 4.4f));
                wheels = new Transform[0];
                return;
            }
            Material body = Art.Lit(police ? new Color(0.92f, 0.92f, 0.95f) : paint);
            Material trim = Art.Lit(new Color(0.06f, 0.06f, 0.07f));
            Material glass = Art.Lit(Glass);
            Material chrome = Art.Lit(new Color(0.7f, 0.71f, 0.75f));

            B(t, 0, 0.56f, 0, 1.82f, 0.44f, 4.16f, body, 0.09f);                         // lower body
            B(t, 0, 0.8f, 1.32f, 1.68f, 0.12f, 1.3f, body, 0.05f);                       // hood
            B(t, 0, 0.81f, -1.62f, 1.68f, 0.14f, 0.86f, body, 0.05f);                    // boot lid
            B(t, 0, 1.05f, -0.25f, 1.5f, 0.46f, 1.9f, glass, 0.1f);                      // glasshouse
            Meshes.Wedge(t, new Vector3(0, 1.05f, 0.93f), Quaternion.identity, new Vector3(1.46f, 0.44f, 0.5f), glass);                // windscreen
            Meshes.Wedge(t, new Vector3(0, 1.05f, -1.4f), Quaternion.Euler(0, 180, 0), new Vector3(1.46f, 0.44f, 0.44f), glass);       // rear window
            B(t, 0, 1.3f, -0.25f, 1.48f, 0.07f, 1.7f, body, 0.03f);                      // roof
            B(t, -0.745f, 1.05f, -0.3f, 0.05f, 0.46f, 0.12f, body, 0.015f);              // B pillars
            B(t, 0.745f, 1.05f, -0.3f, 0.05f, 0.46f, 0.12f, body, 0.015f);
            B(t, 0, 0.42f, 2.1f, 1.86f, 0.2f, 0.16f, trim, 0.05f);                       // bumpers
            B(t, 0, 0.42f, -2.1f, 1.86f, 0.2f, 0.16f, trim, 0.05f);
            B(t, 0, 0.6f, 2.085f, 0.8f, 0.14f, 0.05f, trim, 0.01f);                      // grille
            Material head = Art.Unlit(new Color(1f, 0.96f, 0.82f)), tail = Art.Unlit(new Color(0.85f, 0.06f, 0.06f));
            B(t, -0.64f, 0.66f, 2.075f, 0.34f, 0.12f, 0.05f, head, 0.02f);
            B(t, 0.64f, 0.66f, 2.075f, 0.34f, 0.12f, 0.05f, head, 0.02f);
            B(t, -0.64f, 0.68f, -2.075f, 0.36f, 0.1f, 0.05f, tail, 0.02f);
            B(t, 0.64f, 0.68f, -2.075f, 0.36f, 0.1f, 0.05f, tail, 0.02f);
            B(t, -0.97f, 0.93f, 0.6f, 0.14f, 0.08f, 0.1f, body, 0.02f);                  // mirrors
            B(t, 0.97f, 0.93f, 0.6f, 0.14f, 0.08f, 0.1f, body, 0.02f);
            B(t, 0, 0.36f, 0, 1.86f, 0.08f, 2.0f, trim, 0.02f);                          // sills

            if (police)
            {
                Material navy = Art.Lit(new Color(0.08f, 0.16f, 0.5f));
                B(t, -0.915f, 0.58f, -0.2f, 0.02f, 0.36f, 1.7f, navy, 0.005f);            // door livery
                B(t, 0.915f, 0.58f, -0.2f, 0.02f, 0.36f, 1.7f, navy, 0.005f);
                B(t, 0, 0.865f, 1.32f, 0.5f, 0.01f, 1.26f, navy, 0.003f);                // hood stripe
                B(t, 0, 1.355f, -0.25f, 1.16f, 0.05f, 0.3f, trim, 0.015f);               // light bar base
                lightL = B(t, -0.3f, 1.41f, -0.25f, 0.52f, 0.1f, 0.26f, Art.UnlitUnique(Color.red), 0.03f).GetComponent<Renderer>();
                lightR = B(t, 0.3f, 1.41f, -0.25f, 0.52f, 0.1f, 0.26f, Art.UnlitUnique(Color.blue), 0.03f).GetComponent<Renderer>();
            }
            else
            {
                B(t, 0, 0.9f, -2.02f, 1.5f, 0.04f, 0.2f, body, 0.012f);                  // lip spoiler
            }

            wheels = new Transform[4];
            int k = 0;
            Material rubber = Art.Lit(new Color(0.05f, 0.05f, 0.055f));
            Quaternion axle = Quaternion.Euler(0, 0, -90);                               // lathe Y -> local X
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    // Dark arch behind each wheel.
                    Meshes.CylX(t, new Vector3(sx * 0.85f, 0.37f, sz * 1.32f), 0.84f, 0.16f, trim);
                    Transform pivot = Art.Empty("Wheel", t, new Vector3(sx * 0.9f, 0.34f, sz * 1.32f));
                    Meshes.Tyre(pivot, Vector3.zero, axle, 0.68f, 0.24f, rubber);
                    Meshes.CylX(pivot, Vector3.zero, 0.42f, 0.2f, chrome);                // rim
                    B(pivot, sx * 0.105f, 0, 0, 0.02f, 0.36f, 0.07f, trim, 0.008f);      // spokes (make the spin readable)
                    B(pivot, sx * 0.105f, 0, 0, 0.02f, 0.07f, 0.36f, trim, 0.008f);
                    wheels[k++] = pivot;
                }
        }

        // ------------------------------------------------------------------ world props

        /// <summary>Street ATM about 1 x 2.2 x 0.8, screen facing +Z.</summary>
        public static void Atm(Transform t, out Renderer screen)
        {
            if (Kit.Has("Prop_ATM"))
            {
                Kit.Spawn("Prop_ATM", t, Vector3.zero, 0, Kit.ScaleToFit("Prop_ATM", 1, 2.06f));
                // The game recolours this pane to show ready / cooling down.
                var pane = Art.Box(t, new Vector3(0, 1.34f, 0.402f), new Vector3(0.54f, 0.38f, 0.01f), Art.Unlit(World.HackColor), false);
                pane.transform.localRotation = Quaternion.Euler(-12f, 0, 0);
                screen = pane.GetComponent<Renderer>();
                return;
            }
            Material shell = Art.Lit(new Color(0.16f, 0.17f, 0.21f));
            Material panel = Art.Lit(new Color(0.3f, 0.31f, 0.35f));
            Material dark = Art.Lit(new Color(0.05f, 0.05f, 0.06f));
            B(t, 0, 0.95f, 0, 1f, 1.9f, 0.76f, shell, 0.05f);
            B(t, 0, 1.15f, 0.375f, 0.84f, 1.2f, 0.04f, panel, 0.015f);                   // fascia
            B(t, 0, 1.4f, 0.392f, 0.72f, 0.54f, 0.02f, dark, 0.01f);                     // bezel
            screen = B(t, 0, 1.4f, 0.405f, 0.62f, 0.44f, 0.02f, Art.Unlit(World.HackColor), 0.008f).GetComponent<Renderer>();
            BR(t, 0, 0.98f, 0.43f, -25, 0, 0, 0.5f, 0.03f, 0.2f, panel, 0.01f);          // keypad shelf
            BR(t, -0.08f, 1.0f, 0.44f, -25, 0, 0, 0.22f, 0.012f, 0.13f, dark, 0.004f);   // keys
            B(t, 0.24f, 1.0f, 0.4f, 0.14f, 0.02f, 0.02f, Art.Unlit(new Color(0.3f, 1f, 0.4f)), 0.004f);   // card slot
            B(t, 0, 0.74f, 0.4f, 0.5f, 0.05f, 0.02f, dark, 0.006f);                      // cash slot
            B(t, -0.505f, 1f, 0, 0.012f, 1.5f, 0.1f, Art.Unlit(World.HackColor), 0.003f);
            B(t, 0.505f, 1f, 0, 0.012f, 1.5f, 0.1f, Art.Unlit(World.HackColor), 0.003f);
            B(t, 0, 2.05f, 0, 1.1f, 0.3f, 0.86f, Art.Unlit(World.CoinColor), 0.04f);     // header sign
            B(t, 0, 1.91f, 0, 1.12f, 0.04f, 0.88f, dark, 0.01f);
            Z(t, 0, 2.05f, 0.435f, 0.22f, 0.02f, Art.Lit(new Color(0.75f, 0.55f, 0.1f)));   // coin emblem
        }

        /// <summary>Open-frame mining rig about 1.4 x 1.5 x 1.1 with six empty GPU slots and a status LED.</summary>
        public static void Rig(Transform t, out Transform[] gpuSlots, out Renderer led)
        {
            if (Kit.Has("Prop_Rig"))
            {
                Kit.Spawn("Prop_Rig", t, Vector3.zero, 0, Kit.ScaleToFit("Prop_Rig", 0, 1.36f));
                gpuSlots = new Transform[6];
                for (int i = 0; i < 6; i++) gpuSlots[i] = Art.Empty("Slot", t, new Vector3(-0.5f + i * 0.2f, 0.66f, 0));
                led = Art.Box(t, new Vector3(0, 1.27f, 0.44f), new Vector3(1.2f, 0.04f, 0.03f), Art.Unlit(Color.green), false).GetComponent<Renderer>();
                return;
            }
            Material frame = Art.Lit(new Color(0.62f, 0.63f, 0.67f));
            Material dark = Art.Lit(new Color(0.1f, 0.11f, 0.13f));
            // Corner posts and rails of the open aluminium frame.
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    B(t, sx * 0.675f, 0.75f, sz * 0.525f, 0.05f, 1.5f, 0.05f, frame, 0.008f);
            B(t, 0, 0.04f, 0, 1.4f, 0.08f, 1.1f, dark, 0.015f);                          // base tray
            B(t, 0, 0.62f, 0, 1.38f, 0.04f, 1.06f, frame, 0.008f);                       // GPU shelf
            B(t, 0, 1.47f, 0.525f, 1.4f, 0.05f, 0.05f, frame, 0.008f);                   // top rails
            B(t, 0, 1.47f, -0.525f, 1.4f, 0.05f, 0.05f, frame, 0.008f);
            B(t, -0.36f, 0.22f, 0.05f, 0.5f, 0.26f, 0.44f, dark, 0.02f);                 // power supply
            Z(t, -0.36f, 0.22f, 0.275f, 0.2f, 0.012f, Art.Lit(new Color(0.3f, 0.3f, 0.33f)));
            B(t, 0.3f, 0.1f, 0, 0.62f, 0.03f, 0.74f, Art.Lit(new Color(0.08f, 0.3f, 0.16f)), 0.006f);   // motherboard
            B(t, 0.38f, 0.18f, 0.1f, 0.12f, 0.12f, 0.12f, frame, 0.01f);                 // CPU cooler
            B(t, -0.12f, 0.42f, 0.2f, 0.03f, 0.42f, 0.03f, Art.Lit(new Color(0.9f, 0.75f, 0.1f)), 0.008f);   // cables
            B(t, 0.06f, 0.42f, -0.2f, 0.03f, 0.42f, 0.03f, Art.Lit(new Color(0.8f, 0.12f, 0.1f)), 0.008f);
            B(t, 0.3f, 0.36f, -0.3f, 0.03f, 0.5f, 0.03f, dark, 0.008f);

            gpuSlots = new Transform[6];
            for (int i = 0; i < 6; i++)
                gpuSlots[i] = Art.Empty("Slot", t, new Vector3(-0.5f + i * 0.2f, 1.0f, 0));
            led = B(t, 0, 1.47f, 0.56f, 1.2f, 0.06f, 0.03f, Art.Unlit(Color.green), 0.01f).GetComponent<Renderer>();
        }

        /// <summary>One graphics card standing in a rig slot (about 0.12 x 0.7 x 0.9).</summary>
        public static GameObject Gpu(Transform slot)
        {
            if (Kit.Has("Prop_GPU")) return Kit.Spawn("Prop_GPU", slot, Vector3.zero, 0, Kit.ScaleToFit("Prop_GPU", 1, 0.42f)).gameObject;
            Transform g = Art.Empty("GPU", slot, Vector3.zero);
            Material shroud = Art.Lit(new Color(0.13f, 0.14f, 0.17f));
            Material fan = Art.Lit(new Color(0.32f, 0.33f, 0.37f));
            B(g, -0.045f, 0, 0, 0.02f, 0.62f, 0.88f, Art.Lit(new Color(0.22f, 0.23f, 0.26f)), 0.006f);   // backplate
            B(g, 0.005f, 0, 0, 0.08f, 0.66f, 0.9f, shroud, 0.02f);                       // shroud
            for (int i = -1; i <= 1; i++)
                Meshes.CylX(g, new Vector3(0.05f, 0, i * 0.29f), 0.25f, 0.014f, fan);     // fans
            B(g, 0.03f, 0.335f, 0, 0.03f, 0.014f, 0.84f, Art.Unlit(World.HackColor), 0.004f);   // RGB strip
            B(g, 0, 0, 0.455f, 0.1f, 0.68f, 0.012f, Art.Lit(Steel), 0.004f);             // IO bracket
            return g.gameObject;
        }

        /// <summary>Turret: static pedestal plus a head pivot at about y = 1.55 whose barrel points along +Z.</summary>
        public static void Turret(Transform t, out Transform head, out Renderer led)
        {
            if (Kit.Has("Prop_TurretBase") && Kit.Has("Prop_TurretHead"))
            {
                Kit.Spawn("Prop_TurretBase", t, Vector3.zero, 0, Kit.ScaleToFit("Prop_TurretBase", 1, 1.29f));
                head = Art.Empty("Head", t, new Vector3(0, 1.5f, 0));
                Kit.Spawn("Prop_TurretHead", head, Vector3.zero, 0, Kit.ScaleToFit("Prop_TurretHead", 1, 0.92f), false, true);
                led = Art.Box(head, new Vector3(0, 0.3f, -0.1f), new Vector3(0.16f, 0.05f, 0.16f), Art.Unlit(Color.gray), false).GetComponent<Renderer>();
                return;
            }
            Material armour = Art.Lit(new Color(0.24f, 0.25f, 0.28f));
            Material dark = Art.Lit(new Color(0.09f, 0.09f, 0.1f));
            B(t, 0, 0.08f, 0, 0.92f, 0.16f, 0.92f, dark, 0.04f);                         // foot plate
            Meshes.CylY(t, new Vector3(0, 0.7f, 0), 0.52f, 1.1f, armour, 0.68f);         // tapered column
            Meshes.CylY(t, new Vector3(0, 1.28f, 0), 0.56f, 0.1f, dark);                 // slew ring
            B(t, 0, 0.45f, 0.24f, 0.26f, 0.34f, 0.08f, Art.Lit(new Color(0.75f, 0.6f, 0.1f)), 0.015f);   // service hatch

            head = Art.Empty("Head", t, new Vector3(0, 1.55f, 0));
            B(head, 0, 0, 0, 0.6f, 0.42f, 0.76f, armour, 0.06f);
            B(head, 0, -0.02f, 0.42f, 0.4f, 0.24f, 0.14f, dark, 0.03f);                  // mantlet
            Z(head, -0.11f, -0.02f, 0.78f, 0.09f, 0.62f, dark);                          // twin barrels
            Z(head, 0.11f, -0.02f, 0.78f, 0.09f, 0.62f, dark);
            Z(head, -0.11f, -0.02f, 1.08f, 0.12f, 0.06f, armour);
            Z(head, 0.11f, -0.02f, 1.08f, 0.12f, 0.06f, armour);
            B(head, -0.4f, -0.04f, -0.05f, 0.2f, 0.3f, 0.42f, Art.Lit(Olive), 0.03f);    // ammo box
            Meshes.Ball(head, new Vector3(0.2f, 0.19f, 0.3f), Vector3.one * 0.16f, dark);   // sensor
            Z(head, 0.2f, 0.19f, 0.38f, 0.07f, 0.01f, Art.Unlit(new Color(1f, 0.2f, 0.15f)));
            Meshes.CylY(head, new Vector3(-0.2f, 0.42f, -0.28f), 0.015f, 0.42f, dark);   // antenna
            led = B(head, 0, 0.235f, -0.08f, 0.26f, 0.07f, 0.26f, Art.Unlit(Color.gray), 0.02f).GetComponent<Renderer>();
        }

        /// <summary>Extra facade detail for a generic tower whose footprint is w x d, height h, centred on baseCenter (ground level).</summary>
        public static void Tower(Transform parent, Vector3 baseCenter, float w, float d, float h, System.Random rng)
        {
            Vector3 c = baseCenter;
            float v = 0.26f + (float)rng.NextDouble() * 0.2f;
            Material stone = Art.Lit(new Color(v, v * 0.98f, v * 0.94f));
            Material trim = Art.Lit(new Color(0.7f, 0.7f, 0.73f));
            Material glass = Art.Lit(Glass);
            Material dark = Art.Lit(new Color(0.11f, 0.11f, 0.13f));
            Color[] neon = { new Color(1f, 0.25f, 0.6f), new Color(0.2f, 0.9f, 1f), new Color(1f, 0.75f, 0.1f), new Color(0.5f, 1f, 0.35f), new Color(1f, 0.4f, 0.15f) };
            Color sign = neon[rng.Next(neon.Length)];
            Color[] cloth = { new Color(0.7f, 0.15f, 0.12f), new Color(0.12f, 0.35f, 0.6f), new Color(0.15f, 0.45f, 0.25f), new Color(0.75f, 0.6f, 0.15f) };

            // Ground-floor podium with shopfront glazing on every side.
            float podium = Mathf.Min(4f, h * 0.4f);
            Art.Box(parent, c + Vector3.up * (podium / 2f), new Vector3(w + 0.3f, podium, d + 0.3f), stone, false);
            float gy = Mathf.Min(1.5f, podium * 0.45f), gh = Mathf.Min(2.2f, podium * 0.6f);
            Art.Box(parent, c + new Vector3(0, gy, d / 2f + 0.16f), new Vector3(w * 0.78f, gh, 0.06f), glass, false);
            Art.Box(parent, c + new Vector3(0, gy, -d / 2f - 0.16f), new Vector3(w * 0.78f, gh, 0.06f), glass, false);
            Art.Box(parent, c + new Vector3(w / 2f + 0.16f, gy, 0), new Vector3(0.06f, gh, d * 0.78f), glass, false);
            Art.Box(parent, c + new Vector3(-w / 2f - 0.16f, gy, 0), new Vector3(0.06f, gh, d * 0.78f), glass, false);

            // Entrance with door, awning and a lit sign on one random side.
            int side = rng.Next(4);
            Vector3 n = side == 0 ? Vector3.forward : (side == 1 ? Vector3.back : (side == 2 ? Vector3.right : Vector3.left));
            float half = side < 2 ? d / 2f : w / 2f;
            Transform e = Art.Empty("Entrance", parent, c + n * (half + 0.2f));
            e.localRotation = Quaternion.LookRotation(n);
            Art.Box(e, new Vector3(0, 1.35f, 0), new Vector3(2.5f, 2.7f, 0.2f), trim, false);
            Art.Box(e, new Vector3(0, 1.2f, 0.07f), new Vector3(1.8f, 2.4f, 0.12f), dark, false);
            Meshes.Wedge(e, new Vector3(0, 3.0f, 0.85f), Quaternion.identity, new Vector3(3.3f, 0.5f, 1.7f), Art.Lit(cloth[rng.Next(cloth.Length)]));
            if (podium > 3.9f) Art.Box(e, new Vector3(0, 3.6f, 0.08f), new Vector3(2.3f, 0.42f, 0.1f), Art.Unlit(sign), false);

            // Horizontal ledges and corner pilasters break up the facade.
            int ledges = Mathf.Min(3, (int)(h / 12f));
            for (int i = 0; i < ledges; i++)
            {
                float y = podium + (h - podium) * (i + 1) / (ledges + 1f);
                Art.Box(parent, c + Vector3.up * y, new Vector3(w + 0.5f, 0.35f, d + 0.5f), trim, false);
            }
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    Art.Box(parent, c + new Vector3(sx * w / 2f, h / 2f, sz * d / 2f), new Vector3(0.8f, h, 0.8f), stone, false);

            // Parapet around the roof.
            float py = h + 0.75f;
            Art.Box(parent, c + new Vector3(0, py, d / 2f + 0.35f), new Vector3(w + 0.95f, 0.9f, 0.25f), stone, false);
            Art.Box(parent, c + new Vector3(0, py, -d / 2f - 0.35f), new Vector3(w + 0.95f, 0.9f, 0.25f), stone, false);
            Art.Box(parent, c + new Vector3(w / 2f + 0.35f, py, 0), new Vector3(0.25f, 0.9f, d + 0.95f), stone, false);
            Art.Box(parent, c + new Vector3(-w / 2f - 0.35f, py, 0), new Vector3(0.25f, 0.9f, d + 0.95f), stone, false);

            // One rooftop feature, kept clear of the +X / -Z quadrant.
            float ry = h + 0.6f;
            Vector3 spot = c + new Vector3(-w * 0.2f, ry, d * 0.18f);
            switch (rng.Next(4))
            {
                case 0:     // water tank
                    Art.Box(parent, spot + Vector3.up * 0.5f, new Vector3(2f, 1f, 2f), dark, false);
                    Meshes.CylY(parent, spot + Vector3.up * 2.1f, 2.6f, 2.2f, Art.Lit(new Color(0.45f, 0.31f, 0.2f)));
                    Meshes.CylY(parent, spot + Vector3.up * 3.55f, 2.8f, 0.7f, dark, 0.05f);
                    break;
                case 1:     // billboard
                {
                    float bw = Mathf.Min(w * 0.75f, 9f);
                    Vector3 bc = c + new Vector3(0, ry, d * 0.3f);
                    Art.Box(parent, bc + new Vector3(-bw * 0.3f, 1f, 0), new Vector3(0.25f, 2f, 0.25f), dark, false);
                    Art.Box(parent, bc + new Vector3(bw * 0.3f, 1f, 0), new Vector3(0.25f, 2f, 0.25f), dark, false);
                    Art.Box(parent, bc + Vector3.up * 3.5f, new Vector3(bw, 3.2f, 0.3f), dark, false);
                    Art.Box(parent, bc + new Vector3(0, 3.5f, 0), new Vector3(bw - 0.5f, 2.7f, 0.36f), Art.Unlit(sign), false);
                    break;
                }
                case 2:     // air-handling units
                    for (int i = 0; i < 3; i++)
                        Meshes.RBox(parent, spot + new Vector3(i * 2.4f - 1.2f, 0.65f, 0), new Vector3(1.9f, 1.3f, 1.6f), trim, 0.12f);
                    break;
                default:    // comms mast with dish and beacon
                    Meshes.CylY(parent, spot + Vector3.up * 3.5f, 0.3f, 7f, dark, 0.4f);
                    Meshes.Ball(parent, spot + new Vector3(0.5f, 3.2f, 0), new Vector3(0.35f, 1.5f, 1.5f), trim);
                    Meshes.Ball(parent, spot + Vector3.up * 7.1f, Vector3.one * 0.45f, Art.Unlit(new Color(1f, 0.15f, 0.1f)));
                    break;
            }
        }

        /// <summary>Arms-dealer kiosk about 2 x 2.6 x 1.6, counter facing +Z.</summary>
        public static void Dealer(Transform t)
        {
            Material wall = Art.Lit(new Color(0.2f, 0.21f, 0.24f));
            Material dark = Art.Lit(new Color(0.07f, 0.07f, 0.08f));
            Material top = Art.Lit(new Color(0.5f, 0.38f, 0.22f));
            Material canopy = Art.Lit(new Color(0.65f, 0.14f, 0.1f));
            B(t, 0, 1.1f, -0.7f, 2f, 2.2f, 0.14f, wall, 0.03f);                          // back wall
            B(t, -0.94f, 1.1f, -0.05f, 0.12f, 2.2f, 1.4f, wall, 0.03f);                  // side walls
            B(t, 0.94f, 1.1f, -0.05f, 0.12f, 2.2f, 1.4f, wall, 0.03f);
            B(t, 0, 0.5f, 0.45f, 1.9f, 1f, 0.5f, wall, 0.03f);                           // counter
            B(t, 0, 1.02f, 0.47f, 2f, 0.06f, 0.62f, top, 0.015f);
            B(t, 0, 0.5f, 0.705f, 1.5f, 0.5f, 0.02f, Art.Lit(new Color(0.85f, 0.7f, 0.1f)), 0.005f);   // hazard panel
            // Gun rack silhouettes on the back wall.
            for (int i = 0; i < 3; i++)
            {
                float y = 1.25f + i * 0.3f, x = (i % 2 == 0 ? -0.08f : 0.08f);
                B(t, x, y, -0.6f, 1.0f - i * 0.15f, 0.07f, 0.05f, dark, 0.01f);
                B(t, x - 0.3f, y - 0.07f, -0.6f, 0.07f, 0.14f, 0.04f, dark, 0.008f);
            }
            B(t, -0.55f, 1.17f, 0.42f, 0.5f, 0.24f, 0.34f, Art.Lit(Olive), 0.02f);       // ammo crate
            B(t, 0.5f, 1.09f, 0.45f, 0.4f, 0.08f, 0.26f, dark, 0.01f);                   // gun case
            B(t, 0, 2.28f, 0.1f, 2.3f, 0.12f, 1.9f, canopy, 0.03f);                      // canopy
            B(t, 0, 2.14f, 1.03f, 2.3f, 0.26f, 0.04f, Art.Lit(new Color(0.9f, 0.88f, 0.82f)), 0.01f);   // valance
            B(t, 0, 2.2f, 0.4f, 1.7f, 0.03f, 0.08f, Art.Unlit(new Color(1f, 0.93f, 0.75f)), 0.006f);   // strip light
            B(t, 0, 2.55f, 0.72f, 1.72f, 0.4f, 0.1f, dark, 0.02f);                       // sign backing
            B(t, 0, 2.55f, 0.78f, 1.56f, 0.28f, 0.04f, Art.Unlit(new Color(1f, 0.35f, 0.15f)), 0.01f);  // glowing sign
        }
    }
}
