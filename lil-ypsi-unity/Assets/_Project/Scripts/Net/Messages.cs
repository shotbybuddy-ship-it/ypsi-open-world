using System;
using System.Globalization;
using System.Text;
using LilYpsi.People;
using UnityEngine;

namespace LilYpsi.Net
{
    /// <summary>
    /// Where a player is and what they do at one moment. It goes over the line about twelve times a second, so it is a
    /// short text and not JSON: s|time|driving|x|y|z|yaw|pitch|roll|vx|vy|vz|flags|steer, and on foot the parked car after that.
    /// </summary>
    public struct PlayerState
    {
        [Flags] public enum Flag { None = 0, Braking = 1, InAir = 2, Headlights = 4, Pistol = 8, Down = 16, Fighting = 32, Sitting = 64, Eating = 128, Inside = 256 }

        /// <summary>Seconds on the clock of whoever sent it.</summary>
        public double time;
        public bool driving;
        public Vector3 at, turn, speed;
        public Flag flags;
        public float steer;
        /// <summary>Where the empty car stands. Only on foot.</summary>
        public Vector3 carAt;
        public float carYaw;

        public readonly Quaternion Rotation => Quaternion.Euler(turn);

        public readonly string Encode()
        {
            var s = new StringBuilder("s|", 128);
            s.Append(((long)(time * 1000.0) % 10000000000000L).ToString(CultureInfo.InvariantCulture)).Append(driving ? "|1" : "|0");
            foreach (float f in new[] { at.x, at.y, at.z, Round(turn.y), Round(turn.x), Round(turn.z), speed.x, speed.y, speed.z, (int)flags, steer }) Put(f);
            if (!driving) foreach (float f in new[] { carAt.x, carAt.y, carAt.z, Round(carYaw) }) Put(f);
            return s.ToString();

            static float Round(float angle) => Mathf.DeltaAngle(0f, angle);
            void Put(float f) => s.Append('|').Append((float.IsNaN(f) || float.IsInfinity(f) ? 0f : Mathf.Clamp(f, -99999f, 99999f)).ToString("0.##", CultureInfo.InvariantCulture));
        }

        /// <summary>From the relay, which puts the number of the player in front. False for anything that is not one.</summary>
        public static bool TryDecode(string text, out int id, out PlayerState state)
        {
            (id, state) = (0, default);
            if (text == null || text.Length > 260 || !text.StartsWith("s|", StringComparison.Ordinal)) return false;
            string[] parts = text.Split('|');
            if (parts.Length is not (15 or 19) || !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out id) || !long.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out long ms) || parts[3] is not ("0" or "1")) return false;
            var f = new float[15];
            for (int i = 4; i < parts.Length; i++)
                if (!float.TryParse(parts[i], NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out f[i - 4]) || float.IsNaN(f[i - 4]) || Mathf.Abs(f[i - 4]) > 1e6f) return false;
            state = new PlayerState
            {
                time = ms / 1000.0, driving = parts[3] == "1", at = new(f[0], f[1], f[2]), turn = new(f[4], f[3], f[5]), speed = new(f[6], f[7], f[8]), flags = (Flag)(int)f[9], steer = Mathf.Clamp(f[10], -1f, 1f),
                carAt = new(f[11], f[12], f[13]), carYaw = f[14],
            };
            return state.driving || parts.Length == 19;
        }
    }

    /// <summary>Words from people. The relay cleans them in the same way, so nobody can send colours or break the screen.</summary>
    public static class ChatText
    {
        public const int Longest = 160, LongestNews = 140;

        public static string Clean(string typed, int most = Longest)
        {
            var clean = new StringBuilder();
            foreach (char c in typed ?? "")
            {
                if (c is '<' or '>' or >= '\u200b' and <= '\u200f' or >= '\u202a' and <= '\u202e' or >= '\u2060' and <= '\u206f' or '\ufeff') continue;
                bool gap = char.IsControl(c) || char.IsWhiteSpace(c);
                if (gap && (clean.Length == 0 || clean[^1] == ' ')) continue;
                clean.Append(gap ? ' ' : c);
                if (clean.Length >= most) break;
            }
            if (clean.Length > 0 && char.IsHighSurrogate(clean[^1])) clean.Length--;
            return clean.ToString().Trim();
        }
    }

    // ---- What the game sends. Small ones, because JsonUtility always writes every field. ----

    [Serializable] class HelloMessage { public string t = "hello"; public int v = 2; public CharacterProfile look; }
    [Serializable] class LookMessage { public string t = "look"; public CharacterProfile look; }
    [Serializable] class ChatMessage { public string t = "chat"; public string text; }
    [Serializable] class LoginMessage { public string t = "login"; public string pin; }
    [Serializable] class AdminMessage { public string t = "admin"; public string action; public int target; public float hour; public string text; }

    /// <summary>In, grab, alarm or out, in which house. The relay answers everybody with the whole state of that house.</summary>
    [Serializable] class HouseMessage { public string t = "house"; public string act; public int house, loot; }

    /// <summary>Something in a red zone. See ZoneNews for what each act means.</summary>
    [Serializable] class ZoneMessage { public string t = "zone"; public string act; public int zone, rival, to, cash, kind; public float x, y, z, strength; }

    // ---- What it gets. One class with everything any message can have. ----

    [Serializable] class PlayerCard { public int id; public bool staff; public CharacterProfile look; }

    [Serializable]
    class Incoming
    {
        public string t, name, text, reason, action, act;
        public int id, day, house, loot, taken, zone, rival, to, cash, kind, beaten, owner;
        public bool ok, staff, alarm;
        public float hour, rate, x, y, z, yaw, wait, strength;
        public CharacterProfile look;
        public PlayerCard player;
        public PlayerCard[] players;
    }
}
