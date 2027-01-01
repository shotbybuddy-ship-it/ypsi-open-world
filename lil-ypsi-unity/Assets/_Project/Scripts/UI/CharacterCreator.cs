using System.Linq;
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
    /// and can be turned by dragging. On the right: name and gender, and a page each for the full fit with its colourway, hat,
    /// shades, chain and bag. Things the player does not own show their price and cannot be put on: they are sold in the
    /// clothing shops, and a line says so.
    /// Done saves it. Esc leaves everything as it was, except the first time, when there is nothing to go back to.
    /// </summary>
    public class CharacterCreator : DressingRoom
    {
        public enum Page { Me, Fit, Hat, Shades, Chain, Bag }

        [Header("In the order of Page")]
        [SerializeField] Button[] tabs;
        [SerializeField] GameObject mePage, stylePage;
        [SerializeField] TypeField nameField;
        [SerializeField] Button[] frames, colours;
        [SerializeField] Text colourName, hint;
        [SerializeField] Button random, done;
        [SerializeField] SpawnPicker picker;
        [SerializeField] Color off = new(0.125f, 0.19f, 0.275f), on = new(0.1f, 0.45f, 0.27f), locked = new(0.07f, 0.09f, 0.12f);

        readonly Random luck = new();
        WearItem asked;

        public Page Now { get; private set; }
        public Button[] Tabs => tabs;
        public Button[] Frames => frames;
        public Button[] Colours => colours;
        public Button Random => random;
        public Button Done => done;
        public TypeField NameField => nameField;
        /// <summary>Where to get what is locked. Empty when nothing on the page is.</summary>
        public string Hint => hint.text;

        protected override void Awake()
        {
            base.Awake();
            Every(tabs, i => Show((Page)i));
            Every(frames, i => Change(() => Be((Frame)i)));
            Every(colours, i => Change(() => Colour(i)));
            random.onClick.AddListener(() => Change(() => draft.Shuffle(luck, (Frame)draft.frame, MyCharacter.Closet.Owns)));
            done.onClick.AddListener(Keep);
            nameField.Done += _ =>
            {
                if (draft == null) return;
                draft.name = CharacterProfile.CleanName(nameField.Value);
                nameField.Value = draft.name;
            };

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
            FitView();
            if (!nameField.Editing) base.Update();
        }

        public void Show()
        {
            if (Open) return;
            OpenRoom(!picker.Waiting);
            nameField.Value = draft.name;
            Show(Page.Me);
            FitView();
        }

        void Close()
        {
            nameField.End(false);
            CloseRoom(!picker.Waiting);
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
            if ((page == Page.Bag) != (Now == Page.Bag)) studio.Face(page == Page.Bag ? FromBehind : FromFront);
            Now = page;
            asked = null;
            mePage.SetActive(page == Page.Me);
            stylePage.SetActive(page != Page.Me);
            LookAt(page == Page.Me ? Slot.Fit : Slot);
            Refresh();
        }

        /// <summary>What can be chosen on this page, in the order of the buttons.</summary>
        WearItem[] Choices => Now == Page.Me ? new WearItem[0] : Wardrobe.Of(Slot).Where(i => i.Slot != Slot.Fit || i.Frame == (Frame)draft.frame).ToArray();
        Slot Slot => (Slot)((int)Now - 1);

        protected override void Choose(int number)
        {
            WearItem[] all = Choices;
            if (number >= all.Length) return;
            if (!MyCharacter.Closet.Owns(all[number])) { Locked(all[number]); return; }
            Change(() => draft[Slot] = all[number].Number);
        }

        void Colour(int number)
        {
            WearItem dye = Wardrobe.Of(Dyes)[number];
            if (MyCharacter.Closet.Owns(dye)) draft[Dyes] = number; else Locked(dye);
        }

        // Only the page of fits and the page of hats have colours.
        Slot Dyes => Now == Page.Fit ? Slot.Colourway : Slot.HatColour;

        void Locked(WearItem item)
        {
            asked = item;
            Refresh();
        }

        // The other gender has other fits.
        void Be(Frame who)
        {
            if ((Frame)draft.frame == who) return;
            draft.frame = (int)who;
            draft = MyCharacter.Closet.Allow(draft.Tidy());
        }

        void Change(System.Action how)
        {
            asked = null;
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
            if (Now == Page.Me) return;
            WearItem[] all = Choices;
            for (int i = 0; i < buttons.Length; i++)
            {
                buttons[i].gameObject.SetActive(i < all.Length);
                if (i >= all.Length) continue;
                bool owned = MyCharacter.Closet.Owns(all[i]);
                buttons[i].GetComponentInChildren<Text>().text = owned ? all[i].Name : $"{all[i].Name}  ${all[i].Price}";
                buttons[i].image.color = !owned ? locked : draft[Slot] == all[i].Number ? on : off;
            }
            Color[] paint = Now == Page.Fit ? Wardrobe.Colourways.Select(c => c.top).ToArray() : Now == Page.Hat && draft.hat > 0 ? Wardrobe.HatColours : new Color[0];
            for (int i = 0; i < colours.Length; i++)
            {
                colours[i].gameObject.SetActive(i < paint.Length);
                if (i >= paint.Length) continue;
                WearItem dye = Wardrobe.Of(Dyes)[i];
                colours[i].image.color = paint[i];
                colours[i].GetComponentInChildren<Text>(true).text = MyCharacter.Closet.Owns(dye) ? "" : "$" + dye.Price;
            }
            colourName.text = Now == Page.Fit ? "Colorway: " + Wardrobe.Colourways[draft.colourway].name : paint.Length > 0 ? "Color: " + Wardrobe.HatDyes[draft.hatColour].Name : "";
            bool locks = all.Any(i => !MyCharacter.Closet.Owns(i)) || paint.Length > 0 && Wardrobe.Of(Dyes).Any(i => !MyCharacter.Closet.Owns(i));
            hint.text = asked != null ? $"{asked.Name} is ${asked.Price} at the Clothing Shop. Look for the hanger on the map." : locks ? "Locked drip is sold at the Clothing Shops. Look for the hanger on the map." : "";
            Ring(colours, Now == Page.Fit ? draft.colourway : draft.hatColour);

            void Mark(Button[] all, int chosen) { for (int i = 0; i < all.Length; i++) all[i].image.color = i == chosen ? on : off; }
            static void Ring(Button[] all, int chosen) { for (int i = 0; i < all.Length; i++) all[i].transform.GetChild(0).gameObject.SetActive(i == chosen); }
        }

    }
}
