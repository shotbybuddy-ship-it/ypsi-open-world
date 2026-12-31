using System;
using UnityEngine;

namespace LilYpsi.Crime
{
    /// <summary>What the game remembers about the player's trouble with the law, beside the cash.</summary>
    [Serializable]
    public class CrimeRecord
    {
        public int stars, hotGoods, custody, bail;
        public float left, battery, lastCall, nextPing;
        /// <summary>The monitor was cut off, and it told the police about the breakout.</summary>
        public bool cut, alerted;
        public float[] waits = Array.Empty<float>();

        /// <summary>Nonsense in the browser's storage must not lock anybody up forever.</summary>
        internal CrimeRecord Tidy()
        {
            stars = Mathf.Clamp(stars, 0, WantedLevel.Most);
            hotGoods = Mathf.Clamp(hotGoods, 0, 100000);
            custody = Enum.IsDefined(typeof(Custody), custody) ? custody : 0;
            left = Sane(left, JailSentence.Longest);
            battery = Sane(battery, JailSentence.BatteryTime);
            lastCall = Sane(lastCall, JailSentence.FinalPing);
            nextPing = Sane(nextPing, JailSentence.PingEvery);
            bail = Mathf.Clamp(bail, 0, JailSentence.HighestBail);
            if (custody == (int)Custody.Free) (left, battery, lastCall, nextPing, bail, cut, alerted) = (0f, 0f, 0f, 0f, 0, false, false);
            else if (bail == 0) bail = JailSentence.BailFor(1);
            return this;
        }

        static float Sane(float value, float most) => float.IsNaN(value) ? 0f : Mathf.Clamp(value, 0f, most);
    }

    /// <summary>Where that is kept between visits. In multiplayer the server gets one of its own, like IWalletStore.</summary>
    public interface ICrimeStore
    {
        CrimeRecord Load();
        void Save(CrimeRecord record);
    }

    public class LocalCrimeStore : ICrimeStore
    {
        readonly string key;
        public LocalCrimeStore(string key = "LilYpsi.Crime") => this.key = key;

        public CrimeRecord Load() => Read(PlayerPrefs.GetString(key, ""));

        public static CrimeRecord Read(string saved)
        {
            try { return (string.IsNullOrEmpty(saved) ? null : JsonUtility.FromJson<CrimeRecord>(saved))?.Tidy() ?? new CrimeRecord(); }
            catch (ArgumentException) { return new CrimeRecord(); }
        }

        public void Save(CrimeRecord record)
        {
            PlayerPrefs.SetString(key, JsonUtility.ToJson(record));
            PlayerPrefs.Save();
        }
    }

    /// <summary>Remembers only until the game closes. For the tests.</summary>
    public class MemoryCrimeStore : ICrimeStore
    {
        string saved;
        public MemoryCrimeStore(CrimeRecord record = null) { if (record != null) Save(record); }
        public CrimeRecord Load() => LocalCrimeStore.Read(saved);
        public void Save(CrimeRecord record) => saved = JsonUtility.ToJson(record);
    }
}
