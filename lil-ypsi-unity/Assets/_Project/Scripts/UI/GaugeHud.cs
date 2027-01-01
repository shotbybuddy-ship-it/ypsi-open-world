using LilYpsi.Core;
using LilYpsi.Player;
using LilYpsi.Town;
using UnityEngine;
using UnityEngine.UI;

namespace LilYpsi.UI
{
    /// <summary>
    /// One slim gauge at the minimap: gas in the car, energy on foot. It also tells what G does with a gas can,
    /// and a tap on it does the same. At a pump a second bar shows the dollars running.
    /// </summary>
    public class GaugeHud : MonoBehaviour
    {
        [SerializeField] FuelManager fuel;
        [SerializeField] DinerManager diners;
        [SerializeField] GetInAndOut player;
        [SerializeField] YberHud news;
        [SerializeField] Button button;
        [SerializeField] Image icon, part;
        [SerializeField] Sprite gasIcon, energyIcon;
        [SerializeField] Text words, more;
        [SerializeField] GameObject pumpBar;
        [SerializeField] RectTransform pumpPart;
        [SerializeField] Text pumpWords;

        static readonly Color gas = new(0.98f, 0.79f, 0.25f), low = new(1f, 0.5f, 0.2f), empty = new(1f, 0.25f, 0.2f), fit = new(0.45f, 0.85f, 0.55f), kick = new(0.4f, 0.85f, 1f), tired = new(1f, 0.55f, 0.45f);

        public string Words => words.text;
        public string More => more.text;
        public string PumpWords => pumpBar.activeSelf ? pumpWords.text : "";
        public bool ShowsGas => icon.sprite == gasIcon;
        /// <summary>How much of the bar is filled, 0 to 1.</summary>
        public float Part => part.rectTransform.anchorMax.x;
        public Button Button => button;

        void Start()
        {
            fuel.Said += news.Tell;
            diners.Said += news.Tell;
            button.onClick.AddListener(fuel.UseCan);
        }

        void LateUpdate()
        {
            news.OverMenus = diners.Eating;
            bool touch = GameSettings.TouchControls;
            if (player.Walking)
            {
                Energy e = diners.Energy;
                Show(energyIcon, e.Level / Energy.Full, e.Winded ? tired : e.Boosted ? kick : fit, "Energy", Mathf.CeilToInt(e.Level - 0.001f), touch);
            }
            else
            {
                FuelTank tank = fuel.Tank;
                bool blink = tank.Percent <= 10 && Mathf.Repeat(Time.unscaledTime, 1f) < 0.5f;
                Show(gasIcon, tank.Level / FuelTank.Full, tank.Percent <= 10 ? blink ? empty : low : tank.Percent <= 20 ? low : gas, "Gas", tank.Percent, touch);
            }
            // There is a button for the can on a phone, and no room for more words.
            Say(more, touch ? "" : fuel.Can == FuelManager.CanUse.Buy ? $"G  Gas can ${FuelManager.CanPrice}" : fuel.Can == FuelManager.CanUse.Pour ? $"G  Use gas can ({fuel.Cans})"
                : player.Walking ? diners.Energy.Boosted ? $"Sprint +{(diners.Energy.BoostSpeed - 1f) * 100f:0}%   {Dish.Clock(diners.Energy.BoostLeft)}" : "" : fuel.Cans > 0 ? fuel.Cans == 1 ? "1 gas can" : $"{fuel.Cans} gas cans" : "");

            if (pumpBar.activeSelf != fuel.Pumping) pumpBar.SetActive(fuel.Pumping);
            if (!fuel.Pumping) return;
            Say(pumpWords, $"Lil-Fill   ${fuel.Meter.Paid}   {fuel.Tank.Percent}%");
            pumpPart.anchorMax = new Vector2(fuel.Tank.Level / FuelTank.Full, 1f);
        }

        void Show(Sprite sprite, float full, Color colour, string name, int percent, bool touch)
        {
            if (icon.sprite != sprite) icon.sprite = sprite;
            if (part.color != colour) part.color = colour;
            if (Mathf.Abs(part.rectTransform.anchorMax.x - full) > 0.002f) part.rectTransform.anchorMax = new Vector2(full, 1f);
            Say(words, touch ? percent + "%" : $"{name}  {percent}%");
        }

        static void Say(Text text, string now) { if (text.text != now) text.text = now; }
    }
}
