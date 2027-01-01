using System;

namespace LilYpsi.Combat
{
    /// <summary>
    /// The rules of a fist fight, without anything 3D: jab, hook, elbow. Pressing again while a swing is on its way books the
    /// next one. Waiting too long starts again with the jab, and after the elbow there is a short pause. Out of
    /// breath, everything is slower and weaker.
    /// </summary>
    public class MeleeCombo
    {
        public struct Swing
        {
            public HitKind kind;
            /// <summary>Seconds until the fist is there, and until the next swing can begin.</summary>
            public float hitAt, length;
            /// <summary>Percent of energy.</summary>
            public float cost;
        }

        /// <summary>The times fit the clips, see PersonBody.punchFrom and the speeds in MoveMaker.</summary>
        public static readonly Swing[] Swings =
        {
            new() { kind = HitKind.Punch, hitAt = 0.2f, length = 0.4f, cost = 3.5f },
            new() { kind = HitKind.Hook, hitAt = 0.26f, length = 0.52f, cost = 5f },
            new() { kind = HitKind.Elbow, hitAt = 0.24f, length = 0.68f, cost = 8f },
        };
        /// <summary>Seconds after a swing in which the next one goes on with the combo.</summary>
        public const float GoOn = 0.6f;
        public const float AfterElbow = 0.3f, TiredSpeed = 0.68f, TiredStrength = 0.6f;

        float time, idle = 99f, rest;
        int next;
        bool booked, tired, landed;

        /// <summary>0 to 2 during a swing, otherwise -1.</summary>
        public int Stage { get; private set; } = -1;
        public bool Busy => Stage >= 0;
        public float Strength => tired ? TiredStrength : 1f;
        public float Speed => tired ? TiredSpeed : 1f;
        public event Action<int> Started;
        /// <summary>The moment the fist is there, whether it hits anybody or not.</summary>
        public event Action<HitKind> Landed;

        /// <summary>False when it does nothing at all.</summary>
        public bool Press(bool tired)
        {
            if (Busy)
            {
                // The elbow is the end of it: a press in the middle of it must not start the next round.
                if (Stage == Swings.Length - 1) return false;
                return booked = true;
            }
            if (rest > 0f) return false;
            Begin(tired);
            return true;
        }

        void Begin(bool tired)
        {
            if (idle > GoOn) next = 0;
            this.tired = tired;
            (Stage, time, landed, booked) = (next, 0f, false, false);
            next = (next + 1) % Swings.Length;
            Started?.Invoke(Stage);
        }

        /// <param name="tired">Out of breath right now, for a swing that was booked.</param>
        public void Tick(float dt, bool tired)
        {
            rest -= dt;
            if (!Busy) { idle += dt; return; }
            time += dt * Speed;
            Swing now = Swings[Stage];
            if (!landed && time >= now.hitAt)
            {
                landed = true;
                Landed?.Invoke(now.kind);
                if (!Busy) return; // stopped by whoever listens
            }
            if (time < now.length) return;
            if (Stage == Swings.Length - 1) rest = AfterElbow;
            (Stage, idle) = (-1, 0f);
            if (booked) Begin(tired);
        }

        /// <summary>Knocked down, or a pistol in the hand.</summary>
        public void Stop() => (Stage, booked, next, idle, rest) = (-1, false, 0, 99f, 0f);
    }
}
