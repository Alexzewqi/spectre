using UnityEngine;

namespace CryptoHeist
{
    /// <summary>
    /// A stylised humanoid assembled from procedural meshes: tapered two-segment
    /// limbs, shaped torso, head with face detail and team outfit. Cops wear a
    /// uniform, tactical vest and cap; robbers a hoodie, balaclava and bandana.
    /// All animation (walk, run, aim, idle, stun, downed) is procedural.
    /// </summary>
    public class CharacterModel : MonoBehaviour
    {
        Transform body, torso, chest, head;
        Transform thighL, thighR, kneeL, kneeR;
        Transform shoulderL, shoulderR, elbowL, elbowR, mount;
        GameObject bag, gun;
        RigDriver rig;                  // set when the imported animated character is used instead of the generated one
        WeaponDef weapon;
        int shownRarity = -1, hold;     // hold: 0 empty hands, 1 sidearm, 2 long gun, 3 gadget
        float phase, clock;

        const float HipY = 0.93f;

        static readonly Color[] Skin = { new Color(0.96f, 0.8f, 0.68f), new Color(0.78f, 0.57f, 0.42f), new Color(0.5f, 0.35f, 0.26f), new Color(0.88f, 0.69f, 0.53f) };
        static readonly Color[] Accent = { new Color(1f, 0.2f, 0.3f), new Color(0.3f, 1f, 0.5f), new Color(1f, 0.8f, 0.1f), new Color(0.7f, 0.3f, 1f), new Color(0.2f, 0.9f, 1f), new Color(1f, 0.5f, 0.1f) };
        static readonly Color[] Hoodie = { new Color(0.1f, 0.1f, 0.115f), new Color(0.15f, 0.2f, 0.16f), new Color(0.25f, 0.1f, 0.11f), new Color(0.12f, 0.14f, 0.23f) };
        static readonly Color[] Hair = { new Color(0.12f, 0.09f, 0.07f), new Color(0.3f, 0.2f, 0.1f), new Color(0.05f, 0.05f, 0.05f) };

        /// <summary>World position of the barrel tip of whatever is in hand.</summary>
        public Vector3 MuzzlePos
        {
            get
            {
                if (rig != null) return rig.MuzzlePos;
                if (gun != null && weapon != null) return mount.TransformPoint(new Vector3(0, 0.03f, Models.MuzzleZ(weapon)));
                return transform.position + Vector3.up * 1.4f;
            }
        }

        // ------------------------------------------------------------------ construction

