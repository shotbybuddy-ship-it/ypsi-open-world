using LilYpsi.Combat;
using LilYpsi.Core;
using LilYpsi.Player;
using UnityEngine;
using UnityEngine.UI;

namespace LilYpsi.UI
{
    /// <summary>HP, rounds, the crosshair, red edges when something hurts, and the words when the player is knocked out.</summary>
    public class CombatHud : MonoBehaviour
    {
        [SerializeField] PlayerCombat combat;
        [SerializeField] GetInAndOut player;
        [SerializeField] YberHud news;
        [SerializeField] Image part, edges;
        [SerializeField] Text words, rounds;
        [SerializeField] GameObject weapon, crosshair, knockedOut;
        [SerializeField] Image[] ticks;
        [SerializeField] Text big, why;

        static readonly Color well = new(0.9f, 0.27f, 0.3f), heals = new(0.45f, 0.9f, 0.5f), low = new(1f, 0.16f, 0.12f), plain = new(1f, 1f, 1f, 0.9f), onSomebody = new(1f, 0.3f, 0.2f, 1f);
        const float Low = 0.3f;

        float red, healed, mark;

        public string Words => words.text;
        public string Rounds => weapon.activeSelf ? rounds.text : "";
        /// <summary>How much of the bar is filled, 0 to 1.</summary>
        public float Part => part.rectTransform.anchorMax.x;
        public bool CrosshairShows => crosshair.activeInHierarchy;
        public bool KnockedOutShows => knockedOut.activeInHierarchy;
        public string KnockedOutWords => big.text + " " + why.text;

        void Start()
        {
            PlayerHealth health = combat.Health;
            health.Changed += by => { if (by < 0f) red = Mathf.Min(1f, red + 0.35f - by / 60f); else healed = 1f; };
            health.WentDown += (police, where) =>
            {
                big.text = police ? "BUSTED" : "KNOCKED OUT";
                why.text = (police ? "The YPD put you on the ground.\n" : "") + $"You wake up at {where}";
            };
            health.WokeUp += fee => news.Tell(fee > 0 ? $"All patched up. The clinic took ${fee}" : "All patched up, on the house", fee == 0);
            combat.Landed += _ => mark = 1f;
        }

        void LateUpdate()
        {
            PlayerHealth health = combat.Health;
            float dt = Time.unscaledDeltaTime;
            (red, healed, mark) = (Mathf.MoveTowards(red, 0f, dt * 1.6f), Mathf.MoveTowards(healed, 0f, dt), Mathf.MoveTowards(mark, 0f, dt * 6f));
            if (Mathf.Abs(Part - health.Part) > 0.001f) part.rectTransform.anchorMax = new Vector2(health.Part, 1f);
            part.color = health.Part < Low ? low : Color.Lerp(well, heals, healed);
            int hp = Mathf.CeilToInt(health.Level - 0.001f);
            Say(words, GameSettings.TouchControls ? $"{hp} HP" : $"Health  {hp}");

            // On a phone the rounds are on the Reload button.
            bool armed = combat.Armed && player.Walking;
            Show(weapon, armed && !GameSettings.TouchControls);
            if (armed) Say(rounds, combat.Pistol.Reloading ? "Reloading..." : $"Pistol  {combat.Pistol.Loaded} / {combat.Pistol.Spare}");
            Show(crosshair, armed && combat.Ready);
            if (crosshair.activeSelf)
            {
                Color now = combat.OnTarget ? onSomebody : plain;
                foreach (Image tick in ticks) tick.color = now;
                crosshair.transform.localScale = Vector3.one * (1f + 0.5f * mark);
            }
            float glow = Mathf.Max(red, !health.Down && health.Part < Low ? 0.28f + 0.12f * Mathf.Sin(Time.unscaledTime * 5f) : 0f);
            Show(edges.gameObject, glow > 0.01f);
            edges.color = new Color(0.9f, 0.05f, 0.03f, glow * 0.75f);
            Show(knockedOut, health.Down);
        }

        static void Say(Text text, string now) { if (text.text != now) text.text = now; }
        static void Show(GameObject thing, bool show) { if (thing.activeSelf != show) thing.SetActive(show); }
    }
}
