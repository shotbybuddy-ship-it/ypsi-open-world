using LilYpsi.Core;
using UnityEngine;
using UnityEngine.UI;

namespace LilYpsi.UI
{
    /// <summary>The player's cash, top right. What was just paid or earned shows under it for a moment.</summary>
    public class CashHud : MonoBehaviour
    {
        [SerializeField] Wallet wallet;
        [SerializeField] Text cash, change;
        [SerializeField] Color paid = new(1f, 0.45f, 0.4f), earned = new(0.5f, 0.95f, 0.55f);

        const float ShowFor = 3f, FadeTime = 0.6f;
        [Tooltip("Things that can be under the cash. What was paid goes under the lowest one that shows.")]
        [SerializeField] RectTransform[] under = { };
        float hideAt;

        /// <summary>What is on the screen now.</summary>
        public string Shown => cash.text;

        void Start()
        {
            wallet.Changed += Show;
            cash.text = Dollars(wallet.Cash);
            change.text = "";
        }

        void OnDestroy() => wallet.Changed -= Show;

        static string Dollars(int amount) => "$" + amount.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);

        void Show(int amount)
        {
            cash.text = Dollars(wallet.Cash);
            change.text = (amount < 0 ? "- " : "+ ") + Dollars(Mathf.Abs(amount));
            change.color = amount < 0 ? paid : earned;
            hideAt = Time.unscaledTime + ShowFor;
        }

        void Update()
        {
            if (change.text == "") return;
            RectTransform purse = (RectTransform)transform;
            float low = purse.anchoredPosition.y - purse.rect.height;
            foreach (RectTransform r in under)
                if (r.gameObject.activeSelf && Mathf.Abs(r.anchoredPosition.x - purse.anchoredPosition.x) < 60f) low = Mathf.Min(low, r.anchoredPosition.y - r.rect.height);
            var place = new Vector2(change.rectTransform.anchoredPosition.x, low - purse.anchoredPosition.y + purse.rect.height - 1f);
            if (change.rectTransform.anchoredPosition != place) change.rectTransform.anchoredPosition = place;
            float left = Mathf.Clamp01((hideAt - Time.unscaledTime) / FadeTime);
            Color colour = change.color;
            if (colour.a != left) { colour.a = left; change.color = colour; }
            if (left <= 0f) change.text = "";
        }
    }
}
