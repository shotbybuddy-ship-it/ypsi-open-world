using LilYpsi.Core;
using LilYpsi.Wayfinding;
using LilYpsi.Zones;
using UnityEngine;
using UnityEngine.UI;

namespace LilYpsi.UI
{
    /// <summary>
    /// The red zones on the screen. Inside one the frame of the minimap is red, with a strip in it that tells who is left of
    /// the crew and how much money is carried. It is a part of the minimap, so it can never cover anything else. Going in
    /// and out shows a banner for a moment, in the place of the crime banner, which goes first. Both maps show the
    /// zones, the crates, and the crew that is close.
    /// </summary>
    [DefaultExecutionOrder(61)] // after the maps and the crime marks
    public class ZoneHud : MonoBehaviour
    {
        [SerializeField] RedZoneManager zones;
        [SerializeField] Minimap minimap;
        [SerializeField] FullMap full;
        [SerializeField] CrimeMarks marks;
        [SerializeField] GameObject strip, banner, crimeBanner;
        [SerializeField] Text stripWords, bannerWords;
        [SerializeField] Image frame, bannerBack;
        [SerializeField] ZoneShape small, large;
        [Tooltip("Copied for each zone. The first is for the minimap, the second for the big map.")]
        [SerializeField] RectTransform[] crate;
        [Tooltip("Copied for each of the crew that is close.")]
        [SerializeField] RectTransform rival;

        const float ShowFor = 3.2f, LineWide = 3f, NamesFrom = 0.09f;
        static readonly Color red = new(0.78f, 0.09f, 0.07f, 0.95f), green = new(0.09f, 0.42f, 0.22f, 0.95f), empty = new(0.55f, 0.55f, 0.55f, 0.8f);

        readonly RectTransform[][] crates = new RectTransform[2][];
        readonly RectTransform[] dots = new RectTransform[CrewState.Most];
        Color usual;
        float until, drawnZoom;

        public string Strip => strip.activeInHierarchy ? stripWords.text : "";
        public string Banner => banner.activeInHierarchy ? bannerWords.text : "";
        public ZoneShape Small => small;
        public ZoneShape Large => large;
        /// <summary>The marks of the crates, on the minimap (0) and the big map (1).</summary>
        public RectTransform[] Crates(int map) => crates[map];

        void Start()
        {
            usual = frame.color;
            for (int m = 0; m < 2; m++)
            {
                crates[m] = new RectTransform[zones.Map.zones.Length];
                for (int i = 0; i < crates[m].Length; i++) crates[m][i] = Copy(crate[m]);
            }
            for (int i = 0; i < dots.Length; i++) dots[i] = Copy(rival);
            zones.Entered += () => Tell("RED ZONE\n<size=17>Higher pay, higher risk. Get out to keep the money</size>", red);
            zones.Left += got => Tell(got > 0 ? $"OUT OF THE RED ZONE\n<size=17>${got} is yours</size>" : "OUT OF THE RED ZONE", green);
            full.Snaps.Add(SnapTo);
        }

        static RectTransform Copy(RectTransform from)
        {
            RectTransform copy = Instantiate(from, from.parent);
            copy.SetSiblingIndex(from.GetSiblingIndex());
            return copy;
        }

        void Tell(string words, Color back)
        {
            (bannerWords.text, bannerBack.color, until) = (words, back, Time.unscaledTime + ShowFor);
        }

        Vector2? SnapTo(Vector2 spot, float reach)
        {
            Vector2? best = null;
            foreach (RedZones.Zone z in zones.Map.zones)
            {
                float away = Vector2.Distance(Gps.Flat(z.stash), spot);
                if (marks.ShowSpots && away < reach) (best, reach) = (Gps.Flat(z.stash), away);
            }
            return best;
        }

        void LateUpdate()
        {
            bool inside = zones.Now >= 0;
            Show(strip, inside);
            Color now = inside ? red : usual;
            if (frame.color != now) frame.color = now;
            if (inside)
            {
                Turf t = zones.Board[zones.Now];
                string crew = t.taken ? "Empty" : t.Standing > 0 ? $"Crew {t.Standing}" : "Stash open", words = zones.Risk.Carried > 0 ? $"RED ZONE   {crew}   ${zones.Risk.Carried}" : $"RED ZONE   {crew}";
                if (stripWords.text != words) stripWords.text = words;
            }
            Show(banner, Time.unscaledTime < until && !Controls.InMenu && !crimeBanner.activeSelf);
            if (full.Open) DrawLarge(); else DrawSmall();
        }

        void DrawSmall()
        {
            small.Draw(zones.Map, minimap.Map.Middle, LineWide / 0.55f);
            for (int i = 0; i < crates[0].Length; i++)
            {
                Vector2 at = minimap.On(Gps.Flat(zones.Map.zones[i].stash), out bool outside);
                Place(crates[0][i], !outside || i == zones.Now && !zones.Board[i].taken, at, zones.Board[i].taken); // stays at the edge inside its zone
            }
            var crew = zones.Crew;
            for (int i = 0; i < dots.Length; i++)
            {
                bool outside = true;
                Vector2 at = i < crew.Count && !crew[i].Downed ? minimap.On(Gps.Flat(crew[i].Feet), out outside) : default;
                Show(dots[i].gameObject, !outside);
                if (!outside) dots[i].anchoredPosition = at;
            }
        }

        void DrawLarge()
        {
            if (drawnZoom == 0f || full.Zoom > drawnZoom * 1.3f || full.Zoom < drawnZoom / 1.3f) drawnZoom = full.Zoom;
            large.Draw(zones.Map, Vector2.zero, LineWide / drawnZoom);
            for (int i = 0; i < crates[1].Length; i++)
            {
                Place(crates[1][i], marks.ShowSpots, full.On(Gps.Flat(zones.Map.zones[i].stash)), zones.Board[i].taken);
                Show(crates[1][i].GetChild(0).gameObject, full.Zoom > NamesFrom);
            }
        }

        static void Place(RectTransform icon, bool show, Vector2 at, bool taken)
        {
            Show(icon.gameObject, show);
            if (!show) return;
            icon.anchoredPosition = at;
            var image = icon.GetComponent<Image>();
            Color colour = taken ? empty : Color.white;
            if (image.color != colour) image.color = colour;
        }

        static void Show(GameObject thing, bool show) { if (thing.activeSelf != show) thing.SetActive(show); }
    }
}
