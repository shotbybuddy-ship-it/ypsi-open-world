using System.Collections.Generic;
using System.Linq;
using LilYpsi.MapData;
using LilYpsi.Town;
using NUnit.Framework;
using UnityEngine;

namespace LilYpsi.Tests
{
    /// <summary>The rules of gas, pumps and food, without a scene.</summary>
    public class TownRulesTests
    {
        const float Top = 45f;

        [Test]
        public void ParkedBurnsNothingAndChasesBurnMost()
        {
            Assert.AreEqual(0f, FuelTank.BurnRate(0f, 0f, Top));
            float cruise = FuelTank.BurnRate(0.35f, 14f, Top), chase = FuelTank.BurnRate(1f, Top, Top);
            Assert.Greater(cruise, 0f);
            Assert.Greater(chase, cruise * 3f);
            Assert.Greater(FuelTank.BurnRate(1f, 20f, Top), FuelTank.BurnRate(0.5f, 20f, Top));
            Assert.Greater(FuelTank.BurnRate(1f, 30f, Top), FuelTank.BurnRate(1f, 20f, Top));
            Assert.Greater(100f / cruise, 15 * 60f, "a tank is a good while of driving");
            Assert.Greater(100f / chase, 6 * 60f);
            var tank = new FuelTank(50f);
            tank.Burn(3600f, 0f, 0f, Top);
            Assert.AreEqual(50f, tank.Level);
        }

        [Test]
        public void WarnsOnceAt20And10AndThenRunsDry()
        {
            var tank = new FuelTank(22f);
            var heard = new List<int>();
            int dry = 0;
            tank.Low += heard.Add;
            tank.RanDry += () => dry++;
            for (int i = 0; i < 400; i++) tank.Burn(1f, 1f, Top, Top);
            CollectionAssert.AreEqual(new[] { 20, 10 }, heard);
            Assert.AreEqual(1, dry);
            Assert.AreEqual(0f, tank.Level);
            Assert.AreEqual(0f, tank.Power);
            tank.Add(30f);
            Assert.AreEqual(1f, tank.Power);
        }

        [Test]
        public void CoughsBeforeItDies()
        {
            var tank = new FuelTank(0.01f);
            while (!tank.Dry) tank.Burn(0.02f, 1f, 20f, Top);
            var power = new List<float>();
            for (float t = 0f; t < 4f; t += 0.02f) { tank.Burn(0.02f, 1f, 20f, Top); power.Add(tank.Power); }
            Assert.IsTrue(power.Any(p => p > 0f), "sputters");
            Assert.IsTrue(power.All(p => p <= 0.5f));
            Assert.IsTrue(power.Skip(150).All(p => p == 0f), "and then it is quiet");
            Assert.AreEqual(0f, new FuelTank(0f).Power, "a game that starts empty does not cough");
        }

        [Test]
        public void AFullTankCostsExactlyWhatTheSignSays([Values(20, 24, 28, 32, 36)] int price, [Values(0.007f, 0.016f, 0.05f)] float frame)
        {
            var tank = new FuelTank(0f);
            var meter = new PumpMeter();
            int cash = 100;
            Assert.AreEqual(price, meter.PriceToFill(tank, price));
            meter.PickUp();
            int frames = 0;
            while (meter.Run(tank, price, frame, d => { if (cash < d) return false; cash -= d; return true; })) Assert.Less(++frames, 5000);
            Assert.AreEqual(100f, tank.Level);
            Assert.That(100 - cash, Is.InRange(price, price + 1));
            Assert.AreEqual(100 - cash, meter.Paid);
        }

        [Test]
        public void StoppingHalfwayLosesNothing()
        {
            var tank = new FuelTank(0f);
            var meter = new PumpMeter();
            int paid = 0;
            bool Pay(int d) { paid += d; return true; }
            for (int i = 0; i < 300 && tank.Level < 100f; i++) { meter.PickUp(); meter.Run(tank, 20, 0.05f, Pay); } // lets go after every blink
            Assert.AreEqual(100f, tank.Level);
            Assert.That(paid, Is.InRange(20, 21));
        }

        [Test]
        public void ThePumpStopsWithTheLastDollar()
        {
            var tank = new FuelTank(0f);
            var meter = new PumpMeter();
            int cash = 5;
            while (meter.Run(tank, 20, 0.016f, d => { if (cash < d) return false; cash -= d; return true; })) { }
            Assert.AreEqual(0, cash);
            Assert.AreEqual(25f, tank.Level, 0.1f);
        }

