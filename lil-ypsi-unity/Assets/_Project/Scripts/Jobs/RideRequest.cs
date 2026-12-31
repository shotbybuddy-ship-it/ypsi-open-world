using System;
using LilYpsi.MapData;
using UnityEngine;

namespace LilYpsi.Jobs
{
    /// <summary>One person who wants a ride. The same for AI passengers and, later, real players.</summary>
    public class RideRequest
    {
        public string rider;
        public CityRideSpots.Spot pickup, dropoff;
        /// <summary>Dollars, without the tip.</summary>
        public int fare;
        /// <summary>The game draws a walking passenger. False for a real player, who has a body already.</summary>
        public bool drawPassenger = true;

        /// <summary>Metres in a straight line.</summary>
        public float Length => Vector3.Distance(pickup.road, dropoff.road);
    }

    public enum RideEnd { Paid, Declined, TimedOut, Cancelled, WentOffDuty, CarWasMoved, RiderGaveUp }

    /// <summary>
    /// Where ride requests come from. AiRides makes them up for solo play. In multiplayer another one can
    /// hand out requests from real players; the job, the beacon and the screen stay the same.
    /// </summary>
    public interface IRideSource
    {
        /// <summary>Somebody who wants a ride, or null when nobody does right now.</summary>
        RideRequest Find(Vector3 driver);
        /// <summary>The driver said yes. False when it is too late, such as when another driver was quicker.</summary>
        bool Claim(RideRequest ride);
        /// <summary>The offer or the ride is over.</summary>
        void Ended(RideRequest ride, RideEnd how);
        /// <summary>The rider does not want the ride any more.</summary>
        event Action<RideRequest> GaveUp;
    }

    /// <summary>What a ride costs and what a good driver gets on top.</summary>
    public static class RideRates
    {
        const float Start = 25f, PerKm = 8f, MostForSpeed = 0.15f, MostForCare = 0.10f;
        const float StreetsAreLonger = 1.35f, GoodSpeed = 13f, Spare = 20f; // m/s, about 29 mph; seconds

        public static int Fare(float metres) => Mathf.RoundToInt(Start + metres / 1000f * PerKm);

        /// <summary>Seconds a good driver needs. Up to that, the whole speed tip.</summary>
        public static float GoodTime(float metres) => metres * StreetsAreLonger / GoodSpeed + Spare;

        public static int SpeedTip(RideRequest ride, float seconds)
        {
            float late = seconds / GoodTime(ride.Length) - 1f;
            return Mathf.RoundToInt(ride.fare * MostForSpeed * Mathf.Clamp01(1f - late / 0.6f));
        }

        /// <summary>Every bump costs a third of the careful driving tip.</summary>
        public static int CareTip(RideRequest ride, int bumps) => Mathf.RoundToInt(ride.fare * MostForCare * Mathf.Clamp01(1f - bumps / 3f));
    }
}
