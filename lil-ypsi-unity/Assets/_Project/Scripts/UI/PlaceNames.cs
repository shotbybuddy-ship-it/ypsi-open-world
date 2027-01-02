using LilYpsi.Core;
using LilYpsi.Player;
using LilYpsi.Streaming;
using UnityEngine;
using UnityEngine.UI;

namespace LilYpsi.UI
{
    /// <summary>
    /// The street and area name in the bottom right corner, such as "Harriet St — South Side". A new name
    /// fades in when the player gets there. The names come from the map's own road and area data.
    /// On a phone it never runs into the Chat button: a long name gets smaller, and on an upright phone it is at the top,
    /// under the clock.
    /// </summary>
    public class PlaceNames : MonoBehaviour
    {
        [SerializeField] ChunkStreamer streamer;
        [SerializeField] GetInAndOut player;
        [SerializeField] Text street, area;
        [Tooltip("The dash between them is drawn, because the font in the web build does not have one.")]
        [SerializeField] GameObject dash;
        [SerializeField] CanvasGroup group;

        // A name must hold for a moment first, so crossing an intersection does not make it flicker.
        const float LookEvery = 0.2f, HoldFor = 0.45f, FadeOut = 0.18f, FadeIn = 0.5f;

        // In the units of the canvas: the Chat button ends at 370, and on an upright phone the cards end at 303.
        const float ChatEnds = 382f, CardsEnd = 316f, Edge = 26f, UnderClock = -206f;
        RectTransform row;
        Vector2 corner, pivot, place;

        string wantedStreet = "", wantedArea = "";
        float lookAt, since;

        /// <summary>What is on the screen now.</summary>
        public string Shown => Together(street.text, area.text);
        public bool Visible => group.alpha > 0.99f;

        static string Together(string street, string area) => area == "" ? street : street == "" ? area : $"{street} — {area}";

        void Awake()
        {
            group.alpha = 0f;
            Write("", "");
            row = (RectTransform)street.transform.parent;
            (corner, pivot, place) = (row.anchorMin, row.pivot, row.anchoredPosition);
        }

        void LateUpdate()
        {
            if (group.alpha <= 0f) return;
            Rect screen = ((RectTransform)row.parent).rect;
            bool fingers = GameSettings.TouchControls, upright = fingers && screen.height > screen.width * 1.15f;
            Vector2 at = upright ? new Vector2(-Edge, UnderClock) : place, from = upright ? Vector2.one : corner;
            if (row.anchorMin != from) (row.anchorMin, row.anchorMax, row.pivot) = (from, from, upright ? Vector2.one : pivot);
            if (row.anchoredPosition != at) row.anchoredPosition = at;
            float room = screen.width - Edge - (upright ? CardsEnd : fingers ? ChatEnds : Edge), wide = LayoutUtility.GetPreferredWidth(row), size = wide > room ? room / wide : 1f;
            if (!Mathf.Approximately(row.localScale.x, size)) row.localScale = new Vector3(size, size, 1f);
        }

        void Write(string newStreet, string newArea)
        {
            street.text = newStreet;
            area.text = newArea;
            street.gameObject.SetActive(newStreet != "");
            area.gameObject.SetActive(newArea != "");
            dash.SetActive(newStreet != "" && newArea != "");
        }

        void Update()
        {
            if (streamer.Manifest == null) return;
            if (Time.unscaledTime >= lookAt)
            {
                lookAt = Time.unscaledTime + LookEvery;
                (string newStreet, string newArea) = streamer.NamesAt(player.Outside);
                if (newStreet != wantedStreet || newArea != wantedArea)
                {
                    (wantedStreet, wantedArea) = (newStreet, newArea);
                    since = Time.unscaledTime;
                }
            }

            bool same = street.text == wantedStreet && area.text == wantedArea;
            bool change = !same && Time.unscaledTime - since >= HoldFor;
            if (change && group.alpha <= 0f)
            {
                Write(wantedStreet, wantedArea);
                same = true;
                change = false;
            }
            float goal = change || streamer.Covered || Controls.InMenu || Shown == "" ? 0f : 1f;
            group.alpha = Mathf.MoveTowards(group.alpha, goal, Time.unscaledDeltaTime / (goal > group.alpha ? FadeIn : FadeOut));
        }
    }
}
