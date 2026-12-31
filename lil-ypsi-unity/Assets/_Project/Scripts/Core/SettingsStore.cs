using System.Collections.Generic;
using UnityEngine;

namespace LilYpsi.Core
{
    /// <summary>Where the choices from the Settings menu are kept between visits.</summary>
    public interface ISettingsStore
    {
        /// <summary>False when nothing was saved.</summary>
        bool TryLoad(string key, out int value);
        void Save(string key, int value);
    }

    /// <summary>Saves in the same place as the cash (LocalWalletStore): this browser or computer.</summary>
    public class LocalSettingsStore : ISettingsStore
    {
        readonly string prefix;

        public LocalSettingsStore(string prefix = "LilYpsi.") => this.prefix = prefix;

        public bool TryLoad(string key, out int value)
        {
            value = PlayerPrefs.GetInt(prefix + key, 0);
            return PlayerPrefs.HasKey(prefix + key);
        }

        public void Save(string key, int value)
        {
            PlayerPrefs.SetInt(prefix + key, value);
            PlayerPrefs.Save(); // now, because a closing browser tab gives no warning
        }
    }

    /// <summary>Remembers only until the game closes. Used by the tests, so they never touch real choices.</summary>
    public class MemorySettingsStore : ISettingsStore
    {
        readonly Dictionary<string, int> saved = new();

        public bool TryLoad(string key, out int value) => saved.TryGetValue(key, out value);
        public void Save(string key, int value) => saved[key] = value;
    }
}
