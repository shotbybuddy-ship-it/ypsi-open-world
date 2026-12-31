using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;

namespace LilYpsi.UI
{
    /// <summary>Turns fingers or the mouse on the big map into sliding, zooming and tapping. Places are in pixels of the screen.</summary>
    public class MapTouch : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IInitializePotentialDragHandler, IDragHandler, IScrollHandler
    {
        readonly Dictionary<int, Vector2> fingers = new();
        Vector2 start;
        bool moved;

        /// <summary>From here to there.</summary>
        public event Action<Vector2, Vector2> Slid;
        /// <summary>This many times bigger, around this spot.</summary>
        public event Action<float, Vector2> Zoomed;
        public event Action<Vector2> Tapped;

        // A finger is never quite still.
        static float Still => Screen.height / 45f;

        void OnDisable() => fingers.Clear();

        public void OnPointerDown(PointerEventData press)
        {
            fingers[press.pointerId] = press.position;
            moved = fingers.Count > 1; // two fingers never tap
            start = press.position;
        }

        public void OnInitializePotentialDrag(PointerEventData press) => press.useDragThreshold = false;

        public void OnDrag(PointerEventData press)
        {
            if (!fingers.TryGetValue(press.pointerId, out Vector2 old)) return;
            Vector2 now = press.position;
            if (!moved && (now - start).magnitude < Still) return;
            moved = true;
            fingers[press.pointerId] = now;
            if (fingers.Count == 1) { Slid?.Invoke(old, now); return; }
            Vector2 other = fingers.First(f => f.Key != press.pointerId).Value;
            Slid?.Invoke((old + other) / 2f, (now + other) / 2f);
            Zoomed?.Invoke(Mathf.Clamp(Vector2.Distance(now, other) / Mathf.Max(Vector2.Distance(old, other), 1f), 0.5f, 2f), (now + other) / 2f);
        }

        public void OnPointerUp(PointerEventData press)
        {
            if (!fingers.Remove(press.pointerId)) return;
            if (!moved && fingers.Count == 0 && press.button == PointerEventData.InputButton.Left) Tapped?.Invoke(press.position);
        }

        public void OnScroll(PointerEventData wheel) => Zoomed?.Invoke(Mathf.Exp(Mathf.Clamp(wheel.scrollDelta.y, -3f, 3f) * 0.08f), wheel.position);
    }
}
