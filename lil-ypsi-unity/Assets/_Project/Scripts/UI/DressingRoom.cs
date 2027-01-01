using LilYpsi.Core;
using LilYpsi.People;
using UnityEngine;
using UnityEngine.UI;

namespace LilYpsi.UI
{
    /// <summary>A menu with the player's character in it, live, that can be turned by dragging. Common to the Character Creator and the clothing shops.</summary>
    public abstract class DressingRoom : MenuPanel
    {
        [SerializeField] RawImage view;
        [SerializeField] TurnPad turn;

        protected const float FromFront = 158f, FromBehind = 318f;

        protected CharacterProfile draft;
        protected Studio studio;
        int cityLayers;
        Camera city;

        public Studio Studio => studio;
        /// <summary>What is on the character right now. Nothing of it is kept by itself.</summary>
        public CharacterProfile Draft => draft;

        protected override void Awake()
        {
            base.Awake();
            turn.Turned += degrees => { if (studio != null) studio.Turn(degrees); };
        }

        protected void OpenRoom(bool pause)
        {
            draft = MyCharacter.Mine.Copy();
            studio = Studio.Make(draft);
            city = Camera.main;
            (cityLayers, city.cullingMask) = (city.cullingMask, 0); // nobody sees the city now
            SetOpen(true);
            if (pause) Controls.Paused = true;
        }

        protected void CloseRoom(bool paused)
        {
            SetOpen(false);
            if (paused) Controls.Paused = false;
            Tidy();
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            Tidy();
        }

        void Tidy()
        {
            if (studio == null) return;
            view.texture = null;
            Destroy(studio.gameObject);
            studio = null;
            if (city != null) city.cullingMask = cityLayers;
            Resources.UnloadUnusedAssets(); // the fits that were only tried on
        }

        /// <summary>Shows the part of the body where these things are worn.</summary>
        protected void LookAt(Slot slot)
        {
            switch (slot)
            {
                case Slot.Hat or Slot.HatColour: studio.Frame(1.38f, 1.96f, 0.58f); break;
                case Slot.Shades: studio.Frame(1.46f, 1.86f, 0.44f); break;
                case Slot.Chain: studio.Frame(1.12f, 1.78f, 0.66f); break;
                case Slot.Bag: studio.Frame(0.7f, 1.95f, 1.05f); break;
                default: studio.Frame(0f, 1.95f, 1.1f); break;
            }
        }

        /// <summary>The picture is as sharp as the place where it is shown. Call it every frame.</summary>
        protected void FitView()
        {
            Canvas screen = view.canvas.rootCanvas;
            Vector2 size = view.rectTransform.rect.size * screen.scaleFactor;
            studio.SetSize(size.x, size.y);
            if (view.texture != studio.Film) view.texture = studio.Film;
        }
    }
}
