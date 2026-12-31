using UnityEngine;

namespace LilYpsi.People
{
    /// <summary>Swings the arms and legs of a simple block person to match the walking speed.</summary>
    public class WalkAnimation : MonoBehaviour
    {
        [SerializeField] WalkingPerson person;
        [SerializeField] Transform leftLeg, rightLeg, leftArm, rightArm;
        [Tooltip("Metres covered by two steps.")]
        [SerializeField] float stride = 1.7f;

        float phase, swing;

        void Update()
        {
            float speed = Mathf.Abs(person.Speed);
            phase = Mathf.Repeat(phase + person.Speed / (stride + speed * 0.15f) * Mathf.PI * 2f * Time.deltaTime, Mathf.PI * 2f);
            swing = Mathf.Lerp(swing, Mathf.Clamp(speed * 14f, 0f, 48f), 1f - Mathf.Exp(-10f * Time.deltaTime));

            float angle = Mathf.Sin(phase) * swing;
            leftLeg.localRotation = Quaternion.Euler(angle, 0f, 0f);
            rightLeg.localRotation = Quaternion.Euler(-angle, 0f, 0f);
            leftArm.localRotation = Quaternion.Euler(-angle * 0.8f, 0f, 0f);
            rightArm.localRotation = Quaternion.Euler(angle * 0.8f, 0f, 0f);
        }
    }
}
