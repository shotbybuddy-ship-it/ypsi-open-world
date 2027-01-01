using System;
using UnityEngine;

namespace LilYpsi.Combat
{
    /// <summary>How much somebody can take, without anything 3D. The player, officers and SWAT all have one.</summary>
    public class Health
    {
        public const float Usual = 100f;

        public Health(float most = Usual) => Level = Most = Mathf.Max(1f, most);

        public float Most { get; }
        public float Level { get; private set; }
        /// <summary>0 to 1.</summary>
        public float Part => Level / Most;
        public bool Down => Level <= 0f;
        /// <summary>How much was added, or taken away when negative.</summary>
        public event Action<float> Changed;
        /// <summary>The last bit is gone. Once, until Refill.</summary>
        public event Action WentDown;

        /// <summary>Returns how much it really took. Nothing from somebody who is down already.</summary>
        public float Damage(float amount)
        {
            if (Down || !(amount > 0f)) return 0f;
            float before = Level;
            Level = Mathf.Max(0f, Level - amount);
            Changed?.Invoke(Level - before);
            if (Down) WentDown?.Invoke();
            return before - Level;
        }

        /// <summary>Returns how much it really gave. Does not wake up somebody who is down: that is what Refill is for.</summary>
        public float Heal(float amount)
        {
            if (Down || !(amount > 0f)) return 0f;
            float before = Level;
            Level = Mathf.Min(Most, Level + amount);
            if (Level > before) Changed?.Invoke(Level - before);
            return Level - before;
        }

        public void Refill()
        {
            float before = Level;
            Level = Most;
            if (Level > before) Changed?.Invoke(Level - before);
        }
    }
}
