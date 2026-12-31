using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LilYpsi.EditorTools
{
    /// <summary>
    /// A bought-in car model (Assets/Models/Vehicles, CC0 by Grab3D) made to fit our car: the wheels go where our
    /// wheels are and the bumpers stay at our collision box, so nothing about driving changes. It is also cut
    /// into the parts the game needs: paint, inside, chrome, glass, lamps and wheels.
    /// </summary>
    class CarModel
    {
        const string Folder = "Assets/Models/Vehicles/";
        const float WheelZ = 1.35f, WheelY = -0.2f, Arch = 0.405f, TyreRadius = 0.346f, StraightTo = 1.72f;

        /// <summary>What we know of one file: its wheels and arches in metres, and how wide and high it should be here.</summary>
        internal class Source
        {
            public string file;
            public float frontWheel, backWheel, wheelHeight, wheelRadius, arch, wide = 1f, high = 1f;
            /// <summary>From the middle between the wheels to the bumpers in the file, and how long that may be here.</summary>
            public float frontEnd, backEnd, end;
            /// <summary>Is this colour of the picture car paint?</summary>
            public Func<Color, bool> isPaint;
        }

        public readonly List<(string name, List<Vector3> at, List<Vector3> normal, List<Vector2> uv, List<int> triangles)> parts = new();
        readonly Source source;
        readonly Texture2D picture;

        public CarModel(Source source)
        {
            this.source = source;
            string path = Folder + source.file + ".fbx";
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            if (!importer.isReadable || importer.materialImportMode != ModelImporterMaterialImportMode.None)
            {
                importer.isReadable = true;
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                (importer.importAnimation, importer.importCameras, importer.importLights) = (false, false, false);
                importer.animationType = ModelImporterAnimationType.None;
                importer.SaveAndReimport();
            }
            picture = Read(source.file + "_body_basecolor");
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            MeshFilter[] pieces = model.GetComponentsInChildren<MeshFilter>();
            // The front left wheel tells which way the car looks.
            MeshFilter left = pieces.Single(p => p.name.EndsWith("_wheel_fl"));
            Matrix4x4 ahead = Matrix4x4.Rotate(Quaternion.Euler(0f, Middle(left.sharedMesh.vertices.Select(v => left.transform.localToWorldMatrix.MultiplyPoint3x4(v)).ToArray()).z < 0f ? 180f : 0f, 0f));
            foreach (MeshFilter piece in pieces) Take(piece, ahead * piece.transform.localToWorldMatrix);
            Object.DestroyImmediate(picture);
        }

        /// <summary>A picture of the model as it was downloaded.</summary>
        public static Texture2D Read(string name)
        {
            var picture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            picture.LoadImage(File.ReadAllBytes(Folder + "Textures/" + name + ".png"));
            return picture;
        }

        void Take(MeshFilter piece, Matrix4x4 place)
        {
            Mesh mesh = piece.sharedMesh;
            string name = piece.name;
            Vector3[] at = mesh.vertices.Select(v => place.MultiplyPoint3x4(v)).ToArray(), normal = mesh.normals.Select(n => place.inverse.transpose.MultiplyVector(n).normalized).ToArray();
            Vector2[] uv = mesh.uv.Length > 0 ? mesh.uv : new Vector2[at.Length];
            bool wheel = name.Contains("_wheel_"), mirrored = place.determinant < 0f;
            if (wheel && !name.Contains("_wheel_fl")) return; // one wheel is enough, the others are the same or its mirror image
            if (wheel) at = at.Select(v => v - Middle(at)).Select(v => v * (TyreRadius / source.wheelRadius)).ToArray();
            else (at, normal) = (at.Select(Fit).ToArray(), at.Select((v, i) => FitNormal(v, normal[i])).ToArray());

            for (int sub = 0; sub < mesh.subMeshCount; sub++)
            {
                int[] t = mesh.GetTriangles(sub);
                if (mirrored) for (int i = 0; i < t.Length; i += 3) (t[i], t[i + 1]) = (t[i + 1], t[i]);
                if (wheel) Add(sub == 0 ? "Tyre" : "Rim" + sub, t);
                else if (name.EndsWith("_windows")) Add("Glass", t);
                else if (name.EndsWith("_lightbar")) Add("Bar" + sub, t);
                else foreach (var group in Sorted(at, uv, t)) Add(group.Key, group.SelectMany(i => new[] { t[i], t[i + 1], t[i + 2] }).ToArray());
            }

            void Add(string part, int[] t)
            {
                int k = parts.FindIndex(p => p.name == part);
                if (k < 0) { k = parts.Count; parts.Add((part, new(), new(), new(), new())); }
                var to = parts[k];
                var number = new Dictionary<int, int>();
                foreach (int i in t)
                {
                    if (!number.TryGetValue(i, out int n))
                    {
                        number[i] = n = to.at.Count;
                        to.at.Add(at[i]); to.normal.Add(normal[i]); to.uv.Add(uv[i]);
                    }
                    to.triangles.Add(n);
                }
            }
        }

        static Vector3 Middle(Vector3[] at)
        {
            Vector3 low = at.Aggregate(Vector3.Min), high = at.Aggregate(Vector3.Max);
            return (low + high) / 2f;
        }

        // ---- Making it fit ----

        float Stretch => 2f * WheelZ / (source.frontWheel - source.backWheel);

        // Wheels where ours are, a round opening for our tyres, and the ends pushed in to our length.
        Vector3 Fit(Vector3 p)
        {
            float z = (p.z - (source.frontWheel + source.backWheel) / 2f) * Stretch, y = (p.y - source.wheelHeight) * source.high + WheelY;
            var to = new Vector3(p.x * source.wide, y, z);
            float over = Mathf.Abs(z) - StraightTo;
            if (over > 0f)
            {
                float natural = (z > 0f ? source.frontEnd : source.backEnd) * Stretch - StraightTo;
                to.z = Mathf.Sign(z) * (StraightTo + over * Mathf.Min(1f, (source.end - StraightTo) / natural));
            }
            float side = Mathf.InverseLerp(0.35f, 0.55f, Mathf.Abs(p.x));
            if (side > 0f)
            {
                bool front = p.z > (source.frontWheel + source.backWheel) / 2f;
                var from = new Vector2(p.z - (front ? source.frontWheel : source.backWheel), p.y - source.wheelHeight);
                float r = from.magnitude, near = side * (1f - Mathf.SmoothStep(0f, 1f, (r - source.arch) / 0.24f));
                if (near > 0f)
                {
                    Vector2 round = from * (Arch / source.arch);
                    to = Vector3.Lerp(to, new Vector3(to.x, WheelY + round.y, (front ? WheelZ : -WheelZ) + round.x), near);
                }
            }
            return to;
        }

        Vector3 FitNormal(Vector3 p, Vector3 n)
        {
            // How the car is bent right here: follow two directions along the surface.
            Vector3 a = Vector3.Cross(n, Mathf.Abs(n.y) < 0.9f ? Vector3.up : Vector3.right).normalized, b = Vector3.Cross(n, a);
            Vector3 middle = Fit(p), bent = Vector3.Cross((Fit(p + a * 0.002f) - middle) * 500f, (Fit(p + b * 0.002f) - middle) * 500f).normalized;
            return Vector3.Dot(bent, n) < 0f ? -bent : bent;
        }

        // ---- Which part is what ----

        // The body is one piece. Loose bits at both ends are the lamps, the rest goes by the colour in its picture.
        IEnumerable<IGrouping<string, int>> Sorted(Vector3[] at, Vector2[] uv, int[] t)
        {
            var spots = new Dictionary<Vector3Int, int>();
            int[] spot = at.Select(p => { var key = Vector3Int.RoundToInt(p * 5000f); return spots.TryGetValue(key, out int n) ? n : spots[key] = spots.Count; }).ToArray();
            int[] parent = Enumerable.Range(0, spots.Count).ToArray();
            int Top(int i) { while (parent[i] != i) i = parent[i] = parent[parent[i]]; return i; }
            for (int i = 0; i < t.Length; i += 3) foreach (int j in new[] { 1, 2 }) parent[Top(spot[t[i + j]])] = Top(spot[t[i]]);

            return Enumerable.Range(0, t.Length / 3).Select(i => i * 3).GroupBy(i => Top(spot[t[i]])).SelectMany(bit =>
            {
                Vector3 low = Vector3.positiveInfinity, high = Vector3.negativeInfinity;
                foreach (int i in bit) for (int j = 0; j < 3; j++) (low, high) = (Vector3.Min(low, at[t[i + j]]), Vector3.Max(high, at[t[i + j]]));
                Color c = bit.Select(i => ColourOf(uv, t, i)).Aggregate((a, b) => a + b) / bit.Count();
                bool small = high.z - low.z < 0.2f && bit.Count() < 400;
                string all = small && low.z > 1.9f && c.g > 0.7f && high.y - low.y > 0.1f && Mathf.Abs(low.x + high.x) > 0.6f ? "Headlights"
                           : small && high.z < -1.9f && c.r > 0.75f && c.g < 0.55f ? "Taillights" : null;
                return bit.Select(i => (i, all ?? Kind(ColourOf(uv, t, i))));
            }).GroupBy(x => x.Item2, x => x.i);

            string Kind(Color c) => source.isPaint(c) ? "Paint" : c.r > 0.8f && c.b > c.r && c.b - c.r < 0.08f ? "Chrome" : "Inside";
        }

        Color ColourOf(Vector2[] uv, int[] t, int i)
        {
            Vector2 middle = (uv[t[i]] + uv[t[i + 1]] + uv[t[i + 2]]) / 3f;
            return picture.GetPixelBilinear(middle.x, middle.y);
        }

        // ---- For the car maker ----

        public Mesh ToMesh(string name, params string[] from)
        {
            var mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt16 };
            var (at, normal, uv, t) = (new List<Vector3>(), new List<Vector3>(), new List<Vector2>(), new List<int>());
            foreach (var part in parts.Where(p => from.Contains(p.name)))
            {
                t.AddRange(part.triangles.Select(i => i + at.Count));
                at.AddRange(part.at); normal.AddRange(part.normal); uv.AddRange(part.uv);
            }
            mesh.SetVertices(at);
            mesh.SetNormals(normal);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(t, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>How far out the painted side is at this height and place, or 0 where there is none.</summary>
        public float SideAt(int side, float y, float z)
        {
            float best = 0f;
            foreach (var part in parts.Where(p => p.name == "Paint"))
                for (int i = 0; i < part.triangles.Count; i += 3)
                {
                    Vector3 a = part.at[part.triangles[i]], b = part.at[part.triangles[i + 1]], c = part.at[part.triangles[i + 2]];
                    if (a.x * side < 0.5f) continue;
                    float area = (b.z - a.z) * (c.y - a.y) - (b.y - a.y) * (c.z - a.z);
                    if (Mathf.Abs(area) < 1e-9f) continue;
                    float u = ((z - a.z) * (c.y - a.y) - (y - a.y) * (c.z - a.z)) / area, v = ((b.z - a.z) * (y - a.y) - (b.y - a.y) * (z - a.z)) / area;
                    if (u < -0.001f || v < -0.001f || u + v > 1.001f) continue;
                    best = Mathf.Max(best, side * (a.x + (b.x - a.x) * u + (c.x - a.x) * v));
                }
            return best;
        }
    }
}
