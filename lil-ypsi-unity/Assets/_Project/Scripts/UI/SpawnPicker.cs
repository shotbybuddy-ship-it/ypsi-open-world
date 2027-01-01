using LilYpsi.Core;
using LilYpsi.Crime;
using LilYpsi.MapData;
using LilYpsi.Net;
using LilYpsi.People;
using LilYpsi.Player;
using LilYpsi.Streaming;
using LilYpsi.Travel;
using UnityEngine;
using UnityEngine.UI;

namespace LilYpsi.UI
{
    /// <summary>
    /// The first thing a player sees once the map has loaded: pick a neighborhood and start there, in the
    /// car. The game waits, and the rest of the screen stays hidden, until one is picked.
    /// </summary>
    public class SpawnPicker : MenuPanel
    {
        [SerializeField] ChunkStreamer streamer;
        [SerializeField] BusStops bus;
        [SerializeField] Wallet wallet;
        [Tooltip("The line under the cards.")]
        [SerializeField] Text start;
        [Tooltip("Cash, Yber and minimap. Hidden until the game starts.")]
        [SerializeField] CanvasGroup hud;
        [SerializeField] FollowCamera view;
        [SerializeField] CharacterCreator creator;
        [SerializeField] Multiplayer net;

        const float FadeTime = 0.6f;

        /// <summary>True from the start of the game until a neighborhood is picked.</summary>
        public bool Waiting { get; private set; } = true;

        protected override void Awake()
        {
            base.Awake();
            hud.alpha = 0f;
        }

        void Start()
        {
            // Nobody drives off before picking, not even while the map is still loading.
            Controls.SetMenu(this, Waiting);
            CityClock.Held = view.Showcase = Waiting;
            if (wallet.Returning) start.text = $"Welcome back! You have ${wallet.Cash:N0} and your old beater car. Drive for Lil-Yber (Y) to earn more.";
            CrimeRecord trouble = JailManager.Store.Load();
            if (trouble.custody == (int)Custody.Jailed) start.text = "You are still locked up at the YPD. Pick any neighborhood to go back to your cell.";
            else if (trouble.custody == (int)Custody.OnTheRun) start.text = "You still wear an ankle monitor. The YPD will find you wherever you start.";
            for (int i = 0; i < buttons.Length; i++)
            {
                CityHubs.Hub hub = bus.Hubs[i];
                Text[] words = buttons[i].GetComponentsInChildren<Text>(true);
                words[0].text = hub.name;
                words[1].text = hub.about;
                words[2].text = Controls.RowNames[i];
            }
        }

        protected override void Update()
        {
            // First somebody has to be somebody: the Character Creator comes before this.
            if (Waiting && !Open && MyCharacter.Made && !creator.Open && streamer.Manifest != null && !streamer.Covered) SetOpen(true);
            base.Update();
            float goal = Waiting || streamer.Covered ? 0f : 1f;
            hud.interactable = hud.blocksRaycasts = goal > 0f; // the Yber buttons
            if (hud.alpha != goal) hud.alpha = Mathf.MoveTowards(hud.alpha, goal, Time.unscaledDeltaTime / FadeTime);
        }

        protected override void Choose(int number)
        {
            if (!Waiting) return;
            bus.Go(bus.Hubs[number], false);
            net.MakeRoom(bus.Hubs[number]);
            Skip();
        }

        /// <summary>Starts the game right where the car already is. Used by the tests.</summary>
        public void Skip()
        {
            if (view.Showcase) { view.Showcase = false; view.SnapBehind(); }
            Waiting = CityClock.Held = false;
            SetOpen(false);
        }
    }
}
