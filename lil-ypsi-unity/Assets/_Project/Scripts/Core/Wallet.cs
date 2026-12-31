using System;
using UnityEngine;

namespace LilYpsi.Core
{
    /// <summary>
    /// The player's cash, in whole dollars. Everything that costs or pays money goes through here. Every
    /// change is saved at once in <see cref="Store"/>, which the server can take over later.
    /// </summary>
    public class Wallet : MonoBehaviour
    {
        [SerializeField] int startingCash = 100;

        /// <summary>Where cash is kept. Set it before the scene opens.</summary>
        public static IWalletStore Store { get; set; } = new LocalWalletStore();

        public int Cash { get; private set; }
        /// <summary>True when the cash comes from an earlier visit.</summary>
        public bool Returning { get; private set; }
        /// <summary>Called with how much was added, or taken away when negative.</summary>
        public event Action<int> Changed;

        // The editor keeps old values around between plays.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Begin() => Store = new LocalWalletStore();

        void Awake()
        {
            Returning = Store.TryLoad(out int saved);
            Cash = Returning ? saved : startingCash;
        }

        public bool CanPay(int price) => price >= 0 && Cash >= price;

        /// <summary>Pays, or does nothing and returns false when there is not enough.</summary>
        public bool TryPay(int price)
        {
            if (!CanPay(price)) return false;
            if (price > 0) Change(-price);
            return true;
        }

        public void Earn(int amount)
        {
            if (amount > 0) Change(amount);
        }

        void Change(int amount)
        {
            Cash = (int)Math.Min((long)Cash + amount, int.MaxValue);
            Store.Save(Cash);
            Changed?.Invoke(amount);
        }
    }
}
