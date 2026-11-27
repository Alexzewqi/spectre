using System.Collections.Generic;
using UnityEngine;

namespace CryptoHeist
{
    /// <summary>
    /// Procedural mesh library: bevelled boxes, tapered limbs, low-poly spheres,
    /// cylinders / frustums, wedges and tyres. Meshes are generated once and cached.
    /// Nothing made here has a collider.
    /// </summary>
    public static class Meshes
    {
        static readonly Dictionary<string, Mesh> cache = new Dictionary<string, Mesh>();

        // ------------------------------------------------------------------ mesh builder

        class Builder
        {
            public readonly List<Vector3> v = new List<Vector3>();
            public readonly List<int> t = new List<int>();
            public Vector3 centre;

            public int Add(Vector3 p) { v.Add(p); return v.Count - 1; }

            /// <summary>Adds a triangle wound so it faces away from the builder's centre.</summary>
            public void Tri(int a, int b, int c)
            {
                Vector3 n = Vector3.Cross(v[b] - v[a], v[c] - v[a]);
                if (n.sqrMagnitude < 1e-12f) return;
                Vector3 mid = (v[a] + v[b] + v[c]) / 3f - centre;
                if (Vector3.Dot(n, mid) < 0) { int s = b; b = c; c = s; }
                t.Add(a); t.Add(b); t.Add(c);
            }

            public void Quad(int a, int b, int c, int d) { Tri(a, b, c); Tri(a, c, d); }

            /// <summary>Flat-shaded convex polygon with its own vertices.</summary>
            public void Face(params Vector3[] pts)
            {
                int first = v.Count;
                for (int i = 0; i < pts.Length; i++) v.Add(pts[i]);
                for (int i = 1; i < pts.Length - 1; i++) Tri(first, first + i, first + i + 1);
            }

            public Mesh Build(string name)
            {
                var m = new Mesh();
                m.name = name;
                m.SetVertices(v);
                m.SetTriangles(t, 0);
                m.RecalculateNormals();
                m.RecalculateBounds();
                return m;
            }
        }

        static string Key(string kind, float a, float b = 0, float c = 0, float d = 0)
        {
            return kind + Mathf.RoundToInt(a * 1000f) + "_" + Mathf.RoundToInt(b * 1000f) + "_" + Mathf.RoundToInt(c * 1000f) + "_" + Mathf.RoundToInt(d * 1000f);
        }

        // ------------------------------------------------------------------ meshes

        /// <summary>Box of the given real size with chamfered edges and corners. Normals blend across the bevels so it reads as rounded.</summary>
        public static Mesh RoundedBoxMesh(Vector3 size, float bevel)
        {
            bevel = Mathf.Clamp(bevel, 0.001f, 0.45f * Mathf.Min(size.x, Mathf.Min(size.y, size.z)));
            string key = Key("rbox", size.x, size.y, size.z, bevel);
            Mesh m;
            if (cache.TryGetValue(key, out m) && m != null) return m;

            // 24 vertices: each face owns four, inset by the bevel. Index = axis*8 + sign bit*4 + u bit*2 + v bit.
            var pos = new Vector3[24];
            var nrm = new Vector3[24];
            for (int a = 0; a < 3; a++)
            {
                int u = (a + 1) % 3, w = (a + 2) % 3;
                for (int bits = 0; bits < 8; bits++)
                {
                    float s = (bits & 4) != 0 ? 1f : -1f, su = (bits & 2) != 0 ? 1f : -1f, sw = (bits & 1) != 0 ? 1f : -1f;
                    Vector3 p = Vector3.zero, n = Vector3.zero;
                    p[a] = s * size[a] / 2f;
                    p[u] = su * (size[u] / 2f - bevel);
                    p[w] = sw * (size[w] / 2f - bevel);
                    n[a] = s;
                    pos[a * 8 + bits] = p;
                    nrm[a * 8 + bits] = n;
                }
            }
            var b = new Builder();
            b.v.AddRange(pos);
            var sg = new int[3];
            for (int corner = 0; corner < 8; corner++)
            {
                sg[0] = (corner & 1) != 0 ? 1 : -1;
                sg[1] = (corner & 2) != 0 ? 1 : -1;
                sg[2] = (corner & 4) != 0 ? 1 : -1;
                // Corner triangle.
                b.Tri(BoxIndex(0, sg), BoxIndex(1, sg), BoxIndex(2, sg));
                // Edge quads: one per edge, emitted from the corner at the negative end of the edge's axis.
                for (int c = 0; c < 3; c++)
                {
                    if (sg[c] > 0) continue;
                    int a = (c + 1) % 3, a2 = (c + 2) % 3;
                    int i0 = BoxIndex(a, sg), i3 = BoxIndex(a2, sg);
                    sg[c] = 1;
                    int i1 = BoxIndex(a, sg), i2 = BoxIndex(a2, sg);
                    sg[c] = -1;
                    b.Quad(i0, i1, i2, i3);
                }
            }
            for (int a = 0; a < 3; a++)
                for (int s = 0; s < 2; s++)
                {
                    int o = a * 8 + s * 4;
                    b.Quad(o, o + 2, o + 3, o + 1);
                }
            m = new Mesh();
            m.name = key;
            m.SetVertices(b.v);
            m.SetNormals(new List<Vector3>(nrm));
            m.SetTriangles(b.t, 0);
            m.RecalculateBounds();
            cache[key] = m;
            return m;
        }

