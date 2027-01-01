using System;
using System.Collections.Generic;
using UnityEngine;

namespace LilYpsi.People
{
    /// <summary>The bones of a person, each with the one it hangs from in BodyBuilder.Parents.</summary>
    public enum Bone { Hips, Spine, Chest, Neck, Head, ArmL, ForearmL, HandL, ArmR, ForearmR, HandR, ThighL, ShinL, FootL, ThighR, ShinR, FootR }

    /// <summary>One slice of a tube: its middle, and how far it reaches sideways, to the front and to the back.</summary>
    public struct Ring
    {
        public Vector3 at, side, front;
        public float wide, ahead, behind;

        public Ring(float x, float y, float z, float wide, float ahead, float behind) : this(new Vector3(x, y, z), wide, ahead, behind) { }
        public Ring(Vector3 at, float wide, float ahead, float behind) =>
            (this.at, this.wide, this.ahead, this.behind, side, front) = (at, wide, ahead, behind, Vector3.right, Vector3.forward);
        public Ring(float x, float y, float z, float round) : this(x, y, z, round, round, round) { }

        /// <summary>Angle 0 is the front, a quarter turn is the right.</summary>
        public Vector3 Point(float angle)
        {
            float c = Mathf.Cos(angle);
            return at + side * (Mathf.Sin(angle) * wide) + front * (c * (c > 0f ? ahead : behind));
        }
    }

    public enum End { Open, Closed, Hem }

    /// <summary>Collects the points, colours and bone weights of one body, and makes a mesh of them. Alpha of a colour is its shine.</summary>
    public class Clay
    {
        readonly List<Vector3> at = new();
        readonly List<Vector2> cloth = new();
        readonly List<Color> colours = new();
        readonly List<BoneWeight> weights = new();
        readonly List<int> faces = new();

        public int Points => at.Count;

        int Add(Vector3 p, Vector2 weave, Color colour, BoneWeight weight)
        {
            at.Add(p);
            cloth.Add(weave);
            colours.Add(colour);
            weights.Add(weight);
            return at.Count - 1;
        }

        /// <summary>A skin over rings. Cloth gets a weave, skin and rubber do not.</summary>
        public void Tube(IReadOnlyList<Ring> rings, int sides, Func<int, float, Color> paint, Func<Vector3, BoneWeight> skin, End first, End last, bool woven, Func<Vector3, Vector3> shape = null)
        {
            int start = at.Count, from = faces.Count;
            float along = 0f;
            for (int r = 0; r < rings.Count; r++)
            {
                if (r > 0) along += Vector3.Distance(rings[r].at, rings[r - 1].at);
                for (int s = 0; s < sides; s++)
                {
                    float angle = s * Mathf.PI * 2f / sides;
                    Vector3 p = rings[r].Point(angle);
                    if (shape != null) p = shape(p);
                    float around = Mathf.Min(angle, Mathf.PI * 2f - angle) * rings[r].wide;
                    Add(p, woven ? new Vector2(around + 1f, along + 1f) : Vector2.zero, paint(r, angle), skin(p));
                }
            }
            float outward = 0f;
            for (int r = 1; r < rings.Count; r++)
                for (int s = 0; s < sides; s++)
                {
                    int a = start + (r - 1) * sides + s, b = start + (r - 1) * sides + (s + 1) % sides, c = a + sides, d = b + sides;
                    Quad(a, b, c, d);
                    outward += Vector3.Dot(Vector3.Cross(at[b] - at[a], at[c] - at[a]), at[a] - rings[r - 1].at);
                }
            Close(first, 0, rings[0], rings.Count > 1 ? rings[1].at - rings[0].at : Vector3.zero, false);
            Close(last, rings.Count - 1, rings[^1], rings.Count > 1 ? rings[^2].at - rings[^1].at : Vector3.zero, true);
            if (outward < 0f) for (int i = from; i < faces.Count; i += 3) (faces[i + 1], faces[i + 2]) = (faces[i + 2], faces[i + 1]);

            void Close(End end, int ring, Ring of, Vector3 inside, bool far)
            {
                if (end == End.Open) return;
                int edge = start + ring * sides;
                Vector3 middle = Vector3.zero;
                for (int s = 0; s < sides; s++) middle += at[edge + s] / sides;
                if (end == End.Hem)
                {
                    // Dark inside: points of its own, so the edge stays sharp.
                    middle += inside.normalized * 0.02f;
                    int inner = at.Count;
                    for (int s = 0; s < sides; s++) Add(at[edge + s], Vector2.zero, Dark(colours[edge + s]), weights[edge + s]);
                    edge = inner;
                }
                int centre = Add(middle, Vector2.zero, end == End.Hem ? Dark(colours[edge]) : colours[edge], skin(middle));
                for (int s = 0; s < sides; s++)
                {
                    int a = edge + s, b = edge + (s + 1) % sides;
                    if (far) Triangle(a, b, centre); else Triangle(b, a, centre);
                }
            }
        }

