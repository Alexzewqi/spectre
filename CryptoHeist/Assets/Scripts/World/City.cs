using System.Collections.Generic;
using UnityEngine;

namespace CryptoHeist
{
    /// <summary>
    /// Builds the whole map procedurally: a 5x5-block city with a crypto vault
    /// (bank) in the centre, the police station in the south-west and the
    /// robbers' mining hideout in the north-east. Also owns the navigation grid.
    /// </summary>
    public class City : MonoBehaviour
    {
        public static City I;

        public const float Cell = 2f;
        public const int N = 126, BlockN = 18, RoadN = 6, Period = 24, Blocks = 5;
        public const float Half = N * Cell / 2f;

        public readonly bool[,] blocked = new bool[N, N];
        public Texture2D mapTex;

        public Vector3 bankCenter, stationCenter, hideoutCenter, depositPoint;
        public readonly List<Vector3> copSpawns = new List<Vector3>();
        public readonly List<Vector3> robberSpawns = new List<Vector3>();
        public readonly List<Vector3> jailSpawns = new List<Vector3>();
        public readonly List<Vector3> lootSpots = new List<Vector3>();
        public readonly List<Vector3> roadPoints = new List<Vector3>();
        public readonly List<Vector3> hideoutPoints = new List<Vector3>();
        public readonly List<Vector3> bankPoints = new List<Vector3>();
        public readonly List<Vector4> carSpots = new List<Vector4>(); // xyz + yaw
        public readonly List<Atm> atms = new List<Atm>();
        public readonly List<Vector3> dealers = new List<Vector3>();
        public readonly List<Store> stores = new List<Store>();
        int storeBudget, genericBlocks;
        public readonly List<MiningRig> rigs = new List<MiningRig>();
        public readonly List<Turret> turrets = new List<Turret>();
        public VaultDoor vaultDoor;
        public StashServer stash;

        System.Random rng;
        Material wallMat, sidewalkMat;

        static readonly string[] BankPlan =
        {
            "##############",
            "#G.G.G..G.G.G#",
            "#............#",
            "#.G.G....G.G.#",
            "######VV######",
            "#T..........T#",
            "#............#",
            "#..cc....cc..#",
            "#............#",
            "#....pccp....#",
            "#............#",
            "#............D",
            "#............D",
            "######DD######",
        };

        static readonly string[] StationPlan =
        {
            "#####DDDD#####",
            "#.s.s.s.s.s.s#",
            "#............#",
            "#..cc....cc..#",
            "#............D",
            "#............D",
            "#............#",
            "#............#",
            "####D####....#",
            "#.....#......#",
            "#.J.J.#..cc..#",
            "#.....#......#",
            "#.J.J.#.S..S.#",
            "##############",
        };

        static readonly string[] HideoutPlan =
        {
            "##############",
            "#M.M.M.M.M..X#",
            "#............#",
            "#M.M.M.M....S#",
            "#............#",
            "#..cc....T...#",
            "#............#",
            "D............#",
            "D....cc......#",
            "#............#",
            "#T...........#",
            "#............#",
            "#.s.s.s.s.s.s#",
            "#####DDDD#####",
        };

        // ------------------------------------------------------------------ grid helpers

        public Vector3 CellCenter(int x, int z)
        {
            return new Vector3((x + 0.5f) * Cell - Half, 0, (z + 0.5f) * Cell - Half);
        }

        public void ToCell(Vector3 p, out int x, out int z)
        {
            x = Mathf.FloorToInt((p.x + Half) / Cell);
            z = Mathf.FloorToInt((p.z + Half) / Cell);
        }

        public bool IsBlocked(int x, int z)
        {
            return x < 0 || z < 0 || x >= N || z >= N || blocked[x, z];
        }

        public bool IsBlockedAt(Vector3 p)
        {
            int x, z;
            ToCell(p, out x, out z);
            return IsBlocked(x, z);
        }

