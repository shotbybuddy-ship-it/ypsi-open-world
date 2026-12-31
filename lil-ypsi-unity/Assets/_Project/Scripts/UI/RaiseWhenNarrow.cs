using LilYpsi.Core;
using UnityEngine;

namespace LilYpsi.UI
{
    /// <summary>Lifts a text in the bottom middle above the minimap when the window is too narrow for both.</summary>
    public class RaiseWhenNarrow : MonoBehaviour
    {
        [SerializeField] float narrow = 900f, low = 50f, high = 225f;
        [Tooltip("With touch controls: over the street name, beside the small minimap.")]
        [SerializeField] float touch = 78f;

        RectTransform words, screen;

        void Awake()
        {
            words = (RectTransform)transform;
            screen = (RectTransform)words.parent;
        }

        void LateUpdate()
        {
            float y = GameSettings.TouchControls ? touch : screen.rect.width < narrow ? high : low;
            if (words.anchoredPosition.y != y) words.anchoredPosition = new Vector2(words.anchoredPosition.x, y);
        }
    }
}
