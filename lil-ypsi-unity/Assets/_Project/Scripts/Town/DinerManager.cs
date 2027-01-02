using System;
using LilYpsi.Combat;
using LilYpsi.Core;
using LilYpsi.Crime;
using LilYpsi.MapData;
using LilYpsi.Net;
using LilYpsi.People;
using LilYpsi.Player;
using LilYpsi.Sound;
using LilYpsi.Streaming;
using LilYpsi.UI;
using UnityEngine;

namespace LilYpsi.Town
{
    /// <summary>
    /// The diners on E Michigan Ave, and what their food does. Walk up to the window or pull up in the car, press
    /// E and pick something. On foot the player sits down on the bench and eats, and HP comes back with every bite. In the car,
    /// or with the police around, it is food to go and works at once. Also looks after the player's breath on foot. The rules are in Energy.
    /// </summary>
    public class DinerManager : MonoBehaviour, Controls.IHandsOff
    {
        [SerializeField] CityPlaces city;
        [SerializeField] GetInAndOut player;
        [SerializeField] WalkingPerson person;
        [SerializeField] PersonBody body;
        [SerializeField] ChunkStreamer streamer;
        [SerializeField] Wallet wallet;
        [SerializeField] Supplies supplies;
        [SerializeField] DinerMenu menu;
        [SerializeField] GameSounds sounds;
        [SerializeField] PlayerHealth health;
        [SerializeField] PlayerCombat combat;
        [SerializeField] WantedManager wanted;
        [SerializeField] FollowCamera followCamera;

        const float SprintFrom = 3f; // metres per second
        /// <summary>Seconds for a meal on the bench, and in how many bites the HP comes back.</summary>
        public const float MealTime = 4.5f;
        const int Bites = 3;
        const float SeatReach = 7f, SeatRoom = 0.7f;

        GetInAndOut.Offer offer;
        float mealEnds, toHeal;
        int bitesLeft;

        public CityPlaces.Diner[] Diners => city.diners;
        public Wallet Wallet => wallet;
        public PlayerHealth Health => health;
        public Energy Energy => supplies.Energy;
        /// <summary>The diner the player is at, or null.</summary>
        public CityPlaces.Diner Here { get; private set; }
        /// <summary>In the middle of a meal. Keys and buttons wait until it is over.</summary>
        public bool Eating { get; private set; }
        /// <summary>On a bench, and not just standing beside one that is taken.</summary>
        public bool Sitting { get; private set; }
        public event Action<string, bool> Said;

        void Awake() => offer = new GetInAndOut.Offer { order = 1, words = "E  Eat at Diner", word = "Eat", accept = () => menu.Show(this) };

        // Getting hit is the end of lunch.
        void Start() => health.Changed += by => { if (by < 0f) Finish(); };

        void OnDisable() => Finish(false);

        void Update()
        {
            if (Eating) { Chew(); return; }
            if (!Controls.Paused && !streamer.Covered) Energy.Tick(Time.deltaTime, player.Walking && Controls.Running && person.Speed > SprintFrom);
            person.SprintTimes = Energy.Sprint;
            if (menu.Open) return;
            Here = streamer.Covered ? null : Array.Find(city.diners, d => d.IsAt(player.Current.position, player.Walking));
            player.Offers(this, Here == null ? null : offer);
        }

        /// <summary>Pays and eats. False, and nothing happens, without enough cash.</summary>
        public bool Buy(Dish dish)
        {
            if (Eating || Here == null || Array.IndexOf(Dish.MenuOf(Here.kind), dish) < 0 || !wallet.TryPay(dish.price)) return false;
            Energy.Eat(dish);
            supplies.Save();
            sounds.Play(SoundBank.Meal, 0.7f);
            float gives = Mathf.Min(dish.health, health.Most - health.Level);
            Said?.Invoke($"{dish.name}!  {(gives < 1f ? "HP is full" : $"+{Mathf.CeilToInt(gives)} HP")}, sprint +{(Energy.BoostSpeed - 1f) * 100f:0}% for {Dish.Clock(Energy.BoostLeft)}", true);
            if (player.Walking && !wanted.InTrouble) SitDown(dish); else health.Heal(dish.health);
            return true;
        }

        void SitDown(Dish dish)
        {
            (Eating, toHeal, bitesLeft, mealEnds) = (true, dish.health, Bites, Time.time + MealTime);
            combat.Equip(false); // nobody eats with a pistol in the hand
            if (FreeSeat() is CityPlaces.Seat seat)
            {
                Sitting = true;
                person.MoveTo(seat.at, seat.facing);
                followCamera.SnapBehind();
                followCamera.Look(150f, 4f); // the wall is behind them, so from the front
            }
            (body.Sitting, body.Eating) = (Sitting, true);
            player.Offers(this, null);
            Controls.SetMenu(this, true);
        }

        // The closest one where no other player sits.
        CityPlaces.Seat? FreeSeat()
        {
            CityPlaces.Seat? best = null;
            float reach = SeatReach;
            RemotePlayer[] others = FindObjectsByType<RemotePlayer>();
            foreach (CityPlaces.Seat seat in Here.seats)
            {
                float away = Vector3.Distance(seat.at, person.transform.position);
                if (away >= reach || Array.Exists(others, o => Vector3.Distance(o.Position, seat.at) < SeatRoom)) continue;
                (best, reach) = (seat, away);
            }
            return best;
        }

        void Chew()
        {
            // Knocked out, or taken away by staff or a jump.
            if (health.Down || !player.Walking || streamer.Covered) { toHeal = health.Down ? 0f : toHeal; Finish(); return; }
            float left = mealEnds - Time.time;
            if (bitesLeft > 1 && left < MealTime * bitesLeft / (Bites + 1f))
            {
                float part = toHeal / bitesLeft;
                (toHeal, bitesLeft) = (toHeal - part, bitesLeft - 1);
                health.Heal(part);
            }
            if (left <= 0f) Finish();
        }

        // What is paid for always works, also when something cuts the meal short.
        void Finish(bool look = true)
        {
            if (!Eating) return;
            bool sat = Sitting;
            (Eating, Sitting, body.Sitting, body.Eating) = (false, false, false, false);
            Controls.SetMenu(this, false);
            if (!health.Down) health.Heal(toHeal);
            toHeal = 0f;
            if (look && sat && player.Walking) followCamera.SnapBehind();
        }
    }
}