        /// <summary>True when a character-wide corridor between a and b crosses no blocked cell.</summary>
        public bool LineClear(Vector3 a, Vector3 b)
        {
            Vector3 d = b - a;
            d.y = 0;
            float len = d.magnitude;
            if (len < 0.01f) return true;
            Vector3 dir = d / len;
            Vector3 side = new Vector3(-dir.z, 0, dir.x) * 0.5f;
            for (float t = 0; t <= len; t += 0.5f)
            {
                Vector3 p = a + dir * t;
                if (IsBlockedAt(p) || IsBlockedAt(p + side) || IsBlockedAt(p - side)) return false;
            }
            return !IsBlockedAt(b);
        }

        public Vector3 RandomRoadPoint()
        {
            Vector3 p = roadPoints[Random.Range(0, roadPoints.Count)];
            return p + new Vector3(Random.Range(-3f, 3f), 0, Random.Range(-3f, 3f));
        }

        public static bool InBounds(Vector3 p)
        {
            return Mathf.Abs(p.x) < Half - 1 && Mathf.Abs(p.z) < Half - 1;
        }

        // ------------------------------------------------------------------ construction

        public void Build(int seed)
        {
            I = this;
            rng = new System.Random(seed);
            Transform root = transform;
            float size = N * Cell;
            wallMat = Art.Lit(new Color(0.55f, 0.56f, 0.6f));
            sidewalkMat = Art.Lit(new Color(0.42f, 0.43f, 0.46f));

            // Ground (the asphalt is the road surface) and the city wall.
            Art.Box(root, new Vector3(0, -0.5f, 0), new Vector3(size + 80, 1, size + 80), Mats.Tiled("asphalt", (size + 80) / 3f, (size + 80) / 3f));
            var cityWall = Art.Lit(new Color(0.2f, 0.21f, 0.25f));
            Art.Box(root, new Vector3(0, 5, Half + 1), new Vector3(size + 4, 10, 2), cityWall);
            Art.Box(root, new Vector3(0, 5, -Half - 1), new Vector3(size + 4, 10, 2), cityWall);
            Art.Box(root, new Vector3(Half + 1, 5, 0), new Vector3(2, 10, size + 4), cityWall);
            Art.Box(root, new Vector3(-Half - 1, 5, 0), new Vector3(2, 10, size + 4), cityWall);

            // Lane markings and road waypoints.
            var mark = Art.Lit(new Color(0.8f, 0.8f, 0.65f));
            for (int i = 0; i <= Blocks; i++)
            {
                float c = (i * Period + RoadN / 2) * Cell - Half;
                for (float t = -Half + 4; t < Half; t += 8)
                {
                    Art.Box(root, new Vector3(c, 0.01f, t), new Vector3(0.25f, 0.02f, 3), mark, false);
                    Art.Box(root, new Vector3(t, 0.01f, c), new Vector3(3, 0.02f, 0.25f), mark, false);
                }
                for (int j = 0; j <= Blocks; j++)
                {
                    float c2 = (j * Period + RoadN / 2) * Cell - Half;
                    roadPoints.Add(new Vector3(c, 0, c2));
                    if (j < Blocks)
                    {
                        float mid = c2 + Period * Cell / 2f;
                        roadPoints.Add(new Vector3(c, 0, mid));
                        roadPoints.Add(new Vector3(mid, 0, c));
                    }
                }
            }

            for (int bx = 0; bx < Blocks; bx++)
                for (int bz = 0; bz < Blocks; bz++)
                {
                    int ox = RoadN + bx * Period, oz = RoadN + bz * Period;
                    Vector3 c = new Vector3((ox + BlockN / 2f) * Cell - Half, 0, (oz + BlockN / 2f) * Cell - Half);
                    Art.Box(root, c + Vector3.up * 0.05f, new Vector3(BlockN * Cell, 0.1f, BlockN * Cell), Mats.Tiled("paving", BlockN * Cell / 2f, BlockN * Cell / 2f));
                    BuildLamps(ox, oz);

                    if (bx == 2 && bz == 2) BuildBank(ox + 2, oz + 2, c);
                    else if (bx == 0 && bz == 0) BuildStation(ox + 2, oz + 2, c);
                    else if (bx == 4 && bz == 4) BuildHideout(ox + 2, oz + 2, c);
                    else if ((bx == 1 && bz == 3) || (bx == 3 && bz == 1)) BuildPark(ox + 2, oz + 2, c);
                    else
                    {
                        BuildGenericBlock(ox + 2, oz + 2);
                        if ((bx + bz) % 2 == 1) PlaceAtm(ox + 1, oz + 1, 225f);
                        else
                        {
                            if (bx == bz || bx + bz == Blocks - 1)
                            {
                                // Arms dealer kiosk on the south-east corner, counter facing the street.
                                int dx = ox + BlockN - 2, dz = oz + 1;
                                blocked[dx, dz] = true;
                                Vector3 dp = CellCenter(dx, dz) + Vector3.up * 0.1f;
                                ShopTerminal.Create(transform, dp, 180f, "Arms dealer");
                                dealers.Add(dp);
                            }
                            // A parking spot on the street east of this block.
                            float roadX = ((bx + 1) * Period + 1) * Cell - Half + 0.4f;
                            carSpots.Add(new Vector4(roadX, 0.2f, c.z + rng.Next(-8, 8), 0));
                        }
                    }
                }

            // Two patrol-car bays outside the station.
            carSpots.Add(new Vector4(stationCenter.x - 6, 0.2f, stationCenter.z + 21.5f, 90));
            carSpots.Add(new Vector4(stationCenter.x + 6, 0.2f, stationCenter.z + 21.5f, 90));

            BuildClouds();
            BuildMapTexture();
        }

