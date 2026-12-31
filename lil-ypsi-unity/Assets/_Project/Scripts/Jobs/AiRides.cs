using System;
using System.Linq;
using LilYpsi.MapData;
using UnityEngine;

namespace LilYpsi.Jobs
{
    /// <summary>Made-up passengers for solo play: somebody not far away who wants to go to another neighborhood.</summary>
    public class AiRides : IRideSource
    {
        const float NotRightHere = 60f, ShortestRide = 500f;
        const int Closest = 6;
        static readonly string[] Names = { "Maya", "Andre", "Tasha", "Luis", "Priya", "Marcus", "Jordan", "Keisha", "Sam", "Nina", "Devon", "Rosa", "Tyler", "Amina", "Chris", "Bea" };

        readonly CityRideSpots.Spot[] spots;
        readonly System.Random dice;
        CityRideSpots.Spot last;
        int name;

        public event Action<RideRequest> GaveUp { add { } remove { } } // AI passengers are patient

        public AiRides(CityRideSpots.Spot[] spots, int? seed = null)
        {
            this.spots = spots;
            dice = seed is int s ? new System.Random(s) : new System.Random();
            name = dice.Next(Names.Length);
        }

        public RideRequest Find(Vector3 driver)
        {
            CityRideSpots.Spot[] near = spots.Where(s => s != last && Vector3.Distance(s.road, driver) > NotRightHere)
                .OrderBy(s => (s.road - driver).sqrMagnitude).Take(Closest).ToArray();
            if (near.Length == 0) return null;
            CityRideSpots.Spot from = near[dice.Next(near.Length)];
            CityRideSpots.Spot to = PickEnd(from);
            if (to == null) return null;
            last = to;
            var ride = new RideRequest { rider = Names[name++ % Names.Length], pickup = from, dropoff = to };
            ride.fare = RideRates.Fare(ride.Length);
            return ride;
        }

        // Any other neighborhood, but close ones more often. A ride across the whole map is rare and pays well.
        CityRideSpots.Spot PickEnd(CityRideSpots.Spot from)
        {
            var ends = spots.Where(s => s.area != from.area && Vector3.Distance(s.road, from.road) > ShortestRide)
                .Select(s => (spot: s, chance: 1f / (300f + Vector3.Distance(s.road, from.road)))).ToArray();
            double left = dice.NextDouble() * ends.Sum(e => e.chance);
            foreach ((CityRideSpots.Spot spot, float chance) in ends)
                if ((left -= chance) <= 0) return spot;
            return ends.Length > 0 ? ends[^1].spot : null;
        }

        public bool Claim(RideRequest ride) => true;
        public void Ended(RideRequest ride, RideEnd how) { }
    }
}
