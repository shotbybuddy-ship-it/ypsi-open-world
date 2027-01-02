using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace LilYpsi.Zones
{
    /// <summary>
    /// One of a crew at one moment. The game of one player moves the crew, and tells the others about eight times a second.
    /// A short text: z|time|zone, and for each of them number|flags|x|y|z|yaw|speed|aim|x|y|z. Aim is how far they are with
    /// taking aim, 0 to 1, and the last three are at what.
    /// </summary>
    public struct CrewState
    {
        [Flags] public enum Flag { None = 0, Armed = 1, Fighting = 2, InAir = 4, Down = 8 }

        public const int Most = 4, Fields = 11;

        public int number;
        public Flag flags;
        public Vector3 at;
        public float yaw, speed, aim;
        public Vector3 aimAt;

        public readonly bool Has(Flag flag) => (flags & flag) != 0;

        public static string Encode(double time, int zone, List<CrewState> crew)
        {
            var s = new StringBuilder("z|", 200);
            s.Append(((long)(time * 1000.0) % 10000000000000L).ToString(CultureInfo.InvariantCulture)).Append('|').Append(zone.ToString(CultureInfo.InvariantCulture));
            for (int i = 0; i < crew.Count && i < Most; i++)
            {
                CrewState c = crew[i];
                foreach (float f in new[] { c.number, (int)c.flags, c.at.x, c.at.y, c.at.z, Mathf.DeltaAngle(0f, c.yaw), c.speed, c.aim, c.aimAt.x, c.aimAt.y, c.aimAt.z })
                    s.Append('|').Append((float.IsNaN(f) || float.IsInfinity(f) ? 0f : Mathf.Clamp(f, -99999f, 99999f)).ToString("0.##", CultureInfo.InvariantCulture));
            }
            return s.ToString();
        }

        /// <summary>From the relay, which puts the number of the player in front. False for anything that is not one.</summary>
        public static bool TryDecode(string text, out int id, out double time, out int zone, List<CrewState> crew)
        {
            (id, time, zone) = (0, 0.0, 0);
            crew.Clear();
            if (text == null || text.Length > 600 || !text.StartsWith("z|", StringComparison.Ordinal)) return false;
            string[] parts = text.Split('|');
            int count = (parts.Length - 4) / Fields;
            if (parts.Length < 4 || parts.Length != 4 + count * Fields || count > Most) return false;
            if (!int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out id) || !long.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out long ms) || !int.TryParse(parts[3], NumberStyles.None, CultureInfo.InvariantCulture, out zone)) return false;
            time = ms / 1000.0;
            var f = new float[Fields];
            for (int i = 0; i < count; i++)
            {
                for (int k = 0; k < Fields; k++)
                    if (!float.TryParse(parts[4 + i * Fields + k], NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out f[k]) || float.IsNaN(f[k]) || Mathf.Abs(f[k]) > 1e6f) { crew.Clear(); return false; }
                var c = new CrewState { number = (int)f[0], flags = (Flag)((int)f[1] & 15), at = new(f[2], f[3], f[4]), yaw = f[5], speed = Mathf.Clamp(f[6], -10f, 10f), aim = Mathf.Clamp01(f[7]), aimAt = new(f[8], f[9], f[10]) };
                if (c.number is >= 0 and < Most) crew.Add(c);
            }
            return true;
        }
    }
}
