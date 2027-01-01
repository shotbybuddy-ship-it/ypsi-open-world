using UnityEngine;
using UnityEngine.Rendering;
using LilYpsi.Vehicles;

namespace LilYpsi.People
{
    public enum Pose { Idle, Walk, Sprint, Jump, Seated }

    /// <summary>
    /// The body of somebody on foot or in a car. It makes its own bones, wears a CharacterProfile, and moves the bones in
    /// code: standing, walking, sprinting, jumping and sitting at the wheel. The walk uses joint angles measured on real
    /// people. The same body shows the player, other players, and the one in the Character Creator.
    /// </summary>
    public class PersonBody : MonoBehaviour
    {
        [Tooltip("Uses this person's speed. Empty for somebody who is moved by something else.")]
        [SerializeField] WalkingPerson person;
        [SerializeField] Material material;
        [Tooltip("Always wears what the player made in the Character Creator.")]
        [SerializeField] bool isMine;
        [SerializeField] bool seated;

        /// <summary>The driver's seat, seen from the middle of the car. The left side, as in every American car.</summary>
        public static readonly Vector3 Seat = new(-0.37f, -0.16f, -0.12f);

        const float WalkUntil = 2.9f, SprintFrom = 4.1f, InAirAfter = 0.09f;

        Transform[] bones;
        Vector3[] joints;
        SkinnedMeshRenderer skin;
        Mesh mesh;
        float phase, moving, running, air, sit, offGround, lean, clock;
        string worn;
        CarController wheel;

        /// <summary>Metres per second, negative backwards.</summary>
        public float Speed { get; set; }
        public bool Jumping { get; set; }
        public bool Seated { get => seated; set => seated = value; }
        /// <summary>-1 to 1, turns the hands on the wheel.</summary>
        public float Steer { get; set; }
        public Pose Pose { get; private set; }
        public CharacterProfile Wearing { get; private set; }
        public SkinnedMeshRenderer Skin => skin;
        public Transform Of(Bone bone) => bones[(int)bone];
        /// <summary>Top of the head when standing, in metres.</summary>
        public float Height => 1.78f * BodyBuilder.SizeOf(Wearing != null && Wearing.Female);
        public Material Material { set { material = value; if (skin != null) skin.sharedMaterial = value; } }

        /// <summary>Makes a new one under something else.</summary>
        public static PersonBody Make(Transform parent, Material material, CharacterProfile profile)
        {
            var body = new GameObject("Person body").AddComponent<PersonBody>();
            body.transform.SetParent(parent, false);
            body.material = material;
            body.Wear(profile);
            return body;
        }

        void Awake()
        {
            clock = Random.value * 20f;
            wheel = GetComponentInParent<CarController>();
            if (!isMine) return;
            MyCharacter.Changed += WearMine;
            WearMine();
        }

        void OnDestroy()
        {
            if (isMine) MyCharacter.Changed -= WearMine;
            if (mesh != null) Destroy(mesh);
        }

        void WearMine() => Wear(MyCharacter.Mine);

        public void Wear(CharacterProfile profile)
        {
            profile = profile.Copy().Tidy();
            string now = profile.ToJson();
            if (now == worn) return;
            worn = now;
            Wearing = profile;
            if (bones == null) MakeBones();
            joints = BodyBuilder.Joints(profile.Female);
            for (int i = 0; i < bones.Length; i++)
            {
                int parent = BodyBuilder.Parents[i];
                bones[i].localPosition = parent < 0 ? joints[i] : joints[i] - joints[parent];
            }
            Mesh old = mesh;
            mesh = BodyBuilder.Build(profile);
            skin.sharedMesh = mesh;
            skin.sharedMaterial = material;
            // Roomy enough for every pose, so nobody has to work it out each frame.
            skin.localBounds = new Bounds(new Vector3(0f, -0.05f, 0f), new Vector3(1.7f, 2.2f, 1.7f));
            if (old != null) Destroy(old);
        }

        void MakeBones()
        {
            bones = new Transform[BodyBuilder.BoneCount];
            for (int i = 0; i < bones.Length; i++)
            {
                bones[i] = new GameObject(((Bone)i).ToString()).transform;
                int parent = BodyBuilder.Parents[i];
                bones[i].SetParent(parent < 0 ? transform : bones[parent], false);
            }
            var looks = new GameObject("Skin");
            looks.transform.SetParent(transform, false);
            skin = looks.AddComponent<SkinnedMeshRenderer>();
            (skin.bones, skin.rootBone, skin.quality, skin.updateWhenOffscreen, skin.shadowCastingMode) = (bones, bones[0], SkinQuality.Bone4, false, ShadowCastingMode.On);
        }

