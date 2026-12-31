using LilYpsi.Core;
using LilYpsi.People;
using UnityEngine;

namespace LilYpsi.Player
{
    /// <summary>The player walks, runs and jumps, from any device in Controls.</summary>
    [RequireComponent(typeof(WalkingPerson))]
    public class PlayerWalkInput : MonoBehaviour
    {
        WalkingPerson person;

        void Awake() => person = GetComponent<WalkingPerson>();

        // While a menu is open these are all zero, so the person stands still.
        void Update() => person.SetInput(Controls.Walk.ReadValue<float>(), Controls.Turn.ReadValue<float>(), Controls.Run.IsPressed(), Controls.Jump.WasPressedThisFrame());
    }
}
