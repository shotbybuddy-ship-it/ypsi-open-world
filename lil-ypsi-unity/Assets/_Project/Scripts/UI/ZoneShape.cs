using LilYpsi.Zones;
using UnityEngine;
using UnityEngine.UI;

namespace LilYpsi.UI
{
    /// <summary>The red zones on a map: a red haze with a line around it. One unit is one metre.</summary>
    public class ZoneShape : MaskableGraphic
    {
        [SerializeField] Color32 line = new(255, 56, 44, 235);

        RedZones zones;
        Vector2 origin;
        float wide;

        /// <summary>How many zones are drawn.</summary>
        public int Drawn { get; private set; }

        /// <param name="middle">The spot on the map at 0, 0 of this object.</param>
        /// <param name="metresWide">How thick the line is.</param>
        public void Draw(RedZones map, Vector2 middle, float metresWide)
        {
            if (map == zones && middle == origin && metresWide == wide) return;
            (zones, origin, wide) = (map, middle, metresWide);
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper shape)
        {
            shape.Clear();
            Drawn = 0;
            if (zones == null) return;
            foreach (RedZones.Zone z in zones.zones)
            {
                int first = shape.currentVertCount, count = z.edge.Length;
                var all = new Vector2[count + 1];
                for (int i = 0; i <= count; i++) all[i] = z.edge[i % count];
                for (int i = 0; i < count; i++) shape.AddVert(z.edge[i] - origin, color, Vector2.zero);
                for (int i = 2; i < count; i++) shape.AddTriangle(first, first + i - 1, first + i);
                Vector2 low = all[0], high = all[0];
                foreach (Vector2 p in all) (low, high) = (Vector2.Min(low, p), Vector2.Max(high, p));
                MapBands.Line(shape, all, origin, wide * 0.5f, wide * 0.15f, line, Rect.MinMaxRect(low.x, low.y, high.x, high.y));
                Drawn++;
            }
        }
    }
}
