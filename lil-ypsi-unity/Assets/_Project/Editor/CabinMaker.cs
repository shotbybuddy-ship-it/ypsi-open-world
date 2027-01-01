using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LilYpsi.EditorTools
{
    /// <summary>
    /// Room for the legs of a driver. In the model of the sedan the floor is as high as the windows, so nobody fits on its
    /// seats. This opens that floor in front, puts a deeper one under it, and lowers the front seats and the steering wheel.
    /// From outside the car stays the same.
    /// </summary>
    static class CabinMaker
    {
        // Metres from the middle of the car. The opening stops under the dashboard, the floor goes on to the pedals.
        const float Side = 0.72f, Back = -0.49f, OpenTo = 0.45f, Front = 0.74f, Floor = -0.13f, Rim = 0.44f;
        const float CushionDown = 0.50f, SeatsBack = 0.06f, BackFrom = 0.04f, BackTo = 0.67f, Recline = 0.20f;
        static readonly Vector3 WheelMoves = new(0f, -0.17f, 0.04f);

        public static void Open(Mesh inside, Mesh paint)
        {
            var slab = new HashSet<int>();
            Move(inside, slab);
            Move(paint, null);
            Cut(inside, slab.Contains);
            Cut(paint, _ => true);
            Tub(inside, slab.First());
        }

        // The seats and the wheel are loose pieces. Each is found by where it is.
        static void Move(Mesh mesh, HashSet<int> slab)
        {
            Vector3[] at = mesh.vertices;
            foreach (int[] piece in Pieces(at, mesh.triangles))
            {
                Vector3 low = piece.Select(i => at[i]).Aggregate(Vector3.Min), high = piece.Select(i => at[i]).Aggregate(Vector3.Max), size = high - low, middle = (low + high) / 2f;
                Func<Vector3, Vector3> to = null;
                bool seat = Mathf.Abs(size.x - 0.55f) < 0.03f && Mathf.Abs(Mathf.Abs(middle.x) - 0.345f) < 0.03f && low.z > -0.32f && high.z < 0.3f;
                if (seat && high.y < 0.6f) to = p => p + new Vector3(0f, -CushionDown, -SeatsBack);
                else if (seat)
                    to = p =>
                    {
                        float y = Mathf.Lerp(BackFrom, BackTo, Mathf.InverseLerp(low.y, high.y, p.y));
                        return new Vector3(p.x, y, p.z - SeatsBack - (y - BackFrom) * Recline);
                    };
                else if (size.x < 0.4f && middle.x is > -0.45f and < -0.28f && low.y > 0.48f && high.y < 0.86f && low.z > 0f && high.z < 0.43f) to = p => p + WheelMoves;
                else if (slab != null && size.y < 0.08f && size.x > 1.4f && low.y > 0.36f && high.y < 0.46f) slab.UnionWith(piece);
                if (to != null) foreach (int i in piece) at[i] = to(at[i]);
            }
            mesh.vertices = at;
        }

        static IEnumerable<int[]> Pieces(Vector3[] at, int[] t)
        {
            var spots = new Dictionary<Vector3Int, int>();
            int[] spot = at.Select(p => { var key = Vector3Int.RoundToInt(p * 2000f); return spots.TryGetValue(key, out int n) ? n : spots[key] = spots.Count; }).ToArray();
            int[] parent = Enumerable.Range(0, spots.Count).ToArray();
            int Top(int i) { while (parent[i] != i) i = parent[i] = parent[parent[i]]; return i; }
            for (int i = 0; i < t.Length; i += 3) foreach (int j in new[] { 1, 2 }) parent[Top(spot[t[i + j]])] = Top(spot[t[i]]);
            return Enumerable.Range(0, at.Length).GroupBy(i => Top(spot[i])).Select(g => g.ToArray()).ToArray();
        }

        struct Corner
        {
            public Vector3 at, normal;
            public Vector2 uv;
            public static Corner Mix(Corner a, Corner b, float t) => new() { at = Vector3.Lerp(a.at, b.at, t), normal = Vector3.Slerp(a.normal, b.normal, t), uv = Vector2.Lerp(a.uv, b.uv, t) };
        }

        // Cuts the opening out of everything flat at the height of the old floor.
        static void Cut(Mesh mesh, Func<int, bool> may)
        {
            var (at, normal, uv) = (mesh.vertices.ToList(), mesh.normals.ToList(), mesh.uv.ToList());
            var left = new List<int>();
            int[] t = mesh.triangles;
            for (int i = 0; i < t.Length; i += 3)
            {
                int[] three = { t[i], t[i + 1], t[i + 2] };
                Vector3 up = Vector3.Cross(at[three[1]] - at[three[0]], at[three[2]] - at[three[0]]).normalized;
                if (!three.All(k => may(k) && at[k].y is > 0.36f and < 0.47f) || Mathf.Abs(up.y) < 0.7f) { left.AddRange(three); continue; }
                List<Corner> rest = three.Select(k => new Corner { at = at[k], normal = normal[k], uv = uv[k] }).ToList();
                // Off with what is outside each of the four edges. What is left over in the end was the opening.
                foreach (Func<Vector3, float> beyond in new Func<Vector3, float>[] { p => p.x - Side, p => -Side - p.x, p => p.z - OpenTo, p => Back - p.z })
                {
                    Keep(Half(rest, beyond, true));
                    rest = Half(rest, beyond, false);
                }
                void Keep(List<Corner> shape)
                {
                    if (shape.Count < 3) return;
                    int first = at.Count;
                    foreach (Corner c in shape) { at.Add(c.at); normal.Add(c.normal); uv.Add(c.uv); }
                    for (int k = 2; k < shape.Count; k++) left.AddRange(new[] { first, first + k - 1, first + k });
                }
            }
            mesh.SetVertices(at);
            mesh.SetNormals(normal);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(left, 0);
            mesh.RecalculateBounds();
        }

        static List<Corner> Half(List<Corner> shape, Func<Vector3, float> beyond, bool outside)
        {
            var half = new List<Corner>();
            for (int i = 0; i < shape.Count; i++)
            {
                Corner a = shape[i], b = shape[(i + 1) % shape.Count];
                float da = beyond(a.at), db = beyond(b.at);
                if (da > 0f == outside) half.Add(a);
                if (da > 0f != db > 0f) half.Add(Corner.Mix(a, b, da / (da - db)));
            }
            return half;
        }

        // The new floor and its four walls, in the colour of the old floor.
        static void Tub(Mesh mesh, int like)
        {
            var (at, normal, uv, t) = (mesh.vertices.ToList(), mesh.normals.ToList(), mesh.uv.ToList(), mesh.triangles.ToList());
            Vector2 colour = uv[like];
            void Wall(Vector3 corner, Vector3 a, Vector3 b, Vector3 way)
            {
                int first = at.Count;
                foreach (Vector2 k in new Vector2[] { new(0f, 0f), new(1f, 0f), new(1f, 1f), new(0f, 1f) })
                {
                    at.Add(corner + a * k.x + b * k.y);
                    normal.Add(way);
                    uv.Add(colour + k * 0.002f);
                }
                t.AddRange(Vector3.Dot(Vector3.Cross(a, b), way) > 0f ? new[] { first, first + 1, first + 2, first, first + 2, first + 3 } : new[] { first, first + 2, first + 1, first, first + 3, first + 2 });
            }
            Vector3 wide = Vector3.right * (Side * 2f), along = Vector3.forward * (Front - Back), high = Vector3.up * (Rim - Floor), low = new(-Side, Floor, Back);
            Wall(low, wide, along, Vector3.up);
            Wall(low, along, high, Vector3.right);
            Wall(low + wide, along, high, Vector3.left);
            Wall(low, wide, high, Vector3.forward);
            Wall(low + along, wide, high, Vector3.back);
            mesh.SetVertices(at);
            mesh.SetNormals(normal);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(t, 0);
            mesh.RecalculateBounds();
        }
    }
}
