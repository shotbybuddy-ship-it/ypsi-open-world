using LilYpsi.Core;
using UnityEngine;
using UnityEngine.EventSystems;

namespace LilYpsi.UI
{
    /// <summary>The empty part of the screen where a finger drags the view around. One finger at a time.</summary>
    public class LookPad : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IInitializePotentialDragHandler, IDragHandler
    {
        const int Nobody = int.MinValue;
        int finger = Nobody;

        void OnDisable() => finger = Nobody;

        public void OnPointerDown(PointerEventData press)
        {
            if (finger == Nobody) finger = press.pointerId;
        }

        public void OnPointerUp(PointerEventData press)
        {
            if (finger == press.pointerId) finger = Nobody;
        }

        // Follow the finger from the first bit of movement.
        public void OnInitializePotentialDrag(PointerEventData press) => press.useDragThreshold = false;

        public void OnDrag(PointerEventData press)
        {
            if (finger == press.pointerId) Controls.Drag(press.delta / Mathf.Max(Screen.height, 1));
        }
    }
}
