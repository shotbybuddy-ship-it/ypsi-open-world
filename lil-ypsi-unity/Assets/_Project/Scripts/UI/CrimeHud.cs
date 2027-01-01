using LilYpsi.Core;
using LilYpsi.Crime;
using LilYpsi.Wayfinding;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LilYpsi.UI
{
    /// <summary>
    /// Everything on the screen about crime: the wanted stars and hot goods under the cash, the bar while
    /// picking a lock or being boxed in, the card in jail and with the monitor, the red alarm, and BUSTED.
    /// </summary>
    public class CrimeHud : MonoBehaviour
    {
        [SerializeField] CrimeManager crime;
        [SerializeField] WantedManager wanted;
        [SerializeField] JailManager jail;
        [SerializeField] YberHud news;
        [SerializeField] GameObject starRow, goods, bar, card, banner, busted;
        [Tooltip("Three stars, from left to right.")]
        [SerializeField] Image[] stars;
        [SerializeField] RectTransform cooling, barFill;
        [SerializeField] Image flash, barColour, bannerBack;
        [SerializeField] Text goodsWords, barWords, title, line, more, buttonWords, bannerWords, bustedWords;
        [SerializeField] Button goodsButton, cardButton;

        static readonly Color red = new(1f, 0.22f, 0.2f), blue = new(0.3f, 0.52f, 1f), gold = new(0.98f, 0.79f, 0.25f), empty = new(1f, 1f, 1f, 0.16f), amber = new(1f, 0.66f, 0.15f);
        const float BannerFor = 4.5f, BustedFor = 3.4f, FlashEvery = 0.45f;
        float bannerUntil, bustedUntil, refreshAt, coolingWide;

        public bool StarsShown => starRow.activeSelf;
        public Color StarColour(int i) => stars[i].color;
        public string Goods => goods.activeSelf ? goodsWords.text : "";
        public string Banner => banner.activeSelf ? bannerWords.text : "";
        public string Busted => busted.activeSelf ? bustedWords.text : "";
        public string Bar => bar.activeSelf ? barWords.text : "";
        public string Card => card.activeSelf ? string.Join("\n", title.text, line.text, more.text) : "";
        public Button CardButton => cardButton;
        public Button GoodsButton => goodsButton;

        void Awake() => coolingWide = cooling.sizeDelta.x;

        void Start()
        {
            crime.Said += news.Tell;
            wanted.Said += news.Tell;
            jail.Said += news.Tell;
            crime.AlarmTripped += () => Warn("HOUSE ALARM!  YPD IS ON THE WAY");
            crime.Reported += () => Warn("A NEIGHBOR CALLED IT IN!  YPD IS ON THE WAY");
            jail.BrokeOut += () => news.Tell($"You are out! {JailSentence.HeadStart:0} seconds before the monitor calls the YPD. GO!", true);
            jail.Alerted += () => Warn("ANKLE MONITOR TRIPPED\nYPD TRACKING YOUR LOCATION");
            jail.Busted += ShowBusted;
            goodsButton.onClick.AddListener(() => { jail.RouteTo(jail.City.fences); Unlight(); });
            cardButton.onClick.AddListener(() =>
            {
                if (jail.State == Custody.Jailed) jail.PayBail(); else jail.RouteTo(jail.City.cutOffs);
                Unlight();
            });
            LateUpdate();
        }

        static void Unlight() { if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null); }

        void Warn(string words)
        {
            Say(bannerWords, words);
            bannerUntil = Time.unscaledTime + BannerFor;
        }

        void ShowBusted(int stars, int goods, int fee, int seconds)
        {
            bustedUntil = Time.unscaledTime + BustedFor;
            bannerUntil = 0f;
            Say(bustedWords, (goods > 0 ? $"Hot goods worth ${goods} taken.  " : "") + (fee > 0 ? $"Towing: ${fee}.  " : "") + $"{seconds} seconds in the YPD yard.");
        }

        void LateUpdate()
        {
            float now = Time.unscaledTime;
            bool one = Mathf.Repeat(now, FlashEvery * 2f) < FlashEvery;
            Show(busted, now < bustedUntil);
            bool playing = !Controls.InMenu;
            bool warn = now < bannerUntil && playing;
            Show(banner, warn);
            if (warn) Paint(bannerBack, one ? new Color(0.75f, 0.06f, 0.06f, 0.94f) : new Color(0.42f, 0.03f, 0.05f, 0.94f));
            // Red edges for an alarm, a short red pulse for each ping.
            float ping = Time.time - jail.PingTime, glow = warn ? (one ? 0.36f : 0.12f) : jail.State == Custody.OnTheRun && ping < 1.2f ? 0.45f * (1f - ping / 1.2f) : 0f;
            Show(flash.gameObject, glow > 0f && playing);
            if (glow > 0f) Paint(flash, new Color(1f, 0.1f, 0.08f, glow));

            Show(starRow, wanted.Stars > 0);
            if (wanted.Stars > 0)
            {
                Color lit = !wanted.Seen ? gold : one ? red : blue;
                for (int i = 0; i < stars.Length; i++) Paint(stars[i], i < wanted.Stars ? lit : empty);
                var size = new Vector2(coolingWide * (1f - wanted.Cooling), cooling.sizeDelta.y);
                bool cools = wanted.Cooling > 0f;
                Show(cooling.gameObject, cools);
                if (cools) cooling.sizeDelta = size;
            }

            bool picking = crime.Heist.Busy, held = !picking && wanted.Arresting > 0.05f;
            Show(bar, picking || held);
            if (bar.activeSelf)
            {
                float part = picking ? crime.Heist.Progress : wanted.Arresting;
                barFill.anchorMax = new Vector2(Mathf.Clamp01(part), 1f);
                Paint(barColour, picking && !crime.Heist.Alarmed ? amber : red);
                Say(barWords, held ? "They have you! MOVE!" : crime.Heist.Alarmed ? "ALARM! Finish it or run" : crime.Heist.Rushing ? "Forcing the door..." : "Picking the lock...");
            }

            if (now < refreshAt) return;
            refreshAt = now + 0.1f;
            Show(goods, crime.HotGoods > 0);
            if (crime.HotGoods > 0) Say(goodsWords, $"Hot Goods ${crime.HotGoods}");
            FillCard();
        }

        void FillCard()
        {
            JailSentence s = jail.Sentence;
            bool show = s.State != Custody.Free && !jail.Arriving;
            Show(card, show);
            if (!show) return;
            Show(cardButton.gameObject, !s.Cut);
            if (s.State == Custody.Jailed)
            {
                Write($"YPD Jail   {Clock(s.Left)}", "Do your time or pay bail.", "The back fence looks low by the crates...");
                Say(buttonWords, $"E  Pay bail ${s.Bail}");
            }
            else if (s.Cut) Write("Monitor cut off", $"Last call to the YPD: {Mathf.CeilToInt(s.LastCall)}s", "Get away from here!");
            else
            {
                Write($"Ankle monitor   {Clock(s.Battery)}", $"{(s.Alerted ? "Next ping" : "Head start: first ping")} in {Mathf.CeilToInt(s.NextPing)}s", $"Cut it off for ${jail.CutPrice}, or outlast the battery");
                Say(buttonWords, "Route to a cut-off spot");
            }

            void Write(string a, string b, string c) { Say(title, a); Say(line, b); Say(more, c); }
        }

        static string Clock(float seconds)
        {
            int s = Mathf.CeilToInt(seconds);
            return $"{s / 60}:{s % 60:00}";
        }

        static void Say(Text text, string words) { if (text.text != words) text.text = words; }
        static void Show(GameObject thing, bool show) { if (thing.activeSelf != show) thing.SetActive(show); }
        static void Paint(Image image, Color colour) { if (image.color != colour) image.color = colour; }
    }
}
