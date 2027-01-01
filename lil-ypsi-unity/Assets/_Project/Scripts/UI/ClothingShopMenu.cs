using System.Linq;
using LilYpsi.Core;
using LilYpsi.People;
using LilYpsi.Town;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LilYpsi.UI
{
    /// <summary>
    /// The menu of a clothing shop. Tap a thing to see it on your own character. Something you own is put on right away; for
    /// the rest there is one big button with the price. Bought things are worn at once and are yours for good.
    /// </summary>
    public class ClothingShopMenu : DressingRoom
    {
        [Header("The rows are the buttons of the menu. The tabs are in the order of Slots")]
        [SerializeField] Button[] tabs;
        [SerializeField] ScrollRect scroll;
        [SerializeField] Text title, cash, note;
        [SerializeField] Button buy, leave;
        [SerializeField] Color off = new(0.125f, 0.19f, 0.275f), on = new(0.1f, 0.45f, 0.27f), picked = new(0.42f, 0.31f, 0.06f), owned = new(0.56f, 0.93f, 0.58f), price = new(0.98f, 0.79f, 0.25f);

        public static readonly Slot[] Slots = { Slot.Fit, Slot.Colourway, Slot.Hat, Slot.HatColour, Slot.Shades, Slot.Chain, Slot.Bag };
        public static readonly string[] TabNames = { "Fits", "Colors", "Hats", "Hat colors", "Shades", "Chains", "Bags" };

        ClothingShops shops;
        WearItem trying;

        public Slot Now { get; private set; }
        public Button[] Tabs => tabs;
        public Button Buy => buy;
        public Button Leave => leave;
        public ScrollRect Scroll => scroll;
        public string Title => title.text;
        public string Cash => cash.text;
        public string BuyWords => buy.GetComponentInChildren<Text>().text;
        /// <summary>What is being looked at and not owned yet, or null.</summary>
        public WearItem Trying => trying;
        /// <summary>What is on this page, in the order of the rows.</summary>
        public WearItem[] Choices => Wardrobe.Of(Now).Where(i => i.Slot != Slot.Fit || i.Frame == (Frame)MyCharacter.Mine.frame).ToArray();

        protected override void Awake()
        {
            base.Awake();
            for (int i = 0; i < tabs.Length; i++) { Slot slot = Slots[i]; tabs[i].onClick.AddListener(() => Show(slot)); }
            buy.onClick.AddListener(Pay);
            leave.onClick.AddListener(Back);
        }

        protected override void Update()
        {
            if (!Open) return;
            FitView();
            base.Update();
        }

        public void Show(ClothingShops at)
        {
            if (Open || at.Here == null) return;
            shops = at;
            title.text = at.Here.name;
            OpenRoom(true);
            studio.Face(FromFront);
            Show(Slot.Fit);
            FitView();
        }

        protected override void Back() => CloseRoom(true);

        public void Show(Slot slot)
        {
            if ((slot == Slot.Bag) != (Now == Slot.Bag)) studio.Face(slot == Slot.Bag ? FromBehind : FromFront);
            Now = slot;
            trying = null;
            LookAt(slot);
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = 1f;
            Refresh();
        }

        protected override void Choose(int number)
        {
            WearItem[] all = Choices;
            if (number >= all.Length) return;
            WearItem item = all[number];
            trying = MyCharacter.Closet.Owns(item) ? null : item;
            if (trying == null) MyCharacter.Save(MyCharacter.Mine.Copy().PutOn(item));
            Refresh();
        }

        void Pay()
        {
            if (trying == null || !shops.Buy(trying)) return;
            trying = null;
            Refresh();
        }

        void Refresh()
        {
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            // One new thing at a time, over what is really worn: what you see is what you get for the price on the button.
            draft = MyCharacter.Mine.Copy();
            if (trying != null) draft.PutOn(trying);
            studio.Body.Wear(draft);

            cash.text = $"${shops.Wallet.Cash:N0}";
            for (int i = 0; i < tabs.Length; i++) tabs[i].image.color = Slots[i] == Now ? on : off;
            WearItem[] all = Choices;
            for (int i = 0; i < buttons.Length; i++)
            {
                buttons[i].gameObject.SetActive(i < all.Length);
                if (i >= all.Length) continue;
                WearItem item = all[i];
                bool mine = MyCharacter.Closet.Owns(item), worn = MyCharacter.Mine[Now] == item.Number;
                Text[] words = buttons[i].GetComponentsInChildren<Text>(true); // name, price
                words[0].text = item.Name;
                words[1].text = worn && mine ? "Wearing" : mine ? "Owned" : $"${item.Price}";
                words[1].color = mine ? owned : price;
                buttons[i].image.color = item == trying ? picked : worn && mine ? on : off;
                Image dot = buttons[i].transform.Find("Swatch").GetComponent<Image>();
                dot.gameObject.SetActive(Now is Slot.Colourway or Slot.HatColour);
                if (Now == Slot.Colourway) dot.color = Wardrobe.Colourways[item.Number].top;
                else if (Now == Slot.HatColour) dot.color = Wardrobe.HatColours[item.Number];
            }
            var list = scroll.content;
            list.sizeDelta = new Vector2(list.sizeDelta.x, all.Length * RowStep);

            int missing = trying == null ? 0 : trying.Price - shops.Wallet.Cash;
            buy.interactable = trying != null && missing <= 0;
            buy.GetComponentInChildren<Text>().text = trying == null ? "Tap something to try it on" : missing > 0 ? $"${trying.Price}:  need ${missing:N0} more" : $"Buy  ${trying.Price}";
            note.text = trying != null ? "Trying on: " + trying.Name : Now == Slot.Colourway ? "A color goes with every fit" : Now == Slot.HatColour ? "A color goes with caps and skullies" : "Yours to keep once you buy it";
        }

        /// <summary>From one row to the next.</summary>
        public const float RowStep = 50f;
    }
}
