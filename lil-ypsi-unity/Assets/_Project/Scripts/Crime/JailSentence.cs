using System;
using UnityEngine;

namespace LilYpsi.Crime
{
    public enum Custody { Free, Jailed, OnTheRun }

    /// <summary>
    /// The rules of jail and the ankle monitor, without anything 3D. More stars mean a longer time and more
    /// bail. Whoever breaks out has a head start. Then the monitor on their ankle tells the police where they
    /// are, and again every 22 seconds, until it is cut off or its battery is empty after five minutes.
    /// </summary>
    public class JailSentence
    {
        public const float PingEvery = 22f, HeadStart = 18f, BatteryTime = 300f, FinalPing = 15f, Longest = 600f;
        public const int CutPrice = 200, HighestBail = 700;

        static readonly float[] time = { 60f, 90f, 120f };
        static readonly int[] bail = { 75, 125, 175 };

        public static float TimeFor(int stars) => time[Mathf.Clamp(stars, 1, 3) - 1];
        public static int BailFor(int stars) => bail[Mathf.Clamp(stars, 1, 3) - 1];

        public Custody State { get; private set; }
        /// <summary>Seconds in jail still to do. It waits while the player is on the run.</summary>
        public float Left { get; private set; }
        public int Bail { get; private set; }
        /// <summary>Seconds before the monitor is empty.</summary>
        public float Battery { get; private set; }
        public float NextPing { get; private set; }
        /// <summary>The monitor told the police at least once. Before that nobody knows about the breakout.</summary>
        public bool Alerted { get; private set; }
        /// <summary>Over the fence, and the police do not know yet.</summary>
        public bool FreshBreakout => State == Custody.OnTheRun && !Alerted;
        /// <summary>The monitor is off the ankle, but it still calls the police to that spot.</summary>
        public bool Cut { get; private set; }
        /// <summary>Seconds of that last call.</summary>
        public float LastCall { get; private set; }

        public event Action Changed;
        /// <summary>Time to tell the police where the monitor is.</summary>
        public event Action Pinged;
        /// <summary>The time is over.</summary>
        public event Action Served;
        /// <summary>The monitor is gone. True when it was cut off, false when the battery ran out.</summary>
        public event Action<bool> MonitorGone;

        /// <summary>Into jail. Caught again with the monitor on: double the time that was left, and double bail.</summary>
        public void Book(int stars)
        {
            if (State == Custody.OnTheRun)
            {
                Left = Mathf.Min(Mathf.Max(Left * 2f, TimeFor(stars)), Longest);
                Bail = Mathf.Min(Mathf.Max(Bail * 2, BailFor(stars)), HighestBail);
            }
            else (Left, Bail) = (TimeFor(stars), BailFor(stars));
            (State, Battery, Cut, LastCall, Alerted) = (Custody.Jailed, 0f, false, 0f, false);
            Changed?.Invoke();
        }

        public void Release()
        {
            (State, Left, Bail, Battery, Cut, LastCall, Alerted) = (Custody.Free, 0f, 0, 0f, false, 0f, false);
            Changed?.Invoke();
        }

        /// <summary>Over the fence. The first ping comes after the head start.</summary>
        public void BreakOut()
        {
            if (State != Custody.Jailed) return;
            (State, Battery, NextPing, Cut, Alerted) = (Custody.OnTheRun, BatteryTime, HeadStart, false, false);
            Changed?.Invoke();
        }

        /// <summary>The monitor comes off and makes its last call.</summary>
        public bool CutOff()
        {
            if (State != Custody.OnTheRun || Cut) return false;
            (Cut, LastCall, NextPing) = (true, FinalPing, 0f);
            Changed?.Invoke();
            Ping();
            return true;
        }

        void Ping()
        {
            Alerted = true;
            Pinged?.Invoke();
        }

        public void Tick(float dt)
        {
            if (State == Custody.Jailed)
            {
                Left = Mathf.Max(Left - dt, 0f);
                if (Left > 0f) return;
                Release();
                Served?.Invoke();
            }
            else if (State == Custody.OnTheRun)
            {
                if (Cut)
                {
                    LastCall -= dt;
                    if (LastCall <= 0f) End(true);
                    return;
                }
                Battery -= dt;
                if (Battery <= 0f) { End(false); return; }
                NextPing -= dt;
                if (NextPing > 0f) return;
                NextPing += PingEvery;
                Ping();
            }

            void End(bool cut)
            {
                Release();
                MonitorGone?.Invoke(cut);
            }
        }

        public void Save(CrimeRecord to) => (to.custody, to.left, to.bail, to.battery, to.cut, to.lastCall, to.nextPing, to.alerted) = ((int)State, Left, Bail, Battery, Cut, LastCall, NextPing, Alerted);

        public void Restore(CrimeRecord from)
        {
            State = (Custody)from.custody;
            (Left, Bail, Battery, NextPing, Cut, LastCall, Alerted) = (from.left, from.bail, from.battery, Mathf.Max(from.nextPing, 3f), from.cut, from.lastCall, from.alerted || from.cut);
            Changed?.Invoke();
        }
    }
}