        public static CharacterModel Create(Transform parent, Team team, int variant)
        {
            var root = Art.Empty("Model", parent, Vector3.zero);
            var m = root.gameObject.AddComponent<CharacterModel>();
            if (variant < 0) variant = -variant;
            m.rig = RigDriver.TryCreate(root, team, variant);
            if (m.rig != null) return m;
            if (Kit.Has("Char_Torso_Cop") && Kit.Has("Char_Forearm")) { m.BuildFromParts(root, team, variant); return m; }
            bool cop = team == Team.Cops;
            float b = 0.95f + (variant % 3) * 0.05f;          // build: slim, average, broad
            float T = -HipY;                                   // torso parts are placed relative to the hip pivot

            Color skinC = Skin[variant % Skin.Length];
            Color accentC = Accent[variant % Accent.Length];
            Material skin = Art.Lit(skinC);
            Material top = Art.Lit(cop ? new Color(0.11f, 0.17f, 0.4f) : Hoodie[variant % Hoodie.Length]);
            Material pants = Art.Lit(cop ? new Color(0.07f, 0.09f, 0.2f) : (variant % 2 == 0 ? new Color(0.17f, 0.17f, 0.2f) : new Color(0.13f, 0.18f, 0.29f)));
            Material black = Art.Lit(new Color(0.05f, 0.05f, 0.06f));
            Material dark = Art.Lit(new Color(0.1f, 0.1f, 0.12f));
            Material hands = cop ? skin : black;
            Material accent = Art.Lit(accentC);

            m.body = Art.Empty("Body", root, Vector3.zero);
            m.torso = Art.Empty("Torso", m.body, new Vector3(0, HipY, 0));
            Transform t = m.torso;

            // ---- core
            Meshes.RBox(m.body, new Vector3(0, HipY, 0), new Vector3(0.34f * b, 0.19f, 0.2f), pants, 0.05f);
            Meshes.RBox(t, new Vector3(0, 1.08f + T, 0), new Vector3(0.33f * b, 0.2f, 0.19f), top, 0.05f);
            m.chest = Meshes.RBox(t, new Vector3(0, 1.32f + T, 0), new Vector3(0.42f * b, 0.34f, 0.23f), top, 0.07f).transform;
            float shX = 0.21f * b + 0.065f;
            Meshes.Ball(t, new Vector3(-shX, 1.455f + T, 0), new Vector3(0.15f, 0.14f, 0.15f), top);
            Meshes.Ball(t, new Vector3(shX, 1.455f + T, 0), new Vector3(0.15f, 0.14f, 0.15f), top);
            Meshes.CylY(t, new Vector3(0, 1.53f + T, 0), 0.1f, 0.1f, cop ? skin : black);

            // ---- head
            m.head = Art.Empty("Head", t, new Vector3(0, 1.57f + T, 0));
            Transform h = m.head;
            Meshes.Ball(h, new Vector3(0, 0.1f, 0), new Vector3(0.21f, 0.245f, 0.225f), cop ? skin : black);
            if (cop)
            {
                Material cap = Art.Lit(new Color(0.06f, 0.09f, 0.25f));
                Meshes.CylY(h, new Vector3(0, 0.215f, -0.005f), 0.235f, 0.075f, cap);
                Meshes.RBox(h, new Vector3(0, 0.185f, 0.125f), new Vector3(0.2f, 0.02f, 0.13f), black, 0.008f);                // brim
                Meshes.RBox(h, new Vector3(0, 0.225f, 0.112f), new Vector3(0.05f, 0.045f, 0.012f), Art.Lit(World.CoinColor), 0.005f); // cap badge
                Meshes.Ball(h, new Vector3(0, 0.1f, -0.03f), new Vector3(0.215f, 0.2f, 0.19f), Art.Lit(Hair[variant % Hair.Length]));    // hair under the cap
                if (variant % 2 == 0)
                    Meshes.RBox(h, new Vector3(0, 0.125f, 0.103f), new Vector3(0.17f, 0.04f, 0.03f), black, 0.01f);            // shades
                else
                {
                    Meshes.RBox(h, new Vector3(-0.042f, 0.125f, 0.107f), new Vector3(0.03f, 0.02f, 0.012f), black, 0.004f);
                    Meshes.RBox(h, new Vector3(0.042f, 0.125f, 0.107f), new Vector3(0.03f, 0.02f, 0.012f), black, 0.004f);
                }
                Meshes.RBox(h, new Vector3(0, 0.085f, 0.115f), new Vector3(0.028f, 0.045f, 0.03f), skin, 0.01f);               // nose
            }
            else
            {
                Meshes.Ball(h, new Vector3(0, 0.105f, -0.04f), new Vector3(0.275f, 0.285f, 0.26f), top);                       // hood
                Meshes.RBox(h, new Vector3(0, 0.128f, 0.1f), new Vector3(0.15f, 0.04f, 0.03f), skin, 0.01f);                   // eye slit
                Meshes.RBox(h, new Vector3(-0.04f, 0.128f, 0.114f), new Vector3(0.028f, 0.018f, 0.008f), black, 0.003f);
                Meshes.RBox(h, new Vector3(0.04f, 0.128f, 0.114f), new Vector3(0.028f, 0.018f, 0.008f), black, 0.003f);
                Meshes.RBox(h, new Vector3(0, 0.055f, 0.092f), new Vector3(0.18f, 0.085f, 0.06f), accent, 0.025f);             // bandana
                Meshes.RBox(h, new Vector3(0.05f, 0.05f, -0.13f), Quaternion.Euler(0, 0, 25), new Vector3(0.07f, 0.03f, 0.03f), accent, 0.01f); // knot
            }

            // ---- outfit
            if (cop)
            {
                Material vest = Art.Lit(new Color(0.07f, 0.08f, 0.11f));
                Material stripe = Art.Lit(new Color(0.86f, 0.89f, 0.95f));
                Meshes.RBox(t, new Vector3(0, 1.31f + T, 0), new Vector3(0.44f * b, 0.3f, 0.265f), vest, 0.05f);
                Meshes.RBox(t, new Vector3(0, 1.37f + T, 0.134f), new Vector3(0.26f * b, 0.05f, 0.006f), stripe, 0.002f);      // chest POLICE strip
                Meshes.RBox(t, new Vector3(0, 1.36f + T, -0.134f), new Vector3(0.32f * b, 0.07f, 0.006f), stripe, 0.002f);     // back strip
                Meshes.RBox(t, new Vector3(-0.12f * b, 1.29f + T, 0.136f), new Vector3(0.05f, 0.06f, 0.012f), Art.Lit(World.CoinColor), 0.006f); // badge
                Meshes.RBox(t, new Vector3(0.1f * b, 1.25f + T, 0.14f), new Vector3(0.11f, 0.08f, 0.03f), vest, 0.01f);        // pouch
                Meshes.RBox(t, new Vector3(0, 0.99f + T, 0), new Vector3(0.36f * b, 0.055f, 0.215f), black, 0.01f);            // duty belt
                Meshes.RBox(t, new Vector3(0, 0.99f + T, 0.108f), new Vector3(0.05f, 0.045f, 0.012f), Art.Lit(new Color(0.7f, 0.7f, 0.72f)), 0.004f);
                Meshes.RBox(m.body, new Vector3(0.19f * b, 0.86f, 0.01f), new Vector3(0.05f, 0.17f, 0.1f), black, 0.015f);     // holster
                Meshes.RBox(t, new Vector3(-0.17f * b, 1.45f + T, 0.09f), new Vector3(0.045f, 0.08f, 0.035f), dark, 0.008f);   // shoulder radio
            }
            else
            {
                Meshes.RBox(t, new Vector3(0, 1.1f + T, 0.1f), new Vector3(0.24f * b, 0.11f, 0.03f), top, 0.012f);             // hoodie pocket
                Meshes.RBox(t, new Vector3(-0.035f, 1.4f + T, 0.118f), new Vector3(0.012f, 0.12f, 0.008f), accent, 0.003f);     // drawstrings
                Meshes.RBox(t, new Vector3(0.035f, 1.4f + T, 0.118f), new Vector3(0.012f, 0.1f, 0.008f), accent, 0.003f);
                Meshes.RBox(t, new Vector3(0, 0.995f + T, 0), new Vector3(0.345f * b, 0.04f, 0.2f), black, 0.01f);             // belt
            }

            // ---- arms
            m.shoulderL = Art.Empty("ShoulderL", t, new Vector3(-shX, 1.45f + T, 0));
            m.shoulderR = Art.Empty("ShoulderR", t, new Vector3(shX, 1.45f + T, 0));
            m.elbowL = Arm(m.shoulderL, top, hands, cop);
            m.elbowR = Arm(m.shoulderR, top, hands, cop);
            m.mount = Art.Empty("Mount", m.elbowR, new Vector3(0, -0.315f, 0.035f));
            // Gun +Z runs down the forearm, gun +Y is the forearm's +Z (which is "up" once the arm is raised).
            m.mount.localRotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);

