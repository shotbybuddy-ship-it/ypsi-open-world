using System;
using UnityEngine;

namespace LilYpsi.Combat
{
    /// <summary>The rules of the pistol, without anything 3D: one shot for each press, a magazine, and reloading from the spare rounds.</summary>
    public class Pistol
    {
        public const int Magazine = 12, StartSpare = 48, MostSpare = 96;
        /// <summary>Seconds between two shots, and for a new magazine.</summary>
        public const float Every = 0.22f, ReloadTime = 1.5f;

        float ready, reload;

        public int Loaded { get; private set; } = Magazine;
        public int Spare { get; private set; } = StartSpare;
        public bool Reloading => reload > 0f;
        /// <summary>0 to 1.</summary>
        public float ReloadPart => Reloading ? 1f - reload / ReloadTime : 0f;
        public event Action Changed;

        public void Tick(float dt)
        {
            ready -= dt;
            if (!Reloading) return;
            reload -= dt;
            if (reload > 0f) return;
            reload = 0f;
            int take = Mathf.Min(Magazine - Loaded, Spare);
            (Loaded, Spare) = (Loaded + take, Spare - take);
            Changed?.Invoke();
        }

        /// <summary>True when a bullet leaves.</summary>
        public bool TryFire()
        {
            if (Reloading || ready > 0f || Loaded <= 0) return false;
            Loaded--;
            ready = Every;
            Changed?.Invoke();
            return true;
        }

        /// <summary>False when there is nothing to do or nothing left.</summary>
        public bool Reload()
        {
            if (Reloading || Loaded >= Magazine || Spare <= 0) return false;
            reload = ReloadTime;
            Changed?.Invoke();
            return true;
        }

        /// <summary>Put away in the middle of it: the old magazine stays in.</summary>
        public void StopReload()
        {
            if (!Reloading) return;
            reload = 0f;
            Changed?.Invoke();
        }

        public void Add(int rounds)
        {
            Spare = Mathf.Clamp(Spare + rounds, 0, MostSpare);
            Changed?.Invoke();
        }

        /// <summary>A full magazine, and at least what everybody starts with.</summary>
        public void Refill()
        {
            (Loaded, Spare, reload) = (Magazine, Mathf.Max(Spare, StartSpare), 0f);
            Changed?.Invoke();
        }
    }
}