        void Update()
        {
            if (bones == null) return;
            if (person != null)
            {
                Speed = person.Speed;
                offGround = person.OnGround ? 0f : offGround + Time.deltaTime;
                Jumping = offGround > InAirAfter; // not on every little bump
            }
            if (wheel != null) Steer = wheel.Steering;
            Move(Time.deltaTime);
        }

        // ---- Motion ----

        // Degrees over one stride, from heel strike to heel strike. Bending forward is positive.
        static readonly float[] walkHip = { 27, 26, 23, 18, 13, 8, 3, -2, -7, -10, -11, -8, -1, 9, 19, 27, 32, 33, 31, 28 }, walkKnee = { 4, 10, 16, 18, 16, 13, 9, 6, 5, 6, 11, 21, 36, 51, 60, 59, 48, 30, 12, 3 }, walkFoot = { 0, -6, -3, 2, 5, 7, 8, 10, 11, 10, 3, -10, -18, -14, -7, -2, 1, 2, 2, 1 };
        static readonly float[] runHip = { 38, 35, 28, 19, 9, 0, -7, -12, -11, -5, 5, 17, 29, 40, 49, 54, 55, 52, 47, 42 }, runKnee = { 18, 30, 40, 43, 38, 30, 22, 19, 27, 45, 66, 86, 99, 104, 98, 82, 58, 34, 20, 15 }, runFoot = { 4, 12, 21, 23, 18, 8, -6, -18, -20, -14, -7, -2, 1, 3, 5, 6, 7, 7, 6, 5 };

        static float On(float[] curve, float part)
        {
            float x = Mathf.Repeat(part, 1f) * curve.Length;
            int i = (int)x % curve.Length;
            return Mathf.Lerp(curve[i], curve[(i + 1) % curve.Length], x - Mathf.Floor(x));
        }

        static float Ease(float keep, float dt) => 1f - Mathf.Exp(-keep * dt);

        /// <summary>Moves on by some time. Update does it by itself.</summary>
        public void Move(float dt)
        {
            float speed = Mathf.Abs(Speed);
            clock += dt;
            Pose = seated ? Pose.Seated : Jumping ? Pose.Jump : speed < 0.15f ? Pose.Idle : speed < (WalkUntil + SprintFrom) / 2f ? Pose.Walk : Pose.Sprint;
            moving = Mathf.Lerp(moving, Mathf.Clamp01(speed / 0.9f), Ease(10f, dt));
            running = Mathf.Lerp(running, Mathf.InverseLerp(WalkUntil, SprintFrom, speed), Ease(9f, dt));
            air = Mathf.Lerp(air, Jumping && !seated ? 1f : 0f, Ease(Jumping ? 12f : 16f, dt));
            sit = seated ? 1f : Mathf.Lerp(sit, 0f, Ease(20f, dt));
            lean = Mathf.Lerp(lean, Steer, Ease(8f, dt));
            float stride = Mathf.Lerp(1.42f * Mathf.Sqrt(Mathf.Max(speed, 0.1f) / 1.3f), 1.15f + 0.43f * speed, running);
            phase = Mathf.Repeat(phase + Speed * dt / Mathf.Max(stride, 0.45f), 1f);

            if (sit > 0.5f) Sit(); else Stand();
        }

        void Turn(Bone bone, float x, float y = 0f, float z = 0f) => bones[(int)bone].localRotation = Quaternion.Euler(x, y, z);

