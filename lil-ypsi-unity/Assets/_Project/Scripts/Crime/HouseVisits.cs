using System;
using LilYpsi.Core;
using LilYpsi.People;
using LilYpsi.Player;
using LilYpsi.Wayfinding;
using LilYpsi.World;
using UnityEngine;

namespace LilYpsi.Crime
{
    /// <summary>
    /// Walking into a house and out again. The rooms stand far below their own house, so the map stays as it is, the
    /// streets around stay loaded, and two players in the same house really are in the same room. For everybody else,
    /// the police above all, somebody inside is at the porch: see GetInAndOut.Porch.
    /// </summary>
    public class HouseVisits : MonoBehaviour
    {
        [SerializeField] CrimeManager crime;
        [SerializeField] WantedManager wanted;
        [SerializeField] GetInAndOut player;
        [SerializeField] FollowCamera followCamera;
        [SerializeField] Gps gps;
        [Tooltip("The rooms. House 0 has the first, house 1 the second, and so on around.")]
        [SerializeField] HouseInside[] layouts;
        [SerializeField] CanvasGroup fade;

        /// <summary>Metres from the porch down to the floor. Farther than PlayerTrack.Jump, so nobody is seen sliding down there.</summary>
        public const float Depth = 80f;
        const float FadeTime = 0.22f, LootReach = 1.5f, DoorReach = 1.35f, AnswerIn = 1f;

        readonly GetInAndOut.Offer offer = new() { order = 3 };
        Action then;
        float pendingUntil;
        int pending = -1;

        /// <summary>The house the player is in, or -1.</summary>
        public int House { get; private set; } = -1;
        public bool Inside => House >= 0;
        public HouseInside Room { get; private set; }
        /// <summary>The screen is going dark or getting light again.</summary>
        public bool Fading => then != null || fade.alpha > 0f;
        /// <summary>The thing within reach, or -1.</summary>
        public int AtLoot { get; private set; } = -1;
        public bool AtExit { get; private set; }

        /// <summary>For the other players: went in, set off the alarm, or went out.</summary>
        public event Action<HouseAct, int> Did;
        /// <summary>Asks the session for a thing in this house. False when playing alone, and then it is simply taken.</summary>
        public Func<int, int, bool> Ask { get; set; }

        public HouseInside LayoutOf(int house) => layouts[house % layouts.Length];
        Vector3 Door(int house) => crime.City.houses[house].door;
        public Vector3 FloorOf(int house) => Door(house) + Vector3.down * Depth;

        void Awake()
        {
            (fade.alpha, fade.blocksRaycasts, fade.interactable) = (0f, false, false);
            fade.gameObject.SetActive(false);
        }

        void Start() => crime.Heist.AlarmTripped += house => Did?.Invoke(HouseAct.Alarm, house);


        // ---- In and out ----

        /// <summary>Through the front door. Called from the porch.</summary>
        public void Enter(int house)
        {
            if (Inside || then != null || !player.Walking || !crime.Heist.IsOpen(house)) return;
            then = () =>
            {
                // Something may have happened in the dark, such as an arrest on the porch.
                if (!player.Walking || !crime.Open || !CrimeManager.Near(player.Current.position, Door(house), 8f)) return;
                HouseInside plan = LayoutOf(house);
                if (!crime.Heist.Enter(house, crime.City.houses[house].toughness, Array.ConvertAll(plan.loot, l => l.kind))) return;
                House = house;
                pending = -1;
                Room = Instantiate(plan, FloorOf(house), Quaternion.identity);
                player.Porch = Door(house);
                DayNight.Indoors = true;
                Put(Room.transform.TransformPoint(Room.start), 0f);
                player.Current.GetComponent<WalkingPerson>().WaterHeight = -10000f;
                wanted.OffDuty();
                Did?.Invoke(HouseAct.In, house);
            };
        }

        public void Exit()
        {
            if (!Inside || then != null) return;
            then = () =>
            {
                if (!Inside) return;
                Vector3 door = Door(House);
                Put(door + Vector3.up * 0.05f, ToTheStreet(door));
                Leave();
            };
        }

        void Put(Vector3 feet, float yaw)
        {
            Physics.SyncTransforms(); // the new walls, for the camera
            player.WalkFrom(feet, yaw);
            followCamera.SnapBehind();
        }

