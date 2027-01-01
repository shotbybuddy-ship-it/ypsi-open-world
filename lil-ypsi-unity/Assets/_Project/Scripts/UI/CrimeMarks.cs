using System;
using System.Collections.Generic;
using LilYpsi.Crime;
using LilYpsi.Wayfinding;
using UnityEngine;
using UnityEngine.UI;

namespace LilYpsi.UI
{
    /// <summary>
    /// Crime and police on both maps: houses to rob, fences, places that cut a monitor off, police cars with
    /// what they can see, and the red ring of a monitor's ping. A button on the big map hides the crime spots.
    /// </summary>
    [DefaultExecutionOrder(60)] // after the maps have moved
    public class CrimeMarks : MonoBehaviour
    {
        [SerializeField] CrimeManager crime;
        [SerializeField] PoliceDispatch dispatch;
        [SerializeField] JailManager jail;
        [SerializeField] WantedManager wanted;
        [SerializeField] Minimap minimap;
        [SerializeField] FullMap full;
        [Tooltip("Copied for each place. The first of each pair is for the minimap, the second for the big map.")]
        [SerializeField] RectTransform[] house, fence, cutOff, police, ring;
        [SerializeField] Button filter;
        [SerializeField] Text filterWords;

        const float RingFor = 2.5f, RingBig = 130f, NamesFrom = 0.09f;
        static readonly Color red = new(1f, 0.2f, 0.18f), blue = new(0.25f, 0.5f, 1f), shut = new(0.55f, 0.55f, 0.55f, 0.7f);

        class Mark { public RectTransform icon; public Vector2 at; public int house = -1; public bool fence; }
        class Blip { public RectTransform icon; public Image dot, cone; }

        readonly List<Mark>[] marks = { new(), new() };
        readonly List<Blip>[] blips = { new(), new() };

        /// <summary>Crime spots are on the big map.</summary>
        public bool ShowSpots { get; private set; } = true;
        public Button Filter => filter;

        void Start()
        {
            for (int map = 0; map < 2; map++)
            {
                for (int i = 0; i < crime.City.houses.Length; i++) marks[map].Add(new Mark { icon = Copy(house[map]), at = Gps.Flat(crime.City.houses[i].door), house = i });
                foreach (CrimeSpots.Stop s in crime.City.fences) marks[map].Add(new Mark { icon = Copy(fence[map]), at = Gps.Flat(s.road), fence = true });
                foreach (CrimeSpots.Stop s in crime.City.cutOffs) marks[map].Add(new Mark { icon = Copy(cutOff[map]), at = Gps.Flat(s.road) });
            }
            filter.onClick.AddListener(() =>
            {
                ShowSpots = !ShowSpots;
                filterWords.text = ShowSpots ? "Crime spots: On" : "Crime spots: Off";
            });
            full.Snaps.Add(SnapTo);
        }

        static RectTransform Copy(RectTransform from)
        {
            RectTransform copy = Instantiate(from, from.parent);
            copy.SetSiblingIndex(from.GetSiblingIndex());
            return copy;
        }

        /// <summary>The place of a mark close to a tap, so the route goes right there.</summary>
        Vector2? SnapTo(Vector2 spot, float reach)
        {
            Vector2? best = null;
            foreach (Mark m in marks[1])
            {
                float away = Vector2.Distance(m.at, spot);
                if (ShowSpots && away < reach) (best, reach) = (m.at, away);
            }
            return best;
        }

        void LateUpdate()
        {
            if (full.Open) Draw(1);
            else Draw(0);
        }

        void Draw(int map)
        {
            bool big = map == 1, sell = crime.HotGoods > 0, run = jail.State == Custody.OnTheRun && !jail.Sentence.Cut;
            // On the minimap the closest fence stays at the edge while there is something to sell, and so does a place to cut.
            Mark near = null;
            if (!big && (sell || run))
                foreach (Mark m in marks[0])
                    if (m.house < 0 && m.fence == !run && (near == null || Away(m) < Away(near))) near = m;

            foreach (Mark m in marks[map])
            {
                bool outside = false;
                Vector2 at = big ? full.On(m.at) : minimap.On(m.at, out outside);
                Show(m.icon, big ? ShowSpots : !outside || m == near);
                m.icon.anchoredPosition = at;
                if (m.house >= 0) Paint(m.icon.GetComponent<Image>(), crime.Heist.IsOpen(m.house) ? Color.white : shut);
                else if (big) Show((RectTransform)m.icon.GetChild(0), full.Zoom > NamesFrom);
            }

            IReadOnlyList<IPoliceUnit> units = dispatch.Units;
            while (blips[map].Count < units.Count)
            {
                RectTransform icon = Copy(police[map]);
                blips[map].Add(new Blip { icon = icon, cone = icon.GetChild(0).GetComponent<Image>(), dot = icon.GetChild(1).GetComponent<Image>() });
            }
            bool one = Mathf.Repeat(Time.unscaledTime, 0.5f) < 0.25f;
            float scale = big ? full.Zoom : minimap.Scale;
            for (int i = 0; i < blips[map].Count; i++)
            {
                Blip b = blips[map][i];
                bool on = i < units.Count && units[i].OnDuty, outside = false;
                Vector2 at = !on ? default : big ? full.On(Gps.Flat(units[i].Position)) : minimap.On(Gps.Flat(units[i].Position), out outside);
                on &= !outside || units[i].Responding; // one that comes for the player shows at the edge
                Show(b.icon, on);
                if (!on) continue;
                float yaw = Quaternion.LookRotation(units[i].Forward).eulerAngles.y;
                b.icon.anchoredPosition = at;
                b.icon.localRotation = Quaternion.Euler(0f, 0f, big ? -yaw : minimap.TurnOf(yaw));
                Paint(b.dot, units[i].Responding ? one ? red : blue : blue);
                Show(b.cone.rectTransform, !outside);
                b.cone.rectTransform.sizeDelta = Vector2.one * (PoliceCar.SightLong * 2f * scale * (units[i] is PoliceOfficer ? PoliceOfficer.SightPart : 1f));
                Paint(b.cone, units[i].SeesSuspect && wanted.Stars > 0 ? new Color(1f, 0.25f, 0.2f, 0.5f) : new Color(0.45f, 0.65f, 1f, 0.32f));
            }

            float age = Time.time - jail.PingTime;
            Show(ring[map], age < RingFor && jail.State == Custody.OnTheRun);
            if (!ring[map].gameObject.activeSelf) return;
            float grow = Mathf.Repeat(big ? Time.unscaledTime : age, 1.25f) / 1.25f;
            ring[map].anchoredPosition = big ? full.On(Gps.Flat(jail.PingSpot)) : minimap.On(Gps.Flat(jail.PingSpot), out _);
            ring[map].sizeDelta = Vector2.one * Mathf.Lerp(10f, RingBig, grow);
            Paint(ring[map].GetComponent<Image>(), new Color(1f, 0.15f, 0.12f, 1f - grow));

            float Away(Mark m) => (m.at - Gps.Flat(dispatch.Suspect.position)).sqrMagnitude;
        }

        static void Show(RectTransform thing, bool show) { if (thing.gameObject.activeSelf != show) thing.gameObject.SetActive(show); }
        static void Paint(Image image, Color colour) { if (image.color != colour) image.color = colour; }
    }
}