        /// <summary>Low-poly clouds drifting high over the city.</summary>
        void BuildClouds()
        {
            if (!Kit.Has("Cloud_1")) return;
            for (int i = 0; i < 26; i++)
            {
                string cloud = "Cloud_" + (1 + rng.Next(3));
                Vector3 p = new Vector3((float)(rng.NextDouble() * 2 - 1) * 300f, 95f + (float)rng.NextDouble() * 70f, (float)(rng.NextDouble() * 2 - 1) * 300f);
                var t = Kit.Spawn(cloud, transform, p, rng.Next(360), Kit.Natural(cloud) * (9f + (float)rng.NextDouble() * 12f));
                foreach (var r in t.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                t.gameObject.AddComponent<Drift>().velocity = new Vector3(1.6f + (float)rng.NextDouble() * 1.4f, 0, 0.5f);
            }
        }

        void BuildLamps(int ox, int oz)
        {
            if (Kit.Has("Prop_Streetlight"))
            {
                float lampScale = Kit.ScaleToFit("Prop_Streetlight", 1, 6.85f);
                bool lights = Kit.Has("Prop_TrafficLight");
                float lightScale = lights ? Kit.ScaleToFit("Prop_TrafficLight", 1, 4.4f) : 1f;
                for (int i = 0; i < 4; i++)
                {
                    int x = (i & 1) == 0 ? ox : ox + BlockN - 1, z = (i & 2) == 0 ? oz : oz + BlockN - 1;
                    float sx = (i & 1) == 0 ? -1f : 1f, sz = (i & 2) == 0 ? -1f : 1f;
                    Vector3 p = CellCenter(x, z) + Vector3.up * 0.1f;
                    // The lamp arm reaches out over the junction.
                    Kit.Spawn("Prop_Streetlight", transform, p + new Vector3(sx * 0.45f, 0, sz * 0.45f), Mathf.Atan2(sx, sz) * Mathf.Rad2Deg, lampScale);
                    if (lights && (i == 0 || i == 3))
                        Kit.Spawn("Prop_TrafficLight", transform, p + new Vector3(sx * 0.4f, 0, -sz * 0.7f), i == 0 ? 180f : 0f, lightScale);
                }
                // Street furniture on the pavement (decoration only: no colliders, bots walk through).
                Vector3 bc = new Vector3((ox + BlockN / 2f) * Cell - Half, 0.1f, (oz + BlockN / 2f) * Cell - Half);
                float edge = BlockN * Cell / 2f - 1.5f;
                if (Kit.Has("Prop_Bench"))
                {
                    float bs = Kit.ScaleToFit("Prop_Bench", 0, 1.8f);
                    Kit.Spawn("Prop_Bench", transform, bc + new Vector3(-4f, 0, -edge), 180f, bs);
                    Kit.Spawn("Prop_Bench", transform, bc + new Vector3(4f, 0, edge), 0f, bs);
                }
                if (Kit.Has("Prop_Bin"))
                {
                    float bs = Kit.ScaleToFit("Prop_Bin", 1, 0.92f);
                    Kit.Spawn("Prop_Bin", transform, bc + new Vector3(-2.3f, 0, -edge - 0.1f), 0, bs);
                    Kit.Spawn("Prop_Bin", transform, bc + new Vector3(-edge - 0.1f, 0, 5f), 0, bs);
                }
                if (Kit.Has("Prop_Hydrant"))
                    Kit.Spawn("Prop_Hydrant", transform, bc + new Vector3(edge + 0.2f, 0, -6f), 90f, Kit.ScaleToFit("Prop_Hydrant", 1, 0.76f));
                return;
            }
            var pole = Art.Lit(new Color(0.15f, 0.15f, 0.17f));
            var bulb = Art.Unlit(new Color(1f, 0.93f, 0.7f));
            int[] cx = { ox, ox + BlockN - 1 };
            foreach (int x in cx)
                foreach (int z in new[] { oz, oz + BlockN - 1 })
                {
                    Vector3 p = CellCenter(x, z);
                    Art.Cyl(transform, p + Vector3.up * 3f, new Vector3(0.15f, 3f, 0.15f), pole);
                    Art.Ball(transform, p + Vector3.up * 6.1f, Vector3.one * 0.55f, bulb);
                }
        }

        void PlaceAtm(int x, int z, float yaw)
        {
            blocked[x, z] = true;
            atms.Add(Atm.Create(transform, CellCenter(x, z) + Vector3.up * 0.1f, yaw, atms.Count + 1));
        }

        void BuildGenericBlock(int ox, int oz)
        {
            storeBudget = genericBlocks++ % 2 == 0 ? 1 : 0;        // every other block gets a shop to rob
            int mode = rng.Next(5);
            if (mode == 0) Building(ox, oz, 14, 14, rng.Next(34, 60));
            else if (mode == 1)
            {
                Building(ox, oz, 14, 6, rng.Next(14, 34));
                Building(ox, oz + 8, 14, 6, rng.Next(14, 34));
            }
            else if (mode == 2)
            {
                Building(ox, oz, 6, 14, rng.Next(14, 34));
                Building(ox + 8, oz, 6, 14, rng.Next(14, 34));
            }
            else
            {
                for (int i = 0; i < 2; i++)
                    for (int j = 0; j < 2; j++)
                        Building(ox + i * 8, oz + j * 8, 6, 6, rng.Next(8, 30));
            }
        }

        // Mid-rise blocks appear more often than the two tall ones.
        static readonly string[] KitBuildings = { "Bld_1", "Bld_2", "Bld_3", "Bld_4", "Bld_5", "Bld_6", "Bld_7", "Bld_8", "Bld_1", "Bld_5", "Bld_2", "Bld_3" };

        /// <summary>Fills a lot with imported town houses, each on a 12 m plot with its front door toward a street.</summary>
        void KitLots(int cx, int cz, int w, int d)
        {
            for (int ox = 0; ox < w; ox += 8)
                for (int oz = 0; oz < d; oz += 8)
                {
                    int x0 = cx + ox, z0 = cz + oz;
                    for (int x = x0; x < x0 + 6; x++)
                        for (int z = z0; z < z0 + 6; z++)
                            blocked[x, z] = true;
                    Vector3 c = new Vector3((x0 + 3) * Cell - Half, 0.1f, (z0 + 3) * Cell - Half);

                    // Face away from the middle of the block, toward whichever street is nearer.
                    int bx = (x0 - RoadN) / Period, bz = (z0 - RoadN) / Period;
                    float dx = x0 + 3 - (RoadN + bx * Period + BlockN / 2f), dz = z0 + 3 - (RoadN + bz * Period + BlockN / 2f);
                    bool alongX = Mathf.Abs(dx) > Mathf.Abs(dz) || (Mathf.Abs(dx) == Mathf.Abs(dz) && rng.Next(2) == 0);
                    float yaw = alongX ? (dx > 0 ? 90f : 270f) : (dz > 0 ? 0f : 180f);

                    if (storeBudget > 0 && Kit.Has(Store.Kits[stores.Count % 3]))
                    {
                        storeBudget--;
                        PlaceStore(x0, z0, c, yaw);
                        continue;
                    }
                    string name = KitBuildings[rng.Next(KitBuildings.Length)];
                    if (!Kit.Has(name)) name = "Bld_1";
                    Vector3 size = Kit.Measure(name).size;
                    float fx = alongX ? size.z : size.x, fz = alongX ? size.x : size.z;
                    float scale = Mathf.Min(11.7f / fx, 11.7f / fz);
                    Kit.Spawn(name, transform, c, yaw, scale);
                    var solid = Art.Empty("Solid", transform, c);
                    Art.Collider(solid, new Vector3(0, size.y * scale / 2f, 0), new Vector3(fx * scale, size.y * scale, fz * scale));
                }
        }

        /// <summary>A walk-in shop on a 12 m plot. Its outer 2 m strip (walls, shelves) and the counter are blocked for navigation; the doorway and floor are open.</summary>
        void PlaceStore(int x0, int z0, Vector3 c, float yaw)
        {
            float rad = yaw * Mathf.Deg2Rad;
            Vector2 f = new Vector2(Mathf.Round(Mathf.Sin(rad)), Mathf.Round(Mathf.Cos(rad))), r = new Vector2(f.y, -f.x);
            for (int i = 0; i < 6; i++)
                for (int j = 0; j < 6; j++)
                {
                    Vector2 l = new Vector2(i - 2.5f, j - 2.5f);
                    float sx = Vector2.Dot(l, r), sz = Vector2.Dot(l, f);
                    bool ring = Mathf.Max(Mathf.Abs(sx), Mathf.Abs(sz)) > 2f;
                    bool door = sz > 2f && Mathf.Abs(sx) < 1f;
                    bool counter = Mathf.Abs(sz + 1.5f) < 0.1f && Mathf.Abs(sx) < 1f;
                    blocked[x0 + i, z0 + j] = (ring && !door) || counter;
                }
            stores.Add(Store.Create(transform, c, yaw, stores.Count % 3));
        }

        void Building(int cx, int cz, int w, int d, float h)
        {
            if (Kit.Has("Bld_1")) { KitLots(cx, cz, w, d); return; }
            for (int x = cx; x < cx + w; x++)
                for (int z = cz; z < cz + d; z++)
                    blocked[x, z] = true;
            float ww = w * Cell, dd = d * Cell;
            Vector3 c = new Vector3((cx + w / 2f) * Cell - Half, 0.1f, (cz + d / 2f) * Cell - Half);
            float v = 0.55f + (float)rng.NextDouble() * 0.4f;
            Color tint = new Color(v, v * (0.92f + (float)rng.NextDouble() * 0.1f), v * (0.9f + (float)rng.NextDouble() * 0.2f));
            Art.Box(transform, c + Vector3.up * (h / 2f), new Vector3(ww, h, dd), Art.Facade(tint, Mathf.Max(ww, dd) / 8f, h / 8f));
            var roofMat = Art.Lit(new Color(0.2f, 0.2f, 0.23f));
            Art.Box(transform, c + Vector3.up * (h + 0.3f), new Vector3(ww + 0.6f, 0.6f, dd + 0.6f), roofMat, false);
            Models.Tower(transform, c, ww, dd, h, rng);
            if (rng.Next(3) == 0)
            {
                // Neon band around the podium level.
                Color[] neon = { new Color(1f, 0.2f, 0.7f), new Color(0.2f, 0.9f, 1f), new Color(1f, 0.75f, 0.1f), new Color(0.5f, 1f, 0.3f) };
                Art.Box(transform, c + Vector3.up * 4.2f, new Vector3(ww + 0.12f, 0.35f, dd + 0.12f), Art.Unlit(neon[rng.Next(neon.Length)]), false);
            }
        }

        void BuildPark(int ox, int oz, Vector3 center)
        {
            Art.Box(transform, center + Vector3.up * 0.11f, new Vector3(28, 0.04f, 28), Mats.Tiled("grass", 7f, 7f), false);
            var trunk = Art.Lit(new Color(0.35f, 0.24f, 0.14f));
            var leaf = Art.Lit(new Color(0.16f, 0.5f, 0.2f));
            for (int i = 0; i < 9; i++)
            {
                int x = ox + rng.Next(0, 14), z = oz + rng.Next(0, 14);
                if (Mathf.Abs(x - (ox + 7)) < 3 && Mathf.Abs(z - (oz + 7)) < 3) continue;
                if (blocked[x, z]) continue;
                blocked[x, z] = true;
                Vector3 p = CellCenter(x, z);
                if (Kit.Has("Tree_1"))
                {
                    string tree = "Tree_" + (1 + rng.Next(3));
                    Kit.Spawn(tree, transform, p + Vector3.up * 0.1f, rng.Next(360), Kit.Natural(tree) * (0.85f + (float)rng.NextDouble() * 0.45f));
                    Art.Collider(Art.Empty("Trunk", transform, p), new Vector3(0, 1.2f, 0), new Vector3(0.5f, 2.4f, 0.5f));
                    continue;
                }
                Art.Cyl(transform, p + Vector3.up * 1.6f, new Vector3(0.45f, 1.6f, 0.45f), trunk, true);
                float s = 3f + (float)rng.NextDouble() * 1.5f;
                Art.Ball(transform, p + Vector3.up * 4.2f, new Vector3(s, s, s), leaf);
            }
            // SPC coin monument.
            for (int x = ox + 6; x < ox + 8; x++)
                for (int z = oz + 6; z < oz + 8; z++)
                    blocked[x, z] = true;
            Art.Box(transform, center + Vector3.up * 0.7f, new Vector3(3.6f, 1.2f, 3.6f), wallMat);
            var coin = Art.Cyl(transform, center + Vector3.up * 3.6f, new Vector3(4f, 0.25f, 4f), Art.Lit(World.CoinColor));
            coin.transform.localRotation = Quaternion.Euler(90, 30, 0);
            coin.AddComponent<Spinner>().speed = new Vector3(0, 0, 40);
        }

        /// <summary>Raises walls from an ASCII floor plan and reports every special cell.</summary>
        void BuildPlan(string[] plan, int ox, int oz, Vector3 center, float h, string wall, System.Action<char, int, int, Vector3> special)
        {
            int rows = plan.Length, cols = plan[0].Length;
            Art.BoxUV(transform, center + Vector3.up * 0.11f, new Vector3(cols * Cell, 0.04f, rows * Cell), "floor_concrete", false);
            Art.BoxUV(transform, center + Vector3.up * (h + 0.3f), new Vector3(cols * Cell + 0.6f, 0.4f, rows * Cell + 0.6f), "roof");
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                {
                    char ch = plan[r][c];
                    int x = ox + c, z = oz + (rows - 1 - r);
                    Vector3 p = CellCenter(x, z) + Vector3.up * 0.1f;
                    if (ch == '#')
                    {
                        blocked[x, z] = true;
                        Art.BoxUV(transform, p + Vector3.up * (h / 2f), new Vector3(0.5f, h, 0.5f), wall);
                        // Arms reach to the cell edge wherever the wall continues.
                        if (Joins(plan, r, c - 1)) Art.BoxUV(transform, p + new Vector3(-Cell / 4f - 0.125f, h / 2f, 0), new Vector3(Cell / 2f - 0.25f, h, 0.5f), wall);
                        if (Joins(plan, r, c + 1)) Art.BoxUV(transform, p + new Vector3(Cell / 4f + 0.125f, h / 2f, 0), new Vector3(Cell / 2f - 0.25f, h, 0.5f), wall);
                        if (Joins(plan, r - 1, c)) Art.BoxUV(transform, p + new Vector3(0, h / 2f, Cell / 4f + 0.125f), new Vector3(0.5f, h, Cell / 2f - 0.25f), wall);
                        if (Joins(plan, r + 1, c)) Art.BoxUV(transform, p + new Vector3(0, h / 2f, -Cell / 4f - 0.125f), new Vector3(0.5f, h, Cell / 2f - 0.25f), wall);
                    }
                    else if (ch == 'c')
                    {
                        blocked[x, z] = true;
                        Art.BoxUV(transform, p + Vector3.up * 0.6f, new Vector3(Cell, 1.2f, Cell * 0.9f), "crate_wood");
                    }
                    else if (ch == 'p')
                    {
                        blocked[x, z] = true;
                        Art.BoxUV(transform, p + Vector3.up * (h / 2f), new Vector3(1.2f, h, 1.2f), wall);
                    }
                    else if (ch != '.' && ch != 'D')
                    {
                        special(ch, x, z, p);
                    }
                }
        }

        static bool Joins(string[] plan, int r, int c)
        {
            if (r < 0 || c < 0 || r >= plan.Length || c >= plan[0].Length) return false;
            char ch = plan[r][c];
            return ch == '#' || ch == 'D' || ch == 'V';
        }

        /// <summary>Coloured band around a landmark's roof line: the only team colour on the building.</summary>
        void Fascia(Vector3 center, float h, Color col)
        {
            var m = Art.Lit(col);
            const float e = 14.45f;
            Art.Box(transform, center + new Vector3(0, h + 0.3f, e), new Vector3(29.2f, 0.7f, 0.3f), m, false);
            Art.Box(transform, center + new Vector3(0, h + 0.3f, -e), new Vector3(29.2f, 0.7f, 0.3f), m, false);
            Art.Box(transform, center + new Vector3(e, h + 0.3f, 0), new Vector3(0.3f, 0.7f, 29.2f), m, false);
            Art.Box(transform, center + new Vector3(-e, h + 0.3f, 0), new Vector3(0.3f, 0.7f, 29.2f), m, false);
        }

        /// <summary>Landmarks are labelled on the HUD and minimap, so no light pillar is drawn any more.</summary>
        void Beacon(Vector3 center, float h, Color col)
        {
        }


        void BuildBank(int ox, int oz, Vector3 center)
        {
            bankCenter = center;
            const float h = 5f;
            var vaultCells = new List<Vector2Int>();
            Vector3 vaultPos = Vector3.zero;
            BuildPlan(BankPlan, ox, oz, center, h, "wall_stone", (ch, x, z, p) =>
            {
                if (ch == 'G')
                {
                    Art.Box(transform, p + Vector3.up * 0.4f, new Vector3(0.8f, 0.8f, 0.8f), Art.Lit(new Color(0.2f, 0.2f, 0.22f)), false);
                    lootSpots.Add(p + Vector3.up * 1.15f);
                }
                else if (ch == 'V')
                {
                    blocked[x, z] = true;
                    vaultCells.Add(new Vector2Int(x, z));
                    vaultPos += p;
                }
                else if (ch == 'T')
                {
                    blocked[x, z] = true;
                    turrets.Add(Turret.Create(transform, p, Team.Cops, "Vault turret"));
                }
            });
            vaultPos /= Mathf.Max(1, vaultCells.Count);
            vaultDoor = VaultDoor.Create(transform, vaultPos, h, vaultCells);
            for (int i = 0; i < 6; i++)
                bankPoints.Add(center + new Vector3(-8 + i * 3.2f, 0, -6 + (i % 2) * 4));
            // Gold trim so the vault reads as the landmark it is.
            Fascia(center, h, new Color(0.8f, 0.64f, 0.2f));
            Beacon(center, h, World.CoinColor);
        }

        void BuildStation(int ox, int oz, Vector3 center)
        {
            stationCenter = center;
            const float h = 4.6f;
            BuildPlan(StationPlan, ox, oz, center, h, "wall_brick_brown", (ch, x, z, p) =>
            {
                if (ch == 's') copSpawns.Add(p);
                else if (ch == 'J') jailSpawns.Add(p);
                else if (ch == 'S')
                {
                    blocked[x, z] = true;
                    ShopTerminal.Create(transform, p, 0f, "Police armory");
                }
            });
            Fascia(center, h, new Color(0.2f, 0.36f, 0.66f));
            Beacon(center, h, World.CopColor);
        }

        void BuildHideout(int ox, int oz, Vector3 center)
        {
            hideoutCenter = center;
            const float h = 6f;
            BuildPlan(HideoutPlan, ox, oz, center, h, "wall_metal_sheet", (ch, x, z, p) =>
            {
                if (ch == 's') robberSpawns.Add(p);
                else if (ch == 'M')
                {
                    blocked[x, z] = true;
                    rigs.Add(MiningRig.Create(transform, p, rigs.Count + 1));
                }
                else if (ch == 'X')
                {
                    blocked[x, z] = true;
                    stash = StashServer.Create(transform, p);
                    depositPoint = p + new Vector3(-Cell, 0, -Cell);
                }
                else if (ch == 'S')
                {
                    blocked[x, z] = true;
                    ShopTerminal.Create(transform, p, 270f, "Dark-web dealer");
                }
                else if (ch == 'T')
                {
                    blocked[x, z] = true;
                    turrets.Add(Turret.Create(transform, p, Team.Robbers, "Hideout turret"));
                }
            });
            for (int i = 0; i < 6; i++)
                hideoutPoints.Add(center + new Vector3(-7 + i * 2.8f, 0, -2 + (i % 3) * 3));
            Fascia(center, h, new Color(0.62f, 0.25f, 0.2f));
            Beacon(center, h, World.RobberColor);
        }

        void BuildMapTexture()
        {
            mapTex = new Texture2D(N, N, TextureFormat.RGBA32, false);
            mapTex.filterMode = FilterMode.Point;
            mapTex.wrapMode = TextureWrapMode.Clamp;
            var px = new Color[N * N];
            for (int z = 0; z < N; z++)
                for (int x = 0; x < N; x++)
                {
                    bool road = (x % Period) < RoadN || (z % Period) < RoadN;
                    Color c = road ? new Color(0.2f, 0.21f, 0.24f) : new Color(0.3f, 0.31f, 0.35f);
                    if (blocked[x, z]) c = new Color(0.09f, 0.1f, 0.13f);
                    Color tint;
                    if (BlockTint(x, z, out tint)) c = Color.Lerp(c, tint, blocked[x, z] ? 0.75f : 0.3f);
                    px[z * N + x] = c;
                }
            mapTex.SetPixels(px);
            mapTex.Apply();
        }

        bool BlockTint(int x, int z, out Color tint)
        {
            tint = Color.white;
            if ((x % Period) < RoadN || (z % Period) < RoadN) return false;
            int bx = x / Period, bz = z / Period;
            if (bx == 2 && bz == 2) { tint = World.CoinColor; return true; }
            if (bx == 0 && bz == 0) { tint = World.CopColor; return true; }
            if (bx == 4 && bz == 4) { tint = World.RobberColor; return true; }
            if ((bx == 1 && bz == 3) || (bx == 3 && bz == 1)) { tint = new Color(0.2f, 0.6f, 0.25f); return true; }
            return false;
        }
    }

    /// <summary>Constant rotation for fans, coins and beacons.</summary>
    public class Spinner : MonoBehaviour
    {
        public Vector3 speed;
        void Update() { transform.Rotate(speed * Time.deltaTime, Space.Self); }
    }
}
