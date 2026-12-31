using UnityEngine;

namespace LilYpsi.Core
{
    /// <summary>
    /// Where the wallet keeps the player's cash between visits. Now that is this browser or computer. For
    /// multiplayer, make one that asks the server and put it in Wallet.Store; nothing else has to change.
    /// </summary>
    public interface IWalletStore
    {
        /// <summary>False when nothing (or nonsense) was saved.</summary>
        bool TryLoad(out int cash);
        void Save(int cash);
    }

    /// <summary>Saves with Unity's PlayerPrefs. In the web version that is the browser's own storage for this site.</summary>
    public class LocalWalletStore : IWalletStore
    {
        readonly string key;

        public LocalWalletStore(string key = "LilYpsi.Cash") => this.key = key;

        public bool TryLoad(out int cash)
        {
            cash = PlayerPrefs.GetInt(key, -1);
            return cash >= 0;
        }

        public void Save(int cash)
        {
            PlayerPrefs.SetInt(key, cash);
            PlayerPrefs.Save(); // now, because a closing browser tab gives no warning
        }
    }

    /// <summary>Remembers only until the game closes. Used by the tests, so they never touch real savings.</summary>
    public class MemoryWalletStore : IWalletStore
    {
        int? saved;

        public MemoryWalletStore(int? saved = null) => this.saved = saved;

        public bool TryLoad(out int cash)
        {
            cash = saved ?? 0;
            return saved is >= 0;
        }

        public void Save(int cash) => saved = cash;
    }
}
