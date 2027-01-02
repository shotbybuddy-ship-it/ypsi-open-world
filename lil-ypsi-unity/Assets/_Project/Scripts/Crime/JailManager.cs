using System;
using System.Collections;
using LilYpsi.Core;
using LilYpsi.MapData;
using LilYpsi.Player;
using LilYpsi.Streaming;
using LilYpsi.Vehicles;
using LilYpsi.Wayfinding;
using UnityEngine;

namespace LilYpsi.Crime
{
    /// <summary>
    /// The YPD yard in the game: the arrest, doing time, bail, the way over the back fence, and the ankle
    /// monitor with the place that cuts it off. The rules are in JailSentence. It also saves all trouble with
    /// the law, so closing or reloading the page does not get anybody out.
    /// </summary>
    public class JailManager : MonoBehaviour, Controls.IHandsOff, IJail
    {
        [SerializeField] CrimeSpots city;
        [SerializeField] ChunkStreamer streamer;
        [SerializeField] GetInAndOut player;
        [SerializeField] CarController car;
        [SerializeField] Wallet wallet;
        [SerializeField] Gps gps;
        [SerializeField] WantedManager wanted;
        [SerializeField] PoliceDispatch dispatch;
        [SerializeField] CrimeManager crime;
        [Tooltip("What the police ask for towing the car, if the player has it.")]
        [SerializeField] int bookingFee = 25;

        /// <summary>Half the size of the lot, and how deep the building in front is.</summary>
        public const float HalfWide = 12f, HalfDeep = 11f, Building = 6.5f;
        /// <summary>Where the back fence is low, in metres right of the middle.</summary>
        public const float WayOut = 8f;
        /// <summary>No patrol comes closer than this to the way out before the monitor calls, in metres.</summary>
        public const float Standoff = 90f;
        const float OverlayFor = 3.4f, SaveEvery = 3f, Outside = 0.35f;

        GetInAndOut.Offer bail, cut;
        bool moved;
        float saveAt;
        Vector3 cutAt;

        /// <summary>Where trouble is kept between visits. For multiplayer, put a server one here.</summary>
        public static ICrimeStore Store { get; set; } = new LocalCrimeStore();

        public JailSentence Sentence { get; } = new();
        public Custody State => Sentence.State;
        /// <summary>Between the arrest and the yard.</summary>
        public bool Arriving { get; private set; }
        public CrimeSpots City => city;
        public int CutPrice => JailSentence.CutPrice;
        /// <summary>The last place the monitor told the police, and when.</summary>
        public Vector3 PingSpot { get; private set; }
        public float PingTime { get; private set; } = -100f;
        public event Action<string, bool> Said;
        /// <summary>Stars, the worth of the goods that were taken, the fee, and the seconds in jail.</summary>
        public event Action<int, int, int, int> Busted;
        /// <summary>The player is over the fence, with a head start.</summary>
        public event Action BrokeOut;
        /// <summary>The first ping: now the police know.</summary>
        public event Action Alerted;

        Quaternion Turn => Quaternion.Euler(0f, city.jail.facing, 0f);
        /// <summary>From metres in the lot (right, up, to the street) to the world.</summary>
        public Vector3 InLot(float right, float up, float toStreet) => city.jail.middle + Turn * new Vector3(right, up, toStreet);
        public Vector3 YardSpot => InLot(-2f, 0.05f, -3f);
        public Vector3 FrontSpot => InLot(0f, 0f, HalfDeep + 1.6f);

        /// <summary>Behind the low part of the back fence.</summary>
        public Vector3 WayOutSpot => InLot(WayOut, 0f, -HalfDeep);
        /// <summary>Patrols stay away from the way out, or a breakout would be over before it began.</summary>
        public bool KeepsPatrolsAway => State == Custody.Jailed || Sentence.FreshBreakout;

        public bool InYard(Vector3 spot)
        {
            Vector3 p = Quaternion.Inverse(Turn) * (spot - city.jail.middle);
            return Mathf.Abs(p.x) < HalfWide + Outside && p.z > -HalfDeep - Outside && p.z < HalfDeep + Outside;
        }

        void Awake()
        {
            bail = new GetInAndOut.Offer { word = "Bail", order = 3 };
            cut = new GetInAndOut.Offer { word = "Cut", order = 3 };
            Sentence.Pinged += Ping;
            Sentence.Served += () => { LetGo(); Said?.Invoke("You did your time. Stay out of trouble!", true); };
            Sentence.MonitorGone += wasCut =>
            {
                wanted.Level.KeepAtLeast(0);
                Said?.Invoke(wasCut ? "The ankle monitor is dead. You are free!" : "The monitor's battery is empty. Lie low now!", true);
            };
            Sentence.Changed += () => saveAt = 0f;
        }

        void Start()
        {
            CrimeRecord record = Store.Load();
            crime.Heist.Restore(record.hotGoods, record.waits);
            Sentence.Restore(record);
            if (State == Custody.OnTheRun && Sentence.Alerted) wanted.Level.KeepAtLeast(2);
            if (State != Custody.Jailed) wanted.Level.Restore(record.stars);
            crime.Heist.Changed += () => saveAt = 0f;
            wanted.Changed += () => saveAt = 0f;
        }

        void Save()
        {
            var record = new CrimeRecord { stars = wanted.Stars, hotGoods = crime.HotGoods, waits = crime.Heist.Waits() };
            Sentence.Save(record);
            Store.Save(record);
        }

        void OnApplicationPause(bool away) { if (away && Time.timeSinceLevelLoad > 1f) Save(); }

        // ---- Into jail ----