        static int BoxIndex(int axis, int[] sg)
        {
            int u = (axis + 1) % 3, w = (axis + 2) % 3;
            return axis * 8 + (sg[axis] > 0 ? 4 : 0) + (sg[u] > 0 ? 2 : 0) + (sg[w] > 0 ? 1 : 0);
        }

        /// <summary>Surface of revolution around Y. Profile points are (radius, y). With smooth=false every band gets its own vertices, so creases stay sharp.</summary>
        static Mesh Lathe(string key, Vector2[] profile, int segs, bool smooth, Vector3 centre)
        {
            Mesh m;
            if (cache.TryGetValue(key, out m) && m != null) return m;
            var b = new Builder();
            b.centre = centre;
            if (smooth)
            {
                for (int i = 0; i < profile.Length; i++) Ring(b, profile[i], segs);
                for (int i = 0; i < profile.Length - 1; i++) Band(b, i * segs, (i + 1) * segs, segs);
            }
            else
            {
                for (int i = 0; i < profile.Length - 1; i++)
                {
                    int r0 = b.v.Count;
                    Ring(b, profile[i], segs);
                    Ring(b, profile[i + 1], segs);
                    Band(b, r0, r0 + segs, segs);
                }
            }
            m = b.Build(key);
            cache[key] = m;
            return m;
        }

        static void Ring(Builder b, Vector2 p, int segs)
        {
            for (int s = 0; s < segs; s++)
            {
                float a = s / (float)segs * Mathf.PI * 2f;
                b.Add(new Vector3(Mathf.Cos(a) * p.x, p.y, Mathf.Sin(a) * p.x));
            }
        }

        static void Band(Builder b, int r0, int r1, int segs)
        {
            for (int s = 0; s < segs; s++)
            {
                int n = (s + 1) % segs;
                b.Quad(r0 + s, r0 + n, r1 + n, r1 + s);
            }
        }

        /// <summary>Unit sphere (diameter 1), low-poly but smooth-shaded.</summary>
        public static Mesh SphereMesh()
        {
            const int bands = 6;
            var prof = new Vector2[bands + 1];
            for (int i = 0; i <= bands; i++)
            {
                float phi = i / (float)bands * Mathf.PI;
                prof[i] = new Vector2(0.5f * Mathf.Sin(phi), 0.5f * Mathf.Cos(phi));
            }
            prof[0].x = 0; prof[bands].x = 0;
            return Lathe("sphere", prof, 10, true, Vector3.zero);
        }

        /// <summary>Tapered capsule hanging down from the origin: top radius at y=0, bottom radius at y=-length, rounded at both ends.</summary>
        public static Mesh LimbMesh(float rTop, float rBot, float length)
        {
            var prof = new[]
            {
                new Vector2(0, rTop), new Vector2(rTop * 0.72f, rTop * 0.7f), new Vector2(rTop, 0),
                new Vector2(rBot, -length), new Vector2(rBot * 0.72f, -length - rBot * 0.7f), new Vector2(0, -length - rBot),
            };
            return Lathe(Key("limb", rTop, rBot, length), prof, 8, true, new Vector3(0, -length / 2f, 0));
        }

        /// <summary>Unit cylinder along Y (diameter 1, height 1). topRatio below 1 tapers the top into a frustum or cone.</summary>
        public static Mesh CylinderMesh(float topRatio = 1f, int segs = 14)
        {
            topRatio = Mathf.Clamp01(topRatio);
            var prof = new[] { new Vector2(0, -0.5f), new Vector2(0.5f, -0.5f), new Vector2(0.5f * topRatio, 0.5f), new Vector2(0, 0.5f) };
            return Lathe(Key("cyl", topRatio, segs), prof, segs, false, Vector3.zero);
        }

        /// <summary>Unit tyre: axle along Y, diameter 1, width 1, chamfered shoulders, open centre for a rim.</summary>
        public static Mesh TyreMesh()
        {
            var prof = new[]
            {
                new Vector2(0.27f, -0.5f), new Vector2(0.43f, -0.5f), new Vector2(0.5f, -0.3f),
                new Vector2(0.5f, 0.3f), new Vector2(0.43f, 0.5f), new Vector2(0.27f, 0.5f),
            };
            return Lathe("tyre", prof, 16, false, Vector3.zero);
        }

