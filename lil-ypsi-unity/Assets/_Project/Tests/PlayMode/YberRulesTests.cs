using System;
using System.Collections.Generic;
using System.Linq;
using LilYpsi.Jobs;
using LilYpsi.MapData;
using NUnit.Framework;
using UnityEngine;

namespace LilYpsi.Tests
{
    /// <summary>Checks the rules of a Yber shift alone, without opening the game.</summary>
    public class YberRulesTests
    {
        /// <summary>Stands in for real players on a server.</summary>
        class PretendServer : IRideSource
        {
            public RideRequest next;
            public bool tooLate;
            public readonly List<RideEnd> ends = new();
            public event Action<RideRequest> GaveUp;
            public int searches;
            public RideRequest Find(Vector3 driver) { searches++; return next; }
            public bool Claim(RideRequest ride) => !tooLate;
            public void Ended(RideRequest ride, RideEnd how) => ends.Add(how);
            public void GiveUp(RideRequest ride) => GaveUp?.Invoke(ride);
        }

        static readonly Vector3 Start = new(-300f, 0f, 0f), Pickup = Vector3.zero, Dropoff = new(1000f, 0f, 0f);
        PretendServer server;
        YberShift shift;
        Vector3 car;
        Receipt paid;
        int pays;

        [SetUp]
        public void Begin()
        {
            server = new PretendServer { next = new RideRequest { rider = "Test", fare = 40, pickup = Spot("A", Pickup), dropoff = Spot("B", Dropoff) } };
            shift = new YberShift(server);
            (car, paid, pays) = (Start, null, 0);
            shift.Paid += r => { paid = r; pays++; };
        }

        static CityRideSpots.Spot Spot(string area, Vector3 at) => new() { area = area, road = at, curb = at + Vector3.right * 4f };

        void Pass(float seconds, float speed = 0f, bool inCar = true)
        {
            for (float t = 0f; t < seconds; t += 0.05f) shift.Tick(0.05f, new DriverNow { car = car, speed = speed, inCar = inCar });
        }

        void Drive(Vector3 to, float speed = 20f)
        {
            while (car != to)
            {
                car = Vector3.MoveTowards(car, to, speed * 0.05f);
                shift.Tick(0.05f, new DriverNow { car = car, speed = speed, inCar = true });
            }
        }

        void GetOffer() { shift.GoOnDuty(); Pass(YberShift.FirstWait + 0.1f); Assert.AreEqual(YberStage.OfferPending, shift.Stage); }

        void PickUp()
        {
            GetOffer();
            Assert.IsTrue(shift.Accept());
            Drive(Pickup);
            Pass(YberShift.BoardingTime + 0.2f);
            Assert.AreEqual(YberStage.PassengerOnBoard, shift.Stage);
        }

        [Test]
        public void AWholeRidePaysOnceAndTheNextOneFollows()
        {
            Assert.AreEqual(YberStage.OffDuty, shift.Stage);
            Pass(60f);
            Assert.AreEqual(YberStage.OffDuty, shift.Stage, "a ride came while off duty");
            GetOffer();
            Assert.IsTrue(shift.Accept());
            Assert.AreEqual(YberStage.EnRouteToPickup, shift.Stage);
            Drive(Pickup);
            Assert.AreEqual(YberStage.EnRouteToPickup, shift.Stage, "boarded a moving car");
            Pass(0.2f);
            Assert.IsTrue(shift.Boarding);
            Pass(YberShift.BoardingTime);
            Assert.AreEqual(YberStage.PassengerOnBoard, shift.Stage);
            Drive(Dropoff);
            Assert.AreEqual(0, pays, "paid before stopping");
            Pass(0.1f);
            Assert.AreEqual(1, pays);
            Assert.AreEqual(40 + 4 + 8, paid.Total);
            Assert.AreEqual(YberStage.Completed, shift.Stage);
            Pass(YberShift.Cooldown - 0.5f);
            Assert.AreEqual(YberStage.Completed, shift.Stage, "no pause between rides");
            Pass(1f);
            Assert.AreEqual(YberStage.Searching, shift.Stage);
            Pass(YberShift.NextWait);
            Assert.AreEqual(YberStage.OfferPending, shift.Stage);
            Assert.AreEqual(1, pays);
            CollectionAssert.AreEqual(new[] { RideEnd.Paid }, server.ends);
        }

