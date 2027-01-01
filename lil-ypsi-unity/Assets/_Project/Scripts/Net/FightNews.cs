using System;
using System.Globalization;
using System.Text;
using LilYpsi.Combat;
using UnityEngine;

namespace LilYpsi.Net
{
    /// <summary>
    /// One moment of a fight, told to the other players at once. Who has the pistol out or lies on the ground is part of
    /// PlayerState and CopState. Short texts, from the relay with the number of the player after the f:
    /// f|p|stage a punch, f|s|from|to a shot, f|c|cruiser|from|to a shot of an officer, f|r reloading, f|w|kind|x|z we were hit, and
    /// f|h|player|kind|x|z|strength we hit that player. The relay checks the last one, and only tells it to who was hit.
    /// </summary>
    public struct FightNews
    {
        public enum What { Punch, Shot, CopShot, Reload, WasHit, Hit }
        const string Letters = "pscrwh";

        public What what;
        /// <summary>The stage of a punch, the cruiser of an officer, or the player who is hit.</summary>
        public int number;
        public HitKind kind;
        public Vector3 from, to;
        /// <summary>Which way a hit pushes.</summary>
        public Vector3 way;
        public float strength;

        public static FightNews Punch(int stage) => new() { what = What.Punch, number = stage };
        public static FightNews Shot(Vector3 from, Vector3 to) => new() { what = What.Shot, from = from, to = to };
        public static FightNews CopShot(int cruiser, Vector3 from, Vector3 to) => new() { what = What.CopShot, number = cruiser, from = from, to = to };
        public static FightNews Reload() => new() { what = What.Reload };
        public static FightNews WasHit(HitKind kind, Vector3 way) => new() { what = What.WasHit, kind = kind, way = way };
        public static FightNews Hit(int player, HitKind kind, Vector3 way, float strength) => new() { what = What.Hit, number = player, kind = kind, way = way, strength = strength };

        public readonly string Encode()
        {
            var s = new StringBuilder("f|", 80).Append(Letters[(int)what]);
            if (what is What.Punch or What.CopShot or What.Hit) Put(number);
            if (what is What.WasHit or What.Hit) Put((int)kind);
            if (what is What.Shot or What.CopShot) foreach (float f in new[] { from.x, from.y, from.z, to.x, to.y, to.z }) Put(f);
            if (what is What.WasHit or What.Hit) { Put(way.x); Put(way.z); }
            if (what == What.Hit) Put(strength);
            return s.ToString();

            void Put(float f) => s.Append('|').Append((float.IsNaN(f) || float.IsInfinity(f) ? 0f : Mathf.Clamp(f, -99999f, 99999f)).ToString("0.##", CultureInfo.InvariantCulture));
        }

        /// <summary>From the relay. A hit comes without the number of who is hit, because that is us. False for anything else.</summary>
        public static bool TryDecode(string text, out int id, out FightNews news)
        {
            (id, news) = (0, default);
            if (text == null || text.Length > 200 || !text.StartsWith("f|", StringComparison.Ordinal)) return false;
            string[] parts = text.Split('|');
            if (parts.Length < 3 || parts[2].Length != 1 || !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out id)) return false;
            int letter = Letters.IndexOf(parts[2][0]);
            if (letter < 0) return false;
            news.what = (What)letter;
            var f = new float[parts.Length - 3];
            if (f.Length != news.what switch { What.Punch => 1, What.Shot => 6, What.CopShot => 7, What.Reload => 0, What.WasHit => 3, _ => 4 }) return false;
            for (int i = 0; i < f.Length; i++)
                if (!float.TryParse(parts[i + 3], NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out f[i]) || float.IsNaN(f[i]) || Mathf.Abs(f[i]) > 1e6f) return false;
            switch (news.what)
            {
                case What.Punch: news.number = Mathf.Clamp((int)f[0], 0, 2); break;
                case What.Shot: (news.from, news.to) = (new(f[0], f[1], f[2]), new(f[3], f[4], f[5])); break;
                case What.CopShot: (news.number, news.from, news.to) = (Mathf.Clamp((int)f[0], 0, 2), new(f[1], f[2], f[3]), new(f[4], f[5], f[6])); break;
                case What.WasHit or What.Hit:
                    if (f[0] < 0f || f[0] > (int)HitKind.Bullet) return false;
                    (news.kind, news.way, news.strength) = ((HitKind)(int)f[0], new Vector3(f[1], 0f, f[2]).normalized, news.what == What.Hit ? Mathf.Clamp01(f[3]) : 1f);
                    break;
            }
            return true;
        }
    }
}