        [Test]
        public void SprintingTiresAndNeverMoreThanThat()
        {
            var e = new Energy();
            float seconds = 0f;
            while (!e.Winded) { e.Tick(0.1f, true); seconds += 0.1f; }
            Assert.That(seconds, Is.InRange(45f, 90f));
            Assert.That(e.Sprint, Is.InRange(0.5f, 0.9f), "still gets along");
            e.Tick(5f, true);
            Assert.IsTrue(e.Winded, "breathes first");
            Assert.Greater(e.Level, 0f, "gets better also with the key held");
            for (int i = 0; i < 100; i++) e.Tick(0.1f, false);
            Assert.IsFalse(e.Winded);
            Assert.AreEqual(1f, e.Sprint);
        }

        [Test]
        public void TheMenusAndWhatTheyDo()
        {
            (string, int)[] Menu(DinerKind k) => Dish.MenuOf(k).Select(d => (d.name, d.price)).ToArray();
            CollectionAssert.AreEqual(new[] { ("Root Beer Float", 5), ("Coney Dog", 10), ("Smash Burger Basket", 18), ("Full Diner Plate", 28) }, Menu(DinerKind.Bills));
            CollectionAssert.AreEqual(new[] { ("Fountain Drink", 5), ("Coney Dog", 10), ("Big Squeeze Basket", 18), ("Full Diner Plate", 28) }, Menu(DinerKind.Squeeze));
            CollectionAssert.AreEqual(new[] { ("Coffee", 5), ("Breakfast Coney", 10), ("Pancake Stack", 18), ("Bomber Breakfast", 28) }, Menu(DinerKind.Bomber));
            Dish[] all = new[] { DinerKind.Bills, DinerKind.Squeeze, DinerKind.Bomber }.SelectMany(Dish.MenuOf).ToArray();
            foreach (DinerKind k in new[] { DinerKind.Bills, DinerKind.Squeeze, DinerKind.Bomber }) CollectionAssert.AreEqual(new[] { 15f, 30f, 55f, 100f }, Dish.MenuOf(k).Select(d => d.health), "HP");
            foreach (Dish d in all) Assert.IsTrue(d.energy > 0f && d.seconds > 0f && d.speed > 1f && d.rest > 1f, d.name);

            var e = new Energy(10f);
            e.Eat(all.First(d => d.name == "Bomber Breakfast"));
            (float speed, float left) = (e.Sprint, e.BoostLeft);
            e.Eat(all.First(d => d.name == "Coffee"));
            Assert.AreEqual((speed, left), (e.Sprint, e.BoostLeft), "a snack does not spoil the breakfast");
            e.Tick(left + 1f, false);
            Assert.AreEqual(1f, e.Sprint);
            Assert.IsFalse(e.Boosted);
            Energy plain = new(10f), fed = new(10f, 60f, 1.1f, 2f);
            plain.Tick(5f, false);
            fed.Tick(5f, false);
            Assert.Greater(fed.Level, plain.Level, "the breath comes back quicker");
        }

        [Test]
        public void IsSavedAndSurvivesNonsense()
        {
            const string key = "LilYpsi.Test.Supplies";
            try
            {
                var store = new LocalSuppliesStore(key);
                Assert.AreEqual((100f, 0, 100f), (store.Load().fuel, store.Load().cans, store.Load().energy), "a new player, or one from before there was gas, starts full");
                store.Save(new SuppliesRecord { fuel = 42.5f, cans = 2, energy = 30f, boostLeft = 55f, boostSpeed = 1.2f, boostRest = 2f });
                SuppliesRecord r = new LocalSuppliesStore(key).Load();
                Assert.AreEqual((42.5f, 2, 30f, 55f, 1.2f), (r.fuel, r.cans, r.energy, r.boostLeft, r.boostSpeed));
                PlayerPrefs.SetString(key, "{\"fuel\":-900,\"cans\":77,\"energy\":1e9,\"boostSpeed\":50}");
                r = store.Load();
                Assert.AreEqual((0f, Supplies.MostCans, 100f, 1.5f), (r.fuel, r.cans, r.energy, r.boostSpeed));
                PlayerPrefs.SetString(key, "not json");
                Assert.AreEqual(100f, store.Load().fuel);
            }
            finally { PlayerPrefs.DeleteKey(key); }
        }
    }
}
