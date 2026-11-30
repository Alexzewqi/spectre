using System.Collections.Generic;
using UnityEngine;

namespace CryptoHeist
{
    /// <summary>
    /// The game's surface materials: tileable textures with normal maps (Resources/Tex) plus
    /// tint, smoothness, metalness and glow. Models made in Blender name their materials after
    /// these entries and get them applied on spawn, so the look does not depend on how Unity
    /// imports material settings. Works on the built-in pipeline and URP.
    /// </summary>
    public static class Mats
    {
        struct Def
        {
            public string tex;
            public Color tint;
            public float rough, metal, emit, tile;
            public Def(string tex, float r, float g, float b, float rough, float metal = 0f, float emit = 0f, float tile = 1f)
            { this.tex = tex; tint = new Color(r, g, b); this.rough = rough; this.metal = metal; this.emit = emit; this.tile = tile; }
        }

        static readonly Dictionary<string, Def> defs = new Dictionary<string, Def>
        {
            // walls and architecture (must match the names used in the Blender asset script)
            { "wall_brick_red", new Def("brick", 0.74f, 0.37f, 0.29f, 0.85f, 0, 0, 2f) }, { "wall_brick_brown", new Def("brick", 0.56f, 0.4f, 0.3f, 0.85f, 0, 0, 2f) },
            { "wall_brick_tan", new Def("brick", 0.88f, 0.75f, 0.55f, 0.85f, 0, 0, 2f) }, { "wall_plaster_cream", new Def("plaster", 0.95f, 0.9f, 0.78f, 0.9f, 0, 0, 3f) },
            { "wall_plaster_grey", new Def("plaster", 0.78f, 0.8f, 0.83f, 0.9f, 0, 0, 3f) }, { "wall_plaster_blue", new Def("plaster", 0.64f, 0.74f, 0.83f, 0.9f, 0, 0, 3f) },
            { "wall_plaster_white", new Def("plaster", 0.96f, 0.96f, 0.95f, 0.9f, 0, 0, 3f) }, { "wall_concrete", new Def("concrete", 0.84f, 0.84f, 0.84f, 0.8f, 0, 0, 3f) },
            { "trim_stone", new Def("concrete", 1f, 0.98f, 0.93f, 0.75f, 0, 0, 3f) }, { "roof", new Def("roof", 1f, 1f, 1f, 0.95f, 0, 0, 3f) },
            { "frame_dark", new Def(null, 0.1f, 0.11f, 0.13f, 0.45f, 0.7f) }, { "frame_light", new Def(null, 0.86f, 0.86f, 0.87f, 0.5f, 0.2f) },
            { "glass", new Def(null, 0.09f, 0.13f, 0.17f, 0.04f) }, { "spandrel", new Def(null, 0.13f, 0.17f, 0.22f, 0.25f, 0.6f) },
            { "metal_painted", new Def(null, 0.62f, 0.64f, 0.67f, 0.5f, 0.6f) }, { "metal_dark", new Def(null, 0.09f, 0.09f, 0.1f, 0.45f, 0.8f) },
            { "metal_green", new Def(null, 0.1f, 0.24f, 0.17f, 0.45f, 0.6f) }, { "metal_alu", new Def(null, 0.78f, 0.79f, 0.81f, 0.35f, 1f) },
            { "metal_olive", new Def(null, 0.3f, 0.34f, 0.24f, 0.55f, 0.5f) }, { "paint_red", new Def(null, 0.72f, 0.1f, 0.08f, 0.4f, 0.3f) },
            { "paint_yellow", new Def(null, 0.92f, 0.72f, 0.1f, 0.45f, 0.2f) }, { "plastic_black", new Def(null, 0.05f, 0.05f, 0.055f, 0.5f) },
            { "door_wood", new Def("wood", 0.75f, 0.6f, 0.5f, 0.6f, 0, 0, 2f) }, { "bench_wood", new Def("wood", 1f, 0.95f, 0.9f, 0.6f, 0, 0, 2f) },
            { "awning_red", new Def(null, 0.62f, 0.12f, 0.12f, 0.9f) }, { "awning_green", new Def(null, 0.1f, 0.36f, 0.22f, 0.9f) },
            { "awning_blue", new Def(null, 0.12f, 0.26f, 0.5f, 0.9f) }, { "awning_stripe", new Def(null, 0.92f, 0.9f, 0.84f, 0.9f) },
            { "pcb", new Def(null, 0.05f, 0.3f, 0.14f, 0.5f, 0.1f) }, { "gold", new Def(null, 1f, 0.78f, 0.25f, 0.3f, 1f) },
            { "lens_warm", new Def(null, 1f, 0.93f, 0.7f, 0.3f, 0, 4f) }, { "light_red", new Def(null, 1f, 0.12f, 0.08f, 0.3f, 0, 3f) },
            { "light_amber", new Def(null, 0.35f, 0.24f, 0.03f, 0.3f) }, { "light_green", new Def(null, 0.03f, 0.3f, 0.1f, 0.3f) },
            { "screen", new Def(null, 0.2f, 1f, 0.75f, 0.2f, 0, 2.5f) }, { "led_green", new Def(null, 0.2f, 1f, 0.3f, 0.3f, 0, 3f) },
            { "led_rgb", new Def(null, 0.7f, 0.3f, 1f, 0.3f, 0, 3f) },
            // ground and code-built structures
            { "asphalt", new Def("asphalt", 1f, 1f, 1f, 0.88f, 0, 0, 3f) }, { "paving", new Def("paving", 1f, 1f, 1f, 0.85f, 0, 0, 2f) },
            { "grass", new Def("grass", 1f, 1f, 1f, 0.95f, 0, 0, 4f) }, { "floor_concrete", new Def("concrete", 0.62f, 0.62f, 0.64f, 0.7f, 0, 0, 3f) },
            { "wall_stone", new Def("concrete", 0.95f, 0.91f, 0.82f, 0.75f, 0, 0, 3f) }, { "wall_metal_sheet", new Def("metal", 0.8f, 0.82f, 0.85f, 0.5f, 0.55f, 0, 2f) },
            { "wall_wood", new Def("wood", 1f, 0.92f, 0.82f, 0.7f, 0, 0, 2f) }, { "wall_steel", new Def("metal", 0.55f, 0.58f, 0.64f, 0.4f, 0.8f, 0, 2f) },
            { "crate_wood", new Def("wood", 0.85f, 0.75f, 0.6f, 0.75f, 0, 0, 2f) },
            // characters (defaults; the game recolours these per team and variant)
            { "char_top", new Def(null, 0.2f, 0.35f, 0.75f, 0.75f) }, { "char_pants", new Def(null, 0.12f, 0.14f, 0.3f, 0.8f) }, { "char_skin", new Def(null, 0.93f, 0.72f, 0.56f, 0.7f) },
            { "char_glove", new Def(null, 0.93f, 0.72f, 0.56f, 0.7f) }, { "char_dark", new Def(null, 0.08f, 0.08f, 0.1f, 0.6f) }, { "char_accent", new Def(null, 1f, 0.3f, 0.25f, 0.6f) },
            { "char_boot", new Def(null, 0.1f, 0.1f, 0.12f, 0.55f) }, { "char_vest", new Def(null, 0.1f, 0.12f, 0.17f, 0.6f) }, { "char_white", new Def(null, 0.92f, 0.94f, 0.97f, 0.6f) },
            { "char_hair", new Def(null, 0.25f, 0.16f, 0.1f, 0.8f) }, { "char_lens", new Def(null, 0.05f, 0.06f, 0.08f, 0.1f, 0.2f) },
            // weapons
            { "gun_metal", new Def(null, 0.13f, 0.14f, 0.16f, 0.35f, 0.8f) }, { "gun_body", new Def(null, 0.36f, 0.4f, 0.36f, 0.5f, 0.3f) }, { "gun_grip", new Def(null, 0.07f, 0.07f, 0.08f, 0.75f) },
            { "gun_wood", new Def(null, 0.55f, 0.34f, 0.18f, 0.6f) }, { "gun_accent", new Def(null, 0.75f, 0.76f, 0.8f, 0.4f, 0.4f) }, { "gun_tan", new Def(null, 0.72f, 0.62f, 0.45f, 0.55f, 0.2f) },
            // stores, sky, nature
            { "store_floor", new Def("concrete", 0.86f, 0.84f, 0.8f, 0.55f, 0, 0, 3f) }, { "sign_green", new Def(null, 0.1f, 0.62f, 0.3f, 0.5f, 0, 0.6f) }, { "sign_purple", new Def(null, 0.45f, 0.2f, 0.7f, 0.5f, 0, 0.6f) },
            { "sign_red", new Def(null, 0.78f, 0.14f, 0.12f, 0.5f, 0, 0.6f) }, { "sign_white", new Def(null, 0.97f, 0.97f, 0.95f, 0.5f, 0, 0.8f) }, { "shelf", new Def(null, 0.82f, 0.8f, 0.76f, 0.6f, 0.1f) },
            { "goods_a", new Def(null, 0.9f, 0.3f, 0.2f, 0.6f) }, { "goods_b", new Def(null, 0.2f, 0.55f, 0.85f, 0.6f) }, { "goods_c", new Def(null, 0.95f, 0.8f, 0.2f, 0.6f) },
            { "cloud", new Def(null, 1f, 1f, 1f, 0.95f, 0, 0.25f) }, { "bark", new Def(null, 0.42f, 0.28f, 0.17f, 0.9f) }, { "leaf_a", new Def(null, 0.3f, 0.62f, 0.24f, 0.85f) },
            { "leaf_b", new Def(null, 0.2f, 0.5f, 0.22f, 0.85f) }, { "leaf_c", new Def(null, 0.45f, 0.7f, 0.26f, 0.85f) },
        };

