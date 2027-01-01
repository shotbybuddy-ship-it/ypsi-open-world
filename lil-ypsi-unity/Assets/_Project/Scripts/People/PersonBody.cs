using LilYpsi.Vehicles;
using UnityEngine;

namespace LilYpsi.People
{
    public enum Pose { Idle, Walk, Sprint, Jump, Seated }

    /// <summary>
    /// The body of somebody on foot or in a car. It shows the fit, colourway, hat, shades, chain and bag of a CharacterProfile,
    /// and plays the animations from Mixamo: standing, walking, sprinting, jumping and sitting at the wheel. The same body
    /// shows the player, other players, passengers, and the one in the Character Creator.
    /// </summary>
    public class PersonBody : MonoBehaviour
    {
        [Tooltip("Uses this person's speed. Empty for somebody who is moved by something else.")]
        [SerializeField] WalkingPerson person;
        [Tooltip("Always wears what the player made in the Character Creator.")]
        [SerializeField] bool isMine;
        [SerializeField] bool seated;

        /// <summary>The driver's seat, seen from the middle of the car. The left side, as in every American car.</summary>
        public static readonly Vector3 Seat = new(-0.355f, -0.13f, -0.08f);
        /// <summary>The middle of the steering wheel and the floor under the pedals, seen from the seat.</summary>
        static readonly Vector3 Wheel = new(-0.015f, 0.64f, 0.19f), Pedals = new(0f, 0.085f, 0.64f);
        /// <summary>How fast the walking and running clips really go, in metres per second. The steps are sped up to match.</summary>
        public static readonly Vector2 ClipSpeeds = new(1.57f, 4.1f), HerClipSpeeds = new(1.57f, 3.54f);

        const float WalkUntil = 2.9f, SprintFrom = 4.1f, InAirAfter = 0.09f, HipsOverSeat = 0.28f, SeatedSize = 0.89f, Recline = 10f;
        static readonly int blendId = Animator.StringToHash("Blend"), rateId = Animator.StringToHash("Rate"), jumpId = Animator.StringToHash("Jump"), seatedId = Animator.StringToHash("Seated"), armedId = Animator.StringToHash("Armed"), emoteId = Animator.StringToHash("Emote"), whichId = Animator.StringToHash("Which");

        FitRig rig;
        float moving, running, offGround, lean;
        string worn;
        CarController wheel;
        bool studio;
        Vector3 size = Vector3.one; // not every model from Mixamo is as big as the others

        /// <summary>Metres per second, negative backwards.</summary>
        public float Speed { get; set; }
        public bool Jumping { get; set; }
        public bool Seated { get => seated; set => seated = value; }
        /// <summary>Officers only: stands with the pistol out, aiming ahead. Not while walking.</summary>
        public bool Armed { get; set; }
        /// <summary>Which of Uniforms an officer wears, or -1 for everybody else.</summary>
        public int Uniform { get; private set; } = -1;
        /// <summary>The officers from Mixamo, in Resources/Officers: two for patrols, and SWAT for three stars.</summary>
        public static readonly string[] Uniforms = { "Ch15", "Ch18", "Swat" };
        public const int Swat = 2;
        /// <summary>-1 to 1, leans and looks into the bend.</summary>
        public float Steer { get; set; }
        public Pose Pose { get; private set; }
        public CharacterProfile Wearing { get; private set; }
        /// <summary>The character itself, with its bones and what hangs on them.</summary>
        public FitRig Rig => rig;
        public Transform Of(HumanBodyBones bone) => rig.animator.GetBoneTransform(bone);
        /// <summary>Top of the head when standing, in metres.</summary>
        public float Height => rig != null ? rig.height : 1.78f;
        /// <summary>Lit by the lamp of the Character Creator.</summary>
        public bool InStudio { set { studio = value; if (rig != null) rig.Studio = value; } }

