using UnityEngine;

namespace CryptoHeist
{
    /// <summary>
    /// A humanoid built from primitives, with procedural walk / aim / stun / downed
    /// animation. Cops get a uniform, cap and badge; robbers a hoodie and balaclava.
    /// </summary>
    public class CharacterModel : MonoBehaviour
    {
        Transform armL, armR, legL, legR, body;
        GameObject bag, gun;
        Renderer gunRenderer;
        float phase;

        static readonly Color[] Skin = { new Color(0.95f, 0.78f, 0.65f), new Color(0.75f, 0.55f, 0.4f), new Color(0.5f, 0.35f, 0.25f) };
        static readonly Color[] Accent = { new Color(1f, 0.2f, 0.3f), new Color(0.3f, 1f, 0.5f), new Color(1f, 0.8f, 0.1f), new Color(0.7f, 0.3f, 1f), new Color(0.2f, 0.9f, 1f), new Color(1f, 0.5f, 0.1f) };

        public Vector3 MuzzlePos
        {
            get { return gun != null ? gun.transform.position + gun.transform.up * -0.25f : transform.position + Vector3.up * 1.4f; }
        }

        public static CharacterModel Create(Transform parent, Team team, int variant)
        {
            var root = Art.Empty("Model", parent, Vector3.zero);
            var m = root.gameObject.AddComponent<CharacterModel>();
            m.body = Art.Empty("Body", root, Vector3.zero);
            Transform b = m.body;

            bool cop = team == Team.Cops;
            Material top = Art.Lit(cop ? new Color(0.1f, 0.16f, 0.42f) : new Color(0.09f, 0.09f, 0.1f));
            Material pants = Art.Lit(cop ? new Color(0.07f, 0.09f, 0.2f) : new Color(0.2f, 0.2f, 0.22f));
            Material skin = Art.Lit(Skin[variant % Skin.Length]);
            Material shoe = Art.Lit(new Color(0.05f, 0.05f, 0.05f));
            Color accent = Accent[variant % Accent.Length];

            // Torso and head.
            Art.Box(b, new Vector3(0, 1.2f, 0), new Vector3(0.52f, 0.62f, 0.28f), top, false);
            Art.Box(b, new Vector3(0, 0.88f, 0), new Vector3(0.48f, 0.12f, 0.27f), Art.Lit(new Color(0.12f, 0.1f, 0.08f)), false);
            Art.Ball(b, new Vector3(0, 1.68f, 0), new Vector3(0.3f, 0.32f, 0.3f), cop ? skin : Art.Lit(new Color(0.06f, 0.06f, 0.07f)));
            if (cop)
            {
                Material cap = Art.Lit(new Color(0.06f, 0.09f, 0.25f));
                Art.Cyl(b, new Vector3(0, 1.84f, 0), new Vector3(0.33f, 0.04f, 0.33f), cap);
                Art.Box(b, new Vector3(0, 1.82f, 0.17f), new Vector3(0.26f, 0.025f, 0.16f), cap, false);
                Art.Box(b, new Vector3(-0.14f, 1.36f, 0.145f), new Vector3(0.08f, 0.09f, 0.02f), Art.Lit(World.CoinColor), false);
                Art.Box(b, new Vector3(0, 1.72f, 0.14f), new Vector3(0.2f, 0.05f, 0.04f), Art.Lit(new Color(0.05f, 0.05f, 0.05f)), false); // shades
            }
            else
            {
                Art.Box(b, new Vector3(0, 1.72f, 0.135f), new Vector3(0.2f, 0.05f, 0.04f), Art.Unlit(Color.white), false); // eye slit
                Art.Box(b, new Vector3(0, 1.5f, 0.02f), new Vector3(0.36f, 0.08f, 0.32f), Art.Lit(accent), false);        // bandana
                Art.Ball(b, new Vector3(0, 1.62f, -0.1f), new Vector3(0.36f, 0.3f, 0.3f), top);                            // hood
            }

            // Limbs hang from pivots so they can swing.
            m.legL = Limb(b, new Vector3(-0.13f, 0.86f, 0), 0.86f, 0.19f, pants, shoe);
            m.legR = Limb(b, new Vector3(0.13f, 0.86f, 0), 0.86f, 0.19f, pants, shoe);
            m.armL = Limb(b, new Vector3(-0.34f, 1.46f, 0), 0.62f, 0.14f, top, skin);
            m.armR = Limb(b, new Vector3(0.34f, 1.46f, 0), 0.62f, 0.14f, top, skin);

            m.gun = Art.Box(m.armR, new Vector3(0, -0.78f, 0.06f), new Vector3(0.07f, 0.5f, 0.11f), Art.Lit(new Color(0.12f, 0.12f, 0.13f)), false);
            m.gunRenderer = m.gun.GetComponent<Renderer>();

            m.bag = Art.Box(b, new Vector3(0, 1.2f, -0.26f), new Vector3(0.46f, 0.5f, 0.24f), Art.Lit(new Color(0.35f, 0.38f, 0.2f)), false);
            Art.Box(m.bag.transform, new Vector3(0, 0, -0.55f), new Vector3(0.5f, 0.3f, 0.1f), Art.Unlit(World.CoinColor), false);
            m.bag.SetActive(false);
            return m;
        }

