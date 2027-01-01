using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace LilYpsi.Crime
{
    /// <summary>
    /// One cruiser and its officer at one moment, as the other players get to see them. Everybody's game runs the police
    /// that are after its own player, and tells the others about eight times a second while there is a case. A short text:
    /// c|time, then for each cruiser slot|flags|uniform|x|y|z|yaw|pitch|roll|vx|vy|vz|steer and the officer's x|y|z|yaw|speed.
    /// </summary>
    public struct CopState
    {
        [Flags] public enum Flag { None = 0, Lights = 1, Siren = 2, Yelp = 4, OfficerOut = 8, Armed = 16, InAir = 32, Braking = 64, Down = 128, Hurt = 256 }

        public const int Most = 3, Fields = 18;

        /// <summary>Which of the cruisers, from 0.</summary>
        public int slot;
        public Flag flags;
        /// <summary>A number in PersonBody.Uniforms.</summary>
        public int uniform;
        public Vector3 at, turn, speed;
        public float steer;
        public Vector3 feet;
        public float feetYaw, feetSpeed;

        public readonly bool Has(Flag flag) => (flags & flag) != 0;

        public static string Encode(double time, List<CopState> cops)
        {
            var s = new StringBuilder("c|", 160);
            s.Append(((long)(time * 1000.0) % 10000000000000L).ToString(CultureInfo.InvariantCulture));
            for (int i = 0; i < cops.Count && i < Most; i++)
            {
                CopState c = cops[i];
                foreach (float f in new[] { c.slot, (int)c.flags, c.uniform, c.at.x, c.at.y, c.at.z, Angle(c.turn.y), Angle(c.turn.x), Angle(c.turn.z), c.speed.x, c.speed.y, c.speed.z, c.steer, c.feet.x, c.feet.y, c.feet.z, Angle(c.feetYaw), c.feetSpeed })
                    s.Append('|').Append((float.IsNaN(f) || float.IsInfinity(f) ? 0f : Mathf.Clamp(f, -99999f, 99999f)).ToString("0.##", CultureInfo.InvariantCulture));
            }
            return s.ToString();

            static float Angle(float a) => Mathf.DeltaAngle(0f, a);
        }

        /// <summary>From the relay, which puts the number of the player in front. False for anything that is not one.</summary>
        public static bool TryDecode(string text, out int id, out double time, List<CopState> cops)
        {
            (id, time) = (0, 0.0);
            cops.Clear();
            if (text == null || text.Length > 700 || !text.StartsWith("c|", StringComparison.Ordinal)) return false;
            string[] parts = text.Split('|');
            int count = (parts.Length - 3) / Fields;
            if (parts.Length < 3 || parts.Length != 3 + count * Fields || count > Most) return false;
            if (!int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out id) || !long.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out long ms)) return false;
            time = ms / 1000.0;
            var f = new float[Fields];
            for (int i = 0; i < count; i++)
            {
                for (int k = 0; k < Fields; k++)
                    if (!float.TryParse(parts[3 + i * Fields + k], NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out f[k]) || float.IsNaN(f[k]) || Mathf.Abs(f[k]) > 1e6f) { cops.Clear(); return false; }
                var c = new CopState
                {
                    slot = (int)f[0], flags = (Flag)((int)f[1] & 511), uniform = Mathf.Clamp((int)f[2], 0, 2), at = new(f[3], f[4], f[5]), turn = new(f[7], f[6], f[8]), speed = new(f[9], f[10], f[11]),
                    steer = Mathf.Clamp(f[12], -1f, 1f), feet = new(f[13], f[14], f[15]), feetYaw = f[16], feetSpeed = Mathf.Clamp(f[17], -10f, 10f),
                };
                if (c.slot is >= 0 and < Most) cops.Add(c);
            }
            return true;
        }
    }
}
