using UnityEngine;

namespace LilYpsi.MapData
{
    /// <summary>
    /// The roof shape of a building. Homes with a roughly rectangular outline get a pitched roof that
    /// covers the smallest rectangle around the outline. Everything else is flat. Roof shapes are made up.
    /// </summary>
    public readonly struct RoofPlan
    {
        const float BestFit = 0.74f, Slope = 0.7f, NarrowestSpan = 3.5f, WidestSpan = 14f;

        public readonly bool pitched, hipped;
        /// <summary>Middle of the rectangle, and the direction of the ridge.</summary>
        public readonly Vector2 centre, ridge;
        public readonly float halfLength, halfSpan;
        /// <summary>Heights above the building's groundHeight.</summary>
        public readonly float wallTop, ridgeTop;

        public RoofPlan(CityBuildings.Building b)
        {
            Vector2[] p = b.outline;
            float smallest = float.MaxValue;
            centre = ridge = default;
            halfLength = halfSpan = 0f;
            for (int i = 0; i < p.Length; i++)
            {
                Vector2 x = (p[(i + 1) % p.Length] - p[i]).normalized, y = new(-x.y, x.x);
                if (x == Vector2.zero) continue;
                Vector2 low = Vector2.one * float.MaxValue, high = -low;
                foreach (Vector2 q in p)
                {
                    var at = new Vector2(Vector2.Dot(q, x), Vector2.Dot(q, y));
                    low = Vector2.Min(low, at);
                    high = Vector2.Max(high, at);
                }
                Vector2 size = high - low, middle = (low + high) / 2f;
                if (size.x * size.y >= smallest) continue;
                smallest = size.x * size.y;
                centre = x * middle.x + y * middle.y;
                bool longX = size.x >= size.y;
                ridge = longX ? x : y;
                halfLength = Mathf.Max(size.x, size.y) / 2f;
                halfSpan = Mathf.Min(size.x, size.y) / 2f;
            }

            pitched = b.isHome && !b.flatRoof && Polygon.ClockwiseArea(p) > smallest * BestFit && halfSpan * 2f > NarrowestSpan && halfSpan * 2f < WidestSpan;
            int pick = Mathf.Abs(Mathf.RoundToInt(p[0].x * 3f) + Mathf.RoundToInt(p[0].y * 11f));
            hipped = pitched && halfLength > halfSpan * 1.15f && pick % 10 < 3;
            // The measured height is taken as halfway up the roof.
            float rise = halfSpan * Slope;
            wallTop = pitched ? Mathf.Max(b.height - rise / 2f, Mathf.Min(b.height, 2.5f)) : b.height;
            ridgeTop = pitched ? wallTop + rise : b.height;
        }
    }
}