        // Also when somebody was taken out of the house: to jail, by staff, or back to the car.
        void Leave()
        {
            int house = House;
            House = AtLoot = pending = -1;
            AtExit = false;
            player.Porch = null;
            player.Offers(this, null);
            DayNight.Indoors = false;
            if (Room != null) Destroy(Room.gameObject);
            Room = null;
            Did?.Invoke(HouseAct.Out, house);
            crime.Heist.Leave();
        }

        float ToTheStreet(Vector3 door)
        {
            Vector2 way = gps.Roads.Snap(Gps.Flat(door)).spot - Gps.Flat(door);
            return Mathf.Atan2(way.x, way.y) * Mathf.Rad2Deg;
        }

        // ---- Every frame ----

        void Update()
        {
            Fade();
            if (!Inside) return;
            Vector3 feet = player.Current.position;
            if (!player.Walking || !Room.Holds(feet)) { Leave(); return; }
            for (int i = 0; i < Room.loot.Length; i++)
            {
                bool there = !crime.Heist.Busy || !crime.Heist[i].taken;
                if (Room.loot[i].thing.activeSelf != there) Room.loot[i].thing.SetActive(there);
            }
            // No answer from the session: it is lost, or an old one that knows nothing of houses.
            if (pending >= 0 && Time.unscaledTime > pendingUntil) Take(pending);
            Look(Room.transform.InverseTransformPoint(feet));
            player.Offers(this, then == null && crime.Open ? OfferNow() : null);
        }

        void Fade()
        {
            fade.alpha = Mathf.MoveTowards(fade.alpha, then != null ? 1f : 0f, Time.unscaledDeltaTime / FadeTime);
            if (fade.gameObject.activeSelf != Fading) fade.gameObject.SetActive(Fading);
            if (then == null || fade.alpha < 1f) return;
            Action now = then;
            then = null;
            now();
        }

        void Look(Vector3 at)
        {
            (AtLoot, AtExit) = (-1, false);
            float best = LootReach;
            for (int i = 0; crime.Heist.Busy && i < Room.loot.Length; i++)
            {
                float away = Vector2.Distance(Gps.Flat(Room.loot[i].at), Gps.Flat(at));
                if (away < best && !crime.Heist[i].taken && i != pending) (best, AtLoot) = (away, i);
            }
            AtExit = AtLoot < 0 && Gps.Flat(at).magnitude < DoorReach;
        }

        GetInAndOut.Offer OfferNow()
        {
            if (AtLoot >= 0) (offer.word, offer.words, offer.accept) = ("Grab", "E  Grab " + NameOf(Room.loot[AtLoot].kind), Grab);
            else if (AtExit) (offer.word, offer.words, offer.accept) = ("Exit", "E  Exit house", Exit);
            else return null;
            return offer;
        }

        public static string NameOf(LootKind kind) => kind switch { LootKind.Cash => "cash", LootKind.Jewelry => "jewelry", LootKind.Electronics => "electronics", _ => "the safe  (wired to the alarm!)" };

        void Grab()
        {
            if (AtLoot < 0 || pending >= 0) return;
            if (Ask != null && Ask(House, AtLoot)) (pending, pendingUntil) = (AtLoot, Time.unscaledTime + AnswerIn);
            else Take(AtLoot);
        }

        void Take(int i)
        {
            pending = -1;
            crime.Heist.Grab(i);
        }

        /// <summary>News from the session about a house.</summary>
        /// <param name="taken">A bit for each thing that is gone.</param>
        /// <param name="mine">The thing our own player just got, or -1.</param>
        public void Hear(int house, int taken, bool alarm, float wait, int mine)
        {
            if (house < 0 || house >= crime.City.houses.Length) return;
            crime.Heist.Shut(house, wait);
            if (house != House) return;
            if (mine >= 0) Take(mine);
            for (int i = 0; i < crime.Heist.Count; i++)
            {
                if ((taken & 1 << i) == 0 || crime.Heist[i].taken) continue;
                if (i == pending) { pending = -1; crime.Tell("Too late, somebody else took it.", false); }
                crime.Heist.Gone(i);
            }
            if (alarm) crime.Heist.Trip();
        }
    }

    public enum HouseAct { In, Alarm, Out }
}
