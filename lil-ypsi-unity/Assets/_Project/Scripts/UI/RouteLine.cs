using LilYpsi.Wayfinding;
using UnityEngine;
using UnityEngine.UI;

namespace LilYpsi.UI
{
    /// <summary>The bright line of the GPS on a map, from the player to the goal. One unit is one metre.</summary>
    public class RouteLine : MaskableGraphic
    {
        [SerializeField] Color32 edge = new(12, 18, 28, 235);

        Route route;
        Vector2 origin;
        Rect box;
        float from, width;

        /// <summary>How many pieces of the line are drawn.</summary>
        public int Pieces { get; private set; }

        /// <param name="origin">The spot on the map at 0, 0 of this object.</param>
        /// <param name="box">What can be seen, in metres on the map.</param>
        /// <param name="from">Metres of the route that are already done.</param>
        public void Draw(Route way, float done, Vector2 middle, Rect seen, float metresWide, Color colour)
        {
            if (way == route && Mathf.Abs(done - from) < metresWide * 0.2f && middle == origin && seen == box && metresWide == width && colour == color) return;
            (route, from, origin, box, width, color) = (way, done, middle, seen, metresWide, colour);
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper shape)
        {
            shape.Clear();
            Pieces = 0;
            if (route == null || route.points.Count < 2) return;
            var rest = new System.Collections.Generic.List<Vector2> { route.PointAt(from) };
            for (int i = 0; i < route.points.Count; i++) if (route.along[i] > from + 0.1f) rest.Add(route.points[i]);
            float skip = width * 0.35f, soft = width * 0.12f;
            // The dark edge first, so the line stands out on every colour of road.
            MapBands.Line(shape, rest, origin, width * 0.72f, soft, edge, box, skip);
            Pieces = MapBands.Line(shape, rest, origin, width * 0.5f, soft, color, box, skip);
            if (box.Contains(rest[^1])) MapBands.Dot(shape, rest[^1] - origin, width * 0.5f, color);
        }
    }
}
