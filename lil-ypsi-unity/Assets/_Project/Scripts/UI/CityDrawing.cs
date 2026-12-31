using LilYpsi.MapData;
using UnityEngine;
using UnityEngine.UI;

namespace LilYpsi.UI
{
    /// <summary>
    /// One layer of the big city map. One unit is one metre and 0, 0 is the middle of the city. Only the part
    /// that can be seen is drawn, with lines that keep a good width at every zoom.
    /// </summary>
    public class CityDrawing : MaskableGraphic
    {
        public enum Layer { Land, Streets, MainRoads }

        [SerializeField] Layer layer;
        [SerializeField] Color32 land = new(38, 50, 50, 255), street = new(118, 128, 136, 255), small = new(84, 95, 102, 255), main = new(226, 222, 206, 255), highway = new(236, 178, 92, 255);

        CityMap map;
        Rect box;
        float zoom = 1f;

        public int Pieces { get; private set; }

        /// <param name="seen">In metres.</param>
        /// <param name="unitsPerMetre">How much the screen enlarges it.</param>
        public void Draw(CityMap city, Rect seen, float unitsPerMetre)
        {
            (map, box, zoom) = (city, seen, unitsPerMetre);
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper shape)
        {
            shape.Clear();
            Pieces = 0;
            if (map == null) return;
            if (layer == Layer.Land)
            {
                foreach (Rect row in map.land) MapBands.Box(shape, row.min, row.max, land);
                return;
            }
            // Small ones first, so the important ones lie on top.
            if (layer == Layer.Streets)
            {
                if (zoom > 0.13f) { Roads(shape, CityMap.Kind.Private, small, 0.8f); Roads(shape, CityMap.Kind.Small, small, 0.9f); }
                Roads(shape, CityMap.Kind.Street, street, zoom < 0.08f ? 0.8f : 1.3f);
            }
            else
            {
                Roads(shape, CityMap.Kind.Ramp, highway, 1.2f);
                Roads(shape, CityMap.Kind.Main, main, 2.2f);
                Roads(shape, CityMap.Kind.Highway, highway, 2.6f);
            }
        }

        void Roads(VertexHelper shape, CityMap.Kind kind, Color32 colour, float thinnest)
        {
            float soft = 0.9f / zoom;
            foreach (CityMap.Road road in map.roads)
                if (road.kind == kind && road.high.x > box.xMin && road.high.y > box.yMin && road.low.x < box.xMax && road.low.y < box.yMax)
                    Pieces += MapBands.Line(shape, road.points, Vector2.zero, Mathf.Max(road.width, thinnest / zoom) / 2f, soft, colour, box, 2.5f / zoom);
        }
    }
}
