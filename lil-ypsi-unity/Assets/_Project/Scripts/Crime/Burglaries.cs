using System;
using UnityEngine;

namespace LilYpsi.Crime
{
    /// <summary>How hard a house is. Made up for the game; it says nothing about the real place.</summary>
    public enum Toughness { Easy, Medium, Tough }

    /// <summary>What one finished burglary gives.</summary>
    public struct Haul
    {
        public int house, cash, goods;
        public bool alarmed;
    }

    /// <summary>
    /// The rules of robbing a house, without anything 3D: picking the lock, the alarm, the haul, and the
    /// wait before the same house can be done again. The stolen goods are worth nothing until sold.
    /// </summary>
    public class Burglaries
    {
        public const float Cooldown = 480f, RushTimes = 2.4f, RushAlarm = 0.4f;

        static readonly (int low, int high)[] cash = { (25, 36), (34, 48), (46, 60) }, goods = { (120, 180), (180, 260), (260, 350) };
        static readonly float[] pickTime = { 4f, 5f, 6.5f }, alarm = { 0.15f, 0.3f, 0.5f };

        public static float PickTime(Toughness t) => pickTime[(int)t];
        public static float AlarmChance(Toughness t) => alarm[(int)t];
        public static (int low, int high) Cash(Toughness t) => cash[(int)t];
        public static (int low, int high) Goods(Toughness t) => goods[(int)t];

        readonly float[] wait;
        Toughness toughness;
        float alarmAt;

        /// <summary>Random numbers from 0 to 1. A test can put its own here.</summary>
        public Func<float> Dice { get; set; } = () => UnityEngine.Random.value;
        /// <summary>The house being robbed now, or -1.</summary>
        public int Target { get; private set; } = -1;
        public bool Busy => Target >= 0;
        /// <summary>0 to 1.</summary>
        public float Progress { get; private set; }
        public bool Rushing { get; private set; }
        public bool Alarmed { get; private set; }
        public int HotGoods { get; private set; }

        public event Action<int> AlarmTripped;
        public event Action<Haul> Done;
        public event Action GaveUp;
        public event Action Changed;

        public Burglaries(int houses) => wait = new float[houses];

        /// <summary>Seconds before a house can be robbed again.</summary>
        public float WaitFor(int house) => wait[house];
        public bool IsOpen(int house) => wait[house] <= 0f;

        public bool Begin(int house, Toughness how)
        {
            if (Busy || !IsOpen(house)) return false;
            (Target, toughness, Progress, Rushing, Alarmed) = (house, how, 0f, false, false);
            alarmAt = Dice() < AlarmChance(how) ? Mathf.Lerp(0.35f, 0.85f, Dice()) : 2f;
            Changed?.Invoke();
            return true;
        }

        /// <param name="holding">The player still works on the lock.</param>
        /// <param name="force">The player throws a shoulder against the door: quicker, but loud.</param>
        public void Tick(float dt, bool holding, bool force)
        {
            for (int i = 0; i < wait.Length; i++) if (wait[i] > 0f) wait[i] = Mathf.Max(wait[i] - dt, 0f);
            if (!Busy) return;
            if (!holding) { Stop(); return; }
            if (force && !Rushing)
            {
                Rushing = true;
                if (alarmAt > 1f && Dice() < RushAlarm) alarmAt = Mathf.Min(Progress + 0.15f, 0.95f);
            }
            Progress += dt / PickTime(toughness) * (Rushing ? RushTimes : 1f);
            if (!Alarmed && Progress >= alarmAt)
            {
                Alarmed = true;
                AlarmTripped?.Invoke(Target);
                if (!Busy) return;
            }
            if (Progress < 1f) return;
            var haul = new Haul { house = Target, cash = Roll(Cash(toughness)), goods = Roll(Goods(toughness)), alarmed = Alarmed };
            HotGoods += haul.goods;
            wait[Target] = Cooldown;
            End();
            Done?.Invoke(haul);
        }

        /// <summary>Walks away from the door. After an alarm nobody can try this house again for a while.</summary>
        public void Stop()
        {
            if (!Busy) return;
            if (Alarmed) wait[Target] = Cooldown;
            End();
            GaveUp?.Invoke();
        }

        void End()
        {
            (Target, Progress) = (-1, 0f);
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

        public float[] Waits() => (float[])wait.Clone();

        public void Restore(int hotGoods, float[] waits)
        {
            HotGoods = Mathf.Max(hotGoods, 0);
            for (int i = 0; waits != null && i < wait.Length && i < waits.Length; i++) wait[i] = Mathf.Clamp(waits[i], 0f, Cooldown);
            Changed?.Invoke();
        }
    }
}
