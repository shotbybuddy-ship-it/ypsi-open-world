using LilYpsi.Core;
using UnityEngine;
using UnityEngine.UI;

namespace LilYpsi.UI
{
    /// <summary>Lifts a text in the bottom middle above the minimap when the window is too narrow for both.</summary>
    public class RaiseWhenNarrow : MonoBehaviour
    {
        [SerializeField] float narrow = 900f, low = 50f, high = 225f;
        [Tooltip("With touch controls: long words go over the buttons. Short ones fit between the thumbs.")]
        [SerializeField] float touch = 78f;

        const float Room = 135f; // units between the thumbs
        RectTransform words, screen;
        Text text;

        void Awake()
        {
            words = (RectTransform)transform;
            text = GetComponent<Text>();
            screen = (RectTransform)words.parent;
        }

        void LateUpdate()
        {
            float y = GameSettings.TouchControls ? text.preferredWidth < Room ? low : touch : screen.rect.width < narrow ? high : low;
            if (words.anchoredPosition.y != y) words.anchoredPosition = new Vector2(words.anchoredPosition.x, y);
        }
    }
}
