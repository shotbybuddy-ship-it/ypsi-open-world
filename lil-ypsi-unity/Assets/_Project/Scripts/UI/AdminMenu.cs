using System;
using System.Collections.Generic;
using System.Linq;
using LilYpsi.Admin;
using LilYpsi.Core;
using LilYpsi.Net;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LilYpsi.UI
{
    /// <summary>
    /// The staff menu: F9, or the small Admin button in Settings. First it asks for the PIN, with keys big enough for a
    /// finger. Then three pages: Player, World and Players. The rules are in AdminActions, this only shows buttons.
    /// Its first ten buttons are the keys of the PIN: 1 to 9, then 0.
    /// </summary>
    public class AdminMenu : MenuPanel
    {
        [SerializeField] AdminActions actions;
        [SerializeField] YberHud news;
        [SerializeField] GameObject pinPage, mainPage;
        [SerializeField] Text dots, status;
        [SerializeField] Button erase, enter, close;
        [SerializeField] Button[] tabs;
        [SerializeField] GameObject[] pages;

        [Header("Player")]
        [Tooltip("Cash, gas, infinite gas, stamina, car, jail.")]
        [SerializeField] Button[] deeds;
        [SerializeField] Button[] stars, places;
        [SerializeField] Button toPin, lastPlaces, nextPlaces;

        [Header("World")]
        [SerializeField] Button[] times;
        [SerializeField] Text worldWords;
        [Header("World: filming, only on our own screen")]
        [SerializeField] Slider filmTime;
        [SerializeField] Text filmWords;
        [SerializeField] Button freeze, cityTime, drone, feed;

        [Header("Players")]
        [SerializeField] GameObject[] rows;
        [SerializeField] Button lastPlayers, nextPlayers;
        [SerializeField] Text playersWords;
        [SerializeField] TypeField announcement;
        [SerializeField] Button announce;
        [SerializeField] Color off = new(0.125f, 0.19f, 0.275f), on = new(0.1f, 0.45f, 0.27f);

        const float Sure = 4f;
        static readonly Color Good = new(0.56f, 0.93f, 0.58f), Bad = new(1f, 0.55f, 0.45f);
        string pin = "";
        int placesFrom, playersFrom, kicking;
        float kickUntil, refreshAt;
        readonly List<int> listed = new();

        public AdminActions Actions => actions;
        public bool Unlocked => mainPage.activeSelf;
        public string Status => status.text;
        public Button Enter => enter;
        public Button[] Tabs => tabs;
        public Button[] Deeds => deeds;
        public Button[] Stars => stars;
        public Button[] Times => times;
        public Slider FilmTime => filmTime;
        public Button Freeze => freeze;
        public Button CityTime => cityTime;
        public Button Drone => drone;
        public Button Feed => feed;
        public Button[] PlaceButtons => places;
        public GameObject[] Rows => rows;
        public TypeField AnnouncementField => announcement;
        public Button AnnounceButton => announce;

        protected override void Awake()
        {
            base.Awake();
            erase.onClick.AddListener(Erase);
            enter.onClick.AddListener(TryPin);
            close.onClick.AddListener(Back);
            Each(tabs, Turn);
            Func<bool>[] does = { actions.GiveCash, actions.FillTank, actions.ToggleInfiniteFuel, actions.RefillStamina, actions.FixCar, actions.ClearJail };
            Each(deeds, i => does[i]());
            Each(stars, i => actions.SetStars(i));
            Each(places, i => Go(() => actions.Teleport(placesFrom + i)));
            toPin.onClick.AddListener(() => Go(actions.TeleportToPin));
            lastPlaces.onClick.AddListener(() => PagePlaces(-1));
            nextPlaces.onClick.AddListener(() => PagePlaces(1));
            Each(times, i => actions.SetTime(AdminActions.Moments[i].hour));
            (filmTime.minValue, filmTime.maxValue) = (0f, 24f);
            filmTime.onValueChanged.AddListener(hour => { actions.FilmTime(hour); Refresh(); });
            freeze.onClick.AddListener(() => { actions.ToggleFreeze(); Refresh(); });
            cityTime.onClick.AddListener(() => { actions.BackToCityTime(); Refresh(); });
            drone.onClick.AddListener(() => Go(actions.ToggleDrone));
            feed.onClick.AddListener(() => { actions.ToggleFeed(); Refresh(); });
            lastPlayers.onClick.AddListener(() => playersFrom = Mathf.Max(0, playersFrom - rows.Length));
            nextPlayers.onClick.AddListener(() => playersFrom += rows.Length);
            for (int i = 0; i < rows.Length; i++)
            {
                int row = i;
                Button[] three = rows[i].GetComponentsInChildren<Button>(true);
                three[0].onClick.AddListener(() => { if (Who(row, out int id)) Go(() => actions.Goto(id)); });
                three[1].onClick.AddListener(() => { if (Who(row, out int id)) actions.Bring(id); });
                three[2].onClick.AddListener(() => { if (Who(row, out int id)) Kick(id); });
            }
            announce.onClick.AddListener(Announce);
            announcement.Done += entered => { if (entered) Announce(); };

            void Each(Button[] all, Action<int> what)
            {
                for (int i = 0; i < all.Length; i++) { int number = i; all[i].onClick.AddListener(() => { what(number); Refresh(); }); }
            }
        }

        // The actions are ready after everybody's Awake.
        void Start()
        {
            actions.Access.Changed += () => { if (Open) { Say("", true); ShowPage(); } };
            actions.Access.Refused += why => { pin = ""; Say(why, false); ShowDots(); };
            actions.Said += (words, good) => { Say(words, good); if (!Open) news.Tell(words, good); };
        }

        bool Who(int row, out int id)
        {
            bool there = row < listed.Count;
            id = there ? listed[row] : 0;
            return there;
        }

        protected override void Update()
        {
            if (Controls.Staff.WasPressedThisFrame() && Controls.MenuChanged != Time.frameCount)
            {
                if (Open) Back(); else Show();
                return;
            }
            if (!Open || announcement.Editing) return;
            if (!Unlocked)
            {
                // A key that was clicked before must not be pressed again by Enter.
                if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null) EventSystem.current.SetSelectedGameObject(null);
                if (Controls.Enter.WasPressedThisFrame()) { TryPin(); return; }
                if (Controls.Erase.WasPressedThisFrame()) { Erase(); return; }
            }
            base.Update();
            if (Unlocked && Time.unscaledTime > refreshAt) Refresh();
        }

        public void Show()
        {
            // Also while the Drone Cam flies, to change the light. It waits in the air.
            if (Open || Controls.InMenu && !Controls.Only(actions.Drone)) return;
            SetOpen(true);
            pin = "";
            Say("", true);
            ShowPage();
        }

        protected override void Back()
        {
            announcement.End(false);
            SetOpen(false);
        }

        // ---- The PIN ----

        protected override void Choose(int number)
        {
            if (Unlocked || actions.Access.Waiting || pin.Length >= AdminAccess.Longest) return;
            pin += (number + 1) % 10;
            Say("", true);
            ShowDots();
        }

        void Erase()
        {
            if (pin.Length > 0) pin = pin[..^1];
            ShowDots();
        }

        void TryPin()
        {
            if (pin.Length < AdminAccess.Shortest) { Say($"The PIN has at least {AdminAccess.Shortest} digits", false); return; }
            string tried = pin;
            pin = "";
            ShowDots();
            actions.Access.Try(tried);
        }

        void ShowDots() => dots.text = pin.Length == 0 ? "Enter the PIN" : new string('\u2022', pin.Length);

        void Say(string words, bool good) => (status.text, status.color) = (words, good ? Good : Bad);

        // ---- The pages ----

        void ShowPage()
        {
            pinPage.SetActive(!actions.Access.Ready);
            mainPage.SetActive(actions.Access.Ready);
            ShowDots();
            if (actions.Access.Ready) Turn(0);
        }

        void Turn(int page)
        {
            announcement.End(false);
            for (int i = 0; i < pages.Length; i++) pages[i].SetActive(i == page);
            for (int i = 0; i < tabs.Length; i++) tabs[i].image.color = i == page ? on : off;
            Refresh();
        }

        // To another place: the menu would only be in the way there.
        void Go(Func<bool> jump) { if (jump()) Back(); }

        void PagePlaces(int way)
        {
            int all = actions.Places.Count, next = placesFrom + way * places.Length;
            placesFrom = next < 0 ? (all - 1) / places.Length * places.Length : next >= all ? 0 : next;
            Refresh();
        }

        void Refresh()
        {
            refreshAt = Time.unscaledTime + 0.3f;
            if (!Unlocked) return;
            deeds[2].image.color = actions.InfiniteFuel ? on : off;
            deeds[2].GetComponentInChildren<Text>().text = "Infinite Gas: " + (actions.InfiniteFuel ? "On" : "Off");
            for (int i = 0; i < stars.Length; i++) stars[i].image.color = i == actions.Stars ? on : off;
            for (int i = 0; i < places.Length; i++)
            {
                bool there = placesFrom + i < actions.Places.Count;
                places[i].gameObject.SetActive(there);
                if (there) places[i].GetComponentInChildren<Text>().text = actions.Places[placesFrom + i].name;
            }
            filmTime.SetValueWithoutNotify(CityClock.Hour);
            filmWords.text = CityClock.Words;
            Mark(freeze, CityClock.Frozen, "Freeze Time: " + (CityClock.Frozen ? "On" : "Off"));
            Mark(drone, actions.Drone.Flying, actions.Drone.Flying ? "Exit Drone" : "Drone Cam");
            Mark(feed, actions.Feed.On, "Clean Feed (H): " + (actions.Feed.On ? "On" : "Off"));
            cityTime.interactable = CityClock.Filming;
            worldWords.text = (CityClock.Filming ? "Your screen shows a film time. " : $"It is {CityClock.Words} in the city. ") + (actions.Net.Online ? "These four are for every player:" : "You play solo:");

            RelayClient relay = actions.Net.Relay;
            List<Peer> peers = relay.Peers.Values.OrderBy(p => p.id).ToList();
            if (playersFrom >= peers.Count) playersFrom = Mathf.Max(0, (peers.Count - 1) / rows.Length * rows.Length);
            lastPlayers.gameObject.SetActive(playersFrom > 0);
            nextPlayers.gameObject.SetActive(playersFrom + rows.Length < peers.Count);
            playersWords.text = !relay.Online ? "You play solo. Other players show up here when the relay server runs." : peers.Count == 0 ? "You are the only one here right now." : $"{relay.Count} players online, with you";
            listed.Clear();
            if (Time.unscaledTime > kickUntil) kicking = 0;
            for (int i = 0; i < rows.Length; i++)
            {
                bool there = playersFrom + i < peers.Count;
                if (rows[i].activeSelf != there) rows[i].SetActive(there);
                if (!there) continue;
                Peer peer = peers[playersFrom + i];
                listed.Add(peer.id);
                rows[i].GetComponentInChildren<Text>().text = peer.look.name + (peer.staff ? "  (staff)" : "");
                Button kick = rows[i].GetComponentsInChildren<Button>(true)[2];
                kick.interactable = !peer.staff;
                kick.GetComponentInChildren<Text>().text = kicking == peer.id ? "Sure?" : "Kick";
            }
        }

        void Mark(Button button, bool lit, string words)
        {
            button.image.color = lit ? on : off;
            button.GetComponentInChildren<Text>().text = words;
        }

        // Twice, so a slip of the thumb throws nobody out.
        void Kick(int id)
        {
            if (kicking == id) { kicking = 0; actions.Kick(id); }
            else (kicking, kickUntil) = (id, Time.unscaledTime + Sure);
            Refresh();
        }

        void Announce()
        {
            announcement.End(false);
            if (ChatText.Clean(announcement.Value).Length == 0) { Say("Type the announcement first", false); return; }
            if (actions.Announce(announcement.Value)) announcement.Value = "";
        }
    }
}