            // ---- legs
            m.thighL = Art.Empty("HipL", m.body, new Vector3(-0.095f * b, HipY - 0.02f, 0));
            m.thighR = Art.Empty("HipR", m.body, new Vector3(0.095f * b, HipY - 0.02f, 0));
            Material boot = cop ? black : Art.Lit(new Color(0.86f, 0.86f, 0.88f));
            m.kneeL = Leg(m.thighL, pants, boot, cop ? dark : accent);
            m.kneeR = Leg(m.thighR, pants, boot, cop ? dark : accent);

            // ---- loot duffel (robbers carrying cold wallets)
            m.bag = Art.Empty("Bag", t, new Vector3(0, 1.24f + T, -0.25f)).gameObject;
            Material canvas = Art.Lit(new Color(0.33f, 0.36f, 0.2f));
            Meshes.CylX(m.bag.transform, Vector3.zero, 0.27f, 0.5f, canvas);
            Meshes.Ball(m.bag.transform, new Vector3(-0.25f, 0, 0), new Vector3(0.1f, 0.27f, 0.27f), canvas);
            Meshes.Ball(m.bag.transform, new Vector3(0.25f, 0, 0), new Vector3(0.1f, 0.27f, 0.27f), canvas);
            Meshes.RBox(m.bag.transform, new Vector3(0, 0.04f, -0.128f), new Vector3(0.44f, 0.02f, 0.012f), Art.Unlit(World.CoinColor), 0.004f); // zip
            Meshes.RBox(m.bag.transform, new Vector3(-0.13f, 0.06f, 0.16f), Quaternion.Euler(-20, 0, 0), new Vector3(0.04f, 0.34f, 0.015f), black, 0.005f);
            Meshes.RBox(m.bag.transform, new Vector3(0.13f, 0.06f, 0.16f), Quaternion.Euler(-20, 0, 0), new Vector3(0.04f, 0.34f, 0.015f), black, 0.005f);
            m.bag.SetActive(false);
            return m;
        }

