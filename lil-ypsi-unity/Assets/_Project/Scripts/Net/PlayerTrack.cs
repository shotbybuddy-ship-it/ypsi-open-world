using System;
using System.Collections.Generic;
using UnityEngine;

namespace LilYpsi.Net
{
    /// <summary>
    /// Turns the positions that come in now and then into smooth motion. It shows the other player a moment ago, between
    /// two positions that are already here, along a curve that fits their speeds. When the next one is late it goes on
    /// straight ahead for a short while. No 3D in here, so it can be tested.
    /// </summary>
    public class PlayerTrack
    {
        /// <summary>How far in the past the others are shown, in seconds.</summary>
        public const double Delay = 0.17;
        /// <summary>Going on without news for at most this long.</summary>
        public const double Ahead = 0.3;
        /// <summary>More than this between two positions is a jump across the map, not a movement.</summary>
        public const float Jump = 25f;
        const int Most = 24;
        const double Drift = 0.002;

        readonly List<PlayerState> states = new();
        double offset = double.NaN, shown = double.NaN, shownAt;

        public int Count => states.Count;
        public PlayerState Latest => states[^1];
        /// <summary>When the last one came in, on our own clock.</summary>
        public double HeardAt { get; private set; }

        public void Add(PlayerState state, double now)
        {
            HeardAt = now;
            // The quickest message tells best how the two clocks differ. Slowly forget it, clocks drift.
            double late = now - state.time;
            if (double.IsNaN(offset) || late < offset || late > offset + 5.0) offset = late;
            else offset += Drift;
            if (states.Count > 0 && state.time <= states[^1].time)
            {
                if (state.time > states[^1].time - 5.0) return; // an old one that came late
                states.Clear(); // their page was loaded again, with a new clock
                offset = late;
            }
            states.Add(state);
            if (states.Count > Most) states.RemoveAt(0);
        }

        public PlayerState At(double now)
        {
            double t = now - Calm(now) - Delay;
            int next = states.FindIndex(s => s.time >= t);
            if (next == 0) return states[0];
            if (next < 0) return GoOn(states[^1], Mathf.Min((float)(t - states[^1].time), (float)Ahead));

            PlayerState a = states[next - 1], b = states[next];
            if (a.driving != b.driving || Vector3.Distance(a.at, b.at) > Jump) return b;
            float gap = (float)(b.time - a.time), part = (float)((t - a.time) / gap);
            PlayerState now_ = part < 0.5f ? a : b;
            now_.at = Between(a.at, a.speed, b.at, b.speed, gap, part);
            now_.speed = Vector3.Lerp(a.speed, b.speed, part);
            now_.turn = Quaternion.Slerp(a.Rotation, b.Rotation, part).eulerAngles;
            now_.steer = Mathf.Lerp(a.steer, b.steer, part);
            now_.time = t;
            return now_;
        }

        // A message that came extra quickly corrects the clock. That must not make the car hop, so it is done bit by bit.
        double Calm(double now)
        {
            double most = Math.Max(now - shownAt, 0.0) * 0.1;
            shown = double.IsNaN(shown) || Math.Abs(offset - shown) > 0.5 ? offset : shown + Math.Clamp(offset - shown, -most, most);
            shownAt = now;
            return shown;
        }

        static PlayerState GoOn(PlayerState last, float seconds)
        {
            last.at += last.speed * seconds;
            last.time += seconds;
            return last;
        }

        // A curve through both places with both speeds (cubic Hermite). After a long wait the speeds say little, so a straight line then.
        static Vector3 Between(Vector3 a, Vector3 speedA, Vector3 b, Vector3 speedB, float gap, float t)
        {
            if (gap > 0.4f) return Vector3.Lerp(a, b, t);
            float t2 = t * t, t3 = t2 * t;
            return a * (2f * t3 - 3f * t2 + 1f) + speedA * (gap * (t3 - 2f * t2 + t)) + b * (-2f * t3 + 3f * t2) + speedB * (gap * (t3 - t2));
        }
    }
}