        /// <summary>Makes a new one under something else.</summary>
        public static PersonBody Make(Transform parent, CharacterProfile profile)
        {
            var body = new GameObject("Person body").AddComponent<PersonBody>();
            body.transform.SetParent(parent, false);
            body.Wear(profile);
            return body;
        }

        /// <summary>A police officer instead of a character from the wardrobe.</summary>
        /// <param name="person">Who it follows, or null when something else sets Speed.</param>
        public static PersonBody MakeOfficer(Transform parent, int uniform, WalkingPerson person = null)
        {
            var body = new GameObject("Officer body").AddComponent<PersonBody>();
            body.transform.SetParent(parent, false);
            body.person = person;
            body.WearUniform(uniform);
            return body;
        }

        public void WearUniform(int uniform)
        {
            uniform = Mathf.Clamp(uniform, 0, Uniforms.Length - 1);
            if (Uniform == uniform) return;
            (Uniform, Wearing, worn) = (uniform, new CharacterProfile(), null);
            Put(Resources.Load<FitRig>("Officers/" + Uniforms[uniform]));
            if (rig != null) rig.Dress(Wearing);
        }

        void Awake()
        {
            wheel = GetComponentInParent<CarController>();
            if (!isMine) return;
            MyCharacter.Changed += WearMine;
            WearMine();
        }

        void OnDestroy()
        {
            if (isMine) MyCharacter.Changed -= WearMine;
        }

        void WearMine() => Wear(MyCharacter.Mine);

        public void Wear(CharacterProfile profile)
        {
            profile = profile.Copy().Tidy();
            string now = profile.ToJson();
            if (now == worn) return;
            worn = now;
            bool same = rig != null && Wearing.fit == profile.fit;
            Wearing = profile;
            if (!same) Put(Resources.Load<FitRig>("Fits/" + profile.Fit.File)); // only the fits that somebody wears are in memory
            rig.Dress(profile);
            if (studio) rig.Studio = true;
        }

        void Put(FitRig prefab)
        {
            if (rig != null) { rig.gameObject.SetActive(false); if (Application.isPlaying) Destroy(rig.gameObject); else DestroyImmediate(rig.gameObject); }
            rig = null;
            if (prefab == null && Uniform >= 0) return; // a copy of the project without the Mixamo files: nobody to see
            rig = Instantiate(prefab, transform, false);
            rig.transform.localPosition = Vector3.up * rig.lift;
            size = rig.transform.localScale;
        }

        void Update()
        {
            if (rig == null) return;
            if (person != null)
            {
                Speed = person.Speed;
                offGround = person.OnGround ? 0f : offGround + Time.deltaTime;
                Jumping = offGround > InAirAfter; // not on every little bump
            }
            if (wheel != null) Steer = wheel.Steering;
            Tell(Time.deltaTime);
        }

        static float Ease(float keep, float dt) => 1f - Mathf.Exp(-keep * dt);

        // Tells the animator what this person is doing.
        void Tell(float dt)
        {
            float speed = Mathf.Abs(Speed);
            Pose = seated ? Pose.Seated : Jumping ? Pose.Jump : speed < 0.15f ? Pose.Idle : speed < (WalkUntil + SprintFrom) / 2f ? Pose.Walk : Pose.Sprint;
            moving = Mathf.Lerp(moving, Mathf.Clamp01(speed / 0.9f), Ease(10f, dt));
            running = Mathf.Lerp(running, Mathf.InverseLerp(WalkUntil, SprintFrom, speed), Ease(9f, dt));
            lean = Mathf.Lerp(lean, Steer, Ease(8f, dt));
            Vector2 clips = Wearing.Female ? HerClipSpeeds : ClipSpeeds;
            // Feet that do not slide: the clip goes as fast as the ground. Walking backwards plays it backwards.
            float rate = Mathf.Clamp(speed / Mathf.Lerp(clips.x, clips.y, running), 0.6f, 1.9f) * (Speed < 0f ? -1f : 1f);
            Animator a = rig.animator;
            a.SetFloat(blendId, moving + running);
            a.SetFloat(rateId, moving < 0.05f ? 1f : rate);
            a.SetBool(jumpId, Jumping && !seated);
            a.SetBool(seatedId, seated);
            if (Uniform >= 0)
            {
                bool aims = Armed && speed < 0.6f && !Jumping;
                a.SetBool(armedId, aims);
                if (rig.sidearm != null && rig.sidearm.activeSelf != aims) rig.sidearm.SetActive(aims);
            }
            rig.BagHidden = seated;
        }

