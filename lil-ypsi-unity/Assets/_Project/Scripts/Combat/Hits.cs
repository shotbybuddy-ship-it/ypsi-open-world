using System.Collections.Generic;
using UnityEngine;

namespace LilYpsi.Combat
{
    /// <summary>What somebody can be hit with. The numbers go over the line, so only add at the end (also in Server/world.js).</summary>
    public enum HitKind { Punch, Hook, Elbow, Bullet }

    /// <summary>What each hit does. The one who is hit looks it up here, so nobody can send more than this.</summary>
    public static class Hits
    {
        /// <summary>Metres from middle to middle that a fist reaches.</summary>
        public const float Reach = 1.9f;
        /// <summary>Metres a pistol reaches.</summary>
        public const float Range = 90f;

        static readonly (float damage, float push, float stagger)[] all = { (10f, 2.2f, 0.7f), (15f, 3.4f, 0.9f), (24f, 6f, 1.3f), (25f, 1.4f, 0.3f) };

        public static float Damage(HitKind kind) => all[(int)kind].damage;
        /// <summary>Metres per second backwards.</summary>
        public static float Push(HitKind kind) => all[(int)kind].push;
        /// <summary>Seconds an officer cannot do anything.</summary>
        public static float Stagger(HitKind kind) => all[(int)kind].stagger;
    }

    /// <summary>Somebody who can be punched and shot by the player: an officer, or another player.</summary>
    public interface ITarget
    {
        Vector3 Feet { get; }
        float Tall { get; }
        bool CanBeHit { get; }
        /// <param name="way">Away from whoever hits, without length.</param>
        /// <param name="strength">Less than 1 for a tired swing.</param>
        void Take(HitKind kind, Vector3 way, float strength);
    }

    /// <summary>
    /// Everybody who can be hit right now. They are found by their place and height and not by colliders, because other
    /// players must not have any: a bad connection would push our car around.
    /// </summary>
    public static class Targets
    {
        const float Wide = 0.36f;
        static readonly List<ITarget> all = new();

        public static IReadOnlyList<ITarget> All => all;
        public static void Add(ITarget who) { if (!all.Contains(who)) all.Add(who); }
        public static void Remove(ITarget who) => all.Remove(who);

        // The editor keeps old values around between plays.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Begin() => all.Clear();

        public static Vector3 Chest(ITarget who) => who.Feet + Vector3.up * (who.Tall * 0.72f);

        /// <summary>The first one on a line. Walls are not looked at here.</summary>
        public static ITarget OnLine(Vector3 from, Vector3 way, float far, out float away)
        {
            ITarget best = null;
            away = far;
            foreach (ITarget who in all)
                if (who.CanBeHit && Crosses(from, way, who.Feet, who.Tall, out float at) && at < away) (best, away) = (who, at);
            return best;
        }

        static readonly RaycastHit[] hits = new RaycastHit[32];

        /// <summary>Metres to the first solid thing on a line: a wall, the ground or a car. People are not solid here.</summary>
        public static float Wall(Vector3 from, Vector3 way, float far, out bool any)
        {
            int count = Physics.RaycastNonAlloc(from, way, hits, far, ~0, QueryTriggerInteraction.Ignore);
            any = false;
            for (int i = 0; i < count; i++)
                if (hits[i].collider is not CharacterController && hits[i].distance <= far) (far, any) = (hits[i].distance, true);
            return far;
        }

        /// <summary>A line against somebody standing up straight.</summary>
        public static bool Crosses(Vector3 from, Vector3 way, Vector3 feet, float tall, out float away)
        {
            away = 0f;
            var flat = new Vector2(way.x, way.z);
            var to = new Vector2(feet.x - from.x, feet.z - from.z);
            float fast = flat.sqrMagnitude;
            if (fast < 1e-5f) return false;
            float middle = Vector2.Dot(to, flat) / fast, beside = (to - flat * middle).sqrMagnitude;
            if (beside > Wide * Wide) return false;
            away = middle - Mathf.Sqrt((Wide * Wide - beside) / fast);
            if (away < 0f) return false;
            float high = from.y + way.y * middle - feet.y;
            return high > 0f && high < tall + 0.06f;
        }

        /// <summary>The closest one in front, within an arm's reach or a bit more.</summary>
        public static ITarget InFront(Vector3 feet, Vector3 forward, float reach, float half)
        {
            ITarget best = null;
            foreach (ITarget who in all)
            {
                if (!who.CanBeHit) continue;
                Vector3 to = who.Feet - feet;
                if (Mathf.Abs(to.y) > 1.3f) continue;
                to.y = 0f;
                float gap = to.magnitude;
                if (gap > reach || gap > 0.45f && Vector3.Angle(forward, to) > half) continue;
                (best, reach) = (who, gap);
            }
            return best;
        }
    }
}
