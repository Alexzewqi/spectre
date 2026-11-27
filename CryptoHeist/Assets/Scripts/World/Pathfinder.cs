using System.Collections.Generic;
using UnityEngine;

namespace CryptoHeist
{
    /// <summary>A* over the city grid, followed by string-pulling so bots cut corners naturally.</summary>
    public static class Pathfinder
    {
        const int N = City.N;
        static readonly float[] g = new float[N * N];
        static readonly int[] parent = new int[N * N];
        static readonly int[] stamp = new int[N * N];   // == run: open, == -run: closed
        static int run;

        // Binary min-heap of (f, node). Stale entries are skipped when popped.
        static float[] heapF = new float[4096];
        static int[] heapN = new int[4096];
        static int heapCount;
        static readonly List<Vector3> raw = new List<Vector3>();

        static readonly int[] DX = { 1, -1, 0, 0, 1, 1, -1, -1 };
        static readonly int[] DZ = { 0, 0, 1, -1, 1, -1, 1, -1 };

        static void Push(float f, int n)
        {
            if (heapCount == heapF.Length)
            {
                System.Array.Resize(ref heapF, heapCount * 2);
                System.Array.Resize(ref heapN, heapCount * 2);
            }
            int i = heapCount++;
            while (i > 0)
            {
                int p = (i - 1) >> 1;
                if (heapF[p] <= f) break;
                heapF[i] = heapF[p]; heapN[i] = heapN[p];
                i = p;
            }
            heapF[i] = f; heapN[i] = n;
        }

        static int Pop()
        {
            int top = heapN[0];
            heapCount--;
            float f = heapF[heapCount];
            int n = heapN[heapCount];
            int i = 0;
            while (true)
            {
                int c = i * 2 + 1;
                if (c >= heapCount) break;
                if (c + 1 < heapCount && heapF[c + 1] < heapF[c]) c++;
                if (heapF[c] >= f) break;
                heapF[i] = heapF[c]; heapN[i] = heapN[c];
                i = c;
            }
            heapF[i] = f; heapN[i] = n;
            return top;
        }

        /// <summary>Closest walkable cell to (x,z), searching outward in rings.</summary>
        public static bool NearestFree(City city, ref int x, ref int z)
        {
            x = Mathf.Clamp(x, 0, N - 1);
            z = Mathf.Clamp(z, 0, N - 1);
            if (!city.blocked[x, z]) return true;
            for (int r = 1; r < 12; r++)
            {
                int bestX = -1, bestZ = -1, bestD = int.MaxValue;
                for (int dx = -r; dx <= r; dx++)
                    for (int dz = -r; dz <= r; dz++)
                    {
                        if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) != r) continue;
                        int nx = x + dx, nz = z + dz;
                        if (city.IsBlocked(nx, nz)) continue;
                        int d = dx * dx + dz * dz;
                        if (d < bestD) { bestD = d; bestX = nx; bestZ = nz; }
                    }
                if (bestX >= 0) { x = bestX; z = bestZ; return true; }
            }
            return false;
        }

        public static bool Find(Vector3 from, Vector3 to, List<Vector3> path)
        {
            path.Clear();
            var city = City.I;
            if (city == null) return false;
            int sx, sz, tx, tz;
            city.ToCell(from, out sx, out sz);
            city.ToCell(to, out tx, out tz);
            if (!NearestFree(city, ref sx, ref sz) || !NearestFree(city, ref tx, ref tz)) return false;

            run++;
            heapCount = 0;
            int start = sz * N + sx, goal = tz * N + tx;
            g[start] = 0;
            parent[start] = -1;
            stamp[start] = run;
            Push(0, start);
            bool found = false;

            while (heapCount > 0)
            {
                int cur = Pop();
                if (stamp[cur] == -run) continue;
                stamp[cur] = -run;
                if (cur == goal) { found = true; break; }
                int cx = cur % N, cz = cur / N;
                for (int k = 0; k < 8; k++)
                {
                    int nx = cx + DX[k], nz = cz + DZ[k];
                    if (nx < 0 || nz < 0 || nx >= N || nz >= N || city.blocked[nx, nz]) continue;
                    // No squeezing diagonally between two blocked cells.
                    if (k >= 4 && (city.blocked[cx + DX[k], cz] || city.blocked[cx, cz + DZ[k]])) continue;
                    int ni = nz * N + nx;
                    if (stamp[ni] == -run) continue;
                    float ng = g[cur] + (k >= 4 ? 1.4142f : 1f);
                    if (stamp[ni] == run && ng >= g[ni]) continue;
                    g[ni] = ng;
                    parent[ni] = cur;
                    stamp[ni] = run;
                    int hx = Mathf.Abs(nx - tx), hz = Mathf.Abs(nz - tz);
                    float h = Mathf.Max(hx, hz) + 0.4142f * Mathf.Min(hx, hz);
                    Push(ng + h, ni);
                }
            }
            if (!found) return false;

            raw.Clear();
            for (int n = goal; n != -1; n = parent[n])
                raw.Add(city.CellCenter(n % N, n / N));
            raw.Reverse();

            // String pulling: keep only the waypoints where the straight line breaks.
            int anchor = 0;
            while (anchor < raw.Count - 1)
            {
                int next = anchor + 1;
                for (int j = Mathf.Min(raw.Count - 1, anchor + 20); j > anchor + 1; j--)
                {
                    if (city.LineClear(raw[anchor], raw[j])) { next = j; break; }
                }
                path.Add(raw[next]);
                anchor = next;
            }
            if (path.Count == 0) path.Add(raw[raw.Count - 1]);
            return true;
        }
    }
}
