using System;
using LilYpsi.Core;
using LilYpsi.MapData;
using LilYpsi.Player;
using LilYpsi.Streaming;
using UnityEngine;

namespace LilYpsi.Wayfinding
{
    /// <summary>
    /// The player's GPS. It keeps two places to go to: the one a job asks for and the purple waypoint the
    /// player puts on the map. The newest one gets the route. It follows the player along the route and
    /// finds a new one after a wrong turn. The minimap, the big map and the turn banner all read it.
    /// </summary>
    [DefaultExecutionOrder(-50)] // jobs ask it for distances when they start
    public class Gps : MonoBehaviour
    {
        [Tooltip("Made by Lil Ypsi > Make The City Map.")]
        [SerializeField] TextAsset cityMap;
        [SerializeField] ChunkStreamer streamer;
        [SerializeField] GetInAndOut player;
        [SerializeField] Color waypointColour = new(0.72f, 0.36f, 1f);

        const float LookEvery = 0.1f, OffRoute = 24f, Again = 1f, MovedOn = 12f, WentBack = 35f, There = 18f, Moving = 2f;

        Vector3 jobSpot, lastSpot;
        Color jobColour;
        bool hasJob, waypointFirst;
        Vector2 heading, askedAt;
        float lookAt, askedWhen = -10f, farthest;

        public RoadGraph Roads { get; private set; }
        public CityMap Map => Roads.Map;
        /// <summary>The player's own pin on the map, or null.</summary>
        public Vector2? Waypoint { get; private set; }
        /// <summary>The way to go now, or null.</summary>
        public Route Route { get; private set; }
        /// <summary>Metres of the route already behind the player.</summary>
        public float Along { get; private set; }
        /// <summary>Metres still to drive, with the last bit beside the road.</summary>
        public float Left => Route == null ? 0f : Mathf.Max(Route.Length - Along, 0f);
        public bool ToWaypoint => Waypoint.HasValue && (waypointFirst || !hasJob);
        public Vector2? Goal => ToWaypoint ? Waypoint : hasJob ? Flat(jobSpot) : null;
        public Color Colour => ToWaypoint ? waypointColour : jobColour;
        public Color WaypointColour => waypointColour;
        public Turn Next => Route.NextTurn(Along + 4f);
        /// <summary>The route starts behind the player.</summary>
        public bool Backwards => Route != null && Left > 20f && Vector2.Dot(heading, (Route.PointAt(Along + 12f) - Route.PointAt(Along)).normalized) < -0.6f;
        /// <summary>How often a route was worked out.</summary>
        public int Searches { get; private set; }
        /// <summary>The goal or the route changed.</summary>
        public event Action Changed;

        public static Vector2 Flat(Vector3 p) => new(p.x, p.z);

        void Awake() => Roads = new RoadGraph(CityMap.Read(cityMap.bytes));

        /// <summary>Where a job wants the player to go. It takes over the route from the player's waypoint, which stays on the map.</summary>
        public void SetJob(Vector3 spot, Color colour)
        {
            if (hasJob && jobSpot == spot && jobColour == colour) return;
            (hasJob, jobSpot, jobColour, waypointFirst) = (true, spot, colour, false);
            Restart();
        }

        public void ClearJob()
        {
            if (!hasJob) return;
            hasJob = false;
            Restart();
        }

        public void SetWaypoint(Vector2 spot)
        {
            (Waypoint, waypointFirst) = (spot, true);
            Restart();
        }

        public void ClearWaypoint()
        {
            if (Waypoint == null) return;
            (Waypoint, waypointFirst) = (null, false);
            Restart();
        }

        void Restart()
        {
            Route = null;
            Ask();
            Changed?.Invoke();
        }

        void Ask()
        {
            if (Goal is not Vector2 goal) { Route = null; return; }
            Vector2 here = Flat(player.Current.position);
            (askedAt, askedWhen, Along, farthest) = (here, Time.unscaledTime, 0f, 0f);
            Route = Roads.Find(here, goal, heading);
            Searches++;
        }

        void Update()
        {
            if (streamer.Covered || Controls.Paused) return;
            Vector3 spot = player.Current.position;
            Vector2 step = Flat(spot - lastSpot), here = Flat(spot);
            lastSpot = spot;
            // Which way the player really goes, also in reverse. Standing still, which way the car points.
            if (step.magnitude > Moving * Time.deltaTime && step.magnitude < 5f) heading = step.normalized;
            else if (step.magnitude >= 5f || heading == default) heading = Flat(player.Current.forward).normalized;
            if (Time.unscaledTime < lookAt || Goal is not Vector2 goal) return;
            lookAt = Time.unscaledTime + LookEvery;

            if (ToWaypoint && Vector2.Distance(here, goal) < There) { ClearWaypoint(); return; }
            if (Route != null)
            {
                // Close by first, so a route that crosses itself does not skip ahead.
                (float at, float away) = Route.Closest(here, Along - 40f, Along + 90f);
                bool lost = away > OffRoute;
                if (!lost) { Along = at; farthest = Mathf.Max(farthest, at); }
                if (!lost && farthest - at < WentBack) return;
            }
            // Wrong turn. In a parking lot far from any road, asking again only helps after moving.
            if (Time.unscaledTime - askedWhen < Again || Vector2.Distance(here, askedAt) < MovedOn) return;
            Ask();
            Changed?.Invoke();
        }

        /// <summary>Metres to drive between two spots in the world.</summary>
        public float RoadDistance(Vector3 from, Vector3 to) => Roads.Distance(Flat(from), Flat(to));

        // ---- Words ----

        /// <summary>"300 ft" or "1.2 mi".</summary>
        public static string Words(float metres)
        {
            float feet = metres * 3.28084f;
            if (feet < 950f) return Mathf.Max(Mathf.RoundToInt(feet / (feet < 200f ? 10f : 50f)) * (feet < 200f ? 10 : 50), 0) + " ft";
            return (metres / 1609.34f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " mi";
        }

        /// <summary>"Turn right in 300 ft", or "Turn right now".</summary>
        public static string Words(Turn turn, float metres)
        {
            string what = turn.kind switch
            {
                TurnKind.Left => "Turn left", TurnKind.Right => "Turn right", TurnKind.SharpLeft => "Sharp left", TurnKind.SharpRight => "Sharp right",
                TurnKind.KeepLeft => "Keep left", TurnKind.KeepRight => "Keep right", TurnKind.UTurn => "Make a U-turn", TurnKind.Arrive => "Arrive", _ => "Go straight",
            };
            return metres < 12f ? turn.kind == TurnKind.Arrive ? "You are here" : what + " now" : $"{what} in {Words(metres)}";
        }
    }
}
