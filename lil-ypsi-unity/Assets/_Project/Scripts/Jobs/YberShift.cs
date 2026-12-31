using System;
using UnityEngine;

namespace LilYpsi.Jobs
{
    public enum YberStage { OffDuty, Waiting, Offer, ToPickup, Boarding, ToDropoff }

    /// <summary>What the driver is doing right now.</summary>
    public struct DriverNow
    {
        public Vector3 car;
        /// <summary>Metres per second, never negative.</summary>
        public float speed;
        public bool inCar;
    }

    /// <summary>What the passenger paid.</summary>
    public class Receipt
    {
        public RideRequest ride;
        public int speedTip, careTip, bumps;
        public float seconds;
        public int Tip => speedTip + careTip;
        public int Total => ride.fare + Tip;
    }

    /// <summary>
    /// The rules of a Yber shift, step by step: wait, offer, drive to the pickup, let the passenger in, drive
    /// to the drop-off, get paid, wait again. It knows nothing about screens, keys or 3D, so it can be
    /// tested alone, and a server can run the same rules later.
    /// </summary>
    public class YberShift
    {
        public const float FirstWait = 3f, Cooldown = 6f, TryAgain = 4f, AnswerTime = 20f, BoardingTime = 2.2f;
        /// <summary>How close to the middle of the beacon the car must stop, in metres.</summary>
        public const float Reach = 5.5f;
        public const float StoppedSpeed = 0.8f;
        const float OtherLevel = 3f, Jump = 25f; // on a bridge over the spot does not count; no car drives 25 m in one frame

        IRideSource source;
        float timer;
        Vector3 lastCar;
        bool knowsCar;
        int bumps;
        float riding;

        public YberShift(IRideSource source) => Source = source;

        public YberStage Stage { get; private set; } = YberStage.OffDuty;
        public bool OnDuty => Stage != YberStage.OffDuty;
        /// <summary>The offer or the ride of this moment, or null.</summary>
        public RideRequest Ride { get; private set; }
        /// <summary>Accepted and not finished.</summary>
        public bool Busy => Stage is YberStage.ToPickup or YberStage.Boarding or YberStage.ToDropoff;
        public bool HasPassenger => Stage == YberStage.ToDropoff;
        /// <summary>Seconds left to answer an offer.</summary>
        public float TimeLeft => Stage == YberStage.Offer ? Mathf.Max(timer, 0f) : 0f;

        public event Action Changed;
        /// <summary>The passenger pays.</summary>
        public event Action<Receipt> Paid;
        /// <summary>An offer or ride is over, for any reason.</summary>
        public event Action<RideRequest, RideEnd> Ended;

        /// <summary>Who hands out the rides. Can be changed between rides, such as when joining a server.</summary>
        public IRideSource Source
        {
            get => source;
            set
            {
                if (Ride != null) throw new InvalidOperationException("Finish the ride first");
                if (source != null) source.GaveUp -= RiderGaveUp;
                source = value;
                source.GaveUp += RiderGaveUp;
            }
        }

        public void GoOnDuty()
        {
            if (!OnDuty) Go(YberStage.Waiting, FirstWait);
        }

        /// <summary>Stops working. A ride that is not finished is not paid.</summary>
        public void GoOffDuty()
        {
            if (!OnDuty) return;
            if (Ride != null) End(RideEnd.WentOffDuty);
            Go(YberStage.OffDuty);
        }

        public bool Accept()
        {
            if (Stage != YberStage.Offer) return false;
            if (!source.Claim(Ride)) { StopRide(RideEnd.RiderGaveUp); return false; }
            Go(YberStage.ToPickup);
            return true;
        }

        /// <summary>No to an offer, or giving up a ride. Neither pays.</summary>
        public void Cancel()
        {
            if (Stage == YberStage.Offer) StopRide(RideEnd.Declined);
            else if (Busy) StopRide(RideEnd.Cancelled);
        }

        /// <summary>The car hit something. Passengers do not like that.</summary>
        public void Bump()
        {
            if (HasPassenger) bumps++;
        }

        public void Tick(float seconds, DriverNow now)
        {
            bool jumped = knowsCar && Vector3.Distance(lastCar, now.car) > Jump;
            (lastCar, knowsCar) = (now.car, true);
            timer -= seconds;
            switch (Stage)
            {
                case YberStage.Waiting:
                    if (timer > 0f || !now.inCar) break;
                    Ride = source.Find(now.car);
                    if (Ride == null) timer = TryAgain;
                    else Go(YberStage.Offer, AnswerTime);
                    break;
                case YberStage.Offer:
                    if (timer <= 0f) StopRide(RideEnd.TimedOut);
                    break;
                case YberStage.ToPickup:
                    if (StoppedAt(Ride.pickup.road, now)) Go(YberStage.Boarding, BoardingTime);
                    break;
                case YberStage.Boarding:
                    if (!StoppedAt(Ride.pickup.road, now)) Go(YberStage.ToPickup); // drove off too early
                    else if (timer <= 0f)
                    {
                        (bumps, riding) = (0, 0f);
                        Go(YberStage.ToDropoff);
                    }
                    break;
                case YberStage.ToDropoff:
                    // Taking the bus or starting over with somebody in the car would be a free trip.
                    if (jumped) { StopRide(RideEnd.CarWasMoved); break; }
                    riding += seconds;
                    if (StoppedAt(Ride.dropoff.road, now)) Pay();
                    break;
            }
        }

        static bool StoppedAt(Vector3 spot, DriverNow now)
        {
            Vector3 away = now.car - spot;
            return now.inCar && now.speed < StoppedSpeed && Mathf.Abs(away.y) < OtherLevel && away.x * away.x + away.z * away.z < Reach * Reach;
        }

        void Pay()
        {
            var receipt = new Receipt { ride = Ride, seconds = riding, bumps = bumps, speedTip = RideRates.SpeedTip(Ride, riding), careTip = RideRates.CareTip(Ride, bumps) };
            StopRide(RideEnd.Paid);
            Paid?.Invoke(receipt);
        }

        void RiderGaveUp(RideRequest ride)
        {
            if (Ride != null && ride == Ride) StopRide(RideEnd.RiderGaveUp);
        }

        void StopRide(RideEnd how)
        {
            End(how);
            Go(YberStage.Waiting, Cooldown);
        }

        void End(RideEnd how)
        {
            RideRequest ride = Ride;
            Ride = null;
            source.Ended(ride, how);
            Ended?.Invoke(ride, how);
        }

        void Go(YberStage next, float wait = 0f)
        {
            Stage = next;
            timer = wait;
            Changed?.Invoke();
        }
    }
}
