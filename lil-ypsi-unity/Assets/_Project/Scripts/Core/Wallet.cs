using System;
using UnityEngine;

namespace LilYpsi.Core
{
    /// <summary>
    /// The player's cash, in whole dollars. Everything that costs or pays money goes through here, so the
    /// server can take over later. It is not saved: every visit starts with the starting cash.
    /// </summary>
    public class Wallet : MonoBehaviour
    {
        [SerializeField] int startingCash = 100;

        public int Cash { get; private set; }
        /// <summary>Called with how much was added, or taken away when negative.</summary>
        public event Action<int> Changed;

        void Awake() => Cash = startingCash;

        public bool CanPay(int price) => price >= 0 && Cash >= price;

        /// <summary>Pays, or does nothing and returns false when there is not enough.</summary>
        public bool TryPay(int price)
        {
            if (!CanPay(price)) return false;
            Cash -= price;
            if (price > 0) Changed?.Invoke(-price);
            return true;
        }

        public void Earn(int amount)
        {
            if (amount <= 0) return;
            Cash += amount;
            Changed?.Invoke(amount);
        }
    }
}
