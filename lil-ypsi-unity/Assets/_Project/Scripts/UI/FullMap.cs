using System.Collections.Generic;
using System.Linq;
using LilYpsi.Core;
using LilYpsi.Jobs;
using LilYpsi.MapData;
using LilYpsi.Player;
using LilYpsi.Streaming;
using LilYpsi.Travel;
using LilYpsi.Wayfinding;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LilYpsi.UI
{
    /// <summary>
    /// The map of the whole city: M, or a tap on the minimap. North is up. Drag to slide, wheel or pinch to
    /// zoom, and tap to put the purple waypoint somewhere; tapping the pin takes it away. The game is paused
    /// while it is open. Its buttons are, in order: bigger, smaller, find me, clear waypoint, close.
    /// </summary>
    public class FullMap : MenuPanel
    {
        [SerializeField] ChunkStreamer streamer;
        [SerializeField] GetInAndOut player;
        [SerializeField] Transform car;
        [SerializeField] BusStops bus;
        [SerializeField] YberJobs yber;
        [SerializeField] Gps gps;
        [SerializeField] Button minimap;
        [SerializeField] MapTouch touch;
        [Tooltip("The part of the screen with the map, and the map in it.")]
        [SerializeField] RectTransform view, world;
        [SerializeField] CityDrawing land, streets, mainRoads;
        [SerializeField] RawImage water;
        [SerializeField] RouteLine route;
        [SerializeField] RectTransform me, parked;
        [SerializeField] Image jobPin, waypointPin;
        [Tooltip("Copied for every name, landmark and bus stop.")]
        [SerializeField] Text areaName, streetName;
        [SerializeField] RectTransform landmark, police, stop, gas, diner, transit, clothing;
        [SerializeField] Text status;

        const float StartZoom = 0.16f, Nearest = 1.4f, Step = 1.6f, PinReach = 26f, RouteWide = 7f, Spare = 0.35f;
        const int StreetNames = 26;

        class Label { public Text text; public CityMap.Place place; public Vector2 size, above; }

        readonly List<Label> areas = new();
        readonly List<(RectTransform icon, Vector2 at)> icons = new();
        readonly List<(Text text, Vector2 at)> names = new();
        CityMap map;
        Rect drawn;
        float drawnZoom, zoomGoal, namesZoom;
        Vector2 around;

        /// <summary>The spot in the middle of the screen, in metres.</summary>
        public Vector2 Middle { get; private set; }
        /// <summary>Screen units for each metre.</summary>
        public float Zoom { get; private set; } = StartZoom;
        public RouteLine Route => route;
        public MapTouch Touch => touch;
        public Image JobPin => jobPin;
        public Image WaypointPin => waypointPin;
        public string Status => status.text;
        /// <summary>More places that a tap snaps to, such as a fence. See CrimeMarks. Gas, diners, clothing shops and the transit center always do.</summary>
        public List<System.Func<Vector2, float, Vector2?>> Snaps { get; } = new();
        /// <summary>The names of areas that are shown now.</summary>
        public IEnumerable<string> AreaNames => areas.Where(a => a.text.gameObject.activeSelf).Select(a => a.text.text);
        public IEnumerable<string> StreetNamesShown => names.Where(n => n.text.gameObject.activeSelf).Select(n => n.text.text);
        Button Clear => buttons[3];
        float Smallest => Mathf.Min(view.rect.width / map.bounds.width, view.rect.height / map.bounds.height) * 0.95f;

        protected override void Awake()
        {
            base.Awake();
            minimap.onClick.AddListener(Show);
            touch.Slid += (from, to) => { Middle -= (Local(to) - Local(from)) / Zoom; zoomGoal = Zoom; };
            touch.Zoomed += (times, spot) => { ZoomTo(Zoom * times, Local(spot)); zoomGoal = Zoom; };
            touch.Tapped += spot => Tap(Middle + Local(spot) / Zoom);
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            Controls.Paused = false;
        }

        protected override void Update()
        {
            bool key = Controls.Map.WasPressedThisFrame() && Controls.MenuChanged != Time.frameCount;
            if (Open && key) { Back(); return; }
            base.Update();
            if (!Open && key) Show();
        }

        public void Show()
        {
            if (Open || Controls.InMenu || streamer.Covered || streamer.Manifest == null) return;
            if (map == null) Prepare();
            SetOpen(true);
            Controls.Paused = true;
            // Enter must not press a button that nobody chose.
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            (Middle, Zoom, zoomGoal, drawnZoom) = (Gps.Flat(player.Current.position), StartZoom, StartZoom, 0f);
            Canvas.ForceUpdateCanvases();
            LateUpdate();
        }

        protected override void Back()
        {
            SetOpen(false);
            Controls.Paused = false;
        }

        protected override void Choose(int number)
        {
            switch (number)
            {
                case 0: GoTo(zoomGoal * Step); break;
                case 1: GoTo(zoomGoal / Step); break;
                case 2: (Middle, around) = (Gps.Flat(player.Current.position), Vector2.zero); break;
                case 3: gps.ClearWaypoint(); break;
                default: Back(); break;
            }
        }

        void GoTo(float zoom) => (zoomGoal, around) = (Mathf.Clamp(zoom, Smallest, Nearest), Vector2.zero);

        /// <summary>A tap on the map: a new waypoint, or away with the one that is there.</summary>
        public void Tap(Vector2 spot)
        {
            Vector2? place = Closest(spot, PinReach / Zoom);
            // Two diners are neighbors: the one that is closer to the finger counts, not the pin on the other.
            if (gps.Waypoint is Vector2 old && Vector2.Distance(old, spot) * Zoom < PinReach && (place is not Vector2 other || Vector2.Distance(old, spot) <= Vector2.Distance(other, spot) + 1f)) gps.ClearWaypoint();
            else if (map.land.Any(l => l.Contains(spot))) gps.SetWaypoint(place ?? spot);
        }

        // The closest place to a tap that has an icon of its own, so the route goes right there.
        Vector2? Closest(Vector2 spot, float reach)
        {
            Vector2? best = null;
            foreach (CityMap.Place place in map.places) if (place.kind >= CityMap.PlaceKind.Gas) Try(place.at);
            foreach (System.Func<Vector2, float, Vector2?> snap in Snaps) Try(snap(spot, reach));
            return best;

            void Try(Vector2? at)
            {
                if (at is not Vector2 there || Vector2.Distance(there, spot) >= reach) return;
                (best, reach) = (there, Vector2.Distance(there, spot));
            }
        }

        // From pixels to units of this screen, from the middle.
        Vector2 Local(Vector2 pixels)
        {
            Canvas screen = view.GetComponentInParent<Canvas>().rootCanvas;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(view, pixels, screen.renderMode == RenderMode.ScreenSpaceOverlay ? null : screen.worldCamera, out Vector2 spot);
            return spot;
        }

        // The spot under the fingers stays there.
        void ZoomTo(float zoom, Vector2 fixedSpot)
        {
            zoom = Mathf.Clamp(zoom, Smallest, Nearest);
            Middle += fixedSpot / Zoom - fixedSpot / zoom;
            Zoom = zoom;
        }

        // ---- Drawing ----

        void Prepare()
        {
            map = gps.Map;
            var depths = new Texture2D(map.waterWide, map.waterHigh, TextureFormat.R8, false, true) { wrapMode = TextureWrapMode.Clamp, name = "City water" };
            depths.LoadRawTextureData(map.water);
            depths.Apply(false, true);
            water.texture = depths;
            water.rectTransform.anchoredPosition = map.bounds.center;
            water.rectTransform.sizeDelta = map.bounds.size;
            foreach (CityMap.Place place in map.places.OrderByDescending(HasStop).ThenByDescending(p => p.size))
            {
                if (place.kind == CityMap.PlaceKind.Area)
                {
                    Text text = Copy(areaName);
                    text.text = place.name;
                    areas.Add(new Label { text = text, place = place, size = new Vector2(text.preferredWidth, text.preferredHeight), above = HasStop(place) ? Vector2.up * 24f : Vector2.zero }); // over its bus sign
                }
                else
                {
                    RectTransform icon = Copy(place.kind switch { CityMap.PlaceKind.Police => police, CityMap.PlaceKind.Gas => gas, CityMap.PlaceKind.Diner => diner, CityMap.PlaceKind.Transit => transit, CityMap.PlaceKind.Clothing => clothing, _ => landmark });
                    icon.GetComponentInChildren<Text>().text = place.name;
                    icons.Add((icon, place.at));
                }
            }
            foreach (CityHubs.Hub hub in bus.Hubs) icons.Add((Copy(stop), Gps.Flat(hub.stop)));
            for (int i = 0; i < StreetNames; i++) names.Add((Copy(streetName), default));

            bool HasStop(CityMap.Place place) => bus.Hubs.Any(h => h.name.StartsWith(place.name));
        }

        static T Copy<T>(T from) where T : Component
        {
            T copy = Instantiate(from, from.transform.parent);
            copy.transform.SetSiblingIndex(from.transform.GetSiblingIndex()); // under the pins and the player
            copy.gameObject.SetActive(true);
            return copy;
        }

        void LateUpdate()
        {
            if (!Open || map == null) return;
            if (Mathf.Abs(zoomGoal / Zoom - 1f) > 0.002f) ZoomTo(Mathf.Lerp(Zoom, zoomGoal, 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime)), around);
            Middle = Vector2.Max(map.bounds.min, Vector2.Min(map.bounds.max, Middle));

            world.localScale = new Vector3(Zoom, Zoom, 1f);
            world.anchoredPosition = -Middle * Zoom;
            Vector2 size = view.rect.size / Zoom;
            var seen = new Rect(Middle - size / 2f, size);
            // Sliding and zooming only move the drawing. A new one is made when an edge would show or the lines get too thin or thick.
            if (drawnZoom == 0f || Zoom > drawnZoom * 1.3f || Zoom < drawnZoom / 1.3f || !Covers(seen))
            {
                drawn = new Rect(seen.position - size * Spare, size * (1f + 2f * Spare));
                drawnZoom = Zoom;
                foreach (CityDrawing layer in new[] { land, streets, mainRoads }) layer.Draw(map, drawn, Zoom);
                NameStreets(seen);
            }
            route.Draw(gps.Route, gps.Along, Vector2.zero, map.bounds, RouteWide / drawnZoom, gps.Colour);
            if (namesZoom != Zoom) NameAreas();

            foreach (Label a in areas) if (a.text.gameObject.activeSelf) a.text.rectTransform.anchoredPosition = On(a.place.at) + a.above;
            foreach ((Text text, Vector2 at) in names) if (text.gameObject.activeSelf) text.rectTransform.anchoredPosition = On(at);
            foreach ((RectTransform icon, Vector2 at) in icons) icon.anchoredPosition = On(at);
            Transform who = player.Current;
            me.anchoredPosition = On(Gps.Flat(who.position));
            me.localRotation = Quaternion.Euler(0f, 0f, -who.eulerAngles.y);
            Set(parked, player.Walking, Gps.Flat(car.position));
            Set(jobPin.rectTransform, yber.Waypoint.HasValue, Gps.Flat(yber.Waypoint ?? default));
            jobPin.color = yber.WaypointColour;
            Set(waypointPin.rectTransform, gps.Waypoint.HasValue, gps.Waypoint ?? default);
            waypointPin.color = gps.WaypointColour;
            if (Clear.gameObject.activeSelf != gps.Waypoint.HasValue) Clear.gameObject.SetActive(gps.Waypoint.HasValue);

            string words = gps.Goal == null ? "Tap the map to set a waypoint"
                : (gps.ToWaypoint ? "Waypoint" : yber.Shift.HasPassenger ? "Drop-off" : "Pickup") + ":  " + (gps.Route == null ? "no road goes there" : Gps.Words(gps.Left) + " to drive");
            if (status.text != words) status.text = words;

            bool Covers(Rect r) => drawn.Contains(r.min) && drawn.Contains(r.max);
        }

        /// <summary>Where a spot in the world is on the screen, from its middle.</summary>
        public Vector2 On(Vector2 spot) => (spot - Middle) * Zoom;

        void Set(RectTransform icon, bool show, Vector2 at)
        {
            if (icon.gameObject.activeSelf != show) icon.gameObject.SetActive(show);
            icon.anchoredPosition = On(at);
        }

        // The neighborhoods to start in first, then the biggest areas. A name that would touch another one waits until the player zooms in.
        void NameAreas()
        {
            namesZoom = Zoom;
            // From far away the names of landmarks would cover each other. Their signs are enough.
            foreach ((RectTransform icon, _) in icons)
                if (icon.childCount > 0 && icon.GetChild(0).gameObject.activeSelf != Zoom > 0.09f) icon.GetChild(0).gameObject.SetActive(Zoom > 0.09f);
            var taken = new List<Rect>();
            foreach (Label a in areas)
            {
                var box = new Rect(a.place.at * Zoom + a.above - a.size / 2f - Vector2.one * 4f, a.size + Vector2.one * 8f);
                bool free = !taken.Any(t => t.Overlaps(box));
                if (free) taken.Add(box);
                if (a.text.gameObject.activeSelf != free) a.text.gameObject.SetActive(free);
            }
        }

        // The longest piece of each street in view gets its name, main roads first.
        void NameStreets(Rect seen)
        {
            foreach ((Text text, _) in names) text.gameObject.SetActive(false);
            if (Zoom < 0.1f) return;
            var taken = new List<Rect>();
            int used = 0;
            var longest = map.roads.Where(r => map.streets[r.street] != "" && r.kind != CityMap.Kind.Ramp && r.high.x > seen.xMin && r.high.y > seen.yMin && r.low.x < seen.xMax && r.low.y < seen.yMax)
                .GroupBy(r => r.street).Select(g => g.OrderByDescending(r => r.length).First())
                .OrderBy(r => r.kind is CityMap.Kind.Main or CityMap.Kind.Highway ? 0 : 1).ThenByDescending(r => r.length);
            foreach (CityMap.Road road in longest)
            {
                if (used == names.Count) break;
                string name = map.streets[road.street];
                float wide = name.Length * 7f;
                if (road.length * Zoom < wide * (road.kind is CityMap.Kind.Main or CityMap.Kind.Highway ? 0.6f : 1.1f)) continue;
                int k = road.points.Length / 2;
                Vector2 a = road.points[Mathf.Max(k - 1, 0)], b = road.points[k], at = (a + b) / 2f;
                float angle = Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg;
                if (angle > 90f) angle -= 180f; else if (angle < -90f) angle += 180f; // never upside down
                float turned = Mathf.Abs(angle * Mathf.Deg2Rad);
                Vector2 size = new(wide * Mathf.Cos(turned) + 14f, wide * Mathf.Sin(turned) + 14f);
                var box = new Rect(at * Zoom - size / 2f, size);
                if (!seen.Contains(at) || taken.Any(t => t.Overlaps(box))) continue;
                taken.Add(box);
                Text text = names[used].text;
                text.text = name;
                text.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle);
                text.gameObject.SetActive(true);
                names[used++] = (text, at);
            }
        }
    }
}
