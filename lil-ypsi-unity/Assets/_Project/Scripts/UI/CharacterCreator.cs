using LilYpsi.Core;
using LilYpsi.People;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Random = System.Random;

namespace LilYpsi.UI
{
    /// <summary>
    /// The Character Creator. It opens before the very first start, and later from Settings. The character stands on the left
    /// and can be turned by dragging. On the right: name, body and skin, and a page for hair, hat and each piece of clothes.
    /// Done saves it. Esc leaves everything as it was, except the first time, when there is nothing to go back to.
    /// </summary>
    public class CharacterCreator : MenuPanel
    {
        public enum Page { Me, Hair, Hat, Top, Bottoms, Sneakers }

        [Header("In the order of Page")]
        [SerializeField] Button[] tabs;
        [SerializeField] GameObject mePage, stylePage;
        [SerializeField] TypeField nameField;
        [SerializeField] Button[] frames, skins, colours;
        [SerializeField] Button random, done;
        [SerializeField] RawImage view;
        [SerializeField] TurnPad turn;
        [SerializeField] SpawnPicker picker;
        [SerializeField] Material skin;
        [SerializeField] Color off = new(0.125f, 0.19f, 0.275f), on = new(0.1f, 0.45f, 0.27f);

        readonly Random luck = new();
        CharacterProfile draft;
        Studio studio;
        int cityLayers;
        Camera city;

        public Page Now { get; private set; }
        public Button[] Tabs => tabs;
        public Button[] Frames => frames;
        public Button[] Skins => skins;
        public Button[] Colours => colours;
        public Button Random => random;
        public Button Done => done;
        public TypeField NameField => nameField;
        public Studio Studio => studio;
        /// <summary>What is on the character right now. Nothing is kept before Done.</summary>
        public CharacterProfile Draft => draft;

        protected override void Awake()
        {
            base.Awake();
            Every(tabs, i => Show((Page)i));
            Every(frames, i => Change(() => draft.frame = i));
            Every(skins, i => Change(() => draft.skin = i));
            Every(colours, i => Change(() => Colour(i)));
            random.onClick.AddListener(() => Change(() => draft.Shuffle(luck, (Frame)draft.frame)));
            done.onClick.AddListener(Keep);
            nameField.Done += _ =>
            {
                if (draft == null) return;
                draft.name = CharacterProfile.CleanName(nameField.Value);
                nameField.Value = draft.name;
            };
            turn.Turned += degrees => { if (studio != null) studio.Turn(degrees); };
            for (int i = 0; i < skins.Length; i++) skins[i].image.color = CharacterProfile.Skins[i];

            static void Every(Button[] all, System.Action<int> does)
            {
                for (int i = 0; i < all.Length; i++) { int number = i; all[i].onClick.AddListener(() => does(number)); }
            }
        }

        protected override void Update()
        {
            // Before the first start. The map loads in the meantime.
            if (!Open && picker.Waiting && !MyCharacter.Made) Show();
            if (!Open) return;
            Fit();
            if (!nameField.Editing) base.Update();
        }

        public void Show()
        {
            if (Open) return;
            draft = MyCharacter.Mine.Copy();
            studio = Studio.Make(skin, draft);
            city = Camera.main;
            (cityLayers, city.cullingMask) = (city.cullingMask, 0); // nobody sees the city now
            SetOpen(true);
            if (!picker.Waiting) Controls.Paused = true;
            nameField.Value = draft.name;
            Show(Page.Me);
            Fit();
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            Tidy();
        }

        void Close()
        {
            nameField.End(false);
            SetOpen(false);
            if (!picker.Waiting) Controls.Paused = false;
            Tidy();
        }

        void Tidy()
        {
            if (studio == null) return;
            view.texture = null;
            Destroy(studio.gameObject);
            studio = null;
            if (city != null) city.cullingMask = cityLayers;
        }

        void Keep()
        {
            nameField.End(false);
            MyCharacter.Save(draft);
            Close();
        }

        protected override void Back() { if (MyCharacter.Made) Close(); }