        static Color Dark(Color c) => new(c.r * 0.35f, c.g * 0.35f, c.b * 0.35f, 0.05f);

        void Triangle(int a, int b, int c) { faces.Add(a); faces.Add(b); faces.Add(c); }
        void Quad(int a, int b, int c, int d) { Triangle(a, b, c); Triangle(b, d, c); }

        /// <summary>A grid of points that closes around, such as a head. The outside is away from the middle.</summary>
        public void Shell(int rows, int columns, Func<int, int, (Vector3 at, Color colour)> point, Func<Vector3, BoneWeight> skin, Vector3 middle, bool woven)
        {
            int start = at.Count, from = faces.Count;
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < columns; c++)
                {
                    (Vector3 p, Color colour) = point(r, c);
                    Add(p, woven ? new Vector2(Mathf.Min(c, columns - c) * 0.012f + 1f, r * 0.012f + 1f) : Vector2.zero, colour, skin(p));
                }
            float outward = 0f;
            for (int r = 1; r < rows; r++)
                for (int c = 0; c < columns; c++)
                {
                    int a = start + (r - 1) * columns + c, b = start + (r - 1) * columns + (c + 1) % columns, d = a + columns, e = b + columns;
                    Quad(a, b, d, e);
                    outward += Vector3.Dot(Vector3.Cross(at[b] - at[a], at[d] - at[a]), at[a] - middle);
                }
            if (outward < 0f) for (int i = from; i < faces.Count; i += 3) (faces[i + 1], faces[i + 2]) = (faces[i + 2], faces[i + 1]);
        }

        /// <summary>A round lump. Rough makes it frizzy.</summary>
        public void Ball(Vector3 middle, Vector3 reach, int rows, int columns, Color colour, Func<Vector3, BoneWeight> skin, float rough = 0f)
        {
            Shell(rows, columns, (r, c) =>
            {
                float up = Mathf.PI * r / (rows - 1), around = Mathf.PI * 2f * c / columns, wave = r == 0 || r == rows - 1 ? 0f : rough * (Mathf.Repeat(Mathf.Sin(r * 12.99f + c * 78.23f) * 43758.5f, 1f) - 0.5f);
                var way = new Vector3(Mathf.Sin(up) * Mathf.Sin(around), Mathf.Cos(up), Mathf.Sin(up) * Mathf.Cos(around));
                return (middle + Vector3.Scale(way, reach) * (1f + wave), Tone(colour, 1f + wave * 1.6f));
            }, skin, middle, false);
        }

        public static Color Tone(Color c, float times) => new(c.r * times, c.g * times, c.b * times, c.a);

        /// <summary>A round string along a path, such as a braid or a strap.</summary>
        public void Rope(IReadOnlyList<Vector3> path, Func<float, float> thick, int sides, Func<float, Color> paint, Func<Vector3, BoneWeight> skin, float flat = 1f, bool across = false)
        {
            var rings = new Ring[path.Count];
            Vector3 side = across ? Vector3.forward : Vector3.right; // the wide way of a flat one
            for (int i = 0; i < path.Count; i++)
            {
                Vector3 way = (path[Mathf.Min(i + 1, path.Count - 1)] - path[Mathf.Max(i - 1, 0)]).normalized;
                side = Vector3.ProjectOnPlane(side, way);
                if (side.sqrMagnitude < 0.01f) side = Vector3.ProjectOnPlane(Vector3.forward, way);
                side.Normalize();
                float r = thick((float)i / (path.Count - 1));
                rings[i] = new Ring(path[i], r, r * flat, r * flat) { side = side, front = Vector3.Cross(way, side) };
            }
            Tube(rings, sides, (r, _) => paint((float)r / (path.Count - 1)), skin, End.Closed, End.Closed, false);
        }

        public Mesh ToMesh(string name, float scale, Vector3[] joints)
        {
            bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
            for (int i = 0; i < at.Count; i++)
            {
                at[i] *= scale;
                if (linear) { float shine = colours[i].a; Color c = colours[i].linear; c.a = shine; colours[i] = c; }
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(at);
            mesh.SetUVs(0, cloth);
            mesh.SetColors(colours);
            mesh.boneWeights = weights.ToArray();
            mesh.bindposes = Array.ConvertAll(joints, j => Matrix4x4.Translate(-j));
            mesh.SetTriangles(faces, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
