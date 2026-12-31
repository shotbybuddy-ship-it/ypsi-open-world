using System;
using System.Linq;
using LilYpsi.MapData;
using UnityEngine;

namespace LilYpsi.Jobs
{
    /// <summary>
    /// Made-up passengers for solo play. Most stand a few blocks away and go a few kilometres; the first
    /// rides of a shift are short ones close by. A long haul across the map is rare and pays well.
    /// </summary>
    public class AiRides : IRideSource
    {
        const float NotRightHere = 110f, AsTheCrowFlies = 1.3f, FarPickup = 1700f, ShortestRide = 700f;
        const int EasyRides = 3, Tries = 3;
        static readonly string[] Names = { "Maya", "Andre", "Tasha", "Luis", "Priya", "Marcus", "Jordan", "Keisha", "Sam", "Nina", "Devon", "Rosa", "Tyler", "Amina", "Chris", "Bea" };

        readonly CityRideSpots.Spot[] spots;
        readonly Func<Vector3, Vector3, float> roadDistance;
        readonly System.Random dice;
        CityRideSpots.Spot last;
        int name, given;

        public event Action<RideRequest> GaveUp { add { } remove { } } // AI passengers are patient

        /// <param name="roadDistance">Metres to drive between two spots. Without it, a guess from the straight line.</param>
        public AiRides(CityRideSpots.Spot[] spots, int? seed = null, Func<Vector3, Vector3, float> roadDistance = null)
        {
            this.spots = spots;
            this.roadDistance = roadDistance ?? ((a, b) => Vector3.Distance(a, b) * AsTheCrowFlies);
            dice = seed is int s ? new System.Random(s) : new System.Random();
            name = dice.Next(Names.Length);
        }

        public RideRequest Find(Vector3 driver)
        {
            bool easy = given < EasyRides;
            CityRideSpots.Spot from = PickStart(driver, easy);
            CityRideSpots.Spot to = from == null ? null : PickEnd(from, easy);
            if (to == null) return null;
            last = to;
            given++;
            var ride = new RideRequest { rider = Names[name++ % Names.Length], pickup = from, dropoff = to, road = roadDistance(from.road, to.road) };
            ride.fare = RideRates.Fare(ride.Length);
            return ride;
        }

        CityRideSpots.Spot PickStart(Vector3 driver, bool easy)
        {
            var near = spots.Where(s => s != last).Select(s => (spot: s, away: Vector3.Distance(s.road, driver))).Where(s => s.away > NotRightHere).OrderBy(s => s.away).ToList();
            if (near.Count == 0) return null;
            // Out in the country the closest few are all there is.
            var close = near.TakeWhile(s => s.away < FarPickup).ToList();
            if (close.Count < 3) close = near.Take(3).ToList();
            float usual = easy ? 350f : 600f;
            (CityRideSpots.Spot spot, float road) best = (null, float.MaxValue);
            for (int i = 0; i < Tries && close.Count > 0; i++)
            {
                int pick = Roll(close.Select(s => Chance(s.away, usual, usual * 0.8f)).ToArray());
                (CityRideSpots.Spot spot, float away) = close[pick];
                close.RemoveAt(pick);
                float road = roadDistance(driver, spot.road);
                if (road < best.road) best = (spot, road);
                // Across the river it can be close by and still a long drive. Then somebody else asks.
                if (road < away * 2f + 250f) return spot;
            }
            return best.spot;
        }

        // Always another neighborhood.
        CityRideSpots.Spot PickEnd(CityRideSpots.Spot from, bool easy)
        {
            var ends = spots.Where(s => s.area != from.area).Select(s => (spot: s, away: Vector3.Distance(s.road, from.road))).Where(s => s.away > ShortestRide).ToArray();
            if (ends.Length == 0) return null;
            float usual = easy ? 1300f : 2200f;
            return ends[Roll(ends.Select(s => Chance(s.away, usual, usual * 0.6f)).ToArray())].spot;
        }

        // Every spot up to the usual distance is as likely; further away it drops quickly but never to nothing.
        // Divided by the distance, because there are more spots in a wide ring than in a small one.
        static float Chance(float away, float usual, float soft)
        {
            float past = Mathf.Max(0f, away - usual) / soft;
            return 1f / ((1f + past * past * past) * Mathf.Max(away, 200f));
        }

        int Roll(float[] chances)
        {
            double left = dice.NextDouble() * chances.Sum();
            for (int i = 0; i < chances.Length; i++) if ((left -= chances[i]) <= 0) return i;
            return chances.Length - 1;
        }

        public bool Claim(RideRequest ride) => true;
        public void Ended(RideRequest ride, RideEnd how) { }
    }
}
