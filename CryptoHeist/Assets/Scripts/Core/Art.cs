using System.Collections.Generic;
using UnityEngine;

namespace CryptoHeist
{
    /// <summary>
    /// Procedural art kit. Every model in the game is assembled from primitives
    /// with these helpers, so the project needs no imported meshes or textures.
    /// </summary>
    public static class Art
    {
        static Material litBase;
        static Shader unlitShader, unlitOpaqueShader;
        static readonly Dictionary<int, Material> litCache = new Dictionary<int, Material>();
        static readonly Dictionary<int, Material> unlitCache = new Dictionary<int, Material>();
        static Texture2D windowTex;

        // Referenced so code stripping in player builds keeps what CreatePrimitive needs.
        static readonly System.Type[] KeepTypes = { typeof(BoxCollider), typeof(SphereCollider), typeof(CapsuleCollider), typeof(MeshCollider), typeof(MeshFilter), typeof(MeshRenderer) };

        static void Init()
        {
            if (litBase != null) return;
            // Cloning the default primitive material keeps the Standard shader in player builds.
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.SetActive(false);
            litBase = new Material(g.GetComponent<Renderer>().sharedMaterial);
            Object.Destroy(g);
            unlitShader = Resources.Load<Shader>("Shaders/CHUnlit");
            unlitOpaqueShader = Resources.Load<Shader>("Shaders/CHUnlitOpaque");
            if (unlitShader == null) unlitShader = Shader.Find("Sprites/Default");
            if (unlitOpaqueShader == null) unlitOpaqueShader = unlitShader;
        }

        static int Key(Color c)
        {
            Color32 k = c;
            return k.r | (k.g << 8) | (k.b << 16) | (k.a << 24);
        }

        public static Material Lit(Color c)
        {
            Init();
            Material m;
            int k = Key(c);
            if (litCache.TryGetValue(k, out m) && m != null) return m;
            m = new Material(litBase);
            m.color = c;
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.15f);
            litCache[k] = m;
            return m;
        }

        /// <summary>Self-lit colour. Alpha below 1 gives a see-through material.</summary>
        public static Material Unlit(Color c)
        {
            Init();
            Material m;
            int k = Key(c);
            if (unlitCache.TryGetValue(k, out m) && m != null) return m;
            m = new Material(c.a < 0.99f ? unlitShader : unlitOpaqueShader);
            m.color = c;
            unlitCache[k] = m;
            return m;
        }

        /// <summary>A unique (uncached) unlit material whose colour can be animated.</summary>
        public static Material UnlitUnique(Color c)
        {
            Init();
            var m = new Material(c.a < 0.99f ? unlitShader : unlitOpaqueShader);
            m.color = c;
            return m;
        }

        public static GameObject Prim(PrimitiveType type, Transform parent, Vector3 localPos, Vector3 scale, Material mat, bool collider = true)
        {
            var g = GameObject.CreatePrimitive(type);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = localPos;
            g.transform.localScale = scale;
            g.GetComponent<Renderer>().sharedMaterial = mat;
            if (!collider)
            {
                var col = g.GetComponent<Collider>();
                col.enabled = false;
                Object.Destroy(col);
            }
            return g;
        }

        public static GameObject Box(Transform parent, Vector3 localPos, Vector3 scale, Material mat, bool collider = true)
        {
            return Prim(PrimitiveType.Cube, parent, localPos, scale, mat, collider);
        }

        public static GameObject Cyl(Transform parent, Vector3 localPos, Vector3 scale, Material mat, bool collider = false)
        {
            return Prim(PrimitiveType.Cylinder, parent, localPos, scale, mat, collider);
        }

        public static GameObject Ball(Transform parent, Vector3 localPos, Vector3 scale, Material mat, bool collider = false)
        {
            return Prim(PrimitiveType.Sphere, parent, localPos, scale, mat, collider);
        }

        /// <summary>Box collider on a model root (the Models builders are visual-only).</summary>
        public static BoxCollider Collider(Transform t, Vector3 center, Vector3 size)
        {
            var c = t.gameObject.AddComponent<BoxCollider>();
            c.center = center;
            c.size = size;
            return c;
        }

        public static Transform Empty(string name, Transform parent, Vector3 localPos)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = localPos;
            return g.transform;
        }

        /// <summary>Office-tower facade material: a tiled grid of lit and dark windows.</summary>
        public static Material Facade(Color tint, float tilesX, float tilesY)
        {
            Init();
            if (windowTex == null)
            {
                const int S = 64, W = 4;
                windowTex = new Texture2D(S, S, TextureFormat.RGBA32, true);
                var rng = new System.Random(7);
                var px = new Color[S * S];
                for (int i = 0; i < px.Length; i++) px[i] = new Color(0.62f, 0.62f, 0.64f);
                int cell = S / W;
                for (int wy = 0; wy < W; wy++)
                    for (int wx = 0; wx < W; wx++)
                    {
                        double r = rng.NextDouble();
                        Color c = r < 0.3 ? new Color(1f, 0.9f, 0.55f) : (r < 0.45 ? new Color(0.55f, 0.85f, 1f) : new Color(0.12f, 0.16f, 0.24f));
                        for (int y = 3; y < cell - 3; y++)
                            for (int x = 3; x < cell - 3; x++)
                                px[(wy * cell + y) * S + wx * cell + x] = c;
                    }
                windowTex.SetPixels(px);
                windowTex.Apply();
            }
            var m = new Material(litBase);
            m.color = tint;
            m.mainTexture = windowTex;
            m.mainTextureScale = new Vector2(Mathf.Max(1, Mathf.Round(tilesX)), Mathf.Max(1, Mathf.Round(tilesY)));
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.35f);
            return m;
        }
    }
}
