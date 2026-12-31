using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.Layouts;
using UnityEngine.InputSystem.OnScreen;
using UnityEngine.UI;

namespace LilYpsi.UI
{
    /// <summary>
    /// The Left and Right pads. They are one area, so a thumb can slide from one to the other without letting
    /// go, and keeps steering when it slips off. To the game they are a controller's stick, all the way over.
    /// </summary>
    public class SteerPads : OnScreenControl, IPointerDownHandler, IPointerUpHandler, IInitializePotentialDragHandler, IDragHandler
    {
        [InputControl(layout = "Axis")]
        [SerializeField] string path;
        [SerializeField] Image left, right;
        [SerializeField] Color pressed = new(1f, 1f, 1f, 0.5f);

        const int Nobody = int.MinValue;
        int finger = Nobody;
        Color normal;

        protected override string controlPathInternal { get => path; set => path = value; }

        /// <summary>-1 left, 1 right, 0 nothing.</summary>
        public int Way { get; private set; }

        void Awake() => normal = left.color;

        protected override void OnDisable()
        {
            finger = Nobody;
            Go(0);
            base.OnDisable();
        }

        public void OnPointerDown(PointerEventData press)
        {
            finger = press.pointerId; // the newest thumb counts
            Follow(press);
        }

        public void OnInitializePotentialDrag(PointerEventData press) => press.useDragThreshold = false;

        public void OnDrag(PointerEventData press) { if (press.pointerId == finger) Follow(press); }

        public void OnPointerUp(PointerEventData press)
        {
            if (press.pointerId != finger) return;
            finger = Nobody;
            Go(0);
        }

        void Follow(PointerEventData press)
        {
            var area = (RectTransform)transform;
            Canvas screen = GetComponentInParent<Canvas>().rootCanvas;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(area, press.position, screen.renderMode == RenderMode.ScreenSpaceOverlay ? null : screen.worldCamera, out Vector2 spot);
            Go(spot.x < area.rect.center.x ? -1 : 1);
        }

        void Go(int way)
        {
            if (Way == way) return;
            Way = way;
            SendValueToControl((float)way);
            left.color = way < 0 ? pressed : normal;
            right.color = way > 0 ? pressed : normal;
        }
    }
}
