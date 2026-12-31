using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using LilYpsi.Streaming;
using UnityEngine;

namespace LilYpsi.EditorTools
{
    /// <summary>
    /// The street and area names the game shows in the corner. Neighborhood names are real; where one ends
    /// and the next begins is our own guess: each has a middle and a size, and the closest one wins.
    /// Anywhere else it is the name of the city or township.
    /// </summary>
    class AreaNames
    {
        static readonly (string name, float x, float y, float size)[] Places =
        {
            ("Depot Town", 20f, 0f, 230f), ("Downtown", -330f, -560f, 330f), ("Downtown", -620f, -640f, 260f), ("Riverside Park", -150f, -260f, 130f), ("Frog Island Park", -130f, 150f, 120f),
            ("EMU Campus", -1160f, 420f, 520f), ("EMU Campus", -1500f, 900f, 520f), ("Riverside", -575f, 214f, 300f), ("Midtown", -950f, -330f, 330f), ("Normal Park", -1720f, -300f, 480f),
            ("College Heights", -2300f, 420f, 560f), ("Stadium Meadows", -3340f, 620f, 260f), ("Westlawn", -3757f, 59f, 420f),
            ("Historic East Side", 348f, 48f, 330f), ("Prospect Park", 809f, 459f, 350f), ("East Cross", 1386f, 225f, 380f), ("Miles & Garland", 908f, -285f, 330f),
            ("South Side", -1000f, -1440f, 480f), ("South Side", -430f, -1050f, 380f), ("South Side", -1004f, -1840f, 420f), ("Bell Kramer", -262f, -1452f, 260f),
            ("Prospect Gardens", 843f, -1118f, 380f), ("Eastlawn", 1806f, -1163f, 480f), ("Gault Village", 1782f, -2140f, 600f), ("West Willow", 3380f, -1640f, 760f),
            ("Willow Run", 2919f, 1281f, 700f), ("Washington Square", 1856f, 1950f, 280f), ("Oakbrook", 1196f, 2391f, 420f), ("Brookside", 1500f, 3020f, 330f),
            ("Sycamore Meadows", 2100f, 2480f, 440f), ("Danbury Park", 2560f, 2490f, 220f), ("Rawsonville", 4801f, -3418f, 650f),
            ("Carpenter & Washtenaw", -5840f, 880f, 900f),
        };

        /// <summary>One label for each area on the big map. The first of the places with the same name is the main one.</summary>
        internal static IEnumerable<(string name, Vector2 at, float size)> Middles() =>
            Places.GroupBy(p => p.name).Select(g => g.First()).Select(p => (p.name, new Vector2(p.x, p.y), p.size)).Append(("Ford Lake", new Vector2(3300f, -4300f), 900f));

        const float ByTheLake = 170f;

        readonly RawMap raw;
        readonly List<string> zones = new() { "" }, streets = new() { "" };
        readonly Dictionary<string, short> streetNumbers = new() { [""] = 0 };
        readonly RawMap.Area lake;

        public AreaNames(RawMap raw)
        {
            this.raw = raw;
            lake = raw.water.First(w => w.name == "Ford Lake");
        }

        public string[] Zones => zones.ToArray();
        public string[] Streets => streets.ToArray();

        /// <summary>The number of a street name in the manifest's list.</summary>
        public short Street(string name)
        {
            string tidy = Tidy(name ?? "");
            if (streetNumbers.TryGetValue(tidy, out short number)) return number;
            streets.Add(tidy);
            return streetNumbers[tidy] = (short)(streets.Count - 1);
        }

        public void Fill(MapChunk chunk)
        {
            for (int j = 0; j < MapChunk.ZoneSquares; j++)
                for (int i = 0; i < MapChunk.ZoneSquares; i++)
                {
                    string name = Zone(chunk.Corner + new Vector2(i + 0.5f, j + 0.5f) * (MapChunk.Size / MapChunk.ZoneSquares));
                    int number = zones.IndexOf(name);
                    if (number < 0) { number = zones.Count; zones.Add(name); }
                    chunk.zones[j * MapChunk.ZoneSquares + i] = (byte)number;
                }
        }

        string Zone(Vector2 p)
        {
            if (Airfield.Area.Contains(p)) return "Willow Run Airport";
            var near = Places.Select(z => (z.name, away: Vector2.Distance(p, new Vector2(z.x, z.y)) / z.size)).OrderBy(z => z.away).First();
            if (near.away < 1f) return near.name;
            if (lake.Contains(p) || Enumerable.Range(0, 16).Any(k => lake.Contains(p + (Vector2)(Quaternion.Euler(0f, 0f, k * 22.5f) * Vector2.right) * ByTheLake))) return "Ford Lake";
            string town = raw.communities.FirstOrDefault(t => t.Contains(p))?.name ?? "";
            return town.Replace(" Twp", " Township");
        }

        static readonly Dictionary<string, string> RampRoads = new()
        {
            ["Michigan"] = "Michigan Ave", ["Washtenaw"] = "Washtenaw Ave", ["Whittaker"] = "Whittaker Rd", ["Rawsonville"] = "Rawsonville Rd", ["Geddes"] = "Geddes Rd",
            ["Huron"] = "Huron St", ["Hamilton"] = "Hamilton St", ["Tyler"] = "Tyler Rd", ["Wiard"] = "Wiard Rd", ["Ecorse"] = "Ecorse Rd",
        };

        /// <summary>"Huron St S" becomes "Huron St", "E I 94" becomes "I-94 East", "Macarthur Blvd" becomes "MacArthur Blvd".</summary>
        public static string Tidy(string name)
        {
            name = Regex.Replace(name.Trim(), @"\bMacarthur\b", "MacArthur");
            if (name.EndsWith(" Ramp"))
            {
                string to = name[..^5].Split('/')[^1];
                if (Highway(to) is string highway) return "Ramp to " + highway;
                to = Regex.Replace(to, "^[NSEW] ", "");
                return RampRoads.TryGetValue(to, out string road) ? "Ramp to " + road : "Ramp";
            }
            return Highway(name) ?? Regex.Replace(name, @"^(.+ (?:St|Ave|Rd|Dr|Blvd|Ln|Ct|Cir|Way|Pkwy|Hwy)) [NSEW]$", "$1");
        }

        static string Highway(string name)
        {
            Match m = Regex.Match(name, @"^([NSEW]) (I|US|M) (\d+)(?: CD)?$");
            if (!m.Success) return null;
            string way = m.Groups[1].Value switch { "N" => "North", "S" => "South", "E" => "East", _ => "West" };
            return $"{m.Groups[2].Value}-{m.Groups[3].Value} {way}";
        }
    }
}
