using System;
using System.Collections.Generic;
using System.Linq;
using LilYpsi.Jobs;
using LilYpsi.MapData;
using LilYpsi.People;
using LilYpsi.Player;
using LilYpsi.Streaming;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;
using Piece = LilYpsi.EditorTools.BusStopMaker.Piece;

namespace LilYpsi.EditorTools
{
    /// <summary>
    /// Menu: Lil Ypsi > Place The Yber Stops. Finds clear curbs beside real streets in each neighborhood and
    /// saves the list (YpsiRideSpots). Like the bus stops it only reads the finished map. The spots are made
    /// up and never named after an address. It also makes the beacon and the passenger for ScreenMaker.
    /// </summary>
    public static class YberMaker
    {
        public const string SpotsPath = MapFiles.Folder + "YpsiRideSpots.asset";
        const string BeaconMesh = "Assets/_Project/Data/YberBeacon.asset", BeaconMaterial = "Assets/_Project/Materials/YberBeacon.mat";
        const int Each = 5;
        const float Closest = 50f, Farthest = 480f, Between = 90f, FromCurb = 1.4f;

        [MenuItem("Lil Ypsi/Place The Yber Stops")]
        public static void PlaceSpots()
        {
            var map = new BusStopMaker.Chunks();
            CityHubs.Hub[] hubs = AssetDatabase.LoadAssetAtPath<CityHubs>(BusStopMaker.HubsPath).hubs;
            var spots = ScriptableObject.CreateInstance<CityRideSpots>();
            spots.spots = hubs.SelectMany(h => Find(map, hubs, h)).ToArray();
            MapFiles.Save(spots, SpotsPath);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Yber] {spots.spots.Length} pickup spots");
        }

        static IEnumerable<CityRideSpots.Spot> Find(BusStopMaker.Chunks map, CityHubs.Hub[] hubs, CityHubs.Hub hub)
        {
            Vector2 middle = Flat(hub.bay);
            MapChunk[] around = map.Around(middle, 2).ToArray();
            Piece[] roads = around.SelectMany(c => c.roads.Concat(c.runways)).SelectMany(BusStopMaker.Pieces).ToArray();
            Vector2[] crossings = around.SelectMany(c => c.crosswalks).SelectMany(s => s.points).ToArray();
            Vector2[][] buildings = around.SelectMany(c => c.buildings).Select(b => b.outline).ToArray();
            Vector2[] scenery = around.SelectMany(c => c.scenery).Select(s => new Vector2(s.position.x, s.position.z)).ToArray();

            var tries = new List<(float order, Vector2 lane, Vector2 curb, Piece road)>();
            foreach (Piece road in around.SelectMany(c => c.roads).SelectMany(BusStopMaker.Pieces))
            {
                string called = map.manifest.streets[road.street];
                float length = Vector2.Distance(road.a, road.b);
                if (called == "" || called.StartsWith("Ramp") || called.Contains("-") || road.bridge >= 0 || road.width < 5.5f || length < 1f) continue;
                for (float s = Mathf.Min(6f, length / 2f); s < length; s += 12f)
                    foreach (int side in new[] { 1, -1 })
                    {
                        Vector2 along = (road.b - road.a) / length, right = new Vector2(along.y, -along.x) * side, p = Vector2.Lerp(road.a, road.b, s / length);
                        tries.Add((Noise.Random(Mathf.RoundToInt(p.x * 2f), Mathf.RoundToInt(p.y * 2f), side + 71), p + right * (road.width / 4f), p + right * (road.width / 2f + FromCurb), road));
                    }
            }

            var found = new List<Vector2>();
            foreach ((float _, Vector2 lane, Vector2 curb, Piece road) in tries.OrderBy(t => t.order))
            {
                if (!Clear(lane, curb, road)) continue;
                found.Add(lane);
                Debug.Log($"[Yber] {hub.name}: {map.manifest.streets[road.street]} at {lane}, {Vector2.Distance(lane, middle):F0} m from the bus stop");
                yield return new CityRideSpots.Spot { area = hub.name, street = map.manifest.streets[road.street], road = BusStopMaker.OnRoad(map, lane), curb = new Vector3(curb.x, map.At(curb).Ground(curb), curb.y) };
                if (found.Count == Each) yield break;
            }
            throw new Exception($"Only {found.Count} pickup spots in {hub.name}");

            bool Clear(Vector2 lane, Vector2 curb, Piece road)
            {
                float away = Vector2.Distance(lane, middle);
                if (away < Closest || away > Farthest || found.Any(f => Vector2.Distance(f, lane) < Between)) return false;
                if (hubs.Any(h => Vector2.Distance(Flat(h.bay), lane) < away)) return false; // belongs to the next neighborhood
                if (roads.Any(r => r.street != road.street && BusStopMaker.Away(r, lane) < r.width / 2f + 14f)) return false;
                if (roads.Any(r => BusStopMaker.Away(r, curb) < r.width / 2f + 0.8f)) return false;
                if (crossings.Any(c => Vector2.Distance(c, lane) < 9f)) return false;
                if (scenery.Any(t => Vector2.Distance(t, curb) < 1.4f)) return false;
                if (Near(curb, 1.5f) || Near(lane, 3f) || DinerMaker.NeedsRoom(curb)) return false;
                if (LandmarkImporter.Landmarks.Any(l => Vector2.Distance(l.at, curb) < l.room + 4f)) return false;
                foreach (Vector2 q in new[] { lane, curb })
                    if (map.At(q) is not MapChunk c || c.WaterAt(q, out _) || c.bridges.Any(b => b.IsNear(q, 3f))) return false;
                return Mathf.Abs(map.At(curb).Ground(curb) - map.At(lane).Surface(lane)) < 0.4f;
            }

            bool Near(Vector2 p, float room) => buildings.Any(o => BusStopMaker.Inside(o, p) || Enumerable.Range(0, o.Length).Any(i => BusStopMaker.Away(new Piece { a = o[i], b = o[(i + 1) % o.Length] }, p) < room));
        }

