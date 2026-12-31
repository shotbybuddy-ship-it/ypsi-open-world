using LilYpsi.Wayfinding;
using UnityEngine;
using UnityEngine.UI;

namespace LilYpsi.UI
{
    /// <summary>What the GPS says: the next turn with an arrow, the street it goes into, and how far it still is.</summary>
    public class TurnBanner : MonoBehaviour
    {
        [SerializeField] Gps gps;
        [SerializeField] GameObject banner;
        [SerializeField] Image arrow;
        [Tooltip("These point right. For a left turn they are mirrored.")]
        [SerializeField] Sprite straight, slight, right, around, flag;
        [SerializeField] Text turn, street, left;

        const float Far = 800f; // metres. Before that, only the road matters.
        const float RefreshEvery = 0.1f;
        float refreshAt;

        public bool Showing => banner.activeSelf;
        public string TurnWords => turn.text;
        public string StreetWords => street.text;
        public string DistanceWords => left.text;

        void Update()
        {
            if (Time.unscaledTime < refreshAt) return;
            refreshAt = Time.unscaledTime + RefreshEvery;
            bool show = gps.Route != null;
            if (banner.activeSelf != show) banner.SetActive(show);
            if (!show) return;

            Turn next = gps.Next;
            float away = Mathf.Max(next.at - gps.Along, 0f);
            bool back = gps.Backwards, there = next.kind == TurnKind.Arrive, wait = away > Far && !there;
            Say(turn, back ? "Turn around" : wait ? "Stay on this road" : Gps.Words(next, away));
            Say(street, back ? "" : next.onto == "" ? "" : there ? "On " + next.onto : "Onto " + next.onto);
            Say(left, Gps.Words(gps.Left));
            Sprite picture = back ? around : wait ? straight : next.kind switch
            {
                TurnKind.KeepLeft or TurnKind.KeepRight => slight, TurnKind.Left or TurnKind.Right => right,
                TurnKind.SharpLeft or TurnKind.SharpRight or TurnKind.UTurn => around, TurnKind.Arrive => flag, _ => straight,
            };
            if (arrow.sprite != picture) arrow.sprite = picture;
            bool mirrored = back || !wait && next.kind is TurnKind.Left or TurnKind.KeepLeft or TurnKind.SharpLeft or TurnKind.UTurn;
            arrow.rectTransform.localScale = new Vector3(mirrored ? -1f : 1f, 1f, 1f);
            if (arrow.color != gps.Colour) arrow.color = gps.Colour;
        }

        static void Say(Text text, string words) { if (text.text != words) text.text = words; }
    }
}
