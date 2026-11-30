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

        /// <summary>A fresh lit material for the active render pipeline.</summary>
        public static Material NewLit()
        {
            Init();
            return new Material(litBase);
        }

        static readonly Dictionary<string, Mesh> boxMeshes = new Dictionary<string, Mesh>();

        /// <summary>
        /// A box whose texture coordinates are in metres, so a library material (see Mats) tiles at
        /// real-world scale on every face whatever the box's size.
        /// </summary>
        public static GameObject BoxUV(Transform parent, Vector3 localPos, Vector3 size, string material, bool collider = true)
        {
            float tile = Mats.Tile(material);
            string key = size.x.ToString("0.###") + "x" + size.y.ToString("0.###") + "x" + size.z.ToString("0.###") + "@" + tile;
            Mesh mesh;
            if (!boxMeshes.TryGetValue(key, out mesh) || mesh == null)
            {
                Vector3 h = size * 0.5f;
                var v = new Vector3[24]; var n = new Vector3[24]; var uv = new Vector2[24]; var t = new int[36];
                // each face: normal, right axis, up axis
                Vector3[] N = { Vector3.forward, Vector3.back, Vector3.right, Vector3.left, Vector3.up, Vector3.down };
                Vector3[] R = { Vector3.left, Vector3.right, Vector3.forward, Vector3.back, Vector3.right, Vector3.right };
                Vector3[] U = { Vector3.up, Vector3.up, Vector3.up, Vector3.up, Vector3.forward, Vector3.back };
                for (int f = 0; f < 6; f++)
                {
                    float hr = Mathf.Abs(Vector3.Dot(R[f], h)), hu = Mathf.Abs(Vector3.Dot(U[f], h));
                    Vector3 c = Vector3.Scale(N[f], h);
                    for (int k = 0; k < 4; k++)
                    {
                        float a = (k == 0 || k == 3) ? -1f : 1f, b = k < 2 ? -1f : 1f;
                        v[f * 4 + k] = c + R[f] * (a * hr) + U[f] * (b * hu);
                        n[f * 4 + k] = N[f];
                        uv[f * 4 + k] = new Vector2((a + 1f) * hr / tile, (b + 1f) * hu / tile);
                    }
                    int o = f * 4, i = f * 6;
                    t[i] = o; t[i + 1] = o + 2; t[i + 2] = o + 1; t[i + 3] = o; t[i + 4] = o + 3; t[i + 5] = o + 2;
                }
                mesh = new Mesh();
                mesh.name = "Box " + key;
                mesh.vertices = v; mesh.normals = n; mesh.uv = uv; mesh.triangles = t;
                mesh.RecalculateBounds();
                mesh.RecalculateTangents();
                boxMeshes[key] = mesh;
            }
            var g = new GameObject("Box");
            g.transform.SetParent(parent, false);
            g.transform.localPosition = localPos;
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            g.AddComponent<MeshRenderer>().sharedMaterial = Mats.Get(material);
            if (collider) g.AddComponent<BoxCollider>().size = size;
            return g;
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
