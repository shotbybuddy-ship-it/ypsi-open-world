using LilYpsi.MapData;
using LilYpsi.Travel;
using UnityEngine;
using UnityEngine.UI;

namespace LilYpsi.UI
{
    /// <summary>The Bus Route menu: every neighborhood stop, the fare, and the player's cash.</summary>
    public class BusMenu : MenuPanel
    {
        [SerializeField] Text title, cash;
        [SerializeField] Button close;

        BusStops bus;

        protected override void Awake()
        {
            base.Awake();
            close.onClick.AddListener(Back);
        }

        public void Show(BusStops stops)
        {
            if (Open || stops.Here == null) return;
            bus = stops;
            bool canPay = bus.Wallet.CanPay(bus.Fare);
            title.text = "From " + bus.Here.name;
            cash.text = canPay ? $"You have ${bus.Wallet.Cash}" : $"You have ${bus.Wallet.Cash}. You need ${bus.Fare} to ride.";
            for (int i = 0; i < buttons.Length; i++)
            {
                CityHubs.Hub hub = bus.Hubs[i];
                bool here = hub == bus.Here;
                Text[] words = buttons[i].GetComponentsInChildren<Text>(true);
                words[0].text = hub.name;
                words[1].text = here ? "You are here" : "$" + bus.Fare;
                buttons[i].interactable = canPay && !here;
            }
            SetOpen(true);
        }

        protected override void Choose(int number)
        {
            if (bus.Ride(bus.Hubs[number])) SetOpen(false);
        }

        protected override void Back() => SetOpen(false);
    }
}
