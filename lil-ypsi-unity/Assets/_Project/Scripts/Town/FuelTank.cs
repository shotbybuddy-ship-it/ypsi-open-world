using System;
using UnityEngine;

namespace LilYpsi.Town
{
    /// <summary>
    /// The rules of gas, without anything 3D. Cruising sips it, flooring it at top speed drinks it, and standing
    /// still uses nothing. An empty tank makes the engine cough for a moment and then leaves the car to roll out.
    /// </summary>
    public class FuelTank
    {
        public const float Full = 100f, SputterFor = 2.4f;
        /// <summary>A short warning at each of these, in percent.</summary>
        public static readonly int[] Warnings = { 20, 10 };
        // Percent of a tank each second: rolling along, with the gas on, and the extra for going fast.
        const float Rolling = 0.02f, Gas = 0.05f, Fast = 0.15f, Standing = 0.5f;

        float dryFor;

        public FuelTank(float level = Full)
        {
            Level = Mathf.Clamp(level, 0f, Full);
            dryFor = Dry ? SputterFor : 0f;
        }

        /// <summary>In percent.</summary>
        public float Level { get; private set; }
        public bool Dry => Level <= 0f;
        /// <summary>For the eyes: 1% until it is really empty.</summary>
        public int Percent => Mathf.CeilToInt(Level - 0.001f);
        public event Action<int> Low;
        public event Action RanDry;

        /// <summary>Percent of a tank each second. Gas is 0 to 1.</summary>
        public static float BurnRate(float gas, float speed, float topSpeed)
        {
            (gas, speed) = (Mathf.Clamp01(Mathf.Abs(gas)), Mathf.Abs(speed));
            if (gas < 0.01f && speed < Standing) return 0f;
            float part = Mathf.Clamp01(speed / Mathf.Max(topSpeed, 1f));
            return (speed < Standing ? 0f : Rolling) + gas * (Gas + Fast * part * part);
        }

        /// <summary>Call this only while somebody drives.</summary>
        public void Burn(float seconds, float gas, float speed, float topSpeed)
        {
            if (Dry) { dryFor += seconds; return; }
            float before = Level;
            Level = Mathf.Max(0f, Level - BurnRate(gas, speed, topSpeed) * seconds);
            foreach (int line in Warnings) if (before > line && Level <= line && !Dry) Low?.Invoke(line);
            if (!Dry) return;
            dryFor = 0f;
            RanDry?.Invoke();
        }

        /// <summary>How much of the engine there is, 0 to 1. Coughs for a moment after the last drop.</summary>
        public float Power => !Dry ? 1f : dryFor < SputterFor && Mathf.Repeat(dryFor, 0.45f) > 0.27f ? 0.5f * (1f - dryFor / SputterFor) : 0f;

        /// <summary>Puts gas in and says how much fitted.</summary>
        public float Add(float percent)
        {
            float before = Level;
            Level = Mathf.Clamp(Level + Mathf.Max(percent, 0f), 0f, Full);
            if (Full - Level < 0.01f) Level = Full;
            return Level - before;
        }
    }

    /// <summary>The meter on a pump: takes one dollar at a time, and what was paid but not pumped yet is still good the next time.</summary>
    public class PumpMeter
    {
        /// <summary>A whole tank takes about seven seconds.</summary>
        public const float PerSecond = 14f;
        float credit; // percent, paid and not pumped

        /// <summary>Since the handle was picked up.</summary>
        public int Paid { get; private set; }
        public float Pumped { get; private set; }

        public void PickUp() => (Paid, Pumped) = (0, 0f);

        /// <summary>Runs the pump for a moment. False when the tank is full or the money is gone.</summary>
        /// <param name="pay">Takes this many dollars, or says no.</param>
        public bool Run(FuelTank tank, int fullPrice, float seconds, Func<int, bool> pay)
        {
            float want = Mathf.Min(PerSecond * seconds, FuelTank.Full - tank.Level);
            if (want <= 0f) return false;
            while (credit < want - 0.001f && pay(1)) { credit += FuelTank.Full / fullPrice; Paid++; }
            float got = Mathf.Min(want, credit);
            if (got <= 0.0001f) return false;
            credit -= got;
            Pumped += tank.Add(got);
            return tank.Level < FuelTank.Full;
        }

        /// <summary>Dollars to fill up from here.</summary>
        public int PriceToFill(FuelTank tank, int fullPrice) => Mathf.Max(0, Mathf.CeilToInt((FuelTank.Full - tank.Level - credit) * fullPrice / FuelTank.Full - 0.01f));
        public bool HasCredit => credit > 0.05f;
    }
}
