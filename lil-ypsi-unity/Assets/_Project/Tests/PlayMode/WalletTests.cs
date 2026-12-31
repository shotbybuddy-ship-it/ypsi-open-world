using LilYpsi.Core;
using NUnit.Framework;
using UnityEngine;

namespace LilYpsi.Tests
{
    /// <summary>Checks that cash is still there on the next visit.</summary>
    public class WalletTests
    {
        const string Key = "LilYpsi.Test.Cash"; // never the real one

        [SetUp, TearDown]
        public void Clean() => PlayerPrefs.DeleteKey(Key);

        // Opening the wallet again is what a page refresh does.
        static Wallet Visit(IWalletStore store)
        {
            Wallet.Store = store;
            return new GameObject("Wallet").AddComponent<Wallet>();
        }

        [Test]
        public void EarnedAndSpentCashSurvivesARefresh()
        {
            Wallet first = Visit(new LocalWalletStore(Key));
            Assert.AreEqual(100, first.Cash);
            Assert.IsFalse(first.Returning);
            first.Earn(44);
            Assert.IsTrue(first.TryPay(5));
            Object.DestroyImmediate(first.gameObject);

            Wallet second = Visit(new LocalWalletStore(Key));
            Assert.AreEqual(139, second.Cash);
            Assert.IsTrue(second.Returning);
            Assert.IsTrue(second.TryPay(139));
            Object.DestroyImmediate(second.gameObject);

            Wallet broke = Visit(new LocalWalletStore(Key));
            Assert.AreEqual(0, broke.Cash, "broke is not the same as new");
            Object.DestroyImmediate(broke.gameObject);
        }

        [Test]
        public void NonsenseSavingsStartOver()
        {
            PlayerPrefs.SetInt(Key, -50);
            Wallet wallet = Visit(new LocalWalletStore(Key));
            Assert.AreEqual(100, wallet.Cash);
            wallet.Earn(int.MaxValue);
            Assert.AreEqual(int.MaxValue, wallet.Cash);
            Object.DestroyImmediate(wallet.gameObject);
        }

        [Test]
        public void ARefusedPaymentSavesNothing()
        {
            var store = new MemoryWalletStore();
            Wallet wallet = Visit(store);
            Assert.IsFalse(wallet.TryPay(101));
            wallet.Earn(-20);
            Assert.IsFalse(store.TryLoad(out _));
            Assert.AreEqual(100, wallet.Cash);
            Object.DestroyImmediate(wallet.gameObject);
        }
    }
}
