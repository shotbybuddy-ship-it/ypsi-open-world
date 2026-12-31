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
                    if (!box.Overlaps(piece) || shape.currentVertCount > MapBands.MostPoints) continue;
                    MapBands.Box(shape, piece.min - Middle, piece.max - Middle, water);
                }
            }
        }

        void Line(VertexHelper shape, MapChunk.Strip strip, Color32 colour, Rect box) =>
            Pieces += MapBands.Line(shape, strip.points, Middle, Mathf.Max(strip.width, ThinnestRoad) / 2f, SoftEdge, colour, box);
    }
}
