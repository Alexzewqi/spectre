using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace CryptoHeist
{
    /// <summary>
    /// Drives an imported, skinned character (Quaternius animated people): blends
    /// its idle / walk / run / death clips with the Playables API, recolours the
    /// outfit by team, and after animation aims the arms and gun along the look
    /// direction. Used by CharacterModel when the character assets are present.
    /// </summary>
    public class RigDriver : MonoBehaviour
    {
        public static readonly string[] Roster = { "Male_Casual", "Male_Suit", "Female_Casual", "Male_LongSleeve" };
        static readonly Color[] Hoodie = { new Color(0.1f, 0.1f, 0.115f), new Color(0.15f, 0.2f, 0.16f), new Color(0.25f, 0.1f, 0.11f), new Color(0.12f, 0.14f, 0.23f) };

        public Team team;
        public int variant, rarity;
        public string modelName;
        public WeaponDef weapon;
        public float speedNow, pitchNow;
        public bool bagOn, downNow;
        public readonly float[] times = new float[4];      // idle, walk, run, death

        Transform holder, upperR, palmR, upperL, palmL, head, headEnd;
        Transform gunMount, cap;
        GameObject gun, bag;
        Animator animator;
        PlayableGraph graph;
        AnimationMixerPlayable mixer;
        readonly AnimationClipPlayable[] playables = new AnimationClipPlayable[4];
        readonly AnimationClip[] clips = new AnimationClip[4];
        bool hasGraph, custom;
        int hold;                                           // 0 empty, 1 sidearm, 2 long gun, 3 gadget
        float clock;

        public Vector3 MuzzlePos
        {
            get { return gunMount != null && weapon != null ? gunMount.position + gunMount.forward * weapon.modelLength * 0.8f : transform.position + Vector3.up * 1.4f; }
        }

        /// <summary>Returns null (after cleaning up) when the character assets are not in the project.</summary>
        public static RigDriver TryCreate(Transform modelRoot, Team team, int variant)
        {
            if (variant < 0) variant = -variant;
            // Your own characters first: Resources/Custom/Cop, Cop_1..4, Robber, Robber_1..4.
            string own = team == Team.Cops ? "Cop" : "Robber";
            string name = own + "_" + (variant % 4 + 1);
            if (!Kit.Has(name)) name = own;
            if (!Kit.Has(name)) name = Roster[variant % Roster.Length];
            if (!Kit.Has(name)) return null;
            var rig = modelRoot.gameObject.AddComponent<RigDriver>();
            try
            {
                rig.Build(name, team, variant);
                return rig;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("Crypto Heist: could not set up character '" + name + "', using the generated model instead. " + e.Message);
                for (int i = modelRoot.childCount - 1; i >= 0; i--) Destroy(modelRoot.GetChild(i).gameObject);
                Destroy(rig);
                return null;
            }
        }

        static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            for (int i = 0; i < t.childCount; i++)
            {
                var r = FindDeep(t.GetChild(i), name);
                if (r != null) return r;
            }
            return null;
        }

        void Build(string name, Team team, int variant)
        {
            this.team = team;
            this.variant = variant;
            modelName = name;
            holder = Kit.Spawn(name, transform, Vector3.zero, 0, Kit.ScaleToFit(name, 1, 1.8f));

            custom = Kit.IsCustom(name);
            animator = holder.GetComponentInChildren<Animator>();
            if (animator == null && holder.childCount > 0) animator = holder.GetChild(0).gameObject.AddComponent<Animator>();

            if (animator != null && animator.isHuman)
            {
                // Any humanoid rig (Mixamo, store characters): ask the avatar for the bones.
                upperR = animator.GetBoneTransform(HumanBodyBones.RightUpperArm); palmR = animator.GetBoneTransform(HumanBodyBones.RightHand);
                upperL = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm); palmL = animator.GetBoneTransform(HumanBodyBones.LeftHand);
                head = animator.GetBoneTransform(HumanBodyBones.Head);
            }
            else
            {
                upperR = FindDeep(holder, "UpperArm.R"); palmR = FindDeep(holder, "Palm.R");
                upperL = FindDeep(holder, "UpperArm.L"); palmL = FindDeep(holder, "Palm.L");
                head = FindDeep(holder, "Head"); headEnd = FindDeep(holder, "Head_end");
            }

            if (animator != null)
            {
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                // Clips inside the character file, then any shared clips in Resources/Custom/Anim.
                PickClips(Resources.LoadAll<AnimationClip>(Kit.PathOf(name)));
                if (custom)
                {
                    // Shared animation files are matched by FILE name (Mixamo names every clip "mixamo.com").
                    string[] files = { "Idle", "Walk", "Run", "Death" };
                    for (int i = 0; i < 4; i++)
                    {
                        if (clips[i] != null) continue;
                        foreach (var c in Resources.LoadAll<AnimationClip>("Custom/Anim/" + files[i]))
                            if (!c.name.StartsWith("__preview__")) { clips[i] = c; break; }
                    }
                }
                if (clips[0] != null)
                {
                    graph = PlayableGraph.Create("CharacterRig");
                    graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
                    mixer = AnimationMixerPlayable.Create(graph, 4);
                    var output = AnimationPlayableOutput.Create(graph, "Animation", animator);
                    output.SetSourcePlayable(mixer);
                    for (int i = 0; i < 4; i++)
                    {
                        if (clips[i] == null) continue;
                        playables[i] = AnimationClipPlayable.Create(graph, clips[i]);
                        playables[i].SetApplyFootIK(false);
                        playables[i].SetSpeed(0);              // clip time is driven by hand so loops are exact
                        graph.Connect(playables[i], 0, mixer, i);
                    }
                    mixer.SetInputWeight(0, 1f);
                    graph.Play();
                    hasGraph = true;
                }
            }

            if (!custom) Recolour();      // custom characters keep the materials their artist made

            gunMount = Art.Empty("GunMount", transform, new Vector3(0.15f, 1.3f, 0.35f));
            // Duffel bag on the back, shown while carrying loot.
            bag = Art.Box(transform, new Vector3(0, 1.2f, -0.2f), new Vector3(0.34f, 0.42f, 0.17f), Art.Lit(new Color(0.3f, 0.33f, 0.2f)), false);
            Art.Box(bag.transform, new Vector3(0, 0.25f, -0.52f), new Vector3(0.7f, 0.12f, 0.1f), Art.Lit(World.CoinColor), false);
            Art.Box(bag.transform, new Vector3(0, 0.52f, 0), new Vector3(0.9f, 0.1f, 0.9f), Art.Lit(new Color(0.2f, 0.22f, 0.14f)), false);
            bag.SetActive(false);
            if (team == Team.Cops && !custom)
            {
                cap = Art.Empty("Cap", transform, new Vector3(0, 1.78f, 0));
                var navy = Art.Lit(new Color(0.07f, 0.09f, 0.22f));
                Art.Cyl(cap, new Vector3(0, 0.02f, 0), new Vector3(0.3f, 0.045f, 0.3f), navy);
                Art.Box(cap, new Vector3(0, -0.01f, 0.17f), new Vector3(0.24f, 0.025f, 0.16f), navy, false);
                Art.Box(cap, new Vector3(0, 0.03f, 0.145f), new Vector3(0.07f, 0.06f, 0.02f), Art.Lit(World.CoinColor), false);
            }
        }

        /// <summary>Slot clips by name: idle, walk, run (or jog / sprint), death (or dying / die). First match wins.</summary>
        void PickClips(AnimationClip[] found)
        {
            foreach (var c in found)
            {
                string n = c.name.ToLowerInvariant();
                if (n.StartsWith("__preview__")) continue;
                int slot = -1;
                if (n.Contains("idle")) slot = 0;
                else if (n.Contains("walk")) slot = 1;
                else if ((n.Contains("run") || n.Contains("jog") || n.Contains("sprint")) && !n.Contains("jump")) slot = 2;
                else if (n.Contains("death") || n.Contains("dying") || n.Contains("die")) slot = 3;
                if (slot >= 0 && clips[slot] == null) clips[slot] = c;
            }
        }

        /// <summary>Team outfit by material name. Colours in these files are linear, so the rest are lifted to display gamma.</summary>
        void Recolour()
        {
            foreach (var r in holder.GetComponentsInChildren<Renderer>())
            {
                var mats = r.materials;
                foreach (var m in mats)
                {
                    Color c;
                    if (Outfit(m.name, team, variant, out c)) m.color = c;
                    else m.color = m.color.gamma;
                    if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.1f);
                }
            }
        }

        public static bool Outfit(string material, Team team, int variant, out Color c)
        {
            c = Color.white;
            bool top = material.StartsWith("Shirt") || material.StartsWith("Jacket") || material.StartsWith("LightJacket");
            if (team == Team.Cops)
            {
                if (top) { c = new Color(0.13f, 0.21f, 0.47f); return true; }
                if (material.StartsWith("Pants")) { c = new Color(0.09f, 0.11f, 0.24f); return true; }
                if (material.StartsWith("Shoes") || material.StartsWith("Socks")) { c = new Color(0.06f, 0.06f, 0.07f); return true; }
                if (material.StartsWith("Details")) { c = new Color(0.85f, 0.86f, 0.9f); return true; }
                if (material.StartsWith("Tie")) { c = new Color(0.08f, 0.1f, 0.2f); return true; }
                return false;
            }
            if (top) { c = Hoodie[variant % Hoodie.Length]; return true; }
            if (material.StartsWith("Pants")) { c = new Color(0.14f, 0.14f, 0.16f); return true; }
            if (material.StartsWith("Skin")) { c = new Color(0.07f, 0.07f, 0.08f); return true; }          // balaclava and gloves
            if (material.StartsWith("Hair") || material.StartsWith("Eyebrows")) { c = new Color(0.05f, 0.05f, 0.05f); return true; }
            if (material.StartsWith("Eyes")) { c = new Color(0.95f, 0.95f, 0.95f); return true; }
            if (material.StartsWith("Shoes")) { c = new Color(0.85f, 0.85f, 0.88f); return true; }
            if (material.StartsWith("Socks") || material.StartsWith("Details") || material.StartsWith("Tie")) { c = new Color(0.1f, 0.1f, 0.11f); return true; }
            return false;
        }

        void OnDestroy()
        {
            if (hasGraph && graph.IsValid()) graph.Destroy();
        }

        public void SetWeapon(WeaponDef def, int rarity)
        {
            if (def == weapon && rarity == this.rarity && (gun != null || def == null)) return;
            if (gun != null) { gun.SetActive(false); Destroy(gun); gun = null; }
            weapon = def;
            this.rarity = rarity;
            hold = 0;
            if (def == null) return;
            gun = Art.Empty("Gun", gunMount, Vector3.zero).gameObject;
            Models.Gun(gun.transform, def, Mathf.Clamp(rarity, 0, Weapons.RarityColors.Length - 1));
            hold = (def.hack || def.c4) ? 3 : (def.modelLength > 0.45f ? 2 : 1);
        }

        /// <summary>Swing the whole arm from the shoulder so the hand lands on the line toward target.</summary>
        static void Aim(Transform upper, Transform palm, Vector3 target)
        {
            if (upper == null || palm == null) return;
            Vector3 cur = palm.position - upper.position, want = target - upper.position;
            if (cur.sqrMagnitude < 1e-8f || want.sqrMagnitude < 1e-8f) return;
            upper.rotation = Quaternion.FromToRotation(cur, want) * upper.rotation;
        }

        /// <summary>Call from LateUpdate, after the animation has been applied. speed in m/s, pitch in degrees (positive looks up).</summary>
        public void Animate(float speed, float pitch, bool stunned, bool down)
        {
            float dt = Time.deltaTime;
            clock += dt;
            speedNow = speed;
            pitchNow = pitch;
            downNow = down;

            // Clip blending. Times are advanced by hand and wrapped, so imported clips need no loop flag.
            float wIdle = down ? 0f : 1f - Mathf.Clamp01(speed / 1.2f);
            float wRun = down ? 0f : Mathf.Clamp01((speed - 4.2f) / 2.4f);
            float wWalk = down ? 0f : Mathf.Max(0f, 1f - wIdle - wRun);
            times[0] += dt;
            times[1] += dt * Mathf.Clamp(speed / 1.8f, 0.6f, 2.2f);
            times[2] += dt * Mathf.Clamp(speed / 6f, 0.7f, 1.5f);
            times[3] = down ? times[3] + dt : 0f;
            if (hasGraph)
            {
                float[] w = { wIdle, wWalk, wRun, down ? 1f : 0f };
                for (int i = 0; i < 4; i++)
                {
                    if (clips[i] == null) { if (i > 0) w[0] += w[i]; continue; }
                    float len = Mathf.Max(0.05f, clips[i].length);
                    playables[i].SetTime(i == 3 ? Mathf.Min(times[3], len - 0.02f) : Mathf.Repeat(times[i], len));
                }
                for (int i = 0; i < 4; i++) if (clips[i] != null) mixer.SetInputWeight(i, w[i]);
            }

            holder.localRotation = stunned ? Quaternion.Euler(14f + Mathf.Sin(clock * 55f) * 5f, 0, Mathf.Sin(clock * 47f) * 5f) : Quaternion.identity;
            if (bag.activeSelf != (bagOn && !down)) bag.SetActive(bagOn && !down);
            if (gun != null && gun.activeSelf == down) gun.SetActive(!down);

            if (cap != null)
            {
                cap.gameObject.SetActive(!down);
                Vector3 top = headEnd != null ? headEnd.position : (head != null ? head.position + transform.up * 0.2f : transform.position + transform.up * 1.78f);
                cap.position = top - transform.up * 0.03f;
            }
            if (down || weapon == null) return;

            // Aim: shoulder-driven arm pose toward the look direction, then the gun goes in the hand.
            Vector3 up = transform.up, fwd = transform.forward, right = transform.right;
            Vector3 aim = Quaternion.AngleAxis(-pitch, right) * fwd;
            Vector3 chest = transform.position + up * 1.38f;
            Vector3 hand;
            if (stunned) hand = chest + right * 0.3f - up * 0.4f;
            else if (hold == 1) hand = chest + right * 0.2f + aim * 0.55f;
            else if (hold == 2) hand = chest + right * 0.14f + aim * 0.36f - up * 0.14f;
            else hand = chest + right * 0.12f + fwd * 0.34f - up * 0.22f;
            Aim(upperR, palmR, hand);
            Vector3 grip = palmR != null ? palmR.position : hand;
            gunMount.position = grip;
            gunMount.rotation = Quaternion.LookRotation(stunned ? fwd - up : (hold == 3 ? fwd + up * 0.5f : aim), up);
            if (hold == 2 && !stunned) Aim(upperL, palmL, grip + aim * weapon.modelLength * 0.42f - up * 0.02f);
        }
    }
}
