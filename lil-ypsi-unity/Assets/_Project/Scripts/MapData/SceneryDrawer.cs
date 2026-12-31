using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace LilYpsi.MapData
{
    /// <summary>
    /// Draws thousands of trees and streetlights cheaply. The graphics card gets one model and a list of
    /// places per square of the map. Close ones are detailed and cast shadows, far ones are simpler.
    /// This only draws. TreeTrunks makes the trunks solid.
    /// </summary>
    public class SceneryDrawer : MonoBehaviour
    {
        const float SquareSize = 80f;
        const int MostAtOnce = 500;

        [Tooltip("Can be empty when chunks bring their own.")]
        [SerializeField] CityScenery scenery;
        [SerializeField] SceneryCatalog catalog;
        [Tooltip("Metres. Closer than this is detailed and casts shadows.")]
        [SerializeField] float detailed = 110f;

        /// <summary>Closer than this is detailed and casts shadows, in metres.</summary>
        public float Detailed { get => detailed; set => detailed = value; }
        /// <summary>Nothing is drawn past this, because the haze hides it.</summary>
        public float Farthest { get; set; } = float.MaxValue;

        public class Group
        {
            internal SceneryCatalog.Kind kind;
            internal Bounds bounds;
            internal readonly List<Matrix4x4> places = new();
        }

        readonly List<Group> groups = new();
        readonly List<Matrix4x4> visible = new();
        readonly Plane[] view = new Plane[6];

        public int Drawn { get; private set; }
        public SceneryCatalog Catalog => catalog;

        void Awake()
        {
            if (scenery == null) return;
            Add(scenery.spots);
            foreach (object _ in TreeTrunks.Plant(scenery.spots, catalog, transform)) { }
        }

        /// <summary>Starts drawing these. Keep the answer to take them away again.</summary>
        public List<Group> Add(CityScenery.Spot[] spots)
        {
            var added = new List<Group>();
            var found = new Dictionary<(int, int, int), Group>();
            foreach (CityScenery.Spot spot in spots)
            {
                SceneryCatalog.Kind kind = catalog.kinds[spot.kind];
                var key = (Mathf.FloorToInt(spot.position.x / SquareSize), Mathf.FloorToInt(spot.position.z / SquareSize), spot.kind);
                Matrix4x4 place = Matrix4x4.TRS(spot.position, Quaternion.Euler(0f, spot.turn, 0f), Vector3.one * spot.size);
                Bounds bounds = kind.near.bounds;
                float reach = bounds.extents.magnitude * spot.size;
                var around = new Bounds(place.MultiplyPoint3x4(bounds.center), Vector3.one * (reach * 2f));
                if (!found.TryGetValue(key, out Group group))
                {
                    found[key] = group = new Group { kind = kind, bounds = around };
                    added.Add(group);
                }
                group.bounds.Encapsulate(around);
                group.places.Add(place);
            }
            groups.AddRange(added);
            return added;
        }

        public void Remove(List<Group> old)
        {
            var gone = new HashSet<Group>(old);
            groups.RemoveAll(gone.Contains);
        }

        // After the camera has moved.
        void LateUpdate()
        {
            if (Camera.main != null) Draw(Camera.main);
        }

        /// <summary>Draws what this camera can see, for the frame being made now.</summary>
        public void Draw(Camera eye)
        {
            Vector3 at = eye.transform.position;
            GeometryUtility.CalculateFrustumPlanes(eye, view);
            Drawn = 0;
            foreach (Group group in groups)
            {
                float distance = Mathf.Sqrt(group.bounds.SqrDistance(at));
                if (distance > Mathf.Min(group.kind.farthest, Farthest)) continue;
                bool near = distance < detailed;
                // Close ones behind the camera can still throw a shadow into view.
                if (!near && !GeometryUtility.TestPlanesAABB(view, group.bounds)) continue;

                List<Matrix4x4> places = group.places;
                if (distance < 1f && group.kind.hideRadius > 0f) places = WithoutTheOneAround(at, group);
                var how = new RenderParams(catalog.material)
                {
                    worldBounds = group.bounds,
                    shadowCastingMode = near ? ShadowCastingMode.On : ShadowCastingMode.Off,
                    receiveShadows = near,
                };
                for (int start = 0; start < places.Count; start += MostAtOnce)
                    Graphics.RenderMeshInstanced(how, near ? group.kind.near : group.kind.far, 0, places, Mathf.Min(MostAtOnce, places.Count - start), start);
                Drawn += places.Count;
            }
        }

        /// <summary>Adds the light bulbs closer than this to a list, with how far each one shines.</summary>
        public void FindLamps(Vector3 near, float within, List<(Vector3 at, float reach)> found)
        {
            foreach (Group group in groups)
            {
                if (group.kind.lampReach <= 0f || group.bounds.SqrDistance(near) > within * within) continue;
                foreach (Matrix4x4 place in group.places)
                {
                    Vector3 at = place.MultiplyPoint3x4(group.kind.lamp);
                    if ((at - near).sqrMagnitude < within * within) found.Add((at, group.kind.lampReach));
                }
            }
        }

        List<Matrix4x4> WithoutTheOneAround(Vector3 eye, Group group)
        {
            visible.Clear();
            foreach (Matrix4x4 place in group.places)
            {
                float size = place.GetColumn(1).magnitude;
                Vector3 leaves = (Vector3)place.GetColumn(3) + Vector3.up * (group.kind.hideHeight * size);
                if ((leaves - eye).sqrMagnitude > group.kind.hideRadius * group.kind.hideRadius * size * size) visible.Add(place);
            }
            return visible;
        }
    }
}
