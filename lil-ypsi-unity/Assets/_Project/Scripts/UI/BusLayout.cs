using UnityEngine;

namespace LilYpsi.UI
{
    /// <summary>Puts the bus routes in two columns when the screen is too low for one, such as a phone on its side.</summary>
    public class BusLayout : MonoBehaviour
    {
        public const float Wide = 472f, Row = 40f, Gap = 6f, Top = 122f, Bottom = 66f, Side = 24f;
        const float NarrowRow = 372f, Edge = 16f;

        [SerializeField] RectTransform panel;
        [SerializeField] RectTransform[] rows;

        float room;

        public int Columns { get; private set; }

        /// <summary>How high the menu is with this many rows below each other.</summary>
        public static float High(int rows) => Top + rows * (Row + Gap) + Bottom;

        void OnEnable() => room = 0f;

        void LateUpdate()
        {
            float now = ((RectTransform)panel.parent).rect.height;
            if (now == room) return;
            room = now;
            Columns = High(rows.Length) > now - 2f * Edge ? 2 : 1;
            int down = (rows.Length + Columns - 1) / Columns;
            float wide = Columns == 1 ? Wide : NarrowRow;
            panel.sizeDelta = new Vector2(2f * Side + Columns * (wide + Gap) - Gap, High(down));
            for (int i = 0; i < rows.Length; i++)
            {
                rows[i].anchorMin = rows[i].anchorMax = rows[i].pivot = Vector2.up;
                rows[i].sizeDelta = new Vector2(wide, Row);
                rows[i].anchoredPosition = new Vector2(Side + i / down * (wide + Gap), -Top - i % down * (Row + Gap));
            }
        }
    }
}