        // ---- The pages ----

        public void Show(Page page)
        {
            nameField.End(false);
            Now = page;
            mePage.SetActive(page == Page.Me);
            stylePage.SetActive(page != Page.Me);
            switch (page)
            {
                case Page.Me: studio.Frame(0f, 1.95f, 1.1f); break;
                case Page.Hair: studio.Frame(1.28f, 1.98f, 0.62f); break;
                case Page.Hat: studio.Frame(1.34f, 1.96f, 0.58f); break;
                case Page.Top: studio.Frame(0.78f, 1.9f, 0.95f); break;
                case Page.Bottoms: studio.Frame(0f, 1.25f, 0.9f); break;
                case Page.Sneakers: studio.Frame(-0.06f, 0.62f, 0.75f); break;
            }
            Refresh();
        }

        string[] Names => Now switch { Page.Hair => CharacterProfile.HairNames, Page.Hat => CharacterProfile.HatNames, Page.Top => CharacterProfile.TopNames, Page.Bottoms => CharacterProfile.BottomsNames, Page.Sneakers => CharacterProfile.ShoesNames, _ => new string[0] };
        int Style => Now switch { Page.Hair => draft.hair, Page.Hat => draft.hat, Page.Top => draft.top, Page.Bottoms => draft.bottoms, Page.Sneakers => draft.shoes, _ => -1 };
        int StyleColour => Now switch { Page.Hair => draft.hairColour, Page.Hat => draft.hatColour, Page.Top => draft.topColour, Page.Bottoms => draft.bottomsColour, Page.Sneakers => draft.shoesColour, _ => -1 };

        protected override void Choose(int number)
        {
            if (Now == Page.Me || number >= Names.Length) return;
            Change(() =>
            {
                switch (Now)
                {
                    case Page.Hair: draft.hair = number; break;
                    case Page.Hat: draft.hat = number; break;
                    case Page.Top: draft.top = number; break;
                    case Page.Bottoms: draft.bottoms = number; break;
                    case Page.Sneakers: draft.shoes = number; break;
                }
            });
        }

        void Colour(int number)
        {
            switch (Now)
            {
                case Page.Hair: draft.hairColour = number; break;
                case Page.Hat: draft.hatColour = number; break;
                case Page.Top: draft.topColour = number; break;
                case Page.Bottoms: draft.bottomsColour = number; break;
                case Page.Sneakers: draft.shoesColour = number; break;
            }
        }

        void Change(System.Action how)
        {
            how();
            studio.Body.Wear(draft);
            Refresh();
        }

        void Refresh()
        {
            // A chosen button has a colour of its own here. The one pressed last must not glow as well.
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            Mark(tabs, (int)Now);
            Mark(frames, draft.frame);
            Ring(skins, draft.skin);
            if (Now == Page.Me) return;
            string[] names = Names;
            for (int i = 0; i < buttons.Length; i++)
            {
                buttons[i].gameObject.SetActive(i < names.Length);
                if (i < names.Length) buttons[i].GetComponentInChildren<Text>().text = names[i];
            }
            Mark(buttons, Style);
            Color[] paint = Now == Page.Hair ? CharacterProfile.HairColours : CharacterProfile.Clothes;
            for (int i = 0; i < colours.Length; i++)
            {
                colours[i].gameObject.SetActive(i < paint.Length);
                if (i < paint.Length) colours[i].image.color = paint[i];
            }
            Ring(colours, StyleColour);

            void Mark(Button[] all, int chosen) { for (int i = 0; i < all.Length; i++) all[i].image.color = i == chosen ? on : off; }
            static void Ring(Button[] all, int chosen) { for (int i = 0; i < all.Length; i++) all[i].transform.GetChild(0).gameObject.SetActive(i == chosen); }
        }

        void Fit()
        {
            Canvas screen = view.canvas.rootCanvas;
            Vector2 size = view.rectTransform.rect.size * screen.scaleFactor;
            studio.SetSize(size.x, size.y);
            if (view.texture != studio.Film) view.texture = studio.Film;
        }
    }
}
