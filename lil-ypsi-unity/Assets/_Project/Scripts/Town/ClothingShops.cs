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
    /// <summary>The clothing shops. Walk up to the front and press E. What can be bought and what it costs is in Wardrobe.</summary>
    public class ClothingShops : MonoBehaviour
    {
        [SerializeField] CityPlaces city;
        [SerializeField] GetInAndOut player;
        [SerializeField] ChunkStreamer streamer;
        [SerializeField] Wallet wallet;
        [SerializeField] ClothingShopMenu menu;
        [SerializeField] GameSounds sounds;
        [SerializeField] YberHud news;

        GetInAndOut.Offer offer;

        public CityPlaces.Shop[] Shops => city.shops;
        public Wallet Wallet => wallet;
        /// <summary>The shop the player stands at, or null.</summary>
        public CityPlaces.Shop Here { get; private set; }

        void Awake() => offer = new GetInAndOut.Offer { order = 1, words = "E  Clothing Shop", word = "Shop", accept = () => menu.Show(this) };

        void Update()
        {
            if (menu.Open) return;
            Here = streamer.Covered || !player.Walking ? null : Array.Find(city.shops, s => s.IsAt(player.Current.position));
            player.Offers(this, Here == null ? null : offer);
        }

        /// <summary>Pays, keeps it for good and puts it on, also for the other players. False, and nothing happens, without enough cash.</summary>
        public bool Buy(WearItem item)
        {
            if (Here == null || !MyCharacter.Closet.TryBuy(item, wallet)) return false;
            MyCharacter.Save(MyCharacter.Mine.Copy().PutOn(item));
            sounds.Play(SoundBank.Payout, 0.7f);
            news.Tell($"{item.Name} is yours.  -${item.Price}", true);
            return true;
        }
    }
}
