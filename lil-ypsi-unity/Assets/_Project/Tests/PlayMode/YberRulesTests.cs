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
            public RideRequest Find(Vector3 driver) => next;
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

        void GetOffer() { shift.GoOnDuty(); Pass(YberShift.FirstWait + 0.1f); Assert.AreEqual(YberStage.Offer, shift.Stage); }

        void PickUp()
        {
            GetOffer();
            Assert.IsTrue(shift.Accept());
            Drive(Pickup);
            Pass(YberShift.BoardingTime + 0.2f);
            Assert.AreEqual(YberStage.ToDropoff, shift.Stage);
        }

        [Test]
        public void AWholeRidePaysOnceAndTheNextOneFollows()
        {
            Assert.AreEqual(YberStage.OffDuty, shift.Stage);
            Pass(60f);
            Assert.AreEqual(YberStage.OffDuty, shift.Stage, "a ride came while off duty");
            GetOffer();
            Assert.IsTrue(shift.Accept());
            Assert.AreEqual(YberStage.ToPickup, shift.Stage);
            Drive(Pickup);
            Assert.AreEqual(YberStage.ToPickup, shift.Stage, "boarded a moving car");
            Pass(0.2f);
            Assert.AreEqual(YberStage.Boarding, shift.Stage);
            Pass(YberShift.BoardingTime);
            Assert.AreEqual(YberStage.ToDropoff, shift.Stage);
            Drive(Dropoff);
            Assert.AreEqual(0, pays, "paid before stopping");
            Pass(0.1f);
            Assert.AreEqual(1, pays);
            Assert.AreEqual(40 + 6 + 4, paid.Total);
            Assert.AreEqual(YberStage.Waiting, shift.Stage);
            Pass(YberShift.Cooldown - 0.5f);
            Assert.AreEqual(YberStage.Waiting, shift.Stage, "no pause between rides");
            Pass(1f);
            Assert.AreEqual(YberStage.Offer, shift.Stage);
            Assert.AreEqual(1, pays);
            CollectionAssert.AreEqual(new[] { RideEnd.Paid }, server.ends);
        }

        [Test]
        public void DecliningAndMissingAnOfferCostNothing()
        {
            GetOffer();
            shift.Cancel();
            Assert.AreEqual(YberStage.Waiting, shift.Stage);
            Assert.IsNull(shift.Ride);
            Pass(YberShift.Cooldown + 0.2f);
            Assert.AreEqual(YberStage.Offer, shift.Stage);
            Pass(YberShift.AnswerTime + 0.2f);
            Assert.AreEqual(YberStage.Waiting, shift.Stage);
            Assert.IsFalse(shift.Accept(), "accepted an offer that was gone");
            CollectionAssert.AreEqual(new[] { RideEnd.Declined, RideEnd.TimedOut }, server.ends);
            Assert.AreEqual(0, pays);
        }

        [Test]
        public void CancellingOrGoingOffDutyPaysNothing()
        {
            PickUp();
            shift.Cancel();
            Assert.AreEqual(YberStage.Waiting, shift.Stage);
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
            Assert.AreEqual(YberStage.Boarding, shift.Stage);
            Drive(Pickup + Vector3.forward * 12f, 5f);
            Assert.AreEqual(YberStage.ToPickup, shift.Stage);
            Drive(Pickup);
            Pass(YberShift.BoardingTime + 0.3f);
            Assert.AreEqual(YberStage.ToDropoff, shift.Stage);
        }

        [Test]
        public void OnlyTheCarCountsAndOnlyOnTheSameLevel()
        {
            GetOffer();
            shift.Accept();
            Drive(Pickup);
            Pass(3f, 0f, false);
            Assert.AreEqual(YberStage.ToPickup, shift.Stage, "picked up on foot");
            car = Pickup + Vector3.up * 6f;
            Pass(3f);
            Assert.AreEqual(YberStage.ToPickup, shift.Stage, "picked up from a bridge");
            car = Pickup + Vector3.right * (YberShift.Reach + 0.5f);
            Pass(3f);
            Assert.AreEqual(YberStage.ToPickup, shift.Stage, "picked up outside the light");
        }

        [Test]
        public void NoOffersWhileOnFoot()
        {
            shift.GoOnDuty();
            Pass(20f, 0f, false);
            Assert.AreEqual(YberStage.Waiting, shift.Stage);
            Pass(0.1f);
            Assert.AreEqual(YberStage.Offer, shift.Stage);
        }

        [Test]
        public void AFastTravelWithAPassengerEndsTheRide()
        {
            PickUp();
            car = Dropoff;
            Pass(1f);
            Assert.AreEqual(YberStage.Waiting, shift.Stage);
            Assert.AreEqual(0, pays);
            Assert.AreEqual(RideEnd.CarWasMoved, server.ends.Last());
        }

        [Test]
        public void TipsAreForQuickAndCarefulDriving()
        {
            RideRequest ride = server.next;
            float good = RideRates.GoodTime(ride.Length);
            Assert.AreEqual(6, RideRates.SpeedTip(ride, good));
            Assert.AreEqual(3, RideRates.SpeedTip(ride, good * 1.3f));
            Assert.AreEqual(0, RideRates.SpeedTip(ride, good * 3f));
            Assert.AreEqual(4, RideRates.CareTip(ride, 0));
            Assert.AreEqual(0, RideRates.CareTip(ride, 5));
            Assert.AreEqual(35, RideRates.Fare(1250f)); // Depot Town to the Water Tower

            PickUp();
            for (int i = 0; i < 4; i++) shift.Bump();
            Drive(Dropoff);
            Pass(0.1f);
            Assert.AreEqual(46, paid.Total);
        }

        [Test]
        public void ARealPlayerCanGiveUpOrBeTakenByAnotherDriver()
        {
            GetOffer();
            server.tooLate = true;
            Assert.IsFalse(shift.Accept());
            Assert.AreEqual(YberStage.Waiting, shift.Stage);
            server.tooLate = false;
            Pass(YberShift.Cooldown + 0.2f);
            shift.Accept();
            server.GiveUp(new RideRequest()); // somebody else's
            Assert.AreEqual(YberStage.ToPickup, shift.Stage);
            Assert.Throws<InvalidOperationException>(() => shift.Source = new PretendServer());
            server.GiveUp(server.next);
            Assert.AreEqual(YberStage.Waiting, shift.Stage);
            shift.Source = new PretendServer(); // nobody wants a ride there
            Pass(60f);
            Assert.AreEqual(YberStage.Waiting, shift.Stage);
        }
    }
}
