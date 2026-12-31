using UnityEngine;

namespace LilYpsi.EditorTools
{
    /// <summary>Soft cloudy noise that repeats without a seam, for painting textures.</summary>
    static class Noise
    {
        /// <param name="x">0 to 1 across the picture.</param>
        /// <param name="y">0 to 1 up the picture.</param>
        /// <param name="blobs">How many blobs across the picture in the largest layer.</param>
        /// <param name="layers">Each layer is twice as fine and half as strong.</param>
        /// <returns>About 0 to 1, with 0.5 in the middle.</returns>
        public static float Tiling(float x, float y, int blobs, int layers, int seed)
        {
            float sum = 0f, strength = 0.5f, total = 0f;
            for (int i = 0; i < layers; i++, blobs *= 2, strength /= 2f)
            {
                sum += Layer(x * blobs, y * blobs, blobs, seed + i * 17) * strength;
                total += strength;
            }
            return sum / total;
        }

        static float Layer(float x, float y, int size, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float u = Mathf.SmoothStep(0f, 1f, x - x0), v = Mathf.SmoothStep(0f, 1f, y - y0);
            float At(int i, int j) => Random(Wrap(i, size), Wrap(j, size), seed);
            return Mathf.Lerp(Mathf.Lerp(At(x0, y0), At(x0 + 1, y0), u), Mathf.Lerp(At(x0, y0 + 1), At(x0 + 1, y0 + 1), u), v);
        }

        static int Wrap(int i, int size) => (i % size + size) % size;

        /// <summary>The same numbers in always give the same 0 to 1 out.</summary>
        public static float Random(int a, int b, int seed)
        {
            unchecked
            {
                uint h = (uint)(seed * 73856093 ^ a * 19349663 ^ b * 83492791);
                h = (h ^ h >> 13) * 1274126177;
                h ^= h >> 16;
                return (h & 0xffff) / 65535f;
            }
        }
    }
}