        static readonly Color[] RobberTop = { new Color(0.22f, 0.23f, 0.27f), new Color(0.22f, 0.42f, 0.3f), new Color(0.55f, 0.2f, 0.22f), new Color(0.25f, 0.3f, 0.6f), new Color(0.6f, 0.42f, 0.16f) };

        /// <summary>
        /// The stylized character: body parts modelled in Blender, hung on the same joints the
        /// procedural animation drives. Outfit colours are swapped in by material name.
        /// </summary>
        void BuildFromParts(Transform root, Team team, int variant)
        {
            bool cop = team == Team.Cops;
            Color skinC = Skin[variant % Skin.Length];
            var colours = new System.Collections.Generic.Dictionary<string, Material>
            {
                { "char_skin", Mats.Flat(skinC) }, { "char_hair", Mats.Flat(Hair[variant % Hair.Length]) }, { "char_dark", Mats.Flat(new Color(0.07f, 0.07f, 0.09f), 0.4f) },
                { "char_white", Mats.Flat(new Color(0.93f, 0.95f, 0.98f)) }, { "char_lens", Mats.Flat(new Color(0.04f, 0.05f, 0.07f), 0.9f, 0.2f) },
            };
            if (cop)
            {
                colours["char_top"] = Mats.Flat(new Color(0.17f, 0.32f, 0.72f));
                colours["char_pants"] = Mats.Flat(new Color(0.1f, 0.13f, 0.3f));
                colours["char_vest"] = Mats.Flat(new Color(0.09f, 0.1f, 0.14f), 0.35f);
                colours["char_glove"] = Mats.Flat(skinC);
                colours["char_boot"] = Mats.Flat(new Color(0.07f, 0.07f, 0.08f), 0.5f);
                colours["char_accent"] = Mats.Flat(World.CoinColor);
            }
            else
            {
                colours["char_top"] = Mats.Flat(RobberTop[variant % RobberTop.Length]);
                colours["char_pants"] = Mats.Flat(variant % 2 == 0 ? new Color(0.17f, 0.17f, 0.21f) : new Color(0.2f, 0.26f, 0.4f));
                colours["char_glove"] = Mats.Flat(new Color(0.08f, 0.08f, 0.09f));
                colours["char_boot"] = Mats.Flat(new Color(0.92f, 0.92f, 0.94f));
                colours["char_accent"] = Mats.Flat(Accent[variant % Accent.Length]);
            }
            System.Func<string, Transform, Vector3, bool, Transform> part = (name, parent, pos, mirror) =>
            {
                var holder = Kit.SpawnNatural(name, parent, pos, 0, true);
                if (mirror) holder.localScale = new Vector3(-holder.localScale.x, holder.localScale.y, holder.localScale.z);
                Kit.Recolor(holder, colours);
                return holder;
            };

            body = Art.Empty("Body", root, Vector3.zero);
            torso = Art.Empty("Torso", body, new Vector3(0, HipY, 0));
            part("Char_Pelvis", body, new Vector3(0, HipY, 0), false);
            chest = Art.Empty("Chest", torso, Vector3.zero);           // scaled a little by the breathing animation
            part(cop ? "Char_Torso_Cop" : "Char_Torso_Robber", chest, Vector3.zero, false);
            head = Art.Empty("Head", torso, new Vector3(0, 0.64f, 0));
            part(cop ? "Char_Head_Cop" : "Char_Head_Robber", head, Vector3.zero, false);

            const float shX = 0.275f;
            shoulderL = Art.Empty("ShoulderL", torso, new Vector3(-shX, 0.52f, 0));
            shoulderR = Art.Empty("ShoulderR", torso, new Vector3(shX, 0.52f, 0));
            part("Char_UpperArm", shoulderL, Vector3.zero, false);
            part("Char_UpperArm", shoulderR, Vector3.zero, false);
            elbowL = Art.Empty("Elbow", shoulderL, new Vector3(0, -0.27f, 0));
            elbowR = Art.Empty("Elbow", shoulderR, new Vector3(0, -0.27f, 0));
            part("Char_Forearm", elbowL, Vector3.zero, true);
            part("Char_Forearm", elbowR, Vector3.zero, false);
            mount = Art.Empty("Mount", elbowR, new Vector3(0, -0.32f, 0.04f));
            mount.localRotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);