        static Transform Limb(Transform parent, Vector3 pivot, float length, float thick, Material mat, Material end)
        {
            Transform p = Art.Empty("Limb", parent, pivot);
            Art.Box(p, new Vector3(0, -length / 2f, 0), new Vector3(thick, length, thick), mat, false);
            Art.Box(p, new Vector3(0, -length + 0.04f, 0.02f), new Vector3(thick + 0.02f, 0.1f, thick + 0.06f), end, false);
            return p;
        }

        public void ShowBag(bool on) { if (bag.activeSelf != on) bag.SetActive(on); }
        public void SetWeapon(WeaponDef def, int rarity) { SetGun(rarity > 0 ? Weapons.RarityColors[rarity] * 0.6f : new Color(0.12f, 0.12f, 0.13f), def.modelLength); }
        void SetGun(Color c, float length)
        {
            gunRenderer.sharedMaterial = Art.Lit(c);
            gun.transform.localScale = new Vector3(0.07f, length, 0.11f);
            gun.transform.localPosition = new Vector3(0, -0.56f - length / 2f, 0.06f);
        }

        public void Animate(float speed, float pitch, bool stunned, bool down)
        {
            if (down)
            {
                body.localRotation = Quaternion.Euler(-88, 0, 0);
                body.localPosition = new Vector3(0, 0.2f, -0.9f);
                return;
            }
            body.localPosition = Vector3.zero;
            if (stunned)
            {
                float j = Mathf.Sin(Time.time * 60f) * 6f;
                body.localRotation = Quaternion.Euler(18 + j, 0, j);
                armL.localRotation = Quaternion.Euler(-40 + j * 3, 0, -30);
                armR.localRotation = Quaternion.Euler(-40 - j * 3, 0, 30);
                legL.localRotation = legR.localRotation = Quaternion.identity;
                return;
            }
            body.localRotation = Quaternion.identity;
            phase += Time.deltaTime * Mathf.Clamp(speed, 0, 9) * 2.2f;
            float amp = Mathf.Clamp01(speed / 4f) * 38f;
            float s = Mathf.Sin(phase) * amp;
            legL.localRotation = Quaternion.Euler(s, 0, 0);
            legR.localRotation = Quaternion.Euler(-s, 0, 0);
            armL.localRotation = Quaternion.Euler(-s * 0.8f, 0, 0);
            // Right arm holds the weapon out along the aim pitch.
            armR.localRotation = Quaternion.Euler(-88f - pitch, 0, 0);
        }
    }
}
