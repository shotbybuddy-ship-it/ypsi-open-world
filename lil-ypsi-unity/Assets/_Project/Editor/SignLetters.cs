using System.Collections.Generic;
using UnityEngine;

namespace LilYpsi.EditorTools
{
    /// <summary>Plain letters bent out of straight tubes, like simple neon. Our own lettering, not any business's logo.</summary>
    static class SignLetters
    {
        // Each stroke is a line through points on a grid 4 wide and 6 high. "46" is x 4, y 6.
        static readonly Dictionary<char, string> Strokes = new()
        {
            ['A'] = "00 05 16 36 45 40|03 43", ['B'] = "00 06 36 45 44 33 03|33 42 41 30 00", ['C'] = "45 36 16 05 01 10 30 41", ['D'] = "00 06 26 45 41 20 00",
            ['E'] = "46 06 00 40|03 33", ['F'] = "46 06 00|03 33", ['G'] = "45 36 16 05 01 10 30 41 43 23", ['H'] = "00 06|40 46|03 43", ['I'] = "00 06",
            ['K'] = "00 06|46 03 40", ['L'] = "06 00 40", ['M'] = "00 06 23 46 40", ['N'] = "00 06 40 46", ['O'] = "16 36 45 41 30 10 01 05 16",
            ['P'] = "00 06 36 45 44 33 03", ['Q'] = "16 36 45 41 30 10 01 05 16|22 40", ['R'] = "00 06 36 45 44 33 03|23 40", ['S'] = "45 36 16 05 04 13 33 42 41 30 10 01",
            ['T'] = "06 46|26 20", ['U'] = "06 01 10 30 41 46", ['V'] = "06 20 46", ['W'] = "06 10 24 30 46", ['Y'] = "06 23 46|23 20", ['Z'] = "06 46 00 40",
            ['J'] = "46 41 30 10 01", ['X'] = "00 46|06 40",
            ['0'] = "16 36 45 41 30 10 01 05 16", ['1'] = "05 26 20|00 40", ['2'] = "05 16 36 45 44 00 40", ['3'] = "05 16 36 45 44 33 42 41 30 10 01|13 33", ['4'] = "30 36 02 42",
            ['5'] = "46 06 03 33 42 41 30 10 01", ['6'] = "45 36 16 05 01 10 30 41 42 33 03", ['7'] = "06 46 10", ['8'] = "13 04 05 16 36 45 44 33 13 02 01 10 30 41 42 33", ['9'] = "43 13 04 05 16 36 45 41 30 10 01",
            ['\''] = "04 06", ['-'] = "03 33", ['.'] = "00 01",
        };

        const float Gap = 2f, Space = 2.6f;

        static float Width(char c) => c == ' ' ? Space - Gap : c is 'I' or '\'' or '.' ? 0f : c == '-' ? 3f : 4f;

        /// <summary>How long a text gets.</summary>
        public static float Long(string text, float height)
        {
            float total = -Gap;
            foreach (char c in text) total += Width(c) + Gap;
            return total * height / 6f;
        }

        /// <summary>Readable from the side that <paramref name="turn"/> moves "south" to. Without a turn, that is from the south.</summary>
        public static void Write(SolidShape shape, string text, Vector3 centre, float height, float thick, Quaternion turn)
        {
            float unit = height / 6f, total = Long(text, 6f);
            Matrix4x4 before = shape.place;
            shape.place = before * Matrix4x4.TRS(centre, turn, Vector3.one);
            float x = -total / 2f;
            foreach (char c in text)
            {
                if (c != ' ')
                    foreach (string stroke in Strokes[c].Split('|'))
                    {
                        string[] points = stroke.Split(' ');
                        for (int i = 1; i < points.Length; i++) Tube(At(points[i - 1]), At(points[i]));
                    }
                x += Width(c) + Gap;
            }
            shape.place = before;

            Vector2 At(string p) => new Vector2(x + p[0] - '0', p[1] - '0' - 3f) * unit;

            void Tube(Vector2 a, Vector2 b)
            {
                Vector2 along = b - a;
                shape.Box((a + b) / 2f, new Vector3(along.magnitude + thick, thick, thick), Quaternion.Euler(0f, 0f, Mathf.Atan2(along.y, along.x) * Mathf.Rad2Deg));
            }
        }
    }
}
