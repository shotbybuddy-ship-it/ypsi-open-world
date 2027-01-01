using System;
using UnityEngine;

namespace LilYpsi.Crime
{
    /// <summary>How hard a house is. Made up for the game; it says nothing about the real place.</summary>
    public enum Toughness { Easy, Medium, Tough }

    /// <summary>What can be taken inside. Cash and the safe pay at once, the rest is hot goods for a fence.</summary>
    public enum LootKind { Cash, Jewelry, Electronics, Safe }

    /// <summary>One thing to take in a house.</summary>
    public struct Loot
    {
        public LootKind kind;
        public int value;
        public bool taken;
        public readonly bool IsGoods => kind is LootKind.Jewelry or LootKind.Electronics;
    }

    /// <summary>What somebody walked out with.</summary>
    public struct Haul
    {
        public int house, cash, goods;
        public bool alarmed;
        public readonly bool Empty => cash + goods == 0;
    }

    /// <summary>
    /// The rules of robbing a house, without anything 3D: what lies around inside, the alarm that waits for
    /// somebody who stays too long or opens the safe, and the wait before the same house can be done again.
    /// The stolen goods are worth nothing until sold.
    /// </summary>
    public class Burglaries
    {
        public const float Cooldown = 480f;
        /// <summary>The most things in one house. The relay knows this number too.</summary>
        public const int MostLoot = 5;

        static readonly (int low, int high)[] cash = { (25, 36), (34, 48), (46, 60) }, goods = { (120, 180), (180, 260), (260, 350) }, safe = { (40, 60), (60, 90), (90, 130) };
        static readonly float[] quiet = { 50f, 40f, 30f };

        /// <summary>Seconds inside before the alarm goes off by itself.</summary>
        public static float QuietTime(Toughness t) => quiet[(int)t];
        /// <summary>All the cash lying around together, without the safe.</summary>
        public static (int low, int high) Cash(Toughness t) => cash[(int)t];
        /// <summary>All the hot goods of a house together.</summary>
        public static (int low, int high) Goods(Toughness t) => goods[(int)t];
        public static (int low, int high) Safe(Toughness t) => safe[(int)t];

        readonly float[] wait;
        Loot[] loot = Array.Empty<Loot>();
        Haul haul;
        float time, limit;

        /// <summary>Random numbers from 0 to 1. A test can put its own here.</summary>
        public Func<float> Dice { get; set; } = () => UnityEngine.Random.value;
        /// <summary>The house the player is in, or -1.</summary>
        public int Target { get; private set; } = -1;
        public bool Busy => Target >= 0;
        public bool Alarmed { get; private set; }
        /// <summary>Seconds until the alarm goes off by itself.</summary>
        public float QuietLeft => Busy && !Alarmed ? Mathf.Max(limit - time, 0f) : 0f;
        /// <summary>0 to 1: how much of the quiet time is left.</summary>
        public float QuietPart => limit > 0f ? QuietLeft / limit : 0f;
        public int Count => loot.Length;
        public Loot this[int i] => loot[i];
        /// <summary>What was taken in this house so far.</summary>
        public Haul Taken => haul;
        public int HotGoods { get; private set; }

        public event Action<int> AlarmTripped;
        /// <summary>Took something: which one, and what it is.</summary>
        public event Action<int, Loot> Grabbed;
        /// <summary>Left a house with something in the bag.</summary>
        public event Action<Haul> Done;
        /// <summary>Left with empty hands.</summary>
        public event Action GaveUp;
        public event Action Changed;

        public Burglaries(int houses) => wait = new float[houses];

        /// <summary>Seconds before a house can be robbed again.</summary>
        public float WaitFor(int house) => wait[house];
        public bool IsOpen(int house) => wait[house] <= 0f;

