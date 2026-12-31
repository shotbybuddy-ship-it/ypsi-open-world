using System;
using UnityEngine;

namespace LilYpsi.Jobs
{
    public enum YberStage { OffDuty, Searching, OfferPending, EnRouteToPickup, PassengerOnBoard, Completed }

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
    /// The rules of a Yber shift, step by step: search, offer, drive to the pickup, passenger on board, paid,
    /// search again. Only the steps in Allowed exist, and riders are only looked for while Searching, so there
    /// is never a second offer during a ride. It knows nothing about screens, keys or 3D, so it can be tested
    /// alone, and a server can run the same rules later.
    /// </summary>
    public class YberShift
    {
        public const float FirstWait = 3f, Cooldown = 5f, NextWait = 3f, TryAgain = 4f, AnswerTime = 20f, BoardingTime = 2.2f;
        /// <summary>How close to the middle of the beacon the car must stop, in metres.</summary>
        public const float Reach = 5.5f;
        public const float StoppedSpeed = 0.8f;
        const float OtherLevel = 3f, Jumped = 25f; // a bridge over the spot does not count, and nobody drives 25 m in one step

        IRideSource source;
        Vector3 lastCar;
        float timer, riding, smooth = 1f;
        int bumps;

        public YberShift(IRideSource source) => Source = source;

        public YberStage Stage { get; private set; } = YberStage.OffDuty;
        public bool OnDuty => Stage != YberStage.OffDuty;
        /// <summary>The offer or the ride of this moment, or null.</summary>
        public RideRequest Ride { get; private set; }
        /// <summary>Accepted and not finished.</summary>
        public bool Busy => Stage is YberStage.EnRouteToPickup or YberStage.PassengerOnBoard;
        public bool HasPassenger => Stage == YberStage.PassengerOnBoard;
        /// <summary>The car stands at the pickup and the passenger is getting in.</summary>
        public bool Boarding { get; private set; }
        /// <summary>Seconds left to answer an offer.</summary>
        public float TimeLeft => Stage == YberStage.OfferPending ? Mathf.Max(timer, 0f) : 0f;
        /// <summary>How smooth the ride is so far: 1 without a crash, 0 when the passenger has had enough.</summary>
        public float Smooth => smooth;
        /// <summary>The tip when the ride would end now.</summary>
        public int TipSoFar => HasPassenger ? RideRates.SpeedTip(Ride, riding) + RideRates.CareTip(Ride, smooth) : 0;

        public event Action Changed;
        /// <summary>The passenger pays.</summary>
        public event Action<Receipt> Paid;
        /// <summary>An offer or ride is over, for any reason.</summary>
        public event Action<RideRequest, RideEnd> Ended;
        /// <summary>The passenger felt a crash.</summary>
        public event Action<RideRequest> Shaken;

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

        /// <summary>The only steps there are.</summary>
        public static bool Allowed(YberStage from, YberStage to) => to == YberStage.OffDuty ? from != YberStage.OffDuty : (from, to) switch
        {
            (YberStage.OffDuty, YberStage.Searching) => true,
            (YberStage.Searching, YberStage.OfferPending) => true,
            (YberStage.OfferPending, YberStage.EnRouteToPickup) => true,
            (YberStage.EnRouteToPickup, YberStage.PassengerOnBoard) => true,
            (YberStage.PassengerOnBoard, YberStage.Completed) => true,
            // Declined, missed, cancelled, or ready for the next one.
            (YberStage.OfferPending or YberStage.EnRouteToPickup or YberStage.PassengerOnBoard or YberStage.Completed, YberStage.Searching) => true,
            _ => false,
        };

        public void GoOnDuty()
        {
            if (!OnDuty) Go(YberStage.Searching, FirstWait);
        }

        /// <summary>Stops working. A ride that is not finished is not paid.</summary>
        public void GoOffDuty()
        {
            if (!OnDuty) return;
            End(RideEnd.WentOffDuty);
            Go(YberStage.OffDuty);
        }

        public bool Accept()
        {
            if (Stage != YberStage.OfferPending) return false;
            if (!source.Claim(Ride)) { SearchAgain(RideEnd.RiderGaveUp); return false; }
            Go(YberStage.EnRouteToPickup);
            return true;
        }

        /// <summary>No to an offer, or giving up a ride. Neither pays.</summary>
        public void Cancel()
        {
            if (Stage == YberStage.OfferPending) SearchAgain(RideEnd.Declined);
            else if (Busy) SearchAgain(RideEnd.Cancelled);
        }

        /// <summary>The car hit something, losing this much speed at once in metres per second.</summary>
        public void Bump(float hard = 5f)
        {
            if (!HasPassenger) return;
            bumps++;
            smooth = Mathf.Max(0f, smooth - Mathf.Clamp(hard * 0.035f, 0.12f, 0.4f));
            Shaken?.Invoke(Ride);
        }

        public void Tick(float seconds, DriverNow now)
        {
            timer -= seconds;
            bool jumped = Vector3.Distance(now.car, lastCar) > Jumped;
            lastCar = now.car;
            switch (Stage)
            {
                case YberStage.Searching:
                    if (timer > 0f || !now.inCar) break;
                    Ride = source.Find(now.car);
                    if (Ride == null) timer = TryAgain;
                    else Go(YberStage.OfferPending, AnswerTime);
                    break;
                case YberStage.OfferPending:
                    if (timer <= 0f) SearchAgain(RideEnd.TimedOut);
                    break;
                case YberStage.EnRouteToPickup:
                    bool there = StoppedAt(Ride.pickup.road, now);
                    if (there != Boarding)
                    {
                        // Driving off too early starts the pickup again.
                        (Boarding, timer) = (there, BoardingTime);
                        Changed?.Invoke();
                    }
                    else if (Boarding && timer <= 0f)
                    {
                        (bumps, riding, smooth) = (0, 0f, 1f);
                        Go(YberStage.PassengerOnBoard);
                    }
                    break;
                case YberStage.PassengerOnBoard:
                    // The bus is no shortcut. The passenger does not come along.
                    if (jumped) { SearchAgain(RideEnd.CarWasMoved); break; }
                    riding += seconds;
                    if (StoppedAt(Ride.dropoff.road, now)) Pay();
                    break;
                case YberStage.Completed:
                    if (timer <= 0f) Go(YberStage.Searching, NextWait);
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
            var receipt = new Receipt { ride = Ride, seconds = riding, bumps = bumps, speedTip = RideRates.SpeedTip(Ride, riding), careTip = RideRates.CareTip(Ride, smooth) };
            End(RideEnd.Paid);
            Go(YberStage.Completed, Cooldown);
            Paid?.Invoke(receipt);
        }

        void RiderGaveUp(RideRequest ride)
        {
            if (Ride != null && ride == Ride) SearchAgain(RideEnd.RiderGaveUp);
        }

        void SearchAgain(RideEnd how)
        {
            End(how);
            Go(YberStage.Searching, Cooldown);
        }

        void End(RideEnd how)
        {
            RideRequest ride = Ride;
            Ride = null;
            if (ride == null) return;
            source.Ended(ride, how);
            Ended?.Invoke(ride, how);
        }

        void Go(YberStage next, float wait = 0f)
        {
            if (!Allowed(Stage, next)) throw new InvalidOperationException($"A Yber shift cannot go from {Stage} to {next}");
            (Stage, timer, Boarding) = (next, wait, false);
            Changed?.Invoke();
        }
    }
}
