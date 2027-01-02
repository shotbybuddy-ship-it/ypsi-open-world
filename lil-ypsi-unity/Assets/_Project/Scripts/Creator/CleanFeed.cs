using System.Collections.Generic;
using LilYpsi.Admin;
using LilYpsi.Core;
using LilYpsi.UI;
using UnityEngine;

namespace LilYpsi.Creator
{
    /// <summary>
    /// The clean picture for filming: H, or a button in the staff menu, hides everything that is drawn over the city, with the
    /// names of players and the light beacons. A menu that opens always shows, so nobody can get stuck in front of an
    /// empty screen. The loading screen and the black of a front door stay too.
    /// </summary>
    [DefaultExecutionOrder(60)] // after everything that shows something
    public class CleanFeed : MonoBehaviour
    {
        [SerializeField] AdminActions actions;
        [SerializeField] JumpMenu jump;

        static readonly int beacons = Shader.PropertyToID("_CityCleanFeed");
        static readonly HashSet<string> stays = new() { "Loading screen", "House fade" };
        readonly List<Canvas> hidden = new();
        float since;

        /// <summary>Filming without anything over the picture.</summary>
        public bool On { get; private set; }
        /// <summary>Nothing shows right now. Not while a menu is open.</summary>
        public bool Hiding { get; private set; }

        public bool Set(bool on)
        {
            if (on && !actions.Access.Ready) return false;
            (On, since) = (on, Time.unscaledTime);
            Apply();
            return true;
        }

        void Start() => actions.Access.Changed += () => { if (!actions.Access.Ready) Set(false); };

        void OnDisable() { On = false; Apply(); }

        void Update()
        {
            if (Controls.CleanFeed.WasPressedThisFrame() && !Controls.MenuInFront && actions.Access.Ready) Set(!On);
            // A phone has no H: any tap brings the buttons back.
            else if (On && GameSettings.TouchControls && !Controls.MenuInFront && Time.unscaledTime - since > 1f && Controls.Press.WasPressedThisFrame()) Set(false);
        }

        void LateUpdate() { if (On || Hiding) Apply(); }

        void Apply()
        {
            bool hide = On && !Controls.MenuInFront && !(jump != null && jump.Open);
            if (hide)
            {
                // Every frame, because somebody can come into the city while it is on.
                foreach (Canvas c in FindObjectsByType<Canvas>())
                {
                    if (!c.enabled || !c.isRootCanvas || stays.Contains(c.name)) continue;
                    c.enabled = false;
                    hidden.Add(c);
                }
            }
            else if (Hiding)
            {
                foreach (Canvas c in hidden) if (c != null) c.enabled = true;
                hidden.Clear();
            }
            if (Hiding == hide) return;
            Hiding = hide;
            Shader.SetGlobalFloat(beacons, hide ? 1f : 0f);
        }
    }
}
