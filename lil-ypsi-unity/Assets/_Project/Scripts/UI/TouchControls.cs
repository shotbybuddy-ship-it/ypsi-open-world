using LilYpsi.Core;
using LilYpsi.Jobs;
using LilYpsi.Player;
using LilYpsi.Streaming;
using UnityEngine;
using UnityEngine.InputSystem.OnScreen;
using UnityEngine.UI;

namespace LilYpsi.UI
{
    /// <summary>
    /// The buttons on the screen for phones. A stick on the left and E and Y on the right, with the pedals
    /// only while driving. They are Unity's OnScreenStick and OnScreenButton, which act as a controller, so
    /// they press the same actions in Controls as everything else. Hidden in menus and while loading.
    /// </summary>
    public class TouchControls : MonoBehaviour
    {
        [SerializeField] ChunkStreamer streamer;
        [SerializeField] GetInAndOut player;
        [SerializeField] YberJobs yber;
        [Tooltip("Everything. The pedals are inside it.")]
        [SerializeField] GameObject all;
        [SerializeField] GameObject pedals;
        [SerializeField] OnScreenStick stick;
        [SerializeField] OnScreenButton gas, brake, use, duty;
        [SerializeField] LookPad look;
        [SerializeField] Text useWord;

        Button dutyButton;

        public bool Visible => all.activeInHierarchy;
        public bool PedalsVisible => pedals.activeInHierarchy;
        public OnScreenStick Stick => stick;
        public OnScreenButton Gas => gas;
        public OnScreenButton Brake => brake;
        public OnScreenButton Use => use;
        public OnScreenButton Yber => duty;
        public LookPad Look => look;
        public string UseWord => useWord.text;

        void Awake()
        {
            dutyButton = duty.GetComponent<Button>();
            Show(all, false);
        }

        // After the game has decided who is walking, driving or in a menu.
        void LateUpdate()
        {
            bool show = GameSettings.TouchControls && !Controls.InMenu && !streamer.Covered;
            // A stick that is hidden while it is held would stay pushed.
            if (!show && all.activeSelf) ((RectTransform)stick.transform).anchoredPosition = Vector2.zero;
            Show(all, show);
            if (!show) return;
            Show(pedals, !player.Walking);
            if (useWord.text != player.UseWord) useWord.text = player.UseWord;
            if (dutyButton.interactable != yber.CanSwitch) dutyButton.interactable = yber.CanSwitch;
        }

        static void Show(GameObject thing, bool show) { if (thing.activeSelf != show) thing.SetActive(show); }
    }
}