        /// <summary>Unlit artwork drawn with the decal shader: graffiti, shop signs, billboards.</summary>
        static readonly HashSet<string> art = new HashSet<string>
        {
            "graffiti_1", "graffiti_2", "graffiti_3", "graffiti_4", "graffiti_5", "graffiti_6",
            "sign_pizza", "sign_coffee", "sign_market", "sign_laundry", "sign_bar", "sign_tattoo", "sign_gym", "sign_phones", "sign_barber", "sign_books",
            "sign_mart", "sign_jewel", "sign_pawn", "billboard_1", "billboard_2", "billboard_3",
        };
        static Shader decalShader;

        static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();

        public static bool Has(string name) { return defs.ContainsKey(name) || art.Contains(name); }

        /// <summary>Metres one repeat of the material's texture covers (1 for untextured materials).</summary>
        public static float Tile(string name)
        {
            Def d;
            return defs.TryGetValue(name, out d) ? d.tile : 1f;
        }

        static void Surface(Material m, float smooth, float metal)
        {
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smooth);     // built-in Standard
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);     // URP Lit
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
        }

        static void Glow(Material m, Color c)
        {
            if (!m.HasProperty("_EmissionColor")) return;
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }

        public static Material Get(string name)
        {
            Material m;
            if (cache.TryGetValue(name, out m) && m != null) return m;
            if (art.Contains(name))
            {
                if (decalShader == null) decalShader = Resources.Load<Shader>("Shaders/CHDecal");
                m = decalShader != null ? new Material(decalShader) : Art.NewLit();
                m.name = name;
                var picture = Resources.Load<Texture2D>("Tex/" + name);
                if (picture != null) m.mainTexture = picture;
                cache[name] = m;
                return m;
            }
            Def d;
            if (!defs.TryGetValue(name, out d)) d = new Def(null, 0.6f, 0.6f, 0.6f, 0.7f);
            m = Art.NewLit();
            m.name = name;
            m.color = d.tint;
            Surface(m, 1f - d.rough, d.metal);
            if (d.tex != null)
            {
                var albedo = Resources.Load<Texture2D>("Tex/" + d.tex + "_a");
                var normal = Resources.Load<Texture2D>("Tex/" + d.tex + "_n");
                if (albedo != null) m.mainTexture = albedo;
                if (normal != null && m.HasProperty("_BumpMap"))
                {
                    m.SetTexture("_BumpMap", normal);
                    m.EnableKeyword("_NORMALMAP");
                }
            }
            if (d.emit > 0) Glow(m, d.tint * d.emit);
            cache[name] = m;
            return m;
        }

        /// <summary>A plain coloured surface (characters, rarity accents), cached by colour.</summary>
        public static Material Flat(Color c, float smooth = 0.3f, float metal = 0f)
        {
            Color32 k = c;
            string key = "flat|" + k.r + "," + k.g + "," + k.b + "|" + smooth + "|" + metal;
            Material m;
            if (cache.TryGetValue(key, out m) && m != null) return m;
            m = Art.NewLit();
            m.color = c;
            Surface(m, smooth, metal);
            cache[key] = m;
            return m;
        }

        /// <summary>A copy of a material that repeats its texture tx by ty times (for big flat Unity primitives).</summary>
        public static Material Tiled(string name, float tx, float ty)
        {
            string key = name + "|" + Mathf.RoundToInt(tx * 10) + "|" + Mathf.RoundToInt(ty * 10);
            Material m;
            if (cache.TryGetValue(key, out m) && m != null) return m;
            m = new Material(Get(name));
            m.mainTextureScale = new Vector2(tx, ty);
            cache[key] = m;
            return m;
        }

        /// <summary>Swap in library materials on a spawned model, and give imported cars glossy paint and real glass.</summary>
        public static void Apply(string kitName, GameObject inst)
        {
            bool car = kitName.StartsWith("Car_");
            foreach (var r in inst.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    string n = mats[i].name.Replace(" (Instance)", "");
                    if (Has(n)) { mats[i] = Get(n); changed = true; }
                    else if (car)
                    {
                        string key = "car|" + n + "|" + mats[i].color;
                        Material m;
                        if (!cache.TryGetValue(key, out m) || m == null)
                        {
                            if (n.Contains("Windows")) m = Get("glass");
                            else
                            {
                                m = new Material(mats[i]);
                                bool paint = !(n.Contains("Black") || n.Contains("Grey"));
                                Surface(m, paint ? 0.8f : 0.5f, paint ? 0.35f : 0.6f);
                                if (n.Contains("Headlights") || n.Contains("Lights")) Glow(m, m.color * 1.5f);
                            }
                            cache[key] = m;
                        }
                        mats[i] = m; changed = true;
                    }
                }
                if (changed) r.sharedMaterials = mats;
            }
        }
    }
}
