using LilYpsi.Jobs;
using LilYpsi.MapData;
using LilYpsi.Player;
using LilYpsi.Streaming;
using LilYpsi.Travel;
using LilYpsi.Wayfinding;
using UnityEngine;
using UnityEngine.UI;

namespace LilYpsi.UI
{
    /// <summary>
    /// The corner GPS. The map turns with the camera, like in GTA, and the arrow shows which way the player
    /// is heading. Bus stops are blue signs; the closest one stays at the edge when it is off the map.
    /// The Yber pickup or drop-off and the player's own waypoint are pins that never leave the map, and the
    /// route of the GPS is a bright line. At speed it zooms out to show more of the road.
    /// </summary>
    public class Minimap : MonoBehaviour
    {
        [SerializeField] ChunkStreamer streamer;
        [SerializeField] GetInAndOut player;
        [SerializeField] BusStops bus;
        [SerializeField] YberJobs yber;
        [SerializeField] Gps gps;
        [SerializeField] Image pin, waypoint;
        [SerializeField] RouteLine route;
        [SerializeField] Transform eye;
        [SerializeField] RectTransform window, arrow, north;
        [SerializeField] MapDrawing map;
        [Tooltip("One for each bus stop.")]
        [SerializeField] RectTransform[] stops;
        [Tooltip("How big a metre is on the screen, driving and on foot.")]
        [SerializeField] float driving = 0.55f, walking = 1f;
        [Tooltip("At full speed the map is this much smaller.")]
        [SerializeField] float fastZoom = 0.66f;
        [Tooltip("The player sits this far below the middle, to see more of the road ahead.")]
        [SerializeField] float lower = 30f;

        const float Spare = 90f; // metres to move before the map is drawn again
        const float LookEvery = 0.5f, EdgeGap = 13f, NorthGap = 11f, FarSize = 0.75f, Fast = 26f, RouteWide = 7.5f;

        float scale, drawAt, speed;
        Vector2 last;
        int drawn = -1;

        public MapDrawing Map => map;
        /// <summary>The icons, in the same order as the bus stops.</summary>
        public RectTransform[] Stops => stops;
        public RectTransform Arrow => arrow;
        /// <summary>Where the Yber job wants the player to go.</summary>
        public RectTransform Pin => pin.rectTransform;
        public RectTransform WaypointPin => waypoint.rectTransform;
        public RouteLine Route => route;
        /// <summary>Screen units for each metre.</summary>
        public float Scale => scale;
        public RectTransform Window => window;

        /// <summary>Where a spot in the world is on this map. Outside, it is where the line to it leaves the window.</summary>
        public Vector2 On(Vector2 spot, out bool outside) => AtEdge(Vector2.down * lower, (Vector2)(Quaternion.Euler(0f, 0f, eye.eulerAngles.y) * (spot - Gps.Flat(player.Current.position))) * scale, EdgeGap, out outside);
        /// <summary>How far something is turned on this map that has this heading in the world.</summary>
        public float TurnOf(float yaw) => eye.eulerAngles.y - yaw;

        void Start()
        {
            scale = driving;
            Vector2 middle = Vector2.down * lower;
            map.rectTransform.anchoredPosition = arrow.anchoredPosition = middle;
        }

        void LateUpdate()
        {
            if (streamer.Manifest == null) return;
            Vector3 spot = player.Current.position;
            var at = new Vector2(spot.x, spot.z);

            float farthest = (window.rect.size / 2f + Vector2.up * lower).magnitude / Mathf.Min(driving * fastZoom, walking);
            bool moved = drawn < 0 || (at - map.Middle).sqrMagnitude > Spare * Spare;
            if (moved || drawn != streamer.Finished && Time.unscaledTime >= drawAt)
            {
                map.Draw(streamer, at, farthest + Spare);
                drawn = streamer.Finished;
                drawAt = Time.unscaledTime + LookEvery;
            }

            float step = Vector2.Distance(at, last);
            last = at;
            // A jump across the map is not speed.
            if (step < 5f && Time.deltaTime > 0f) speed = Mathf.Lerp(speed, step / Time.deltaTime, 1f - Mathf.Exp(-3f * Time.deltaTime));
            float goal = player.Walking ? walking : driving * Mathf.Lerp(1f, fastZoom, speed / Fast);
            scale = Mathf.Lerp(scale, goal, 1f - Mathf.Exp(-(player.Walking ? 4f : 2f) * Time.unscaledDeltaTime));
            float turn = eye.eulerAngles.y;
            Quaternion spin = Quaternion.Euler(0f, 0f, turn);
            Vector2 middle = Vector2.down * lower;
            map.rectTransform.localRotation = spin;
            map.rectTransform.localScale = new Vector3(scale, scale, 1f);
            map.rectTransform.anchoredPosition = middle + (Vector2)(spin * (map.Middle - at)) * scale;
            arrow.localRotation = Quaternion.Euler(0f, 0f, turn - player.Current.eulerAngles.y);
            north.anchoredPosition = AtEdge(middle, spin * Vector2.up * 1000f, NorthGap, out _);
            PlaceStops(at, middle, spin);
            PlacePin(pin, yber.Waypoint is Vector3 job ? Gps.Flat(job) : null, yber.WaypointColour);
            PlacePin(waypoint, gps.Waypoint, gps.WaypointColour);
            // It turns with the map, because it is a part of it.
            var seen = new Rect(map.Middle - Vector2.one * (farthest + Spare), Vector2.one * (farthest + Spare) * 2f);
            route.Draw(gps.Route, gps.Along, map.Middle, seen, RouteWide / driving, gps.Colour);

            void PlacePin(Image pin, Vector2? goal, Color colour)
            {
                if (pin.gameObject.activeSelf != goal.HasValue) pin.gameObject.SetActive(goal.HasValue);
                if (goal is not Vector2 spot) return;
                pin.rectTransform.anchoredPosition = AtEdge(middle, (Vector2)(spin * (spot - at)) * scale, EdgeGap, out _);
                pin.color = colour;
            }
        }

        void PlaceStops(Vector2 at, Vector2 middle, Quaternion spin)
        {
            int closest = 0;
            float best = float.MaxValue;
            for (int i = 0; i < stops.Length; i++)
            {
                float away = (Flat(bus.Hubs[i]) - at).sqrMagnitude;
                if (away < best) (best, closest) = (away, i);
            }
            for (int i = 0; i < stops.Length; i++)
            {
                Vector2 spot = AtEdge(middle, (Vector2)(spin * (Flat(bus.Hubs[i]) - at)) * scale, EdgeGap, out bool outside);
                bool show = !outside || i == closest;
                if (stops[i].gameObject.activeSelf != show) stops[i].gameObject.SetActive(show);
                if (!show) continue;
                stops[i].anchoredPosition = spot;
                stops[i].localScale = Vector3.one * (outside ? FarSize : 1f);
            }
        }

        static Vector2 Flat(CityHubs.Hub hub) => new(hub.stop.x, hub.stop.z);

        // Somewhere on the map, or where the line to it leaves the window.
        Vector2 AtEdge(Vector2 from, Vector2 way, float gap, out bool outside)
        {
            Vector2 half = window.rect.size / 2f - Vector2.one * gap;
            float keep = 1f;
            for (int axis = 0; axis < 2; axis++)
            {
                if (way[axis] > 0f) keep = Mathf.Min(keep, (half[axis] - from[axis]) / way[axis]);
                else if (way[axis] < 0f) keep = Mathf.Min(keep, (-half[axis] - from[axis]) / way[axis]);
            }
            outside = keep < 1f;
            return from + way * keep;
        }
    }
}