            thighL = Art.Empty("HipL", body, new Vector3(-0.1f, HipY - 0.02f, 0));
            thighR = Art.Empty("HipR", body, new Vector3(0.1f, HipY - 0.02f, 0));
            part("Char_Thigh", thighL, Vector3.zero, false);
            part("Char_Thigh", thighR, Vector3.zero, false);
            kneeL = Art.Empty("Knee", thighL, new Vector3(0, -0.4f, 0));
            kneeR = Art.Empty("Knee", thighR, new Vector3(0, -0.4f, 0));
            part("Char_Shin", kneeL, Vector3.zero, false);
            part("Char_Shin", kneeR, Vector3.zero, false);

            bag = Art.Empty("Bag", torso, new Vector3(0, 0.32f, -0.27f)).gameObject;
            if (Kit.Has("Char_Bag")) Kit.SpawnNatural("Char_Bag", bag.transform, Vector3.zero, 0, true);
            bag.SetActive(false);
        }

        /// <summary>Upper arm + elbow pivot + forearm + hand. Returns the elbow pivot.</summary>
        static Transform Arm(Transform shoulder, Material sleeve, Material hand, bool shortSleeve)
        {
            Meshes.Limb(shoulder, Vector3.zero, 0.058f, 0.048f, 0.27f, sleeve);
            Transform elbow = Art.Empty("Elbow", shoulder, new Vector3(0, -0.27f, 0));
            Meshes.Limb(elbow, Vector3.zero, 0.047f, 0.04f, 0.25f, shortSleeve ? hand : sleeve);
            if (!shortSleeve) Meshes.CylY(elbow, new Vector3(0, -0.24f, 0), 0.1f, 0.04f, sleeve);      // cuff
            Meshes.RBox(elbow, new Vector3(0, -0.305f, 0.005f), new Vector3(0.065f, 0.095f, 0.085f), hand, 0.025f);
            return elbow;
        }

        /// <summary>Thigh + knee pivot + shin + shoe. Returns the knee pivot.</summary>
        static Transform Leg(Transform hip, Material pants, Material shoe, Material sole)
        {
            Meshes.Limb(hip, Vector3.zero, 0.086f, 0.068f, 0.4f, pants);
            Transform knee = Art.Empty("Knee", hip, new Vector3(0, -0.4f, 0));
            Meshes.Limb(knee, Vector3.zero, 0.065f, 0.05f, 0.39f, pants);
            Meshes.RBox(knee, new Vector3(0, -0.435f, 0.045f), new Vector3(0.105f, 0.1f, 0.25f), shoe, 0.035f);
            Meshes.RBox(knee, new Vector3(0, -0.485f, 0.045f), new Vector3(0.11f, 0.03f, 0.255f), sole, 0.01f);
            return knee;
        }

        // ------------------------------------------------------------------ equipment

        public void ShowBag(bool on)
        {
            if (rig != null) { rig.bagOn = on; return; }
            if (bag.activeSelf != on) bag.SetActive(on);
        }

        /// <summary>Swap the model in the right hand. Pass null to holster.</summary>
        public void SetWeapon(WeaponDef def, int rarity)
        {
            if (rig != null) { rig.SetWeapon(def, rarity); return; }
            if (def == weapon && rarity == shownRarity && (gun != null || def == null)) return;
            if (gun != null)
            {
                gun.SetActive(false);
                Destroy(gun);
                gun = null;
            }
            weapon = def;
            shownRarity = rarity;
            hold = 0;
            if (def == null) return;
            gun = Art.Empty("Gun", mount, Vector3.zero).gameObject;
            Models.Gun(gun.transform, def, Mathf.Clamp(rarity, 0, Weapons.RarityColors.Length - 1));
            hold = (def.hack || def.c4) ? 3 : (def.modelLength > 0.45f ? 2 : 1);
        }

        // ------------------------------------------------------------------ animation

        static Quaternion X(float deg) { return Quaternion.Euler(deg, 0, 0); }

        /// <summary>speed in m/s, pitch in degrees (positive looks up).</summary>
        public void Animate(float speed, float pitch, bool stunned, bool down)
        {
            if (rig != null) { rig.Animate(speed, pitch, stunned, down); return; }
            float dt = Time.deltaTime;
            clock += dt;

            if (down)
            {
                // Flat on the back, centred on the capsule, limbs splayed.
                body.localRotation = X(-88f);
                body.localPosition = new Vector3(0, 0.16f, 0.9f);
                torso.localRotation = Quaternion.identity;
                head.localRotation = Quaternion.Euler(0, 25, 0);
                shoulderL.localRotation = Quaternion.Euler(0, 0, -65);
                shoulderR.localRotation = Quaternion.Euler(0, 0, 50);
                elbowL.localRotation = X(-25); elbowR.localRotation = X(-40);
                thighL.localRotation = Quaternion.Euler(-6, 0, -12);
                thighR.localRotation = Quaternion.Euler(4, 0, 14);
                kneeL.localRotation = X(8); kneeR.localRotation = X(30);
                return;
            }

            body.localRotation = Quaternion.identity;

            if (stunned)
            {
                float j = Mathf.Sin(clock * 55f) * 5f;
                body.localPosition = new Vector3(0, -0.05f, 0);
                torso.localRotation = Quaternion.Euler(20 + j, 0, j);
                head.localRotation = Quaternion.Euler(14, 0, -2 * j);
                shoulderL.localRotation = Quaternion.Euler(-30 + j * 3, 0, -38);
                shoulderR.localRotation = Quaternion.Euler(-30 - j * 3, 0, 38);
                elbowL.localRotation = X(-75 + j * 2); elbowR.localRotation = X(-75 - j * 2);
                thighL.localRotation = X(-18); thighR.localRotation = X(-18);
                kneeL.localRotation = X(40); kneeR.localRotation = X(40);
                return;
            }

            speed = Mathf.Clamp(speed, 0, 9f);
            float amp = Mathf.Clamp01(speed / 4.5f);
            float run = Mathf.Clamp01((speed - 5.2f) / 2.5f);
            phase += dt * speed * 2.1f;
            float s = Mathf.Sin(phase), c = Mathf.Cos(phase);
            float breath = Mathf.Sin(clock * 1.7f);

            // Legs: negative X swings a limb forward; knees fold while the leg travels forward.
            float stride = (30f + 12f * run) * amp;
            float fold = (48f + 22f * run) * amp;
            thighL.localRotation = X(-s * stride - 4f * amp);
            thighR.localRotation = X(s * stride - 4f * amp);
            kneeL.localRotation = X(3f + Mathf.Max(0, c) * fold);
            kneeR.localRotation = X(3f + Mathf.Max(0, -c) * fold);

            body.localPosition = new Vector3(0, (Mathf.Abs(c) * 0.035f - 0.02f) * amp, 0);
            float lean = 4f * amp + 7f * run;
            torso.localRotation = Quaternion.Euler(lean + breath * 0.6f, s * 5f * amp, 0);
            chest.localScale = new Vector3(1f, 1f + breath * 0.012f, 1f + breath * 0.02f);
            head.localRotation = X(-Mathf.Clamp(pitch, -45f, 45f) * 0.6f - lean);

            float swing = stride * 0.85f;
            float bend = 14f + 30f * amp + 20f * run;
            Quaternion leftSwing = Quaternion.Euler(s * swing, 0, -4f);
            Quaternion leftBend = X(-bend);
            float aim = pitch - lean;           // the torso lean tips the arms down, so compensate

            switch (hold)
            {
                case 1:     // sidearm held out one-handed
                    shoulderR.localRotation = Quaternion.Euler(-(80f + aim), -4f, 0);
                    elbowR.localRotation = X(-10f);
                    shoulderL.localRotation = leftSwing;
                    elbowL.localRotation = leftBend;
                    break;
                case 2:     // long gun shouldered, left hand on the fore-end
                    shoulderR.localRotation = Quaternion.Euler(-(46f + aim), -6f, 0);
                    elbowR.localRotation = X(-44f);
                    shoulderL.localRotation = Quaternion.Euler(-(64f + aim), 40f, 0);
                    elbowL.localRotation = X(-28f);
                    break;
                case 3:     // gadget held in front of the chest
                    shoulderR.localRotation = Quaternion.Euler(-(36f + aim * 0.8f), -14f, 0);
                    elbowR.localRotation = X(-(54f + aim * 0.2f));
                    shoulderL.localRotation = leftSwing;
                    elbowL.localRotation = leftBend;
                    break;
                default:
                    shoulderR.localRotation = Quaternion.Euler(-s * swing, 0, 4f);
                    elbowR.localRotation = X(-bend);
                    shoulderL.localRotation = leftSwing;
                    elbowL.localRotation = leftBend;
                    break;
            }
        }
    }
}
