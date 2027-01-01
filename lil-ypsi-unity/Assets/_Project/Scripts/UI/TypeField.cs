using System;
using LilYpsi.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LilYpsi.UI
{
    /// <summary>
    /// A line to type in. In the browser a real text field of the page lies over it while typing (TypeBox.jslib), so a phone
    /// shows its keyboard. In the editor the letters come from the keyboard. While typing, no key does anything else.
    /// </summary>
    public class TypeField : MonoBehaviour, IPointerDownHandler
    {
        [SerializeField] Text words;
        [SerializeField] int most = 16;
        [Tooltip("Shown in grey while it is empty.")]
        [SerializeField] string hint = "";

        static readonly Color Ink = Color.white, Faint = new(1f, 1f, 1f, 0.45f);
        string value = "", before = "";
        int startedAt;

        public bool Editing { get; private set; }
        public string Value { get => value; set { this.value = value ?? ""; Show(); } }
        /// <summary>Typing is over. True when the player pressed Enter.</summary>
        public event Action<bool> Done;

#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern void LilYpsiTypeOpen(string text, int most, float left, float top, float wide, float high);
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern int LilYpsiTypeState();
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern string LilYpsiTypeText();
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern void LilYpsiTypeClose();
#endif

        void OnEnable() => Show();
        void OnDisable() => End(false, true);

        // Already when the finger goes down: a browser only shows its keyboard during a touch.
        public void OnPointerDown(PointerEventData press) => Begin();

        public void Begin()
        {
            if (Editing || !isActiveAndEnabled) return;
            (Editing, before, startedAt) = (true, value, Time.frameCount);
            Controls.SetTyping(true);
#if UNITY_WEBGL && !UNITY_EDITOR
            WebGLInput.captureAllKeyboardInput = false;
            var corners = new Vector3[4];
            ((RectTransform)transform).GetWorldCorners(corners);
            LilYpsiTypeOpen(value, most, corners[0].x / Screen.width, 1f - corners[1].y / Screen.height, (corners[2].x - corners[0].x) / Screen.width, (corners[1].y - corners[0].y) / Screen.height);
#else
            Controls.Typed += Put;
#endif
            Show();
        }

        /// <param name="forget">Back to what it was before.</param>
        public void End(bool entered, bool forget = false)
        {
            if (!Editing) return;
            Editing = false;
#if UNITY_WEBGL && !UNITY_EDITOR
            if (!forget) value = Short(LilYpsiTypeText());
            LilYpsiTypeClose();
            WebGLInput.captureAllKeyboardInput = true;
#else
            Controls.Typed -= Put;
#endif
            if (forget) value = before;
            Controls.SetTyping(false);
            Show();
            Done?.Invoke(entered);
        }

        string Short(string text) => text.Length > most ? text[..most] : text;

        void Put(char letter)
        {
            if (letter is '\r' or '\n') { End(true); return; }
            if (letter == '\u001b') { End(false, true); return; }
            if (letter is '\b' or '\u007f') { if (value.Length > 0) value = value[..^1]; }
            else if (!char.IsControl(letter) && value.Length < most) value += letter;
            Show();
        }

        void Update()
        {
            if (!Editing) return;
#if UNITY_WEBGL && !UNITY_EDITOR
            int state = LilYpsiTypeState();
            if (state > 1) { End(state == 2, state == 3); return; }
#endif
            // A press anywhere else is the end of it too.
            if (Time.frameCount > startedAt + 1 && Controls.Press.WasPressedThisFrame()) { End(false); return; }
            Show();
        }

        void Show()
        {
            if (words == null) return;
            bool empty = value.Length == 0;
            string now = Editing ? value + (Time.unscaledTime % 1f < 0.5f ? "|" : "") : empty ? hint : value;
            if (words.text != now) words.text = now;
            words.color = empty && !Editing ? Faint : Ink;
        }
    }
}
