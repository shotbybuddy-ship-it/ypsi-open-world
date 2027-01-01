using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LilYpsi.People
{
    /// <summary>
    /// Models a whole person from a CharacterProfile: body, face, hair and clothes, as one skinned mesh of our own, with
    /// 17 bones. One mesh and one material for everybody keeps a street full of players cheap on a phone. Metres, feet at
    /// zero, looking along z, right hand at plus x. Women are made with their own measures and then a bit smaller.
    /// </summary>
    public static class BodyBuilder
    {
        public const int BoneCount = 17;
        public static readonly int[] Parents = { -1, 0, 1, 2, 3, 2, 5, 6, 2, 8, 9, 0, 11, 12, 0, 14, 15 };
        const float HeadY = 1.642f, HeadZ = 0.018f, WomanSize = 0.945f;
        static readonly Color Rubber = new(0.72f, 0.70f, 0.65f, 0.3f), Ink = new(0.03f, 0.03f, 0.035f, 0.3f), Bone_ = new(0.80f, 0.77f, 0.70f, 0.1f);

        public static float SizeOf(bool woman) => woman ? WomanSize : 1f;

        /// <summary>Where each joint is, standing, in metres.</summary>
        public static Vector3[] Joints(bool woman) => Array.ConvertAll(Measures(woman), j => j * SizeOf(woman));

        static Vector3[] Measures(bool woman)
        {
            (float shoulder, float elbow, float wrist, float hip, float knee) = woman ? (0.162f, 0.208f, 0.240f, 0.090f, 0.088f) : (0.190f, 0.236f, 0.266f, 0.094f, 0.102f);
            return new Vector3[]
            {
                new(0f, 0.96f, 0f), new(0f, 1.08f, 0f), new(0f, 1.25f, -0.01f), new(0f, 1.475f, -0.015f), new(0f, 1.55f, 0f),
                new(-shoulder, 1.42f, -0.012f), new(-elbow, 1.15f, -0.012f), new(-wrist, 0.90f, 0.02f), new(shoulder, 1.42f, -0.012f), new(elbow, 1.15f, -0.012f), new(wrist, 0.90f, 0.02f),
                new(-hip, 0.93f, 0f), new(-knee, 0.50f, 0.004f), new(-knee, 0.085f, -0.018f), new(hip, 0.93f, 0f), new(knee, 0.50f, 0.004f), new(knee, 0.085f, -0.018f),
            };
        }

        static float Step(float from, float to, float x)
        {
            float t = Mathf.Clamp01((x - from) / (to - from));
            return t * t * (3f - 2f * t);
        }

        static float Bump(float x, float wide) => Mathf.Exp(-x * x / (wide * wide));

        // ---- Which bone moves what ----

        static BoneWeight Two(Bone a, Bone b, float part)
        {
            part = Mathf.Clamp01(part);
            return new BoneWeight { boneIndex0 = (int)a, weight0 = 1f - part, boneIndex1 = (int)b, weight1 = part };
        }

        static BoneWeight On(Bone b) => new() { boneIndex0 = (int)b, weight0 = 1f };

        static BoneWeight Trunk(Vector3 p)
        {
            if (p.y < 0.97f)
            {
                // The lower edge follows the thighs, so sitting does not tear a shirt.
                float legs = Step(0.97f, 0.80f, p.y) * 0.75f, right = Step(-0.06f, 0.06f, p.x);
                return new BoneWeight { boneIndex0 = (int)Bone.Hips, weight0 = 1f - legs, boneIndex1 = (int)Bone.ThighL, weight1 = legs * (1f - right), boneIndex2 = (int)Bone.ThighR, weight2 = legs * right };
            }
            if (p.y < 1.14f) return Two(Bone.Hips, Bone.Spine, Step(1.0f, 1.13f, p.y));
            if (p.y < 1.33f) return Two(Bone.Spine, Bone.Chest, Step(1.17f, 1.31f, p.y));
            float side = Step(0.11f, 0.20f, Mathf.Abs(p.x)) * Step(1.30f, 1.38f, p.y) * 0.6f;
            return side > 0f ? Two(Bone.Chest, p.x > 0f ? Bone.ArmR : Bone.ArmL, side) : p.y > 1.46f ? Two(Bone.Chest, Bone.Neck, Step(1.46f, 1.52f, p.y)) : On(Bone.Chest);
        }

        static BoneWeight Throat(Vector3 p) => p.y < 1.50f ? Two(Bone.Chest, Bone.Neck, Step(1.44f, 1.49f, p.y)) : Two(Bone.Neck, Bone.Head, Step(1.50f, 1.57f, p.y));

        static Func<Vector3, BoneWeight> Arm(bool right)
        {
            (Bone arm, Bone fore, Bone hand) = right ? (Bone.ArmR, Bone.ForearmR, Bone.HandR) : (Bone.ArmL, Bone.ForearmL, Bone.HandL);
            return p => p.y > 1.37f ? Two(arm, Bone.Chest, Step(1.38f, 1.50f, p.y) * 0.7f) : p.y > 1.02f ? Two(arm, fore, Step(1.20f, 1.10f, p.y)) : Two(fore, hand, Step(0.925f, 0.885f, p.y));
        }

        static Func<Vector3, BoneWeight> Leg(bool right)
        {
            (Bone thigh, Bone shin, Bone foot) = right ? (Bone.ThighR, Bone.ShinR, Bone.FootR) : (Bone.ThighL, Bone.ShinL, Bone.FootL);
            return p => p.y > 0.70f ? Two(thigh, Bone.Hips, Step(0.84f, 1.0f, p.y)) : p.y > 0.2f ? Two(thigh, shin, Step(0.57f, 0.43f, p.y)) : Two(shin, foot, Step(0.13f, 0.07f, p.y));
        }

        static BoneWeight Skull(Vector3 p) => On(Bone.Head);
        // Long hair lies on the back, so its ends stay with the chest.
        static BoneWeight LongHair(Vector3 p) => Two(Bone.Chest, Bone.Head, Step(1.42f, 1.58f, p.y));

        // ---- The whole person ----

        public static Mesh Build(CharacterProfile who)
        {
            bool woman = who.Female;
            var clay = new Clay();
            Color skin = CharacterProfile.Skins[who.skin], hair = CharacterProfile.HairColours[who.hairColour];
            skin.a = 0.34f;
            hair.a = 0.32f;
            Color top = Cloth(who.topColour), bottoms = Cloth(who.bottomsColour), shoes = Cloth(who.shoesColour, 0.25f), hat = Cloth(who.hatColour);

            Head(clay, woman, skin, hair);
            HairOf(clay, (Hair)who.hair, (Hat)who.hat, hair, skin, woman);
            HatOf(clay, (Hat)who.hat, hat);
            foreach (bool right in new[] { false, true }) Hand(clay, woman, right, skin);
            TopOf(clay, (Top)who.top, woman, top, skin);
            BottomsOf(clay, (Bottoms)who.bottoms, (Shoes)who.shoes, woman, bottoms, skin);
            foreach (bool right in new[] { false, true }) Shoe(clay, (Shoes)who.shoes, woman, right, shoes, skin);
            return clay.ToMesh(woman ? "Woman" : "Man", SizeOf(woman), Joints(woman));

            static Color Cloth(int number, float shine = 0.08f) { Color c = CharacterProfile.Clothes[number]; c.a = shine; return c; }
        }

        // ---- Head and face ----

        // Where the skin is in a direction, from the middle of the head. Up is 0 at the crown, around is 0 in front.
        static Vector3 Face(float up, float around, bool woman)
        {
            var way = new Vector3(Mathf.Sin(up) * Mathf.Sin(around), Mathf.Cos(up), Mathf.Sin(up) * Mathf.Cos(around));
            var p = new Vector3(way.x * 0.079f, way.y * 0.118f, way.z * (way.z > 0f ? 0.094f : 0.101f));
            float low = Step(0.01f, -0.10f, p.y), front = Step(0f, 0.05f, p.z);
            p.x *= 1f - (woman ? 0.27f : 0.17f) * low;
            p.x *= 1f + 0.05f * Bump(p.y - 0.055f, 0.05f);
            if (p.z < 0f) p.z *= 1f - 0.28f * low; // the neck starts under the back of the skull
            float side = Mathf.Abs(p.x), m = woman ? 0.8f : 1f;
            float z = 0f;
            z -= 0.010f * Bump(side - 0.032f, 0.018f) * Bump(p.y - 0.010f, 0.015f);          // eye sockets
            z += 0.0055f * m * Bump(side - 0.028f, 0.026f) * Bump(p.y - 0.034f, 0.011f);      // brow
            z += 0.008f * Bump(p.x, 0.008f) * Bump(p.y - 0.004f, 0.022f);                     // bridge of the nose
            z += 0.021f * Bump(p.x, 0.0115f) * Bump(p.y + 0.024f, 0.013f);                    // its tip
            z += 0.009f * Bump(side - 0.012f, 0.008f) * Bump(p.y + 0.029f, 0.008f);           // and wings
            z += 0.0045f * Bump(side - 0.045f, 0.018f) * Bump(p.y + 0.016f, 0.018f);          // cheeks
            z += (woman ? 0.0085f : 0.007f) * Bump(p.x, 0.022f) * (Bump(p.y + 0.052f, 0.006f) + 1.15f * Bump(p.y + 0.064f, 0.007f)); // lips
            z += (woman ? 0.005f : 0.010f) * Bump(p.x, 0.022f) * Bump(p.y + 0.094f, 0.014f);  // chin
            p.z += z * front;
            return p;
        }

        const int HeadRows = 42, HeadColumns = 44;
        // More points where the face is.
        static float Up(int row) { float t = (float)row / (HeadRows - 1); return Mathf.PI * (t - 0.055f * Mathf.Sin(t * Mathf.PI * 2f)); }
        static float Around(int column) { float t = Mathf.PI * 2f * column / HeadColumns; return t - 0.62f * Mathf.Sin(t); }
        static Vector3 Middle => new(0f, HeadY, HeadZ);

        static void Head(Clay clay, bool woman, Color skin, Color hair)
        {
            Color lips = Color.Lerp(skin, new Color(0.42f, 0.13f, 0.13f), woman ? 0.6f : 0.42f), shade = Clay.Tone(skin, 0.72f);
            lips.a = woman ? 0.55f : 0.4f;
            shade.a = 0.3f;
            clay.Shell(HeadRows, HeadColumns, (r, c) =>
            {
                Vector3 p = Face(Up(r), Around(c), woman);
                Color colour = skin;
                if (p.z > 0.04f)
                {
                    float side = Mathf.Abs(p.x);
                    float mouth = Step(1.15f, 0.75f, Mathf.Sqrt(Mathf.Pow(p.x / 0.027f, 2f) + Mathf.Pow((p.y + 0.058f) / 0.0135f, 2f)));
                    colour = Color.Lerp(colour, lips, mouth);
                    colour = Color.Lerp(colour, Clay.Tone(lips, 0.4f), 0.8f * Bump(p.y + 0.058f, 0.0032f) * Step(0.028f, 0.022f, side));
                    colour = Color.Lerp(colour, shade, 0.65f * Bump(side - 0.031f, 0.018f) * Bump(p.y - 0.010f, 0.013f));
                    colour = Color.Lerp(colour, shade, 0.5f * Bump(side - 0.008f, 0.005f) * Bump(p.y + 0.038f, 0.004f));
                }
                colour = Color.Lerp(colour, shade, 0.7f * Step(-0.085f, -0.115f, p.y));
                return (Middle + p, colour);
            }, Skull, Middle, false);

            float throat = woman ? 0.047f : 0.060f;
            clay.Tube(new Ring[] { new(0f, 1.59f, -0.004f, throat, throat * 0.95f, throat * 1.05f), new(0f, 1.55f, -0.008f, throat, throat * 0.92f, throat * 1.05f), new(0f, 1.51f, -0.014f, throat * 1.03f, throat * 0.95f, throat * 1.08f), new(0f, 1.475f, -0.016f, throat * 1.45f, throat * 1.2f, throat * 1.3f), new(0f, 1.43f, -0.014f, throat * 2f, throat * 1.5f, throat * 1.5f) },
                18, (r, _) => r < 2 ? shade : skin, Throat, End.Open, End.Open, false);

            foreach (float side in new[] { -1f, 1f })
            {
                clay.Ball(Middle + new Vector3(side * 0.081f, -0.006f, -0.008f), new(0.009f, 0.030f, 0.018f), 9, 10, skin, Skull);
                clay.Ball(Middle + new Vector3(side * 0.086f, -0.004f, -0.004f), new(0.005f, 0.017f, 0.009f), 7, 8, shade, Skull);

                var eye = new Vector3(side * 0.0315f, 0.010f, Face(Mathf.PI * 0.47f, side * 0.34f, woman).z - 0.0045f);
                Eye(clay, Middle + eye, woman, skin);

                // The brow lies on the skin.
                var brow = new List<Vector3>();
                for (int i = 0; i <= 5; i++)
                {
                    float t = i / 5f, x = Mathf.Lerp(0.012f, 0.050f, t), y = 0.0345f + (woman ? 0.006f : 0.0035f) * Mathf.Sin(t * Mathf.PI * 0.9f) - 0.0035f * t;
                    brow.Add(Middle + new Vector3(side * x, y, FrontAt(x, y, woman) + 0.0008f));
                }
                Color browColour = Clay.Tone(hair, 0.8f);
                browColour.a = 0.1f;
                clay.Rope(brow, t => (woman ? 0.0026f : 0.0040f) * (1.1f - 0.75f * t), 5, _ => browColour, Skull, 0.55f);
            }
        }

        // How far the face sticks out at a height and side.
        static float FrontAt(float x, float y, bool woman)
        {
            float best = 0f, close = float.MaxValue;
            for (int r = 0; r < 40; r++)
                for (int c = 0; c < 20; c++)
                {
                    Vector3 p = Face(Mathf.Lerp(0.5f, 2.4f, r / 39f), c / 19f * 0.9f, woman);
                    float away = (p.x - x) * (p.x - x) + (p.y - y) * (p.y - y);
                    if (away < close) (close, best) = (away, p.z);
                }
            return best;
        }

        static void Eye(Clay clay, Vector3 at, bool woman, Color skin)
        {
            const float size = 0.0132f;
            Color white = new(0.80f, 0.77f, 0.73f, 0.85f), iris = new(0.16f, 0.085f, 0.045f, 0.9f), pupil = new(0.012f, 0.01f, 0.01f, 0.95f), lid = Clay.Tone(skin, 0.82f);
            lid.a = 0.35f;
            // Rows go from the pupil backwards.
            float[] rows = { 0f, 13f, 15f, 32f, 35f, 52f, 75f, 100f };
            clay.Shell(rows.Length, 14, (r, c) =>
            {
                float a = rows[r] * Mathf.Deg2Rad, b = c * Mathf.PI * 2f / 14f;
                var p = new Vector3(Mathf.Sin(a) * Mathf.Cos(b), Mathf.Sin(a) * Mathf.Sin(b), Mathf.Cos(a)) * size;
                return (at + p, r < 2 ? pupil : r < 4 ? iris : white);
            }, Skull, at, false);
            foreach (bool upper in new[] { true, false })
                clay.Shell(6, 12, (r, c) =>
                {
                    // A cap around the eye that ends above or below the pupil.
                    float edge = upper ? 15f : 23f, a = Mathf.Lerp(edge, 110f, r / 5f) * Mathf.Deg2Rad, b = Mathf.Lerp(-90f, 90f, c / 11f) * Mathf.Deg2Rad;
                    float grow = size + (r == 0 ? 0.0012f : 0.0020f), y = Mathf.Sin(a) * Mathf.Cos(b) * (upper ? 1f : -1f);
                    var p = new Vector3(Mathf.Sin(b) * Mathf.Lerp(1f, Mathf.Sin(a), Mathf.Abs(Mathf.Cos(b))), y, Mathf.Cos(a) * Mathf.Cos(b)) * grow;
                    return (at + p, r == 0 && upper ? woman ? Ink : Clay.Tone(skin, 0.35f) : lid);
                }, Skull, at, false);
        }

        // ---- Hair ----

        // 1 where hair grows, 0 on the face and neck.
        static float Grows(Vector3 p)
        {
            float around = Mathf.Abs(Mathf.Atan2(p.x, p.z)) * Mathf.Rad2Deg;
            float line = around < 42f ? 0.064f - around * 0.0001f : around < 62f ? Mathf.Lerp(0.060f, 0.030f, (around - 42f) / 20f) : around < 82f ? Mathf.Lerp(0.030f, -0.014f, (around - 62f) / 20f) : around < 104f ? Mathf.Lerp(-0.014f, 0.012f, (around - 82f) / 22f) : Mathf.Lerp(0.012f, -0.064f, (around - 104f) / 50f);
            return Step(line - 0.005f, line + 0.005f, p.y);
        }

        static void Scalp(Clay clay, bool woman, Color hair, Func<Vector3, float> thick, Func<Vector3, Color> paint = null)
        {
            clay.Shell(HeadRows, HeadColumns, (r, c) =>
            {
                Vector3 p = Face(Up(r), Around(c), woman), way = new Vector3(p.x / 0.0063f, p.y / 0.0139f, p.z / 0.0095f).normalized;
                float grows = Grows(p);
                return (Middle + p + way * Mathf.Lerp(-0.006f, thick(p), grows), paint == null ? hair : paint(p));
            }, Skull, Middle, false);
        }

        static void HairOf(Clay clay, Hair style, Hat hat, Color hair, Color skin, bool woman)
        {
            if (style == Hair.Bald) return;
            bool covered = hat is not (Hat.None or Hat.Headband);
            float Under(Vector3 p, float thick) => covered ? Mathf.Lerp(thick, Mathf.Min(thick, 0.005f), Step(0.0f, 0.035f, p.y)) : thick;
            float Curl(Vector3 p, float fine) => Mathf.PerlinNoise(p.x * fine + 7.3f, p.y * fine * 0.8f + p.z * fine + 3.1f);
            float High(Vector3 p) => Step(0.02f, 0.085f, p.y);

            switch (style)
            {
                case Hair.BuzzCut: Scalp(clay, woman, Color.Lerp(hair, skin, 0.22f), _ => 0.0022f); break;
                case Hair.LowFade:
                    Scalp(clay, woman, hair, p => Under(p, Mathf.Lerp(0.0012f, 0.016f + 0.006f * Curl(p, 90f), High(p))), p => Color.Lerp(Color.Lerp(hair, skin, 0.6f), Clay.Tone(hair, 0.75f + Curl(p, 120f) * 0.6f), Step(-0.02f, 0.055f, p.y)));
                    break;
                case Hair.Waves:
                    Scalp(clay, woman, hair, p => 0.0035f + 0.0014f * Mathf.Sin(Vector3.Distance(p, new Vector3(0f, 0.11f, -0.04f)) * 480f), p => Color.Lerp(Color.Lerp(hair, skin, 0.5f), Clay.Tone(hair, 1.15f + 0.65f * Mathf.Sin(Vector3.Distance(p, new Vector3(0f, 0.11f, -0.04f)) * 480f)), Step(-0.03f, 0.03f, p.y)));
                    break;
                case Hair.HighTop:
                    Scalp(clay, woman, hair, p => covered ? 0.004f : Mathf.Lerp(0.0015f, 0.004f, High(p)), p => Color.Lerp(Color.Lerp(hair, skin, 0.5f), hair, High(p)));
                    if (covered) break;
                    clay.Tube(new[] { (0.045f, 0.074f), (0.075f, 0.079f), (0.105f, 0.081f), (0.132f, 0.081f), (0.148f, 0.077f), (0.153f, 0.062f) }.Select(s => new Ring(0f, HeadY + s.Item1, HeadZ, s.Item2, s.Item2 * 1.14f, s.Item2 * 1.16f)).ToArray(),
                        26, (r, a) => Clay.Tone(hair, 0.85f + 0.35f * Mathf.PerlinNoise(r * 3.3f, a * 7f)), Skull, End.Open, End.Closed, false);
                    break;
                case Hair.Afro:
                    Scalp(clay, woman, hair, p => Under(p, (0.058f + 0.016f * Curl(p, 70f)) * Mathf.Lerp(0.62f, 1f, Step(-0.06f, 0.06f, p.y))), p => Clay.Tone(hair, 0.65f + 0.8f * Curl(p, 110f)));
                    break;
                case Hair.Cornrows: Rows(0.0052f, -0.070f, false); break;
                case Hair.BoxBraids: Rows(0.004f, -0.03f, true); Hanging(46, 0.0058f, woman ? 1.20f : 1.32f, 6, 0.9f); break;
                case Hair.Locs: Scalp(clay, woman, Clay.Tone(hair, 0.8f), p => Under(p, 0.009f)); Hanging(34, 0.0088f, 1.36f, 5, 1f); break;
                case Hair.Twists:
                    Scalp(clay, woman, Clay.Tone(hair, 0.75f), p => 0.003f);
                    for (int i = 0; i < 74; i++)
                    {
                        Vector3 root = Root(i, 74, out Vector3 way);
                        if (Grows(root) < 0.9f || covered && root.y > 0.025f) continue;
                        Vector3 down = Vector3.down * 0.022f, side = way * 0.030f;
                        clay.Rope(new[] { Middle + root, Middle + root + side, Middle + root + side * 1.35f + down * 0.7f, Middle + root + side * 1.45f + down * 1.7f }, t => 0.0072f * (1f - 0.4f * t), 5, t => Clay.Tone(hair, 0.8f + 0.45f * Mathf.Repeat(t * 3f, 1f)), Skull);
                    }
                    break;
                case Hair.AfroPuffs:
                    Slick();
                    foreach (float side in new[] { -1f, 1f })
                        clay.Ball(Middle + (covered ? new Vector3(side * 0.098f, -0.015f, -0.045f) : new Vector3(side * 0.078f, 0.098f, -0.030f)), Vector3.one * (covered ? 0.040f : 0.058f), 15, 18, hair, Skull, 0.16f);
                    break;
                case Hair.Ponytail:
                    Slick();
                    float knot = covered ? 0.005f : 0.060f;
                    clay.Ball(Middle + new Vector3(0f, knot, -0.108f), new(0.020f, 0.017f, 0.016f), 7, 10, Ink, Skull);
                    clay.Rope(new Vector3[] { Middle + new Vector3(0f, knot, -0.11f), Middle + new Vector3(0f, knot + 0.008f, -0.140f), Middle + new Vector3(0f, knot - 0.045f, -0.160f), new(0f, 1.57f, -0.160f), new(0f, 1.48f, -0.148f), new(0f, 1.38f, -0.150f), new(0f, 1.31f, -0.152f) },
                        t => 0.014f + 0.022f * Mathf.Sin(Mathf.PI * Mathf.Pow(t, 0.7f)), 10, t => Clay.Tone(hair, 0.9f + 0.25f * Mathf.Sin(t * 30f)), LongHair);
                    break;
                case Hair.Bob: Scalp(clay, woman, hair, p => Under(p, 0.013f), Strands); Curtain(-0.105f, 0.020f, 52f, false); break;
                case Hair.SilkPress: Scalp(clay, woman, hair, p => Under(p, 0.011f), Strands); Curtain(-0.37f, 0.018f, 62f, true); break;
                case Hair.TopBun:
                    Slick();
                    if (!covered) clay.Ball(Middle + new Vector3(0f, 0.142f, -0.030f), new(0.042f, 0.036f, 0.042f), 12, 16, hair, Skull, 0.10f);
                    else clay.Ball(Middle + new Vector3(0f, -0.035f, -0.108f), new(0.032f, 0.030f, 0.028f), 12, 16, hair, Skull, 0.10f);
                    break;
            }

            Color Strands(Vector3 p) => Clay.Tone(hair, 0.92f + 0.3f * Mathf.PerlinNoise(Mathf.Atan2(p.x, p.z + 0.02f) * 14f, 1.7f));
            void Slick() => Scalp(clay, woman, hair, _ => 0.0035f, p => Clay.Tone(hair, 0.85f + 0.35f * Mathf.PerlinNoise(p.x * 160f, p.y * 30f)));

            // Spots spread evenly over the head.
            Vector3 Root(int i, int of, out Vector3 way)
            {
                float y = 1f - (i + 0.5f) / of * 1.35f, a = i * 2.39996f;
                float up = Mathf.Acos(Mathf.Clamp(y, -1f, 1f));
                Vector3 p = Face(up, Mathf.Repeat(a + Mathf.PI, Mathf.PI * 2f) - Mathf.PI, woman);
                way = new Vector3(p.x / 0.0063f, p.y / 0.0139f, p.z / 0.0095f).normalized;
                return p;
            }

            void Rows(float thick, float end, bool parted)
            {
                Scalp(clay, woman, Color.Lerp(hair, skin, parted ? 0.25f : 0.5f), _ => 0.0012f);
                const int lines = 9;
                for (int i = 0; i < lines; i++)
                {
                    float t = (i - (lines - 1) / 2f) / ((lines - 1) / 2f);
                    var path = new List<Vector3>();
                    for (int k = 0; k <= 18; k++)
                    {
                        // From the forehead over the top to the back of the head.
                        float turn = Mathf.Lerp(62f, -112f, k / 18f) * Mathf.Deg2Rad, lean = t * 74f * Mathf.Deg2Rad;
                        var way = new Vector3(Mathf.Sin(lean), Mathf.Cos(lean) * Mathf.Cos(turn), Mathf.Cos(lean) * Mathf.Sin(turn));
                        Vector3 p = Face(Mathf.Acos(Mathf.Clamp(way.y, -1f, 1f)), Mathf.Atan2(way.x, way.z), woman);
                        if (Grows(p) > 0.5f && p.y > end) path.Add(Middle + p + way * 0.001f);
                    }
                    if (path.Count > 3) clay.Rope(path, s => thick, 6, s => Clay.Tone(hair, 0.85f + 0.5f * Mathf.Repeat(s * 13f, 1f)), Skull);
                }
            }

            // Ropes that fall around the head and onto the back and shoulders, never in the face.
            void Hanging(int count, float thick, float lowest, int sides, float even)
            {
                for (int i = 0; i < count; i++)
                {
                    float around = Mathf.Lerp(58f, 302f, (i + 0.5f) / count) * Mathf.Deg2Rad, ring = i % 3;
                    if (covered && ring == 0) ring = 1;
                    Vector3 root = Face(Mathf.Lerp(0.55f, 1.25f, ring / 2f), Mathf.Repeat(around + Mathf.PI, Mathf.PI * 2f) - Mathf.PI, woman);
                    var way = new Vector3(Mathf.Sin(around), 0f, Mathf.Cos(around));
                    float back = Step(0.3f, -0.6f, way.z), end = Mathf.Lerp(1.43f, lowest, back * even) + 0.02f * Mathf.Sin(i * 5.1f), gap = 0.012f + 0.005f * (2f - ring);
                    Vector3 Beside(float y, float reach) => new Vector3(way.x * (0.088f + reach), y, HeadZ + way.z * (way.z > 0f ? 0.090f : 0.108f) + way.z * reach);
                    float spread = 0.030f + 0.030f * (1f - back);
                    clay.Rope(new[] { Middle + root, Middle + root + (way + Vector3.up * 0.25f) * gap, Beside(HeadY + 0.02f, gap), Beside(HeadY - 0.07f, gap + 0.002f), Beside(1.52f, gap + spread * 0.5f), Beside(Mathf.Max(1.46f, end), gap + spread), Beside(end, gap + spread + 0.012f * back) },
                        t => thick * (1.05f - 0.25f * t), sides, t => Clay.Tone(hair, 0.8f + 0.4f * Mathf.Repeat(t * 9f + i * 0.37f, 1f)), LongHair);
                }
            }

            // Loose hair: a sheet around the sides and back, open at the face.
            void Curtain(float down, float thick, float open, bool tucked)
            {
                const int rows = 9, half = 16;
                clay.Shell(rows, half * 2, (r, c) =>
                {
                    bool inner = c >= half;
                    int k = inner ? half * 2 - 1 - c : c;
                    float t = (float)r / (rows - 1), around = Mathf.Lerp(open + (tucked ? 14f * t : -6f * t), 360f - open - (tucked ? 14f * t : -6f * t), (float)k / (half - 1)) * Mathf.Deg2Rad;
                    var way = new Vector3(Mathf.Sin(around), 0f, Mathf.Cos(around));
                    float y = Mathf.Lerp(0.045f, down + 0.012f * Mathf.Cos(around * 3f), t), fall = Mathf.Clamp01(-(y + 0.09f) / 0.28f);
                    float tight = Mathf.Lerp(0.93f, 1f, Step(0f, 0.12f, t)), side = (tucked ? Mathf.Lerp(0.092f, 0.118f, fall) : 0.092f + 0.012f * Mathf.Sin(t * Mathf.PI * 0.75f)) + (inner ? -thick * 0.8f : 0f), deep = (way.z > 0f ? 0.092f : Mathf.Lerp(0.113f, 0.140f, fall)) + (inner ? -thick * 0.8f : 0f);
                    float edge = Mathf.Min(k, half - 1 - k) == 0 ? 0.5f : 1f;
                    var p = new Vector3(way.x * side * tight, y, way.z * deep * tight);
                    return (Middle + p * 1f - way * (thick * 0.3f * (1f - edge)), Clay.Tone(hair, (inner ? 0.5f : 0.9f) + 0.32f * Mathf.PerlinNoise(k * 1.9f, 0.4f)));
                }, LongHair, Middle + Vector3.up * (down * 0.5f), false);
            }
        }

        // ---- Hats ----

        static void HatOf(Clay clay, Hat style, Color colour)
        {
            Ring At(float y, float wide, float deep, float z = 0f) => new(0f, HeadY + y, HeadZ - 0.003f + z, wide, deep, deep);
            Color dark = Clay.Tone(colour, 0.7f);
            switch (style)
            {
                case Hat.FittedCap or Hat.BackwardsCap:
                    bool back = style == Hat.BackwardsCap;
                    clay.Tube(new[] { At(0.040f, 0.0905f, 0.1105f), At(0.065f, 0.0905f, 0.1095f), At(0.095f, 0.086f, 0.103f), At(0.120f, 0.072f, 0.086f), At(0.136f, 0.046f, 0.055f), At(0.142f, 0.016f, 0.02f) },
                        28, (r, a) => Mathf.Abs(Mathf.Repeat(a / (Mathf.PI / 3f) + 0.5f, 1f) - 0.5f) < 0.06f ? dark : colour, Skull, End.Hem, End.Closed, true);
                    clay.Ball(Middle + new Vector3(0f, 0.143f, -0.003f), new(0.007f, 0.004f, 0.007f), 5, 8, dark, Skull);
                    // The brim: a curved half moon.
                    float way = back ? -1f : 1f;
                    clay.Shell(5, 30, (r, c) =>
                    {
                        float a = Mathf.Lerp(-78f, 78f, (c % 15) / 14f) * Mathf.Deg2Rad * (c < 15 ? 1f : -1f);
                        float outward = new[] { 0f, 0.5f, 1f, 0.5f, 0f }[r] * 0.068f * Mathf.Sqrt(Mathf.Max(0f, Mathf.Cos(a))), x = Mathf.Sin(a) * (0.088f + outward * 0.1f);
                        float y = 0.044f - outward * 0.16f - Mathf.Pow(x / 0.088f, 2f) * 0.014f + (r < 2 ? 0.0022f : r > 2 ? -0.0022f : 0f);
                        return (Middle + new Vector3(x, y, way * (Mathf.Cos(a) * 0.106f + outward) - 0.003f), r < 3 ? colour : dark);
                    }, Skull, Middle + new Vector3(0f, 0.04f, way * 0.11f), true);
                    break;
                case Hat.Beanie:
                    clay.Tube(new[] { At(0.055f, 0.0885f, 0.108f), At(0.085f, 0.085f, 0.103f, -0.002f), At(0.115f, 0.072f, 0.088f, -0.006f), At(0.138f, 0.050f, 0.060f, -0.012f), At(0.150f, 0.022f, 0.026f, -0.016f) },
                        36, (_, a) => Clay.Tone(colour, 0.9f + 0.16f * Mathf.Sin(a * 18f)), Skull, End.Open, End.Closed, true);
                    clay.Tube(new[] { At(0.028f, 0.088f, 0.108f), At(0.030f, 0.0945f, 0.1145f), At(0.064f, 0.0955f, 0.1155f), At(0.068f, 0.088f, 0.108f) },
                        36, (_, a) => Clay.Tone(colour, 0.8f + 0.22f * Mathf.Sin(a * 18f)), Skull, End.Hem, End.Open, true);
                    break;
                case Hat.Durag:
                    Color silk = colour;
                    silk.a = 0.55f;
                    clay.Tube(new[] { At(0.030f, 0.0865f, 0.1065f, -0.002f), At(0.052f, 0.0875f, 0.1065f), At(0.085f, 0.0785f, 0.096f), At(0.108f, 0.062f, 0.077f), At(0.123f, 0.036f, 0.044f), At(0.127f, 0.012f, 0.014f) }, 28, (r, a) => r == 0 || Mathf.Min(a, Mathf.PI * 2f - a) < 0.12f ? Clay.Tone(silk, 0.72f) : silk, Skull, End.Hem, End.Closed, false);
                    clay.Ball(Middle + new Vector3(0f, 0.010f, -0.106f), new(0.036f, 0.034f, 0.014f), 8, 12, silk, Skull);
                    foreach (float side in new[] { -1f, 1f })
                        clay.Rope(new Vector3[] { Middle + new Vector3(side * 0.008f, 0.01f, -0.112f), Middle + new Vector3(side * 0.020f, -0.05f, -0.128f), new(side * 0.030f, 1.53f, -0.135f), new(side * 0.040f, 1.44f, -0.140f) }, t => 0.016f + 0.006f * t, 8, _ => silk, LongHair, 0.18f);
                    break;
                case Hat.BucketHat:
                    clay.Tube(new[] { At(0.050f, 0.0915f, 0.111f), At(0.085f, 0.088f, 0.106f), At(0.122f, 0.079f, 0.094f), At(0.132f, 0.070f, 0.084f), At(0.134f, 0.03f, 0.04f) }, 28, (r, _) => r == 3 ? dark : colour, Skull, End.Open, End.Closed, true);
                    clay.Tube(new[] { At(0.054f, 0.091f, 0.1105f), At(0.036f, 0.112f, 0.132f), At(0.016f, 0.130f, 0.150f), At(0.014f, 0.129f, 0.149f), At(0.034f, 0.110f, 0.130f), At(0.050f, 0.088f, 0.107f) }, 28, (r, _) => r > 2 ? dark : colour, Skull, End.Open, End.Open, true);
                    break;
                case Hat.Headband:
                    clay.Tube(new[] { At(0.036f, 0.083f, 0.101f), At(0.037f, 0.0895f, 0.108f), At(0.050f, 0.0905f, 0.109f), At(0.063f, 0.0885f, 0.1065f), At(0.064f, 0.081f, 0.099f) }, 30, (_, _) => colour, Skull, End.Open, End.Open, true);
                    break;
            }
        }

        // ---- Arms and hands ----

        static Vector3 AlongArm(Vector3[] joints, bool right, float y)
        {
            Vector3 shoulder = joints[(int)(right ? Bone.ArmR : Bone.ArmL)], elbow = joints[(int)(right ? Bone.ForearmR : Bone.ForearmL)], wrist = joints[(int)(right ? Bone.HandR : Bone.HandL)];
            return y > elbow.y ? Vector3.LerpUnclamped(elbow, shoulder, (y - elbow.y) / (shoulder.y - elbow.y)) : Vector3.LerpUnclamped(wrist, elbow, (y - wrist.y) / (elbow.y - wrist.y));
        }

        static readonly (float y, float r)[] armShape = { (1.450f, 0.012f), (1.442f, 0.030f), (1.420f, 0.047f), (1.37f, 0.055f), (1.31f, 0.051f), (1.24f, 0.046f), (1.18f, 0.042f), (1.13f, 0.041f), (1.08f, 0.0425f), (1.02f, 0.038f), (0.95f, 0.030f), (0.90f, 0.026f) };

        static float Look((float y, float r)[] shape, float y)
        {
            for (int i = 1; i < shape.Length; i++)
                if (y >= shape[i].y) return Mathf.Lerp(shape[i].r, shape[i - 1].r, (y - shape[i].y) / (shape[i - 1].y - shape[i].y));
            return shape[^1].r;
        }

        static void Sleeve(Clay clay, bool woman, bool right, float from, float to, float ease, float cuff, Func<int, float, Color> paint, End end, bool woven, float puff = 0f)
        {
            Vector3[] joints = Measures(woman);
            float slim = woman ? 0.82f : 1f;
            int count = Mathf.Max(4, Mathf.RoundToInt((from - to) / (puff > 0f ? 0.017f : 0.032f)));
            var rings = new Ring[count + 1];
            for (int i = 0; i <= count; i++)
            {
                float t = (float)i / count, y = Mathf.Lerp(from, to, t), r = Look(armShape, y) * slim + ease * Step(1.455f, 1.37f, y);
                r += puff * Mathf.Abs(Mathf.Sin(t * Mathf.PI * 7f)) * Step(0f, 0.1f, t);
                if (cuff > 0f) r = Mathf.Lerp(r, cuff * slim, Step(to + 0.055f, to + 0.030f, y));
                else if (woven && end == End.Hem) r += 0.0035f * Mathf.Sin(t * 19f) * t; // a few creases
                rings[i] = new Ring(AlongArm(joints, right, y) + Vector3.left * ((right ? 1f : -1f) * 0.022f * Step(1.34f, 1.45f, y)), r, r, r);
            }
            clay.Tube(rings, 14, paint, Arm(right), from > 1.43f ? End.Closed : End.Open, end, woven);
        }

        static void Hand(Clay clay, bool woman, bool right, Color skin)
        {
            float side = right ? 1f : -1f, size = woman ? 0.87f : 1f;
            Vector3 wrist = Measures(woman)[(int)(right ? Bone.HandR : Bone.HandL)];
            Func<Vector3, BoneWeight> follow = Arm(right);
            Color palm = Color.Lerp(skin, new Color(0.72f, 0.48f, 0.38f), 0.35f), nail = Color.Lerp(skin, new Color(0.85f, 0.65f, 0.58f), 0.4f);
            (palm.a, nail.a) = (skin.a, 0.6f);
            Vector3 P(float outward, float down, float forward) => wrist + new Vector3(side * outward, -down, forward) * size;
            Ring Slice(float outward, float down, float forward, float thick, float wide) => new(P(outward, down, forward), thick * size, wide * size, wide * size);
            clay.Tube(new[] { Slice(0f, -0.02f, 0f, 0.026f, 0.028f), Slice(0f, 0.004f, 0.002f, 0.0215f, 0.028f), Slice(0.002f, 0.030f, 0.006f, 0.0175f, 0.036f), Slice(0.002f, 0.062f, 0.008f, 0.0165f, 0.042f), Slice(0f, 0.088f, 0.008f, 0.0145f, 0.041f), Slice(-0.001f, 0.098f, 0.008f, 0.010f, 0.036f) },
                14, (r, a) => r > 1 && Mathf.Sin(a) * side < -0.5f ? palm : skin, follow, End.Open, End.Closed, false);
            for (int f = 0; f < 4; f++)
            {
                float z = 0.040f - f * 0.0205f, length = new[] { 0.070f, 0.078f, 0.072f, 0.056f }[f], thick = f == 3 ? 0.0078f : 0.0092f;
                clay.Rope(new[] { P(0f, 0.085f, z), P(-0.002f, 0.085f + length * 0.45f, z + 0.002f), P(-0.011f, 0.085f + length * 0.80f, z + 0.003f), P(-0.022f, 0.085f + length, z + 0.003f) }, t => thick * size * (1f - 0.22f * t), 7, t => t > 0.9f ? nail : skin, follow);
            }
            clay.Rope(new[] { P(-0.004f, 0.020f, 0.022f), P(-0.010f, 0.045f, 0.044f), P(-0.013f, 0.070f, 0.056f), P(-0.014f, 0.092f, 0.060f) }, t => 0.0125f * size * (1f - 0.25f * t), 7, t => t > 0.95f ? nail : skin, follow);
        }

        // ---- Tops ----

        static readonly (float y, float w, float f, float b)[] man =
            { (0.84f, 0.160f, 0.095f, 0.110f), (0.88f, 0.166f, 0.100f, 0.122f), (0.95f, 0.168f, 0.104f, 0.126f), (1.03f, 0.158f, 0.104f, 0.110f), (1.10f, 0.151f, 0.104f, 0.100f), (1.18f, 0.157f, 0.110f, 0.100f), (1.27f, 0.171f, 0.120f, 0.110f), (1.35f, 0.183f, 0.123f, 0.116f), (1.42f, 0.176f, 0.103f, 0.110f), (1.46f, 0.138f, 0.078f, 0.090f), (1.49f, 0.086f, 0.062f, 0.072f) };
        static readonly (float y, float w, float f, float b)[] lady =
            { (0.84f, 0.168f, 0.095f, 0.122f), (0.88f, 0.176f, 0.098f, 0.137f), (0.95f, 0.177f, 0.100f, 0.138f), (1.03f, 0.152f, 0.095f, 0.108f), (1.10f, 0.128f, 0.088f, 0.088f), (1.18f, 0.132f, 0.095f, 0.088f), (1.27f, 0.145f, 0.106f, 0.095f), (1.35f, 0.152f, 0.106f, 0.099f), (1.42f, 0.149f, 0.088f, 0.096f), (1.46f, 0.114f, 0.066f, 0.080f), (1.49f, 0.068f, 0.052f, 0.060f) };

        static Ring Waist(bool woman, float y, float ease)
        {
            var shape = woman ? lady : man;
            int i = 1;
            while (i < shape.Length - 1 && y > shape[i].y) i++;
            var (a, b) = (shape[i - 1], shape[i]);
            float t = Mathf.Clamp01((y - a.y) / (b.y - a.y));
            t = t * t * (3f - 2f * t) * 0.5f + t * 0.5f;
            return new Ring(0f, y, 0f, Mathf.Lerp(a.w, b.w, t) + ease, Mathf.Lerp(a.f, b.f, t) + ease, Mathf.Lerp(a.b, b.b, t) + ease);
        }

        static Func<Vector3, Vector3> Bust(bool woman, float much) => !woman ? null : p =>
        {
            if (p.z > 0f) p.z += much * Bump(p.y - 1.315f, 0.062f) * (Bump(p.x - 0.068f, 0.052f) + Bump(p.x + 0.068f, 0.052f)) * Step(0.01f, 0.07f, p.z);
            return p;
        };

        static void Torso(Clay clay, bool woman, float low, float high, float ease, Func<int, float, Color> paint, End bottom, bool woven, float flare = 0f, float bulge = 0f, float hemTight = 0f, int count = 20)
        {
            var rings = new Ring[count + 1];
            for (int i = 0; i <= count; i++)
            {
                float t = (float)i / count, y = Mathf.Lerp(low, high, t), e = ease * Step(1.50f, 1.44f, y) + 0.003f + flare * Step(1.15f, 0.90f, y);
                if (ease > 0.012f) e += Mathf.Max(0f, Waist(woman, 1.30f, 0f).wide - Waist(woman, y, 0f).wide) * Step(0.95f, 1.08f, y) * Step(1.34f, 1.22f, y) * 0.55f; // loose clothes hang straight
                e += bulge * Mathf.Abs(Mathf.Sin(t * Mathf.PI * 6.5f)) * Step(1.47f, 1.42f, y);
                e -= hemTight * Step(low + 0.055f, low + 0.03f, y);
                rings[i] = Waist(woman, y, e);
            }
            clay.Tube(rings, 30, paint, Trunk, bottom, End.Open, woven, Bust(woman, 0.030f));
        }

        static void TopOf(Clay clay, Top style, bool woman, Color colour, Color skin)
        {
            Color dark = Clay.Tone(colour, 0.68f), light = Color.Lerp(colour, Bone_, 0.75f);
            light.a = colour.a;
            bool[] both = { false, true };
            bool InFront(float angle, float half) => Mathf.Min(angle, Mathf.PI * 2f - angle) < half;
            // Every ring of a torso is about 3 cm.
            switch (style)
            {
                case Top.TankTop:
                    Torso(clay, woman, 1.20f, 1.49f, 0f, (_, _) => skin, End.Open, false);
                    Torso(clay, woman, 0.90f, 1.375f, 0.008f, (r, _) => r == 20 ? dark : colour, End.Hem, true, 0.004f);
                    foreach (bool right in both)
                    {
                        float s = right ? 1f : -1f, x = woman ? 0.085f : 0.102f, chest = woman ? 0.124f : 0.126f;
                        clay.Rope(new Vector3[] { new(s * x, 1.365f, chest - 0.016f), new(s * x * 0.97f, 1.42f, woman ? 0.080f : 0.090f), new(s * x * 0.92f, 1.474f, 0.030f), new(s * x * 0.92f, 1.482f, -0.020f), new(s * x * 0.95f, 1.44f, -0.084f), new(s * x, 1.365f, woman ? -0.096f : -0.116f) }, _ => 0.020f, 8, _ => colour, Trunk, 0.4f);
                        Sleeve(clay, woman, right, 1.450f, 0.90f, 0f, 0f, (_, _) => skin, End.Open, false);
                    }
                    break;
                case Top.TShirt:
                    Torso(clay, woman, woman ? 0.93f : 0.885f, 1.488f, 0.015f, (r, _) => r == 20 ? dark : colour, End.Hem, true, 0.008f);
                    foreach (bool right in both)
                    {
                        Sleeve(clay, woman, right, 1.450f, 1.19f, 0.017f, 0f, (_, _) => colour, End.Hem, true);
                        Sleeve(clay, woman, right, 1.27f, 0.90f, 0f, 0f, (_, _) => skin, End.Open, false);
                    }
                    break;
                case Top.LongSleeve:
                    Torso(clay, woman, 0.90f, 1.494f, 0.011f, (r, _) => r == 20 ? dark : colour, End.Hem, true, 0.004f);
                    foreach (bool right in both) Sleeve(clay, woman, right, 1.450f, 0.905f, 0.009f, 0.033f, (_, _) => colour, End.Hem, true);
                    break;
                case Top.Hoodie:
                    Torso(clay, woman, 0.875f, 1.494f, 0.027f, (r, _) => r < 2 ? dark : colour, End.Hem, true, 0.004f, 0f, 0.014f);
                    Sleeves(0.022f, 0.037f, (r, _) => r > 15 ? dark : colour);
                    Hood();
                    Pouch();
                    foreach (float s in new[] { -1f, 1f }) clay.Rope(new Vector3[] { new(s * 0.032f, 1.475f, 0.088f), new(s * 0.036f, 1.42f, woman ? 0.128f : 0.136f), new(s * 0.038f, 1.35f, woman ? 0.166f : 0.158f) }, _ => 0.0028f, 5, _ => light, Trunk);
                    break;
                case Top.TrackJacket:
                    Torso(clay, woman, 0.895f, 1.494f, 0.019f, (r, a) => InFront(a, 0.11f) ? light : r < 2 ? dark : colour, End.Hem, true, 0.002f, 0f, 0.008f);
                    foreach (bool right in both) { float side = right ? 1f : -1f; Sleeve(clay, woman, right, 1.450f, 0.905f, 0.016f, 0.035f, (r, a) => r > 15 ? dark : Mathf.Sin(a) * side > 0.95f ? light : colour, End.Hem, true); }
                    Collar(0.058f, colour);
                    break;
                case Top.VarsityJacket:
                    Torso(clay, woman, 0.885f, 1.494f, 0.026f, (r, a) => r is 0 or 2 ? light : r == 1 ? dark : InFront(a, 0.11f) ? dark : colour, End.Hem, true, 0.002f, 0f, 0.012f);
                    Sleeves(0.022f, 0.038f, (r, _) => r is 16 or 18 ? dark : Color.Lerp(Bone_, colour, r > 15 ? 0.3f : 0.06f));
                    Collar(0.026f, dark);
                    for (int i = 0; i < 6; i++) { float y = 0.95f + i * 0.085f; clay.Ball(new Vector3(0f, y, Waist(woman, y, 0.033f).ahead + (woman ? 0.02f * Bump(y - 1.315f, 0.06f) : 0f)), new(0.008f, 0.008f, 0.005f), 5, 8, Bone_, Trunk); }
                    break;
                case Top.Puffer:
                    Color shell = colour;
                    shell.a = 0.38f;
                    Torso(clay, woman, 0.90f, 1.494f, 0.034f, (r, a) => InFront(a, 0.06f) ? dark : Clay.Tone(shell, r % 3 == 0 ? 0.82f : 1f), End.Hem, false, 0f, 0.022f, 0.02f, 40);
                    foreach (bool right in both) Sleeve(clay, woman, right, 1.450f, 0.91f, 0.026f, 0.038f, (_, _) => shell, End.Hem, false, 0.015f);
                    Collar(0.072f, shell, 0.018f);
                    break;
            }

            void Sleeves(float ease, float cuff, Func<int, float, Color> paint) { foreach (bool right in both) Sleeve(clay, woman, right, 1.450f, 0.905f, ease, cuff, paint, End.Hem, true); }

            // A hood lying on the shoulders behind the neck.
            void Hood()
            {
                float neck = woman ? 0.064f : 0.078f;
                var path = new List<Vector3>();
                for (int i = 0; i <= 14; i++)
                {
                    float a = Mathf.Lerp(-164f, 164f, i / 14f) * Mathf.Deg2Rad, back = Step(0.2f, 1f, Mathf.Cos(a));
                    path.Add(new Vector3(Mathf.Sin(a) * (neck + 0.014f + 0.012f * back), 1.492f - 0.022f * (1f - back) + 0.008f * back, -0.012f - Mathf.Cos(a) * (neck + 0.012f + 0.026f * back)));
                }
                clay.Rope(path, t => Mathf.Lerp(0.013f, 0.034f, Mathf.Sin(t * Mathf.PI)), 10, _ => colour, Trunk, 0.85f);
                clay.Ball(new Vector3(0f, 1.425f, woman ? -0.128f : -0.145f), new(0.098f, 0.072f, 0.032f), 10, 16, colour, Trunk);
            }

            void Pouch()
            {
                clay.Shell(6, 24, (r, c) =>
                {
                    bool inner = c >= 12;
                    int k = inner ? 23 - c : c;
                    float y = Mathf.Lerp(0.945f, 1.085f, r / 5f), half = Mathf.Lerp(0.115f, 0.075f, r / 5f), x = Mathf.Lerp(-half, half, k / 11f);
                    Ring at = Waist(woman, y, 0.034f);
                    float ahead = at.ahead + (woman ? 0.012f : 0.006f), z = ahead * Mathf.Sqrt(Mathf.Max(0.05f, 1f - x * x / (at.wide * at.wide)));
                    return (new Vector3(x, y, z + (inner ? -0.02f : 0.007f)), r is 0 or 5 || k is 0 or 11 ? dark : colour);
                }, Trunk, new Vector3(0f, 1.01f, 0.1f), true);
            }

            void Collar(float high, Color c, float thick = 0f)
            {
                float neck = woman ? 0.062f : 0.075f;
                Ring At(float y, float grow) => new(0f, y, -0.014f, neck + grow + thick, neck + grow + thick, neck + grow + thick);
                clay.Tube(new[] { At(1.468f, 0.020f), At(1.494f, 0.006f), At(1.494f + high, 0.004f), At(1.497f + high, -0.001f - thick * 0.5f), At(1.494f + high, -0.006f - thick), At(1.485f, -0.004f - thick) }, 22, (r, a) => r > 3 ? Clay.Tone(c, 0.6f) : InFront(a, 0.1f) ? dark : c, Trunk, End.Open, End.Open, c.a < 0.2f);
            }
        }

        // ---- Bottoms ----

        static readonly (float y, float r)[] legShape = { (0.93f, 0.086f), (0.86f, 0.086f), (0.78f, 0.081f), (0.70f, 0.074f), (0.60f, 0.063f), (0.53f, 0.057f), (0.48f, 0.055f), (0.41f, 0.057f), (0.34f, 0.055f), (0.26f, 0.046f), (0.18f, 0.038f), (0.12f, 0.035f), (0.07f, 0.037f) };

        static void LegTube(Clay clay, bool woman, bool right, float from, float to, Func<float, float> ease, Func<int, float, Color> paint, End end, bool woven)
        {
            Vector3[] joints = Measures(woman);
            Vector3 hip = joints[(int)(right ? Bone.ThighR : Bone.ThighL)], knee = joints[(int)(right ? Bone.ShinR : Bone.ShinL)], ankle = joints[(int)(right ? Bone.FootR : Bone.FootL)];
            int count = Mathf.Max(3, Mathf.RoundToInt((from - to) / 0.036f));
            var rings = new Ring[count + 1];
            for (int i = 0; i <= count; i++)
            {
                float y = Mathf.Lerp(from, to, (float)i / count), r = Look(legShape, y) * (woman ? Mathf.Lerp(0.90f, 1.04f, Step(0.5f, 0.85f, y)) : 1f) + ease(y);
                Vector3 at = y > knee.y ? Vector3.LerpUnclamped(knee, hip, (y - knee.y) / (hip.y - knee.y)) : Vector3.LerpUnclamped(ankle, knee, (y - ankle.y) / (knee.y - ankle.y));
                float calf = 0.012f * Bump(y - 0.37f, 0.10f), seat = 0.016f * Step(0.70f, 0.86f, y);
                // At the top the legs stay inside the hips, or they would stick out of a shirt.
                Ring hips = Waist(woman, Mathf.Max(y, 0.84f), ease(y) * 0.5f);
                float top = Step(0.80f, 0.88f, y);
                float Inside(float reach, float most) => Mathf.Lerp(reach, Mathf.Min(reach, most), top);
                rings[i] = new Ring(at, Inside(r, hips.wide - Mathf.Abs(at.x)), Inside(r * 0.98f, hips.ahead - 0.004f), Inside(r + calf + seat, hips.behind - 0.004f));
            }
            clay.Tube(rings, 16, paint, Leg(right), End.Open, end, woven);
        }

        static void BottomsOf(Clay clay, Bottoms style, Shoes shoes, bool woman, Color colour, Color skin)
        {
            Color dark = Clay.Tone(colour, 0.66f), worn = Color.Lerp(colour, new Color(0.62f, 0.66f, 0.70f, colour.a), 0.22f);
            float seat = style switch { Bottoms.Leggings => 0.004f, Bottoms.BaggyJeans or Bottoms.CargoPants => 0.018f, _ => 0.011f };
            // Hips and waistband.
            var rings = new List<Ring>();
            for (int i = 0; i <= 7; i++) { float y = Mathf.Lerp(1.02f, 0.845f, i / 7f); rings.Add(Waist(woman, y, i == 0 ? 0.002f : Mathf.Min(seat * Mathf.Min(1f, i / 2f + 0.3f), y > 0.87f ? 0.006f : 1f))); }
            Ring low = Waist(woman, 0.845f, 0f);
            rings.Add(new Ring(0f, 0.80f, 0f, low.wide * 0.72f, 0.060f, 0.080f));
            clay.Tube(rings, 30, (r, _) => r < 2 ? dark : colour, Trunk, End.Open, End.Closed, true);

            foreach (bool right in new[] { false, true })
            {
                float side = right ? 1f : -1f;
                bool Seam(float a) => Mathf.Abs(Mathf.Sin(a) * side) > 0.985f;
                switch (style)
                {
                    case Bottoms.Jeans:
                        LegTube(clay, woman, right, 0.93f, 0.055f, y => 0.010f + 0.019f * Step(0.55f, 0.15f, y) + Crease(y, 0.0035f), (r, a) => Seam(a) ? dark : r is > 3 and < 10 && Mathf.Cos(a) > 0.4f ? worn : colour, End.Hem, true);
                        break;
                    case Bottoms.BaggyJeans:
                        LegTube(clay, woman, right, 0.93f, 0.030f, y => 0.018f + 0.040f * Step(0.72f, 0.12f, y) + Crease(y, 0.007f), (r, a) => Seam(a) ? dark : r is > 3 and < 11 && Mathf.Cos(a) > 0.3f ? worn : colour, End.Hem, true);
                        break;
                    case Bottoms.CargoPants:
                        LegTube(clay, woman, right, 0.93f, 0.050f, y => 0.017f + 0.026f * Step(0.70f, 0.20f, y) + Crease(y, 0.006f), (_, a) => Seam(a) ? dark : colour, End.Hem, true);
                        float x = Measures(woman)[(int)Bone.ThighR].x * side;
                        clay.Ball(new Vector3(x + side * 0.094f, 0.605f, 0f), new(0.022f, 0.082f, 0.066f), 9, 14, Clay.Tone(colour, 0.9f), Leg(right));
                        clay.Ball(new Vector3(x + side * 0.100f, 0.662f, 0f), new(0.022f, 0.022f, 0.070f), 7, 14, dark, Leg(right));
                        break;
                    case Bottoms.Joggers:
                        LegTube(clay, woman, right, 0.93f, 0.105f, y => y < 0.15f ? 0.008f : 0.014f + 0.018f * Step(0.60f, 0.25f, y) + Crease(y, 0.005f), (r, a) => r > 21 ? dark : Mathf.Sin(a) * side > 0.95f ? Color.Lerp(colour, Bone_, 0.6f) : colour, End.Hem, true);
                        break;
                    case Bottoms.Shorts:
                        LegTube(clay, woman, right, 0.93f, woman ? 0.66f : 0.49f, y => 0.016f + 0.022f * Step(0.85f, 0.50f, y), (_, a) => Mathf.Sin(a) * side > 0.95f ? Color.Lerp(colour, Bone_, 0.6f) : colour, End.Hem, true);
                        LegTube(clay, woman, right, 0.78f, 0.06f, _ => 0f, (_, _) => skin, End.Open, false);
                        break;
                    default:
                        LegTube(clay, woman, right, 0.93f, 0.085f, _ => 0.003f, (_, _) => colour, End.Hem, true);
                        break;
                }
                if (style is Bottoms.Joggers or Bottoms.Leggings) LegTube(clay, woman, right, 0.16f, 0.05f, _ => 0.002f, (_, _) => shoes == Shoes.Slides ? Bone_ : skin, End.Open, false);
            }

            static float Crease(float y, float much) => much * Mathf.Sin(y * 62f) * Step(0.42f, 0.10f, y);
        }

        // ---- Shoes ----

        static void Shoe(Clay clay, Shoes style, bool woman, bool right, Color colour, Color skin)
        {
            Vector3 ankle = Measures(woman)[(int)(right ? Bone.FootR : Bone.FootL)];
            float size = woman ? 0.92f : 1f, side = right ? 1f : -1f;
            Bone foot = right ? Bone.FootR : Bone.FootL;
            BoneWeight Follow(Vector3 p) => p.y > 0.085f ? Leg(right)(p) : On(foot);
            Color dark = Clay.Tone(colour, 0.6f), sole = style == Shoes.WorkBoots ? new Color(0.10f, 0.075f, 0.055f, 0.2f) : style == Shoes.Slides ? dark : Rubber;

            // Slices from heel to toe. Feet point a little outwards.
            Ring Slice(float z, float wide, float low, float high, float over = 0f)
            {
                float turn = side * 0.10f * (z + 0.02f);
                return new Ring(new Vector3(ankle.x + turn + side * 0.004f, (low + high) / 2f, ankle.z + z * size), wide * size, (high - low) / 2f, (high - low) / 2f) { front = Vector3.up };
            }
            bool bare = style == Shoes.Slides, thick = style == Shoes.Runners;
            float floor = thick ? 0.036f : style == Shoes.WorkBoots ? 0.030f : 0.024f;
            float[] along = { -0.072f, -0.058f, -0.020f, 0.030f, 0.080f, 0.125f, 0.160f, 0.182f };
            float[] wide = { 0.022f, 0.036f, 0.039f, 0.040f, 0.047f, 0.046f, 0.036f, 0.016f };
            float[] high = bare ? new[] { 0.055f, 0.078f, 0.094f, 0.086f, 0.066f, 0.052f, 0.046f, 0.040f } : new[] { 0.078f, 0.094f, 0.104f, 0.100f, 0.080f, 0.066f, 0.058f, 0.044f };

            // The sole: flat below.
            clay.Tube(Enumerable.Range(0, 8).Select(i => Slice(along[i] * 1.06f, wide[i] * 1.10f + 0.003f, 0f, floor + (thick && i < 3 ? 0.010f : 0f))).ToArray(), 14, (_, _) => sole, Follow, End.Closed, End.Closed, false,
                p => new Vector3(p.x, p.y < floor * 0.45f ? 0f : p.y, p.z));
            Color upper = bare ? Bone_ : colour;
            if (bare) upper = Color.Lerp(Bone_, colour, 0.08f); // socks
            clay.Tube(Enumerable.Range(0, 8).Select(i => Slice(along[i], wide[i], 0.002f, high[i] + floor - 0.024f)).ToArray(), 16, (r, a) => !bare && style != Shoes.WorkBoots && r is 2 or 3 && Mathf.Abs(Mathf.Sin(a)) > 0.75f && Mathf.Cos(a) < 0.2f ? Color.Lerp(colour, Rubber, 0.6f) : r > 5 && style == Shoes.HighTops ? Rubber : upper, Follow, End.Closed, End.Closed, !bare && style != Shoes.WorkBoots);

            if (bare)
                clay.Rope(new[] { -1f, -0.75f, -0.3f, 0.3f, 0.75f, 1f }.Select(t => new Vector3(ankle.x + side * 0.016f + t * 0.053f * size, 0.022f + 0.056f * Mathf.Sqrt(1f - t * t * 0.96f), ankle.z + 0.098f * size)).ToArray(), _ => 0.030f * size, 8, _ => colour, Follow, 0.16f, true);
            else
            {
                float collar = style switch { Shoes.HighTops => 0.165f, Shoes.WorkBoots => 0.205f, _ => 0.108f };
                int steps = collar > 0.12f ? 4 : 2;
                clay.Tube(Enumerable.Range(0, steps + 1).Select(i => { float t = (float)i / steps, r = Mathf.Lerp(0.043f, 0.046f, t) * size; return new Ring(new Vector3(ankle.x, Mathf.Lerp(0.062f, collar, t), ankle.z + Mathf.Lerp(0.004f, -0.002f, t)), r * 0.92f, r * 1.12f, r * 1.05f); }).ToArray(), 16, (r, _) => r == steps ? dark : colour, Follow, End.Open, End.Hem, style != Shoes.WorkBoots);
                Color lace = style == Shoes.WorkBoots ? new Color(0.45f, 0.33f, 0.16f, 0.1f) : Bone_;
                for (int i = 0; i < 4; i++)
                {
                    float z = Mathf.Lerp(0.050f, 0.100f, i / 3f), y = Mathf.Lerp(0.098f, 0.077f, i / 3f) + floor - 0.024f;
                    clay.Rope(new[] { -1f, -0.4f, 0.4f, 1f }.Select(t => new Vector3(ankle.x + side * 0.10f * z + side * 0.004f + t * 0.024f * size, y - 0.011f * t * t, ankle.z + z * size)).ToArray(), _ => 0.0034f, 5, _ => lace, Follow);
                }
            }
        }
    }
}