        static Vector2 Flat(Vector3 p) => new(p.x, p.z);

        /// <summary>Puts the job, its beacon and its passenger in the open scene. ScreenMaker connects the rest.</summary>
        internal static YberJobs AddToScene()
        {
            var root = new GameObject("Yber");
            var beacon = new GameObject("Beacon", typeof(MeshFilter), typeof(MeshRenderer)).GetComponent<MeshRenderer>();
            beacon.transform.SetParent(root.transform, false);
            beacon.GetComponent<MeshFilter>().sharedMesh = MakeBeacon();
            beacon.sharedMaterial = Load(BeaconMaterial, () => new Material(AssetDatabase.LoadAssetAtPath<Shader>("Assets/_Project/Materials/Beacon.shader")));
            beacon.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            beacon.receiveShadows = false;

            Passenger passenger = MakePassenger(root.transform);
            var jobs = root.AddComponent<YberJobs>();
            var fields = new SerializedObject(jobs);
            fields.FindProperty("city").objectReferenceValue = AssetDatabase.LoadAssetAtPath<CityRideSpots>(SpotsPath);
            fields.FindProperty("beacon").objectReferenceValue = beacon;
            fields.FindProperty("passenger").objectReferenceValue = passenger;
            fields.ApplyModifiedPropertiesWithoutUndo();
            beacon.gameObject.SetActive(false);
            return jobs;
        }

        // An open tube. It starts under the street, so it also closes on a hill.
        static Mesh MakeBeacon()
        {
            const int sides = 40;
            const float low = -1.2f, high = 110f; // over the trees and houses, to see it from far away
            var points = new List<Vector3>();
            var uvs = new List<Vector2>();
            var faces = new List<int>();
            for (int i = 0; i <= sides; i++)
            {
                float angle = i * Mathf.PI * 2f / sides;
                foreach (float y in new[] { low, 0f, high })
                {
                    points.Add(new Vector3(Mathf.Cos(angle) * YberShift.Reach, y, Mathf.Sin(angle) * YberShift.Reach));
                    uvs.Add(new Vector2((float)i / sides, Mathf.Max(y, 0f) / high));
                }
                if (i == 0) continue;
                int k = i * 3;
                for (int up = 0; up < 2; up++) faces.AddRange(new[] { k - 3 + up, k - 2 + up, k + up, k + up, k - 2 + up, k + 1 + up });
            }
            Mesh mesh = Load(BeaconMesh, () => new Mesh());
            mesh.Clear();
            mesh.SetVertices(points);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(faces, 0);
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        static T Load<T>(string path, Func<T> make) where T : Object
        {
            var there = AssetDatabase.LoadAssetAtPath<T>(path);
            if (there != null) return there;
            T made = make();
            AssetDatabase.CreateAsset(made, path);
            return made;
        }

        // The player's own block body without the parts that make it walk and collide.
        static Passenger MakePassenger(Transform parent)
        {
            var body = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Person.prefab"), parent, false);
            body.name = "Passenger";
            body.SetActive(true);
            Object.DestroyImmediate(body.GetComponentInChildren<WalkAnimation>(true));
            Object.DestroyImmediate(body.GetComponentInChildren<PlayerWalkInput>(true));
            Object.DestroyImmediate(body.GetComponentInChildren<WalkingPerson>(true));
            foreach (Collider c in body.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            var passenger = body.AddComponent<Passenger>();
            Transform[] parts = body.GetComponentsInChildren<Transform>(true);
            var fields = new SerializedObject(passenger);
            foreach ((string field, string part) in new[] { ("leftLeg", "Left leg"), ("rightLeg", "Right leg"), ("leftArm", "Left arm"), ("rightArm", "Right arm") })
                fields.FindProperty(field).objectReferenceValue = parts.First(p => p.name == part);
            Fill("top", "PersonTop");
            Fill("skin", "PersonSkin");
            fields.ApplyModifiedPropertiesWithoutUndo();
            return passenger;

            void Fill(string field, string material)
            {
                Renderer[] with = body.GetComponentsInChildren<Renderer>(true).Where(r => r.sharedMaterial.name == material).ToArray();
                SerializedProperty list = fields.FindProperty(field);
                list.arraySize = with.Length;
                for (int i = 0; i < with.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = with[i];
            }
        }
    }
}
