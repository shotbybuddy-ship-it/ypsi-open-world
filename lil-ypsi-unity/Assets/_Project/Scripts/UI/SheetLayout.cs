using UnityEngine;

namespace LilYpsi.UI
{
    /// <summary>
    /// Fits a menu to the window. On a phone held upright the sheet gets as wide as the screen, so its words and buttons are
    /// big enough for a thumb. With a picture of the character beside it, the picture moves from the left to the top.
    /// </summary>
    public class SheetLayout : MonoBehaviour
    {
        [SerializeField] RectTransform sheet;
        [Tooltip("The character. Empty for a menu without one.")]
        [SerializeField] RectTransform view;

        const float Edge = 10f, Biggest = 2f, MostHigh = 0.62f, FootRoom = 26f; // the line at the bottom of a phone without a button

        Vector2 room;

        /// <summary>Taller than it is wide.</summary>
        public bool Upright { get; private set; }

        void OnEnable() => room = Vector2.zero;

        void LateUpdate()
        {
            Vector2 now = ((RectTransform)sheet.parent).rect.size, size = sheet.sizeDelta;
            if (now == room || now.x <= 0f) return;
            room = now;
            Upright = now.y > now.x * 1.1f;
            float fits = Mathf.Min((now.x - 2f * Edge) / size.x, (now.y * (view != null && Upright ? MostHigh : 1f) - 2f * Edge) / size.y);
            float scale = Mathf.Min(Upright ? Biggest : 1f, fits);
            sheet.localScale = new Vector3(scale, scale, 1f);
            if (view == null) return;
            sheet.anchorMin = sheet.anchorMax = sheet.pivot = Upright ? new Vector2(0.5f, 0f) : new Vector2(1f, 0.5f);
            sheet.anchoredPosition = Upright ? new Vector2(0f, FootRoom) : new Vector2(-8f, 0f);
            (view.anchorMin, view.anchorMax) = (Vector2.zero, Vector2.one);
            view.offsetMin = Upright ? new Vector2(0f, FootRoom + size.y * scale + 6f) : Vector2.zero;
            view.offsetMax = Upright ? Vector2.zero : new Vector2(-(size.x * scale + 12f), 0f);
        }
    }
}
