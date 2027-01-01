using LilYpsi.Town;
using UnityEngine;
using UnityEngine.UI;

namespace LilYpsi.UI
{
    /// <summary>The menu of a diner: what there is, what it costs and how much HP it gives back.</summary>
    public class DinerMenu : MenuPanel
    {
        [SerializeField] Text title, about, cash;
        [SerializeField] Button close;

        DinerManager diner;
        Dish[] dishes;

        public string Title => title.text;
        public string About => about.text;
        public string Cash => cash.text;
        public Button CloseButton => close;

        protected override void Awake()
        {
            base.Awake();
            close.onClick.AddListener(Back);
        }

        public void Show(DinerManager at)
        {
            if (Open || at.Here == null) return;
            (diner, dishes) = (at, Dish.MenuOf(at.Here.kind));
            title.text = at.Here.name;
            about.text = at.Here.about;
            cash.text = $"You have ${at.Wallet.Cash:N0}     Health {Mathf.CeilToInt(at.Health.Level)} / {at.Health.Most:0}";
            for (int i = 0; i < buttons.Length; i++)
            {
                Text[] words = buttons[i].GetComponentsInChildren<Text>(true); // name, about, price
                words[0].text = dishes[i].name;
                words[1].text = dishes[i].About;
                words[2].text = "$" + dishes[i].price;
                buttons[i].interactable = at.Wallet.CanPay(dishes[i].price);
            }
            SetOpen(true);
        }

        protected override void Choose(int number)
        {
            if (diner.Buy(dishes[number])) SetOpen(false);
        }

        protected override void Back() => SetOpen(false);
    }
}