        [Test]
        public void DecliningAndMissingAnOfferCostNothing()
        {
            GetOffer();
            shift.Cancel();
            Assert.AreEqual(YberStage.Searching, shift.Stage);
            Assert.IsNull(shift.Ride);
            Pass(YberShift.Cooldown + 0.2f);
            Assert.AreEqual(YberStage.OfferPending, shift.Stage);
            Pass(YberShift.AnswerTime + 0.2f);
            Assert.AreEqual(YberStage.Searching, shift.Stage);
            Assert.IsFalse(shift.Accept(), "accepted an offer that was gone");
            CollectionAssert.AreEqual(new[] { RideEnd.Declined, RideEnd.TimedOut }, server.ends);
            Assert.AreEqual(0, pays);
        }

        [Test]
        public void CancellingOrGoingOffDutyPaysNothing()
        {
            PickUp();
            shift.Cancel();
            Assert.AreEqual(YberStage.Searching, shift.Stage);
            Assert.IsTrue(shift.OnDuty);
            Pass(YberShift.Cooldown + 0.2f);
            shift.Accept();
            shift.GoOffDuty();
            Assert.AreEqual(YberStage.OffDuty, shift.Stage);
            Assert.IsNull(shift.Ride);
            Drive(Dropoff);
            Pass(30f);
            Assert.AreEqual(YberStage.OffDuty, shift.Stage);
            Assert.AreEqual(0, pays);
            CollectionAssert.AreEqual(new[] { RideEnd.Cancelled, RideEnd.WentOffDuty }, server.ends);
        }

        [Test]
        public void DrivingOffWhileBoardingStartsThePickupAgain()
        {
            GetOffer();
            shift.Accept();
            Drive(Pickup);
            Pass(1f);
            Assert.IsTrue(shift.Boarding);
            Drive(Pickup + Vector3.forward * 12f, 5f);
            Assert.AreEqual(YberStage.EnRouteToPickup, shift.Stage);
            Drive(Pickup);
            Pass(YberShift.BoardingTime + 0.3f);
            Assert.AreEqual(YberStage.PassengerOnBoard, shift.Stage);
        }

        [Test]
        public void OnlyTheCarCountsAndOnlyOnTheSameLevel()
        {
            GetOffer();
            shift.Accept();
            Drive(Pickup);
            Pass(3f, 0f, false);
            Assert.AreEqual(YberStage.EnRouteToPickup, shift.Stage, "picked up on foot");
            car = Pickup + Vector3.up * 6f;
            Pass(3f);
            Assert.AreEqual(YberStage.EnRouteToPickup, shift.Stage, "picked up from a bridge");
            car = Pickup + Vector3.right * (YberShift.Reach + 0.5f);
            Pass(3f);
            Assert.AreEqual(YberStage.EnRouteToPickup, shift.Stage, "picked up outside the light");
        }

        [Test]
        public void NoOffersWhileOnFoot()
        {
            shift.GoOnDuty();
            Pass(20f, 0f, false);
            Assert.AreEqual(YberStage.Searching, shift.Stage);
            Pass(0.1f);
            Assert.AreEqual(YberStage.OfferPending, shift.Stage);
        }

        [Test]
        public void AFastTravelWithAPassengerEndsTheRide()
        {
            PickUp();
            car = Dropoff;
            Pass(1f);
            Assert.AreEqual(YberStage.Searching, shift.Stage);
            Assert.AreEqual(0, pays);
            Assert.AreEqual(RideEnd.CarWasMoved, server.ends.Last());
        }

        [Test]
        public void TipsAreForQuickAndCarefulDriving()
        {
            RideRequest ride = server.next;
            float good = RideRates.GoodTime(ride.Length);
            Assert.AreEqual(4, RideRates.SpeedTip(ride, good));
            Assert.AreEqual(2, RideRates.SpeedTip(ride, good * 1.3f));
            Assert.AreEqual(0, RideRates.SpeedTip(ride, good * 3f));
            Assert.AreEqual(8, RideRates.CareTip(ride, 1f));
            Assert.AreEqual(4, RideRates.CareTip(ride, 0.5f));
            Assert.AreEqual(0, RideRates.CareTip(ride, 0f));
            Assert.AreEqual(33, RideRates.Fare(1600f)); // about a mile
            Assert.AreEqual(1300f, ride.Length, 1f, "no guess without a road map");
            ride.road = 2000f;
            Assert.AreEqual(2000f, ride.Length);

            PickUp();
            int shouts = 0, tip = shift.TipSoFar;
            shift.Shaken += r => shouts++;
            Assert.AreEqual(12, tip);
            shift.Bump(4f);
            Assert.Less(shift.TipSoFar, tip);
            Assert.Greater(shift.TipSoFar, tip / 2, "one bump cost too much");
            for (int i = 0; i < 9; i++) shift.Bump(12f);
            Assert.AreEqual(10, shouts);
            Assert.AreEqual(4, shift.TipSoFar);
            Drive(Dropoff);
            Pass(0.1f);
            Assert.AreEqual(44, paid.Total);
            Assert.AreEqual(10, paid.bumps);
        }