        /// <param name="kinds">What lies in this house, in the order of its places.</param>
        public bool Enter(int house, Toughness how, params LootKind[] kinds)
        {
            if (Busy || !IsOpen(house)) return false;
            (Target, Alarmed, time, limit) = (house, false, 0f, QuietTime(how));
            haul = new Haul { house = house };
            loot = Array.ConvertAll(kinds, k => new Loot { kind = k });
            Share(Cash(how), l => l.kind == LootKind.Cash);
            Share(Goods(how), l => l.IsGoods);
            for (int i = 0; i < loot.Length; i++) if (loot[i].kind == LootKind.Safe) loot[i].value = Roll(Safe(how));
            Changed?.Invoke();
            return true;
        }

        // One sum for the whole house, split over the places that have some of it.
        void Share((int low, int high) range, Predicate<Loot> which)
        {
            int left = Roll(range), places = Array.FindAll(loot, which).Length;
            for (int i = 0; i < loot.Length; i++)
            {
                if (!which(loot[i])) continue;
                loot[i].value = left / places--;
                left -= loot[i].value;
            }
        }

        /// <summary>Puts one thing in the bag. The safe is wired: it always sets off the alarm.</summary>
        public bool Grab(int i)
        {
            if (!Busy || i < 0 || i >= loot.Length || loot[i].taken) return false;
            loot[i].taken = true;
            Loot got = loot[i];
            if (got.IsGoods) { haul.goods += got.value; HotGoods += got.value; }
            else haul.cash += got.value;
            Grabbed?.Invoke(i, got);
            if (got.kind == LootKind.Safe) Trip();
            Changed?.Invoke();
            return true;
        }

        /// <summary>Another player in this house was quicker.</summary>
        public void Gone(int i)
        {
            if (!Busy || i < 0 || i >= loot.Length || loot[i].taken) return;
            loot[i].taken = true;
            Changed?.Invoke();
        }

        /// <summary>Sets off the alarm of this house, once.</summary>
        public void Trip()
        {
            if (!Busy || Alarmed) return;
            haul.alarmed = Alarmed = true;
            AlarmTripped?.Invoke(Target);
        }

        public void Tick(float dt)
        {
            for (int i = 0; i < wait.Length; i++) if (wait[i] > 0f) wait[i] = Mathf.Max(wait[i] - dt, 0f);
            if (!Busy) return;
            time += dt;
            if (time >= limit) Trip();
        }

        /// <summary>Out of the door, or taken out of it. After taking anything or an alarm nobody can do this house again for a while.</summary>
        public void Leave()
        {
            if (!Busy) return;
            if (!haul.Empty || Alarmed) wait[Target] = Cooldown;
            Haul got = haul;
            (Target, haul, loot, Alarmed) = (-1, default, Array.Empty<Loot>(), false);
            Changed?.Invoke();
            if (got.Empty) GaveUp?.Invoke(); else Done?.Invoke(got);
        }

        /// <summary>Somebody else robbed this house.</summary>
        public void Shut(int house, float seconds)
        {
            if (house < 0 || house >= wait.Length || !(seconds > wait[house])) return;
            wait[house] = Mathf.Min(seconds, Cooldown);
            Changed?.Invoke();
        }

        /// <summary>Empties the bag: sold, or taken by the police. Returns what it was worth.</summary>
        public int TakeGoods()
        {
            int worth = HotGoods;
            HotGoods = 0;
            if (worth > 0) Changed?.Invoke();
            return worth;
        }

        int Roll((int low, int high) range) => Mathf.Clamp(range.low + Mathf.FloorToInt(Dice() * (range.high - range.low + 1)), range.low, range.high);

        /// <summary>For saving. The house somebody is robbing right now counts as robbed, or loading the page again would fill it up.</summary>
        public float[] Waits()
        {
            var all = (float[])wait.Clone();
            if (Busy && (!haul.Empty || Alarmed)) all[Target] = Cooldown;
            return all;
        }

        public void Restore(int hotGoods, float[] waits)
        {
            HotGoods = Mathf.Max(hotGoods, 0);
            for (int i = 0; waits != null && i < wait.Length && i < waits.Length; i++) wait[i] = Mathf.Clamp(waits[i], 0f, Cooldown);
            Changed?.Invoke();
        }
    }
}
