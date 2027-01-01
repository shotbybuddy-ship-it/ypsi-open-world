using System;
using LilYpsi.Core;
using UnityEngine;

namespace LilYpsi.Town
{
    /// <summary>What the game remembers about gas, gas cans and energy, beside the cash. A new player starts full.</summary>
    [Serializable]
    public class SuppliesRecord
    {
        public float fuel = FuelTank.Full, energy = Energy.Full, boostLeft, boostSpeed = 1f, boostRest = 1f;
        public int cans;

        /// <summary>Nonsense in the browser's storage must not break the car or the legs.</summary>
        internal SuppliesRecord Tidy()
        {
            fuel = Sane(fuel, 0f, FuelTank.Full, FuelTank.Full);
            energy = Sane(energy, 0f, Energy.Full, Energy.Full);
            boostLeft = Sane(boostLeft, 0f, 600f, 0f);
            boostSpeed = Sane(boostSpeed, 1f, 1.5f, 1f);
            boostRest = Sane(boostRest, 1f, 5f, 1f);
            cans = Mathf.Clamp(cans, 0, Supplies.MostCans);
            return this;
        }

        static float Sane(float value, float least, float most, float otherwise) => float.IsNaN(value) ? otherwise : Mathf.Clamp(value, least, most);
    }

    /// <summary>Where that is kept between visits. In multiplayer the server gets one of its own, like IWalletStore.</summary>
    public interface ISuppliesStore
    {
        SuppliesRecord Load();
        void Save(SuppliesRecord record);
    }

    public class LocalSuppliesStore : ISuppliesStore
    {
        readonly string key;
        public LocalSuppliesStore(string key = "LilYpsi.Supplies") => this.key = key;

        public SuppliesRecord Load() => Read(PlayerPrefs.GetString(key, ""));

        public static SuppliesRecord Read(string saved)
        {
            try { return (string.IsNullOrEmpty(saved) ? null : JsonUtility.FromJson<SuppliesRecord>(saved))?.Tidy() ?? new SuppliesRecord(); }
            catch (ArgumentException) { return new SuppliesRecord(); }
        }

        public void Save(SuppliesRecord record)
        {
            PlayerPrefs.SetString(key, JsonUtility.ToJson(record));
            PlayerPrefs.Save();
        }
    }

    /// <summary>Remembers only until the game closes. For the tests.</summary>
    public class MemorySuppliesStore : ISuppliesStore
    {
        string saved;
        public MemorySuppliesStore(SuppliesRecord record = null) { if (record != null) Save(record); }
        public SuppliesRecord Load() => LocalSuppliesStore.Read(saved);
        public void Save(SuppliesRecord record) => saved = JsonUtility.ToJson(record);
    }

    /// <summary>The player's gas, gas cans and energy. Saves them every few seconds, and at once after buying something.</summary>
    [DefaultExecutionOrder(-50)]
    public class Supplies : MonoBehaviour
    {
        public const int MostCans = 3;
        const float SaveEvery = 5f;

        public static ISuppliesStore Store { get; set; } = new LocalSuppliesStore();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Begin() => Store = new LocalSuppliesStore();

        ISuppliesStore store;
        float saveAt;
        string saved;

        public FuelTank Tank { get; private set; }
        public Energy Energy { get; private set; }
        public int Cans { get; private set; }

        void Awake()
        {
            store = Store; // this one until the end, also when a test already brings the next
            SuppliesRecord r = store.Load();
            (Tank, Energy, Cans) = (new FuelTank(r.fuel), new Energy(r.energy, r.boostLeft, r.boostSpeed, r.boostRest), r.cans);
            saved = JsonUtility.ToJson(Now);
        }

        SuppliesRecord Now => new() { fuel = Tank.Level, energy = Energy.Level, boostLeft = Energy.BoostLeft, boostSpeed = Energy.BoostSpeed, boostRest = Energy.BoostRest, cans = Cans };

        /// <summary>One more in the trunk. False when it is full.</summary>
        public bool AddCan()
        {
            if (Cans >= MostCans) return false;
            Cans++;
            Save();
            return true;
        }

        public bool TakeCan()
        {
            if (Cans <= 0) return false;
            Cans--;
            Save();
            return true;
        }

        public void Save()
        {
            saveAt = Time.unscaledTime + SaveEvery;
            string now = JsonUtility.ToJson(Now);
            if (now == saved) return;
            saved = now;
            store.Save(Now);
        }

        void Update() { if (Time.unscaledTime >= saveAt) Save(); }
        void OnApplicationPause(bool paused) { if (paused && store != null) Save(); }
        void OnApplicationFocus(bool focus) { if (!focus && store != null) Save(); }
        void OnDisable() { if (store != null) Save(); }
    }
}