        /// <summary>Moves on by some time, without waiting for the game. Update does it by itself.</summary>
        public void Move(float dt)
        {
            Tell(dt);
            rig.animator.Update(dt);
            LateUpdate();
        }

        /// <summary>0 taunt, 1 taunt with a wave of the hand. Only while standing. For the emotes of a later milestone.</summary>
        public void Emote(int which)
        {
            rig.animator.SetInteger(whichId, which);
            rig.animator.SetTrigger(emoteId);
        }

        void LateUpdate()
        {
            if (rig == null) return;
            // The car is a bit small for people. Nobody notices that whoever sits in it is too, and a cap stays under the roof.
            rig.transform.localScale = size * (seated ? SeatedSize : 1f);
            rig.transform.localRotation = Quaternion.Euler(seated ? -Recline : 0f, 0f, 0f);
            if (!seated) { rig.transform.localPosition = Vector3.up * rig.lift; return; }
            // Everybody sits with their hips in the same place, however long their legs are.
            Vector3 hips = transform.InverseTransformPoint(rig.hips.position) - rig.transform.localPosition;
            rig.transform.localPosition = Vector3.up * HipsOverSeat - hips;
            if (!rig.skin.isVisible) return; // nobody sees it, and then the animator does not put the bones back
            rig.head.Rotate(transform.right, Recline * 0.8f, Space.World); // leans back, but looks at the road
            rig.chest.Rotate(transform.forward, -lean * 4f, Space.World);
            rig.head.Rotate(transform.up, lean * 16f, Space.World);
            // The clip was made for a bigger car. In ours the feet go on the floor and the hands on the wheel.
            foreach (float side in new[] { -1f, 1f })
            {
                bool left = side < 0f;
                Reach(Of(left ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg), Of(left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg), Of(left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot),
                    transform.TransformPoint(Pedals + Vector3.right * (side * 0.12f)), transform.up);
                Vector3 hold = Quaternion.AngleAxis(-lean * 35f, Vector3.forward) * new Vector3(side * 0.14f, 0f, 0f);
                Reach(Of(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm), Of(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm), Of(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand),
                    transform.TransformPoint(Wheel + hold), transform.TransformDirection(new Vector3(side * 0.5f, -1f, 0f)));
            }
        }

        // Bends an arm or a leg so that its end is at a spot. The elbow or knee goes the way of "bend". The hand or foot keeps its turn.
        static void Reach(Transform root, Transform middle, Transform end, Vector3 spot, Vector3 bend)
        {
            float upper = Vector3.Distance(root.position, middle.position), lower = Vector3.Distance(middle.position, end.position);
            Quaternion turn = end.rotation;
            Vector3 way = spot - root.position, straight = way.normalized;
            float far = Mathf.Clamp(way.magnitude, Mathf.Abs(upper - lower) + 0.01f, (upper + lower) * 0.995f);
            float along = (upper * upper + far * far - lower * lower) / (2f * far);
            Vector3 joint = root.position + straight * along + Vector3.ProjectOnPlane(bend, straight).normalized * Mathf.Sqrt(Mathf.Max(0f, upper * upper - along * along));
            root.rotation = Quaternion.FromToRotation(middle.position - root.position, joint - root.position) * root.rotation;
            middle.rotation = Quaternion.FromToRotation(end.position - middle.position, root.position + straight * far - middle.position) * middle.rotation;
            end.rotation = turn;
        }
    }
}
