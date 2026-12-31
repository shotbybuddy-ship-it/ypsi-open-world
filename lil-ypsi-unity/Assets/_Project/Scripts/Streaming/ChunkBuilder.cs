using System;
using System.Collections;
using System.Collections.Generic;
using LilYpsi.MapData;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace LilYpsi.Streaming
{
    [Serializable]
    public class ChunkMaterials
    {
        public Material grass, park, water, asphalt, yellowPaint, whitePaint, sidewalk, buildings, concrete, apron;
    }

    /// <summary>
    /// Turns one chunk file into things you can see and bump into. The work is cut into small steps, so
    /// the streamer can spread it over many frames.
    /// </summary>
    public class ChunkBuilder
    {
        const float GroundError = 0.04f, UnderRoad = 0.1f;
        const int LargestTriangle = 32;
        const float AsphaltHeight = 0.05f, LineHeight = 0.09f, PaintHeight = 0.11f, SidewalkHeight = 0.13f, LineWidth = 0.15f;
        const int BuildingsPerStep = 3, StripsPerStep = 12, WalksPerStep = 25;

        readonly MapChunk chunk;
        readonly ChunkMaterials materials;
        readonly SceneryCatalog catalog;
        readonly List<Mesh> meshes = new();
        static Mesh cube;

        public GameObject Root { get; private set; }

        public ChunkBuilder(MapChunk chunk, ChunkMaterials materials, SceneryCatalog catalog, Transform parent)
        {
            this.chunk = chunk;
            this.materials = materials;
            this.catalog = catalog;
            Root = new GameObject($"Chunk {chunk.cell.x},{chunk.cell.y}") { layer = ChunkStreamer.Layer };
            Root.transform.SetParent(parent, false);
        }

        string Named(string what) => $"{what} {chunk.cell.x},{chunk.cell.y}";

        /// <summary>Each step is a small piece of work. Run it to the end to get the whole chunk.</summary>
        public IEnumerator Steps()
        {
            foreach (object _ in Grass()) yield return null;
            Water();
            yield return null;
            foreach (MapChunk.Bridge b in chunk.bridges) if (b.mine) Bridge(b);
            yield return null;

            var roads = new RoadMeshBuilder();
            for (int i = 0; i < chunk.roads.Length; i++)
            {
                MapChunk.Strip s = chunk.roads[i];
                roads.Road(s.points, s.width, s.roundStart, s.roundEnd, p => chunk.HeightOn(s.bridge, p) + AsphaltHeight);
                if (i % StripsPerStep == StripsPerStep - 1) yield return null;
            }
            yield return null;
            Add("Roads", roads.ToMesh("Roads"), materials.asphalt, true, false);
            yield return null;
            if (chunk.runways.Length > 0 || chunk.concrete.Length > 0)
                foreach (object _ in Airport()) yield return null;
            foreach (bool white in new[] { false, true })
            {
                var lines = new RoadMeshBuilder();
                foreach (MapChunk.Dash d in chunk.dashes)
                    if (d.white == white) lines.Road(new[] { d.from, d.to }, LineWidth, false, false, p => chunk.HeightOn(d.bridge, p) + LineHeight);
                Add(white ? "Lane lines" : "Centre lines", lines.ToMesh("Lines"), white ? materials.whitePaint : materials.yellowPaint, false, false);
            }
            yield return null;

            var walks = new WalkMeshBuilder();
            for (int i = 0; i < chunk.sidewalks.Length; i++)
            {
                MapChunk.Strip s = chunk.sidewalks[i];
                walks.Sidewalk(s.points, s.width, p => chunk.HeightOn(s.bridge, p) + SidewalkHeight);
                if (i % WalksPerStep == WalksPerStep - 1) yield return null;
            }
            Add(Named("Sidewalks"), walks.ToMesh("Sidewalks"), materials.sidewalk, true, false);
            yield return null;
            var paint = new WalkMeshBuilder();
            foreach (MapChunk.Strip s in chunk.crosswalks) paint.Crosswalk(s.points, s.width, p => chunk.HeightOn(s.bridge, p) + PaintHeight);
            Add("Crosswalks", paint.ToMesh("Crosswalks"), materials.whitePaint, false, false);
            yield return null;

            foreach (object _ in TreeTrunks.Plant(chunk.scenery, catalog, Root.transform)) yield return null;
            yield return null;

            if (chunk.buildings.Length == 0) yield break;
            var buildings = new BuildingMeshBuilder.Builder(new BuildingMeshBuilder.Neighbours(chunk.buildings));
            yield return null;
            for (int i = 0; i < chunk.buildings.Length; i++)
            {
                buildings.Add(chunk.buildings[i]);
                if (i % BuildingsPerStep == BuildingsPerStep - 1) yield return null;
            }
            BuildingMeshBuilder.Square done = buildings.ToMeshes(Named("Buildings"));
            yield return null;
            Add(Named("Buildings"), done.visible, materials.buildings, done.solid, true);
        }

        /// <summary>Everything this chunk made, including its share of the browser's memory.</summary>
        public void Destroy()
        {
            foreach (Mesh mesh in meshes) Object.Destroy(mesh);
            meshes.Clear();
            Object.Destroy(Root);
        }

        // ---- Ground ----

        IEnumerable Grass()
        {
            const int points = MapChunk.Points, squares = MapChunk.Squares, wide = MapChunk.WidePoints, margin = MapChunk.Margin;
            var heights = new float[points * points];
            var keep = new bool[points * points];
            for (int j = 0; j < points; j++)
                for (int i = 0; i < points; i++)
                {
                    int k = j * points + i;
                    heights[k] = chunk.heights[(j + margin) * wide + i + margin] * 0.01f - (chunk.underRoad[k] ? UnderRoad : 0f);
                    // Full detail along the edge, so it always fits the next chunk without gaps.
                    keep[k] = i == 0 || j == 0 || i == squares || j == squares || ParkEdge(i, j);
                }
            yield return null;
            var grid = new AdaptiveGrid(squares, heights, keep);
            yield return null;

            var known = new int[points * points];
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            List<int> lawn = new(), park = new();
            Vector2 corner = chunk.Corner;
            grid.Build(GroundError, LargestTriangle, (a, b, c) =>
            {
                Vector2Int ab = b - a, ac = c - a;
                if (ab.x * ac.y - ab.y * ac.x > 0) (b, c) = (c, b); // face up
                List<int> list = chunk.park[(a.y + b.y + c.y) / 3 * squares + (a.x + b.x + c.x) / 3] ? park : lawn;
                list.Add(Point(a));
                list.Add(Point(b));
                list.Add(Point(c));
            });
            yield return null;

            var mesh = new Mesh { name = Named("Grass") };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(lawn, 0);
            mesh.SetTriangles(park, 1);
            GameObject grass = Add(mesh.name, mesh, null, true, false);
            grass.GetComponent<MeshRenderer>().sharedMaterials = new[] { materials.grass, materials.park };
            yield return null;

            int Point(Vector2Int p)
            {
                int k = p.y * points + p.x;
                if (known[k] > 0) return known[k] - 1;
                known[k] = vertices.Count + 1;
                var at = new Vector3(corner.x + p.x * MapChunk.Spacing, heights[k], corner.y + p.y * MapChunk.Spacing);
                int w = (p.y + margin) * wide + p.x + margin;
                vertices.Add(at);
                normals.Add(new Vector3(chunk.heights[w - 1] - chunk.heights[w + 1], 200f * MapChunk.Spacing, chunk.heights[w - wide] - chunk.heights[w + wide]).normalized);
                uvs.Add(new Vector2(at.x, at.z)); // in metres
                return vertices.Count - 1;
            }
        }

        bool ParkEdge(int i, int j)
        {
            if (i == 0 || j == 0 || i == MapChunk.Squares || j == MapChunk.Squares) return false;
            int k = j * MapChunk.Squares + i;
            bool here = chunk.park[k];
            return chunk.park[k - 1] != here || chunk.park[k - MapChunk.Squares] != here || chunk.park[k - MapChunk.Squares - 1] != here;
        }

        // Flat pieces that reach a little under the land, so there is no gap at the shore.
        void Water()
        {
            if (chunk.water == null) return;
            const int points = MapChunk.WaterPoints, squares = MapChunk.WaterSquares;
            var known = new int[points * points];
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var triangles = new List<int>();
            for (int j = 0; j < squares; j++)
                for (int i = 0; i < squares; i++)
                {
                    if (!chunk.water[j * squares + i]) continue;
                    int a = Point(i, j), b = Point(i, j + 1), c = Point(i + 1, j + 1), d = Point(i + 1, j);
                    triangles.AddRange(new[] { a, b, c, a, c, d });
                }
            if (triangles.Count == 0) return;
            var mesh = new Mesh { name = "Water" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            Add("Water", mesh, materials.water, false, false);

            int Point(int i, int j)
            {
                int k = j * points + i;
                if (known[k] > 0) return known[k] - 1;
                vertices.Add(new Vector3(chunk.Corner.x + i * MapChunk.WaterSpacing, chunk.waterHeights[k] * 0.01f, chunk.Corner.y + j * MapChunk.WaterSpacing));
                normals.Add(Vector3.up);
                return (known[k] = vertices.Count) - 1;
            }
        }

        // ---- Airport ----

        IEnumerable Airport()
        {
            // The concrete lies a little lower than the taxiways that cross it, and the runway a little higher.
            const float concrete = AsphaltHeight - 0.02f, runway = AsphaltHeight + 0.015f, square = MapChunk.Spacing * 2f;
            var apron = new PavementMeshBuilder(square, p => chunk.Surface(p) + concrete);
            for (int i = 0; i < chunk.concrete.Length; i += 3)
            {
                apron.Triangle(chunk.concrete[i], chunk.concrete[i + 1], chunk.concrete[i + 2]);
                if (i % 12 == 0) yield return null;
            }
            Add("Apron", apron.ToMesh("Apron"), materials.apron, true, false);
            yield return null;
            var strips = new RoadMeshBuilder();
            foreach (MapChunk.Strip s in chunk.runways)
            {
                bool wide = !s.roundStart && !s.roundEnd;
                strips.Road(s.points, s.width, s.roundStart, s.roundEnd, p => chunk.Surface(p) + (wide ? runway : AsphaltHeight));
                yield return null;
            }
            Add("Runways", strips.ToMesh("Runways"), materials.asphalt, true, false);
            yield return null;
            foreach (bool white in new[] { true, false })
            {
                var paint = new RoadMeshBuilder();
                foreach (MapChunk.Strip s in white ? chunk.whiteLines : chunk.yellowLines) paint.Road(s.points, s.width, false, false, p => chunk.Surface(p) + PaintHeight);
                Add("Runway lines", paint.ToMesh("Lines"), white ? materials.whitePaint : materials.yellowPaint, false, false);
                yield return null;
            }
        }

        // ---- Bridges ----

        void Bridge(MapChunk.Bridge b)
        {
            const float thickness = 0.9f, wallHeight = 1.1f, wallWidth = 0.35f, pierHeight = 10f;
            const float openEnd = 6f; // no wall here, so side streets can join
            Vector3 from = new(b.from.x, b.fromHeight, b.from.y), to = new(b.to.x, b.toHeight, b.to.y);
            Transform bridge = new GameObject("Bridge").transform;
            bridge.SetParent(Root.transform, false);
            bridge.SetPositionAndRotation((from + to) / 2f, Quaternion.LookRotation(to - from));
            float length = Vector3.Distance(from, to);

            Block("Deck", new Vector3(0f, -thickness / 2f, 0f), new Vector3(b.width, thickness, length));
            float start = -length / 2f + (b.openFrom ? openEnd : 0f), end = length / 2f - (b.openTo ? openEnd : 0f);
            if (end - start > 1f)
                foreach (int side in new[] { -1, 1 })
                    if (side < 0 ? b.leftWall : b.rightWall)
                        Block("Wall", new Vector3(side * (b.width - wallWidth) / 2f, wallHeight / 2f, (start + end) / 2f), new Vector3(wallWidth, wallHeight, end - start));
            foreach (float at in b.piers)
                Block("Pier", new Vector3(0f, -thickness - pierHeight / 2f, at - length / 2f), new Vector3(b.width - 3f, pierHeight, 1.4f));

            void Block(string name, Vector3 at, Vector3 size)
            {
                var block = new GameObject(name) { layer = ChunkStreamer.Layer };
                block.transform.SetParent(bridge, false);
                block.transform.localPosition = at;
                block.transform.localScale = size;
                block.AddComponent<MeshFilter>().sharedMesh = Cube();
                block.AddComponent<MeshRenderer>().sharedMaterial = materials.concrete;
                block.AddComponent<BoxCollider>();
            }
        }

        static Mesh Cube()
        {
            if (cube != null) return cube;
            GameObject sample = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube = sample.GetComponent<MeshFilter>().sharedMesh;
            Object.Destroy(sample);
            sample.SetActive(false);
            return cube;
        }

        // ---- Shared ----

        GameObject Add(string name, Mesh mesh, Material material, bool solid, bool shadows) => Add(name, mesh, material, solid ? mesh : null, shadows);

        /// <summary>"solid" is the shape to bump into, or null. It may be simpler than the one to look at.</summary>
        GameObject Add(string name, Mesh mesh, Material material, Mesh solid, bool shadows)
        {
            if (mesh == null) return null;
            var part = new GameObject(name) { layer = ChunkStreamer.Layer };
            part.transform.SetParent(Root.transform, false);
            // Before the mesh to look at. Otherwise Unity first prepares that one for bumping, which is wasted work and an error in the browser.
            if (solid != null) Solid(part, solid);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            Own(mesh);
            if (solid != null && solid != mesh) Own(solid);
            return part;
        }

        void Solid(GameObject part, Mesh mesh)
        {
            var collider = part.AddComponent<MeshCollider>();
            collider.cookingOptions = MeshColliderCookingOptions.UseFastMidphase; // the quickest to prepare
            collider.sharedMesh = mesh;
        }

        // The graphics card has its copy now, so the game does not need one too.
        void Own(Mesh mesh)
        {
            mesh.UploadMeshData(true);
            meshes.Add(mesh);
        }
    }
}
