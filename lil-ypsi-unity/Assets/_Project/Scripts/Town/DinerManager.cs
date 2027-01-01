using System;
using LilYpsi.Core;
using LilYpsi.MapData;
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
    /// E and pick something. Also looks after the player's breath on foot. The rules are in Energy.
    /// </summary>
    public class DinerManager : MonoBehaviour
    {
        [SerializeField] CityPlaces city;
        [SerializeField] GetInAndOut player;
        [SerializeField] WalkingPerson person;
        [SerializeField] ChunkStreamer streamer;
        [SerializeField] Wallet wallet;
        [SerializeField] Supplies supplies;
        [SerializeField] DinerMenu menu;
        [SerializeField] GameSounds sounds;

        const float SprintFrom = 3f; // metres per second

        GetInAndOut.Offer offer;

        public CityPlaces.Diner[] Diners => city.diners;
        public Wallet Wallet => wallet;
        public Energy Energy => supplies.Energy;
        /// <summary>The diner the player is at, or null.</summary>
        public CityPlaces.Diner Here { get; private set; }
        public event Action<string, bool> Said;

        void Awake() => offer = new GetInAndOut.Offer { order = 1, word = "Eat", accept = () => menu.Show(this) };

        void Update()
        {
            if (!Controls.Paused && !streamer.Covered) Energy.Tick(Time.deltaTime, player.Walking && Controls.Running && person.Speed > SprintFrom);
            person.SprintTimes = Energy.Sprint;
            if (menu.Open) return;
            Here = streamer.Covered ? null : Array.Find(city.diners, d => d.IsAt(player.Current.position, player.Walking));
            if (Here != null) offer.words = $"E  {Here.name}   Menu";
            player.Offers(this, Here == null ? null : offer);
        }

        /// <summary>Pays and eats. False, and nothing happens, without enough cash.</summary>
        public bool Buy(Dish dish)
        {
            if (Here == null || Array.IndexOf(Dish.MenuOf(Here.kind), dish) < 0 || !wallet.TryPay(dish.price)) return false;
            Energy.Eat(dish);
            supplies.Save();
            sounds.Play(SoundBank.Meal, 0.7f);
            Said?.Invoke($"{dish.name}!  Sprint +{(Energy.BoostSpeed - 1f) * 100f:0}% for {Dish.Clock(Energy.BoostLeft)}", true);
            return true;
        }
    }
}