        /// <summary>Unit wedge: full height along the back edge (-Z), sloping down to nothing at the front (+Z).</summary>
        public static Mesh WedgeMesh()
        {
            Mesh m;
            if (cache.TryGetValue("wedge", out m) && m != null) return m;
            var b = new Builder();
            b.centre = new Vector3(0, -0.2f, -0.2f);
            Vector3 A = new Vector3(-0.5f, -0.5f, -0.5f), B = new Vector3(0.5f, -0.5f, -0.5f), C = new Vector3(0.5f, -0.5f, 0.5f), D = new Vector3(-0.5f, -0.5f, 0.5f);
            Vector3 E = new Vector3(-0.5f, 0.5f, -0.5f), F = new Vector3(0.5f, 0.5f, -0.5f);
            b.Face(A, B, C, D);
            b.Face(A, B, F, E);
            b.Face(E, F, C, D);
            b.Face(A, D, E);
            b.Face(B, C, F);
            m = b.Build("wedge");
            cache["wedge"] = m;
            return m;
        }

        // ------------------------------------------------------------------ instancing helpers

        public static GameObject Make(Mesh mesh, Transform parent, Vector3 pos, Quaternion rot, Vector3 scale, Material mat)
        {
            var g = new GameObject(mesh.name);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localRotation = rot;
            g.transform.localScale = scale;
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            g.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return g;
        }

        /// <summary>Bevelled box of real-world size (the transform stays unscaled, so bevels are even).</summary>
        public static GameObject RBox(Transform parent, Vector3 pos, Vector3 size, Material mat, float bevel = 0.02f)
        {
            return Make(RoundedBoxMesh(size, bevel), parent, pos, Quaternion.identity, Vector3.one, mat);
        }

        public static GameObject RBox(Transform parent, Vector3 pos, Quaternion rot, Vector3 size, Material mat, float bevel = 0.02f)
        {
            return Make(RoundedBoxMesh(size, bevel), parent, pos, rot, Vector3.one, mat);
        }

        /// <summary>Tapered capsule hanging down -Y from pos.</summary>
        public static GameObject Limb(Transform parent, Vector3 pos, float rTop, float rBot, float length, Material mat)
        {
            return Make(LimbMesh(rTop, rBot, length), parent, pos, Quaternion.identity, Vector3.one, mat);
        }

        /// <summary>Ellipsoid; scale is the full diameter on each axis.</summary>
        public static GameObject Ball(Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            return Make(SphereMesh(), parent, pos, Quaternion.identity, scale, mat);
        }

        /// <summary>Cylinder centred on pos with its axis along the rotated local Y.</summary>
        public static GameObject Cyl(Transform parent, Vector3 pos, Quaternion rot, float diameter, float height, Material mat, float topRatio = 1f)
        {
            return Make(CylinderMesh(topRatio), parent, pos, rot, new Vector3(diameter, height, diameter), mat);
        }

        /// <summary>Upright cylinder (axis Y).</summary>
        public static GameObject CylY(Transform parent, Vector3 pos, float diameter, float height, Material mat, float topRatio = 1f)
        {
            return Cyl(parent, pos, Quaternion.identity, diameter, height, mat, topRatio);
        }

        /// <summary>Cylinder lying along Z (barrels). With topRatio below 1 the narrow end points to +Z.</summary>
        public static GameObject CylZ(Transform parent, Vector3 pos, float diameter, float length, Material mat, float topRatio = 1f)
        {
            return Cyl(parent, pos, Quaternion.Euler(90, 0, 0), diameter, length, mat, topRatio);
        }

        /// <summary>Cylinder lying along X (axles, fans).</summary>
        public static GameObject CylX(Transform parent, Vector3 pos, float diameter, float length, Material mat, float topRatio = 1f)
        {
            return Cyl(parent, pos, Quaternion.Euler(0, 0, -90), diameter, length, mat, topRatio);
        }

        /// <summary>Wedge of the given size: tall at local -Z, sloping to zero at +Z.</summary>
        public static GameObject Wedge(Transform parent, Vector3 pos, Quaternion rot, Vector3 size, Material mat)
        {
            return Make(WedgeMesh(), parent, pos, rot, size, mat);
        }

        /// <summary>Tyre whose axle is the rotated local Y.</summary>
        public static GameObject Tyre(Transform parent, Vector3 pos, Quaternion rot, float diameter, float width, Material mat)
        {
            return Make(TyreMesh(), parent, pos, rot, new Vector3(diameter, width, diameter), mat);
        }
    }
}