        public void Arrest(int stars)
        {
            if (Arriving || State == Custody.Jailed) return;
            int goods = crime.Confiscate(), fee = wallet.TryPay(bookingFee) ? bookingFee : 0;
            Sentence.Book(stars);
            wanted.Level.KeepAtLeast(0);
            wanted.Clear();
            Arriving = true;
            Save(); // reloading the page now does not help
            Busted?.Invoke(stars, goods, fee, Mathf.RoundToInt(Sentence.Left));
            StartCoroutine(TakeIn());
        }

        IEnumerator TakeIn()
        {
            Controls.SetMenu(this, true); // hands off
            yield return new WaitForSeconds(OverlayFor);
            Controls.SetMenu(this, false);
            MoveIn();
        }

        void OnDisable() => Controls.SetMenu(this, false);

        void MoveIn()
        {
            dispatch.StandDown();
            Place(YardSpot, city.jail.facing + 180f);
            (Arriving, moved) = (false, true);
        }

        // The car goes to the curb in front, the player on foot to a spot.
        void Place(Vector3 feet, float facing)
        {
            CrimeSpots.Yard yard = city.jail;
            player.WalkFrom(feet, facing);
            streamer.JumpOnFoot(new MapManifest.Spot { name = "YPD", x = yard.car.x, y = yard.car.y, z = yard.car.z, facing = yard.carFacing }, feet, facing);
        }

        /// <summary>Knocked out in jail: back to the same yard.</summary>
        public void BackToYard()
        {
            dispatch.StandDown();
            Place(YardSpot, city.jail.facing + 180f);
        }

        // ---- Out again ----

        void LetGo()
        {
            wanted.Level.KeepAtLeast(0);
            wanted.Clear();
            Vector3 way = city.jail.car - FrontSpot;
            Place(FrontSpot, Quaternion.LookRotation(new Vector3(way.x, 0f, way.z)).eulerAngles.y);
        }

        /// <summary>Staff lets the player go: out of jail, or the ankle monitor off. False when there is nothing to forgive.</summary>
        public bool Pardon()
        {
            if (Arriving || State == Custody.Free) return false;
            bool jailed = State == Custody.Jailed;
            Sentence.Release();
            if (jailed) LetGo();
            else
            {
                wanted.Level.KeepAtLeast(0);
                wanted.Clear();
            }
            return true;
        }

        public bool PayBail()
        {
            if (State != Custody.Jailed || Arriving || !wallet.TryPay(Sentence.Bail)) return false;
            Sentence.Release();
            LetGo();
            Said?.Invoke("Bail paid. Your car is at the curb.", true);
            return true;
        }

        /// <summary>The cut-off place the player is at, or -1.</summary>
        public int AtCutOff { get; private set; } = -1;

        public bool CutMonitor()
        {
            if (AtCutOff < 0 || State != Custody.OnTheRun || Sentence.Cut || !wallet.TryPay(CutPrice)) return false;
            cutAt = city.cutOffs[AtCutOff].road;
            Sentence.CutOff();
            Said?.Invoke("Cut! It calls the YPD here one last time. GO!", false);
            return true;
        }

        /// <summary>The purple waypoint to the closest cut-off place or fence.</summary>
        public void RouteTo(CrimeSpots.Stop[] stops)
        {
            Vector3 here = player.Current.position, best = stops[0].road;
            foreach (CrimeSpots.Stop stop in stops) if ((stop.road - here).sqrMagnitude < (best - here).sqrMagnitude) best = stop.road;
            gps.SetWaypoint(Gps.Flat(best));
        }

        void Ping()
        {
            PingSpot = Sentence.Cut ? cutAt : player.Outside;
            PingTime = Time.time;
            if (wanted.Level.Lowest < 2)
            {
                // The first one is also how the police hear about the breakout.
                wanted.Level.KeepAtLeast(2);
                wanted.Offend(Offence.Jailbreak, PingSpot);
                Alerted?.Invoke();
            }
            wanted.Level.Reveal(5f);
            dispatch.Call(CallKind.MonitorPing, PingSpot, Sentence.Cut);
        }

        void Escape()
        {
            Sentence.BreakOut();
            BrokeOut?.Invoke();
        }

        void Update()
        {
            if (wanted.Running && !Arriving)
            {
                Vector3 here = player.Current.position;
                if (State == Custody.Jailed && !moved) { MoveIn(); return; } // came back to the game in jail
                if (State == Custody.Jailed && !InYard(here)) Escape();
                if (State != Custody.Jailed) moved = false;
                Sentence.Tick(Time.deltaTime);
                AtCutOff = State == Custody.OnTheRun && !Sentence.Cut ? Array.FindIndex(city.cutOffs, c => CrimeManager.Near(here, c.road, CrimeManager.StopReach) || CrimeManager.Near(here, c.curb, 3f)) : -1;
                player.Offers(this, OfferNow());
            }
            if (Time.unscaledTime < saveAt || wanted.Running == false) return;
            saveAt = Time.unscaledTime + SaveEvery;
            Save();
        }

        GetInAndOut.Offer OfferNow()
        {
            if (State == Custody.Jailed)
            {
                bool rich = wallet.CanPay(Sentence.Bail);
                bail.words = rich ? $"E  Pay bail   ${Sentence.Bail}" : $"Bail is ${Sentence.Bail}. You have ${wallet.Cash:N0}";
                bail.accept = rich ? () => PayBail() : null;
                return bail;
            }
            if (AtCutOff < 0) return null;
            bool can = wallet.CanPay(CutPrice);
            cut.words = can ? $"E  Cut off the ankle monitor   ${CutPrice}" : $"Cutting it off costs ${CutPrice}. You have ${wallet.Cash:N0}";
            cut.accept = can ? () => CutMonitor() : null;
            return cut;
        }
    }
}