        void Stand()
        {
            float wave = phase * Mathf.PI * 2f, step = Mathf.Cos(wave), breath = Mathf.Sin(clock * 1.7f) * (1f + running);
            float still = 1f - moving, sway = Mathf.Sin(clock * 0.55f) * still;
            // Bending forward is a negative turn around x here.
            Turn(Bone.Hips, 2f + running * 6f, -step * Mathf.Lerp(4f, 8f, running) * moving, Mathf.Sin(wave) * 2.4f * moving + sway * 1.2f);
            Turn(Bone.Spine, running * 4f + breath * 0.3f, step * Mathf.Lerp(3.5f, 8f, running) * moving, -Mathf.Sin(wave) * 1.6f * moving - sway * 1.4f);
            Turn(Bone.Chest, running * 3f - breath * 0.5f, step * Mathf.Lerp(3.5f, 8f, running) * moving);
            Turn(Bone.Neck, -running * 5f, -step * Mathf.Lerp(2f, 5f, running) * moving);
            Turn(Bone.Head, -running * 6f + breath * 0.3f - 1f, -step * 2f * moving + Mathf.Sin(clock * 0.37f) * 9f * still, sway * 1.5f);

            Leg(Bone.ThighR, Bone.ShinR, Bone.FootR, phase, 1f);
            Leg(Bone.ThighL, Bone.ShinL, Bone.FootL, phase + 0.5f, -1f);
            Arm(Bone.ArmR, Bone.ForearmR, Bone.HandR, step, 1f);
            Arm(Bone.ArmL, Bone.ForearmL, Bone.HandL, -step, -1f);

            // Stand on the lower shoe. Runners float a moment between steps.
            bones[0].localPosition = joints[0];
            float low = Mathf.Min(Sole(Bone.FootL), Sole(Bone.FootR)), hop = running * moving * 0.05f * Mathf.Max(0f, Mathf.Sin((Mathf.Repeat(phase * 2f, 1f) - 0.68f) / 0.32f * Mathf.PI));
            bones[0].localPosition = joints[0] + Vector3.up * ((hop - low) * (1f - air)) + Vector3.right * (sway * 0.012f);

            void Leg(Bone thigh, Bone shin, Bone foot, float at, float side)
            {
                float hip = Mathf.Lerp(On(walkHip, at) * Mathf.Lerp(0.75f, 1f, moving), On(runHip, at), running) * moving, knee = Mathf.Lerp(On(walkKnee, at), On(runKnee, at), running) * moving, ankle = Mathf.Lerp(On(walkFoot, at), On(runFoot, at), running) * moving;
                bool lead = side > 0f;
                hip = Mathf.Lerp(hip, lead ? 46f : 8f, air);
                knee = Mathf.Lerp(knee, lead ? 72f : 38f, air);
                ankle = Mathf.Lerp(ankle, -24f, air);
                float pelvis = 2f + running * 6f;
                Turn(thigh, -hip - pelvis * still, 0f, side * (1.2f * still + 2.5f * air));
                Turn(shin, knee + 1.5f);
                Turn(foot, -ankle - 1.5f * still);
            }

            void Arm(Bone arm, Bone fore, Bone hand, float swing, float side)
            {
                // The arm goes with the other leg.
                float reach = -swing * Mathf.Lerp(20f, 38f, running) * moving + running * 8f, bend = Mathf.Lerp(8f + 10f * moving + Mathf.Max(0f, -swing) * 10f * moving, 82f, running);
                reach = Mathf.Lerp(reach, -34f, air);
                bend = Mathf.Lerp(bend, 48f, air);
                Turn(arm, reach + Mathf.Sin(clock * 0.9f + side) * 0.8f * still, 0f, side * (1.5f + 30f * air + 6f * running));
                Turn(fore, -bend, 0f, side * -6f * running);
                Turn(hand, -4f, 0f, side * -3f);
            }
        }

        // Height of the lowest point of a shoe over the feet of the person.
        float Sole(Bone foot)
        {
            Transform t = bones[(int)foot];
            float down = -joints[(int)foot].y, toe = transform.InverseTransformPoint(t.TransformPoint(new Vector3(0f, down, 0.14f))).y, heel = transform.InverseTransformPoint(t.TransformPoint(new Vector3(0f, down, -0.06f))).y;
            return Mathf.Min(toe, heel);
        }

        // At the wheel: this object is on the seat, and the hands reach forward.
        void Sit()
        {
            bones[0].localPosition = new Vector3(0f, 0.09f, 0f);
            float breath = Mathf.Sin(clock * 1.5f);
            Turn(Bone.Hips, -14f);
            Turn(Bone.Spine, 2f + breath * 0.3f, 0f, -lean * 2f);
            Turn(Bone.Chest, 4f - breath * 0.4f, lean * 4f, -lean * 2f);
            Turn(Bone.Neck, 4f);
            Turn(Bone.Head, 3f, lean * 14f + Mathf.Sin(clock * 0.4f) * 5f);
            foreach (float side in new[] { -1f, 1f })
            {
                bool right = side > 0f;
                Turn(right ? Bone.ThighR : Bone.ThighL, -72f, side * 7f);
                Turn(right ? Bone.ShinR : Bone.ShinL, right ? 48f : 56f);
                Turn(right ? Bone.FootR : Bone.FootL, 4f);
                float up = lean * side * -13f; // one hand up, one down
                Turn(right ? Bone.ArmR : Bone.ArmL, -44f + up, 0f, side * 9f);
                Turn(right ? Bone.ForearmR : Bone.ForearmL, -46f + up * 0.4f, side * -16f);
                Turn(right ? Bone.HandR : Bone.HandL, 12f, side * -20f, side * 40f);
            }
        }
    }
}
