using LilYpsi.Streaming;
using UnityEngine;
using UnityEngine.UI;

namespace LilYpsi.UI
{
    /// <summary>
    /// The roads and water around one spot, as one flat drawing. One unit is one metre and north is up, so
    /// the minimap only has to slide, turn and resize it. It is drawn from the chunks that are already in
    /// memory and only drawn again when the player has moved a good way.
    /// </summary>
    public class MapDrawing : MaskableGraphic
    {
        [SerializeField] Color32 road = new(150, 158, 164, 255), mainRoad = new(226, 222, 206, 255), runway = new(112, 120, 128, 255), water = new(62, 112, 148, 255);
        [Tooltip("Roads at least this wide, in metres, are main roads.")]
        [SerializeField] float mainWidth = 12.5f;

        const float ThinnestRoad = 8f, SoftEdge = 1.4f;
        const int MostPoints = 60000;

        ChunkStreamer streamer;
        float reach;

        /// <summary>The spot in the middle of the drawing.</summary>
        public Vector2 Middle { get; private set; }
        /// <summary>How many road pieces are drawn.</summary>
        public int Pieces { get; private set; }
        /// <summary>How often it was drawn so far.</summary>
        public int Drawings { get; private set; }

        public void Draw(ChunkStreamer from, Vector2 middle, float metres)
        {
            streamer = from;
            Middle = middle;
            reach = metres;
            rectTransform.sizeDelta = Vector2.one * (metres * 2f);
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper shape)
        {
            shape.Clear();
            Pieces = 0;
            if (streamer == null) return;
            Drawings++;
            var box = new Rect(Middle - Vector2.one * reach, Vector2.one * (reach * 2f));
            foreach (MapChunk chunk in streamer.Chunks()) if (Touches(chunk, box)) Water(shape, chunk, box);
            foreach (MapChunk chunk in streamer.Chunks()) if (Touches(chunk, box)) foreach (MapChunk.Strip s in chunk.runways) Line(shape, s, runway, box);
            foreach (MapChunk chunk in streamer.Chunks()) if (Touches(chunk, box)) foreach (MapChunk.Strip s in chunk.roads) if (s.width < mainWidth) Line(shape, s, road, box);
            foreach (MapChunk chunk in streamer.Chunks()) if (Touches(chunk, box)) foreach (MapChunk.Strip s in chunk.roads) if (s.width >= mainWidth) Line(shape, s, mainRoad, box);
        }

        static bool Touches(MapChunk chunk, Rect box) => box.Overlaps(new Rect(chunk.Corner, Vector2.one * MapChunk.Size));

        // Neighbouring squares in a row become one long one.
        void Water(VertexHelper shape, MapChunk chunk, Rect box)
        {
            if (chunk.water == null) return;
            const float side = MapChunk.WaterSpacing;
            for (int j = 0; j < MapChunk.WaterSquares; j++)
            {
                int start = -1;
                for (int i = 0; i <= MapChunk.WaterSquares; i++)
                {
                    bool wet = i < MapChunk.WaterSquares && chunk.water[j * MapChunk.WaterSquares + i] && chunk.WaterAt(chunk.Corner + new Vector2(i + 0.5f, j + 0.5f) * side, out _);
                    if (wet && start < 0) start = i;
                    if (wet || start < 0) continue;
                    var piece = new Rect(chunk.Corner + new Vector2(start, j) * side, new Vector2((i - start) * side, side));
                    start = -1;
                    if (!box.Overlaps(piece) || shape.currentVertCount > MostPoints) continue;
                    int v = shape.currentVertCount;
                    Vector2 low = piece.min - Middle, high = piece.max - Middle;
                    Point(shape, low, water);
                    Point(shape, new Vector2(low.x, high.y), water);
                    Point(shape, high, water);
                    Point(shape, new Vector2(high.x, low.y), water);
                    shape.AddTriangle(v, v + 1, v + 2);
                    shape.AddTriangle(v, v + 2, v + 3);
                }
            }
        }

        // A band with soft edges, so it looks smooth without extra work for the graphics card.
        void Line(VertexHelper shape, MapChunk.Strip strip, Color32 colour, Rect box)
        {
            float half = Mathf.Max(strip.width, ThinnestRoad) / 2f;
            Color32 clear = colour;
            clear.a = 0;
            for (int i = 1; i < strip.points.Length; i++)
            {
                Vector2 a = strip.points[i - 1], b = strip.points[i], along = b - a;
                float length = along.magnitude;
                Vector2 low = Vector2.Min(a, b), high = Vector2.Max(a, b);
                if (length < 0.01f || high.x < box.xMin || high.y < box.yMin || low.x > box.xMax || low.y > box.yMax || shape.currentVertCount > MostPoints) continue;
                along /= length;
                Vector2 side = new(along.y, -along.x), more = along * (half * 0.4f); // a little longer, to fill the gaps in bends
                a -= Middle + more;
                b += more - Middle;
                int v = shape.currentVertCount;
                for (int e = 0; e < 2; e++)
                {
                    Vector2 end = e == 0 ? a : b;
                    Point(shape, end - side * (half + SoftEdge), clear);
                    Point(shape, end - side * half, colour);
                    Point(shape, end + side * half, colour);
                    Point(shape, end + side * (half + SoftEdge), clear);
                }
                for (int k = 0; k < 3; k++)
                {
                    shape.AddTriangle(v + k, v + k + 4, v + k + 5);
                    shape.AddTriangle(v + k, v + k + 5, v + k + 1);
                }
                Pieces++;
            }
        }

        static void Point(VertexHelper shape, Vector2 at, Color32 colour) => shape.AddVert(at, colour, Vector2.zero);
    }
}
