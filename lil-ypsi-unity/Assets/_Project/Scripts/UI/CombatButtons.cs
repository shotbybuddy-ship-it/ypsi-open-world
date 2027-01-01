using LilYpsi.Combat;
using LilYpsi.Core;
using LilYpsi.Crime;
using UnityEngine;
using UnityEngine.InputSystem.OnScreen;
using UnityEngine.UI;

namespace LilYpsi.UI
{
    /// <summary>
    /// The buttons of a fight on a phone: Hit or Fire, the other weapon, and Reload with the rounds on it. Only on foot. On an
    /// upright phone everything is drawn half as big, so there they move up into the free space and get bigger.
    /// </summary>
    public class CombatButtons : MonoBehaviour
    {
        [SerializeField] PlayerCombat combat;
        [SerializeField] JailManager jail;
        [SerializeField] OnScreenButton attack, swap, reload;
        [SerializeField] Text attackWord, swapWord, reloadWord;

        // From the bottom right corner, in the units of the canvas: where, and how big.
        static readonly (Vector2 at, float size)[] sideways = { (new(-152f, 70f), 96f), (new(-260f, 132f), 58f), (new(-260f, 68f), 58f) };
        static readonly (Vector2 at, float size)[] upright = { (new(-24f, 330f), 164f), (new(-204f, 330f), 118f), (new(-338f, 330f), 118f) };

        bool? stands;

        public OnScreenButton Attack => attack;
        public OnScreenButton Swap => swap;
        public OnScreenButton Reload => reload;
        public string AttackWord => attackWord.text;
        public string ReloadWord => reloadWord.text;

        void LateUpdate()
        {
            Place();
            bool foot = combat.Ready, armed = foot && combat.Armed;
            Show(attack.gameObject, foot);
            Show(swap.gameObject, foot && jail.State != Custody.Jailed);
            Show(reload.gameObject, armed);
            if (!foot) return;
            Say(attackWord, armed ? "Fire" : "Hit");
            Say(swapWord, armed ? "Fists" : "Pistol");
            if (armed) Say(reloadWord, combat.Pistol.Reloading ? "..." : $"Reload\n{combat.Pistol.Loaded}/{combat.Pistol.Spare}");
        }

        void Place()
        {
            Rect screen = ((RectTransform)transform).rect;
            bool now = screen.height > screen.width * 1.15f;
            if (stands == now) return;
            stands = now;
            OnScreenButton[] all = { attack, swap, reload };
            for (int i = 0; i < all.Length; i++)
            {
                (Vector2 at, float size) = (now ? upright : sideways)[i];
                var r = (RectTransform)all[i].transform;
                (r.anchoredPosition, r.sizeDelta) = (at, Vector2.one * size);
            }
            attackWord.fontSize = now ? 34 : 23;
            swapWord.fontSize = reloadWord.fontSize = now ? 26 : 14;
        }

        static void Say(Text text, string now) { if (text.text != now) text.text = now; }
        static void Show(GameObject thing, bool show) { if (thing.activeSelf != show) thing.SetActive(show); }
    }
}
