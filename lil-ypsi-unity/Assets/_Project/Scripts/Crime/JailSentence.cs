using System;
using UnityEngine;

namespace LilYpsi.Crime
{
    public enum Custody { Free, Jailed, OnTheRun }

    /// <summary>
    /// The rules of jail and the ankle monitor, without anything 3D. More stars mean a longer time and more
    /// bail. Whoever breaks out wears a monitor that tells the police where they are every 12 seconds, until
    /// it is cut off or its battery is empty after five minutes.
    /// </summary>
    public class JailSentence
    {
        public const float PingEvery = 12f, BatteryTime = 300f, FinalPing = 15f, Longest = 600f;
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
            (State, Battery, Cut, LastCall) = (Custody.Jailed, 0f, false, 0f);
            Changed?.Invoke();
        }

        public void Release()
        {
            (State, Left, Bail, Battery, Cut, LastCall) = (Custody.Free, 0f, 0, 0f, false, 0f);
            Changed?.Invoke();
        }

        /// <summary>Over the fence: the monitor goes off at once.</summary>
        public void BreakOut()
        {
            if (State != Custody.Jailed) return;
            (State, Battery, NextPing, Cut) = (Custody.OnTheRun, BatteryTime, PingEvery, false);
            Changed?.Invoke();
            Pinged?.Invoke();
        }

        /// <summary>The monitor comes off and makes its last call.</summary>
        public bool CutOff()
        {
            if (State != Custody.OnTheRun || Cut) return false;
            (Cut, LastCall, NextPing) = (true, FinalPing, 0f);
            Changed?.Invoke();
            Pinged?.Invoke();
            return true;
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
                Pinged?.Invoke();
            }

            void End(bool cut)
            {
                Release();
                MonitorGone?.Invoke(cut);
            }
        }

        public void Save(CrimeRecord to) => (to.custody, to.left, to.bail, to.battery, to.cut, to.lastCall) = ((int)State, Left, Bail, Battery, Cut, LastCall);

        public void Restore(CrimeRecord from)
        {
            State = (Custody)from.custody;
            (Left, Bail, Battery, NextPing, Cut, LastCall) = (from.left, from.bail, from.battery, Mathf.Min(3f, PingEvery), from.cut, from.lastCall);
            Changed?.Invoke();
        }
    }
}
