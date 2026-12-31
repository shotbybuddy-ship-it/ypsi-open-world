using System.Collections.Generic;
using LilYpsi.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LilYpsi.UI
{
    /// <summary>
    /// A menu that stops the game's controls while it is open. Its rows work with the mouse, a finger, the
    /// number keys, and with arrows and Enter or a controller.
    /// </summary>
    public abstract class MenuPanel : MonoBehaviour
    {
        [SerializeField] protected GameObject panel;
        [SerializeField] protected Button[] buttons;

        int openedAt;

        public bool Open => panel.activeSelf;
        public IReadOnlyList<Button> Buttons => buttons;

        protected virtual void Awake()
        {
            panel.SetActive(false);
            for (int i = 0; i < buttons.Length; i++)
            {
                int number = i;
                buttons[i].onClick.AddListener(() => Choose(number));
            }
        }

        protected virtual void OnDisable() => Controls.SetMenu(this, false);

        protected virtual void Update()
        {
            // The press that opened the menu must not also choose something in it.
            if (!Open || Time.frameCount == openedAt) return;
            if (Controls.Back.WasPressedThisFrame()) { Back(); return; }
            for (int i = 0; i < buttons.Length && i < Controls.Rows.Count; i++)
                if (Controls.Rows[i].WasPressedThisFrame() && buttons[i].interactable) { Choose(i); return; }
        }

        protected abstract void Choose(int number);
        protected virtual void Back() { }

        protected void SetOpen(bool open)
        {
            panel.SetActive(open);
            Controls.SetMenu(this, open);
            openedAt = Time.frameCount;
            EventSystem events = EventSystem.current;
            if (events == null) return;
            // Only in menus. While playing, the arrows drive and must not move through old buttons.
            events.sendNavigationEvents = open;
            Button first = open ? System.Array.Find(buttons, b => b.interactable) : null;
            events.SetSelectedGameObject(first != null ? first.gameObject : null);
        }
    }
}
