using LilYpsi.Core;
using UnityEngine;

namespace LilYpsi.UI
{
    /// <summary>
    /// Where the short messages show with touch controls. On a phone on its side: in the gap between the HP and the clock, in
    /// two lines when it is narrow. On an upright phone: in the free space under everything at the top, in full size.
    /// </summary>
    public class ToastPlace : MonoBehaviour
    {
        // In the units of the canvas. The HP ends at 352 from the left, and the clock starts 272 from the right.
        const float Left = 358f, Right = 278f, Top = -69f, Widest = 430f, Small = 0.72f, Free = -312f;

        void LateUpdate()
        {
            if (!GameSettings.TouchControls) return; // TouchLayout put it back
            var toast = (RectTransform)transform;
            Rect screen = ((RectTransform)toast.parent).rect;
            bool upright = screen.height > screen.width * 1.15f;
            float scale = upright ? 1.25f : Small, room = (screen.width - Left - Right) / scale, wide = upright ? Widest : Mathf.Min(Widest, room);
            toast.anchorMin = toast.anchorMax = toast.pivot = new Vector2(0.5f, 1f);
            toast.localScale = Vector3.one * scale;
            toast.sizeDelta = new Vector2(wide, wide < 400f ? 60f : 42f);
            toast.anchoredPosition = upright ? new Vector2(0f, Free) : new Vector2((Left - Right) / 2f, Top);
        }
    }
}
