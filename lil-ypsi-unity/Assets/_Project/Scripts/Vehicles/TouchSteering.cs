using LilYpsi.Core;
using UnityEngine;

namespace LilYpsi.Vehicles
{
    /// <summary>
    /// Makes steering with a thumb gentle. A pad is all or nothing, so the wheel turns further the longer it is
    /// held and springs back when it is let go. The faster the car, the less it turns: never more than the tyres
    /// can hold, so it does not spin. Only numbers, so it can be tested alone.
    /// </summary>
    public class TouchSteering
    {
        const float WheelBase = 2.7f;
        const float Sideways = 9.5f; // m/s2 in the sharpest turn at 100%. The tyres hold about 16.
        const float PadTime = 0.32f, StickTime = 0.12f, CentreTime = 0.14f; // seconds from straight to full, and back
        const float StickCurve = 1.6f; // small pushes steer only a little

        float push;

        /// <summary>What goes to the car, -1 to 1.</summary>
        public float Value { get; private set; }

        /// <summary>The most it steers at a speed, as a part of what the wheels can do.</summary>
        /// <param name="fullAngle">How far the wheels can turn at this speed, in degrees.</param>
        /// <param name="sensitivity">1 is normal.</param>
        public static float Most(float speed, float fullAngle, float sensitivity)
        {
            float angle = Mathf.Atan(Sideways * sensitivity * WheelBase / Mathf.Max(speed * speed, 0.01f)) * Mathf.Rad2Deg;
            return Mathf.Clamp01(angle / fullAngle);
        }

        /// <param name="want">The thumb, -1 to 1.</param>
        /// <param name="handbrake">The handbrake is on: all the steering there is, for a slide.</param>
        public float Step(float want, float speed, float fullAngle, float seconds, SteeringStyle style, float sensitivity, bool handbrake = false)
        {
            bool stick = style == SteeringStyle.Thumbstick;
            float aim = stick ? Mathf.Sign(want) * Mathf.Pow(Mathf.Abs(want), StickCurve) : want;
            // Going to the other side, first quickly back to the middle.
            if (push * aim < 0f || Mathf.Abs(aim) < Mathf.Abs(push))
            {
                float stop = push * aim < 0f ? 0f : aim, before = push;
                push = Mathf.MoveTowards(push, stop, seconds / CentreTime);
                seconds = Mathf.Max(0f, seconds - Mathf.Abs(push - before) * CentreTime);
            }
            push = Mathf.MoveTowards(push, aim, seconds / (stick ? StickTime : PadTime / Mathf.Max(sensitivity, 0.1f)));
            return Value = push * (handbrake ? 1f : Most(speed, fullAngle, sensitivity));
        }

        public void Centre() => push = Value = 0f;
    }
}
