using System.Collections.Generic;
using LilYpsi.Core;
using LilYpsi.Net;
using LilYpsi.People;
using UnityEngine;
using UnityEngine.UI;

namespace LilYpsi.UI
{
    /// <summary>
    /// The chat: T or Enter on a keyboard, the Chat button on a phone. New lines show for a while and then fade away. Also
    /// shows how many players are online, who comes and goes, and the announcements of staff.
    /// </summary>
    public class ChatBox : MonoBehaviour
    {
        [SerializeField] Multiplayer net;
        [SerializeField] YberHud news;
        [SerializeField] Button button;
        [SerializeField] CanvasGroup log;
        [SerializeField] Text lines, online, announcement;
        [SerializeField] GameObject typing, banner;
        [SerializeField] TypeField field;

        const int Kept = 8;
        const float ShownFor = 11f, FadeTime = 1.5f, BannerFor = 9f;
        const string NameColour = "#8FC7FF", MyColour = "#9BE8A0", StaffColour = "#FAC940", GameColour = "#B5C2CF";

        readonly List<string> kept = new();
        float fadeAt = -100f, bannerUntil;

        public bool Typing => typing.activeSelf;
        public Button Button => button;
        public TypeField Field => field;
        public string Lines => lines.text;
        public string Online => online.text;
        public string Announcement => banner.activeSelf ? announcement.text : "";

        void Awake()
        {
            typing.SetActive(false);
            banner.SetActive(false);
            lines.text = "";
            button.onClick.AddListener(Begin);
            field.Done += Finished;
        }

        void Start()
        {
            RelayClient relay = net.Relay;
            relay.Joined += p => { if (relay.Online) Note($"{p.look.name} is in the city"); };
            relay.Left += p => { if (relay.Online) Note($"{p.look.name} left"); };
            relay.Said += (id, name, staff, words) =>
            {
                if (id == 0) Note(words);
                else Add($"<color={(staff ? StaffColour : id == relay.Id ? MyColour : NameColour)}><b>{(staff ? "[Staff] " : "")}{name}:</b></color> {words}");
            };
            relay.Announced += (name, words) =>
            {
                announcement.text = words;
                banner.SetActive(true);
                bannerUntil = Time.unscaledTime + BannerFor;
                Add($"<color={StaffColour}><b>Announcement:</b> {words}</color>");
            };
            relay.Kicked += why => { Note(why); news.Tell(why, false); };
        }

        void Note(string words) => Add($"<color={GameColour}>{words}</color>");

        void Add(string line)
        {
            kept.Add(line);
            if (kept.Count > Kept) kept.RemoveAt(0);
            lines.text = string.Join("\n", kept);
            fadeAt = Time.unscaledTime + ShownFor;
        }

        void Update()
        {
            if (!Typing && Controls.Chat.WasPressedThisFrame() && !Controls.InMenu && Controls.MenuChanged != Time.frameCount) Begin();
            bool fingers = GameSettings.TouchControls && !Controls.InMenu;
            if (button.gameObject.activeSelf != fingers) button.gameObject.SetActive(fingers);
            log.alpha = Typing ? 1f : Mathf.Clamp01((fadeAt - Time.unscaledTime) / FadeTime);
            string count = net.Online ? $"Players Online: {net.Relay.Count}" : "Solo";
            if (online.text != count) online.text = count;
            if (banner.activeSelf && Time.unscaledTime > bannerUntil) banner.SetActive(false);
        }

        public void Begin()
        {
            if (Typing || Controls.InMenu) return;
            typing.SetActive(true);
            Controls.SetMenu(this, true); // the letters must not drive
            field.Value = "";
            field.Begin();
        }

        void Finished(bool entered)
        {
            string words = ChatText.Clean(field.Value);
            field.Value = "";
            typing.SetActive(false);
            Controls.SetMenu(this, false);
            if (!entered || words.Length == 0) return;
            if (net.Relay.Say(words)) return;
            Add($"<color={MyColour}><b>{MyCharacter.Mine.name}:</b></color> {words}");
            Note("You play solo right now, so nobody else can read this.");
        }

        void OnDisable() => Controls.SetMenu(this, false);
    }
}