        // The bug from the playtest: new requests in the middle of a ride.
        [Test]
        public void NobodyIsLookedForDuringARide()
        {
            GetOffer();
            int searches = server.searches, offers = 0;
            shift.Changed += () => { if (shift.Stage is YberStage.Searching or YberStage.OfferPending) offers++; };
            shift.Accept();
            Pass(300f, 10f);
            Pass(60f, 0f, false); // left the car
            Assert.AreEqual(YberStage.EnRouteToPickup, shift.Stage);
            shift.GoOnDuty(); // pressing things does not start a second one
            Assert.IsFalse(shift.Accept());
            Drive(Pickup);
            Pass(YberShift.BoardingTime + 0.2f);
            Assert.AreEqual(YberStage.PassengerOnBoard, shift.Stage);
            RideRequest ride = shift.Ride;
            Pass(300f, 10f);
            Pass(60f, 0f, false);
            shift.GoOnDuty();
            Assert.IsFalse(shift.Accept());
            Assert.AreEqual(YberStage.PassengerOnBoard, shift.Stage);
            Assert.AreSame(ride, shift.Ride);
            Assert.AreEqual(searches, server.searches, "looked for riders during a ride");
            Assert.AreEqual(0, offers);
            Drive(Dropoff);
            Pass(0.1f);
            Assert.AreEqual(YberStage.Completed, shift.Stage);
            Pass(YberShift.Cooldown - 0.5f);
            Assert.AreEqual(searches, server.searches);
            Assert.AreEqual(1, pays);
        }

        [Test]
        public void OnlyTheRightStepsAreAllowed()
        {
            var next = new Dictionary<YberStage, YberStage[]>
            {
                [YberStage.OffDuty] = new[] { YberStage.Searching },
                [YberStage.Searching] = new[] { YberStage.OfferPending, YberStage.OffDuty },
                [YberStage.OfferPending] = new[] { YberStage.EnRouteToPickup, YberStage.Searching, YberStage.OffDuty },
                [YberStage.EnRouteToPickup] = new[] { YberStage.PassengerOnBoard, YberStage.Searching, YberStage.OffDuty },
                [YberStage.PassengerOnBoard] = new[] { YberStage.Completed, YberStage.Searching, YberStage.OffDuty },
                [YberStage.Completed] = new[] { YberStage.Searching, YberStage.OffDuty },
            };
            foreach (YberStage a in Enum.GetValues(typeof(YberStage)))
                foreach (YberStage b in Enum.GetValues(typeof(YberStage)))
                    Assert.AreEqual(next[a].Contains(b), YberShift.Allowed(a, b), $"{a} to {b}");
        }

        [Test]
        public void ARealPlayerCanGiveUpOrBeTakenByAnotherDriver()
        {
            GetOffer();
            server.tooLate = true;
            Assert.IsFalse(shift.Accept());
            Assert.AreEqual(YberStage.Searching, shift.Stage);
            server.tooLate = false;
            Pass(YberShift.Cooldown + 0.2f);
            shift.Accept();
            server.GiveUp(new RideRequest()); // somebody else's
            Assert.AreEqual(YberStage.EnRouteToPickup, shift.Stage);
            Assert.Throws<InvalidOperationException>(() => shift.Source = new PretendServer());
            server.GiveUp(server.next);
            Assert.AreEqual(YberStage.Searching, shift.Stage);
            shift.Source = new PretendServer(); // nobody wants a ride there
            Pass(60f);
            Assert.AreEqual(YberStage.Searching, shift.Stage);
        }
    }
}
