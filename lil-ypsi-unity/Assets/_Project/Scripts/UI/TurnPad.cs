using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace LilYpsi.UI
{
    /// <summary>Turns something by dragging sideways over it.</summary>
    public class TurnPad : MonoBehaviour, IDragHandler
    {
        const float FullTurn = 420f; // degrees for the width of the screen

        /// <summary>Degrees.</summary>
        public event Action<float> Turned;

        public void OnDrag(PointerEventData finger) => Turned?.Invoke(-finger.delta.x / Screen.width * FullTurn);
    }
}
