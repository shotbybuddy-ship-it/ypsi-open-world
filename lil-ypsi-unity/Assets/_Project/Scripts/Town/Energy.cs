using LilYpsi.MapData;
using UnityEngine;

namespace LilYpsi.Town
{
    /// <summary>Something to eat or drink, and what it does.</summary>
    public class Dish
    {
        public string name;
        public int price;
        /// <summary>HP it gives back, and energy in percent.</summary>
        public float health, energy;
        /// <summary>How long the kick lasts in seconds, how much faster a sprint is, and how much quicker the breath comes back.</summary>
        public float seconds, speed, rest;

        public string About => $"+{health:0} HP   +{energy:0} energy   sprint +{(speed - 1f) * 100f:0}% for {Clock(seconds)}";
        public static string Clock(float seconds) => $"{Mathf.CeilToInt(seconds) / 60}:{Mathf.CeilToInt(seconds) % 60:00}";

        // Every diner has the same four sizes at the same prices, under names of its own. The most expensive one fills everything up.
        static Dish Drink(string name) => new() { name = name, price = 5, health = 15f, energy = 20f, seconds = 50f, speed = 1.08f, rest = 1.5f };
        static Dish Snack(string name) => new() { name = name, price = 10, health = 30f, energy = 45f, seconds = 90f, speed = 1.12f, rest = 1.6f };
        static Dish Basket(string name) => new() { name = name, price = 18, health = 55f, energy = 70f, seconds = 120f, speed = 1.15f, rest = 1.8f };
        static Dish Plate(string name) => new() { name = name, price = 28, health = 100f, energy = 100f, seconds = 240f, speed = 1.25f, rest = 2.5f };

        static readonly Dish[] bills = { Drink("Root Beer Float"), Snack("Coney Dog"), Basket("Smash Burger Basket"), Plate("Full Diner Plate") };
        static readonly Dish[] squeeze = { Drink("Fountain Drink"), Snack("Coney Dog"), Basket("Big Squeeze Basket"), Plate("Full Diner Plate") };
        static readonly Dish[] bomber = { Drink("Coffee"), Snack("Breakfast Coney"), Basket("Pancake Stack"), Plate("Bomber Breakfast") };

        public static Dish[] MenuOf(DinerKind diner) => diner switch { DinerKind.Bills => bills, DinerKind.Squeeze => squeeze, _ => bomber };
    }

    /// <summary>
    /// The player's breath, without anything 3D. Sprinting uses it and everything else brings it back. Out of
    /// breath only means jogging for a while: it never hurts anybody. Good food gives a kick for a time.
    /// </summary>
    public class Energy
    {
        public const float Full = 100f, JogUntil = 20f, JogSpeed = 0.62f;
        /// <summary>Percent each second. A full minute of sprinting, and back in under one.</summary>
        public const float Drain = 1.65f, Rest = 2.2f;

        public Energy(float level = Full, float boostLeft = 0f, float boostSpeed = 1f, float boostRest = 1f)
        {
            Level = Mathf.Clamp(level, 0f, Full);
            (BoostLeft, BoostSpeed, BoostRest) = boostLeft > 0f ? (boostLeft, boostSpeed, boostRest) : (0f, 1f, 1f);
            Winded = Level <= 0f;
        }

        public float Level { get; private set; }
        /// <summary>Out of breath: only jogging until some of it is back.</summary>
        public bool Winded { get; private set; }
        public float BoostLeft { get; private set; }
        public float BoostSpeed { get; private set; }
        public float BoostRest { get; private set; }
        public bool Boosted => BoostLeft > 0f;
        /// <summary>A sprint is this many times as fast as normal.</summary>
        public float Sprint => Winded ? JogSpeed : BoostSpeed;

        public void Tick(float seconds, bool sprinting)
        {
            Level = Mathf.Clamp(Level + (sprinting && !Winded ? -Drain : Rest * BoostRest) * seconds, 0f, Full);
            if (Level <= 0f) Winded = true;
            else if (Level >= JogUntil) Winded = false;
            if (!Boosted) return;
            BoostLeft -= seconds;
            if (BoostLeft <= 0f) (BoostLeft, BoostSpeed, BoostRest) = (0f, 1f, 1f);
        }

        /// <summary>For one big effort, such as a punch. At 0 the player is out of breath, like after a long sprint.</summary>
        public void Spend(float percent)
        {
            Level = Mathf.Max(0f, Level - Mathf.Max(0f, percent));
            if (Level <= 0f) Winded = true;
        }

        /// <summary>All of it back at once.</summary>
        public void Refill() => (Level, Winded) = (Full, false);

        /// <summary>A snack on top of a big meal never makes it worse: the best of both counts.</summary>
        public void Eat(Dish dish)
        {
            Level = Mathf.Min(Full, Level + dish.energy);
            Winded &= Level < JogUntil;
            (BoostLeft, BoostSpeed, BoostRest) = (Mathf.Max(BoostLeft, dish.seconds), Mathf.Max(BoostSpeed, dish.speed), Mathf.Max(BoostRest, dish.rest));
        }
    }
}
