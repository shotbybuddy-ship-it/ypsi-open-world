using LilYpsi.Vehicles;
using UnityEngine;

namespace LilYpsi.People
{
    public enum Pose { Idle, Walk, Sprint, Jump, Seated, Down, Bench }

    /// <summary>
    /// The body of somebody on foot or in a car. It shows the fit, colourway, hat, shades, chain and bag of a CharacterProfile,
    /// and plays the animations from Mixamo: standing, walking, sprinting, jumping, sitting at the wheel, and
    /// fighting. Flinching from a hit, sitting on a bench and eating are done with the bones, because there are no clips for them. The same body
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
        static readonly int blendId = Animator.StringToHash("Blend"), rateId = Animator.StringToHash("Rate"), jumpId = Animator.StringToHash("Jump"), seatedId = Animator.StringToHash("Seated"), armedId = Animator.StringToHash("Armed"), emoteId = Animator.StringToHash("Emote"), whichId = Animator.StringToHash("Which"), fightId = Animator.StringToHash("Fighting"), downId = Animator.StringToHash("Down"), swingId = Animator.StringToHash("Swing");
        static readonly int[] punchIds = { Animator.StringToHash("Punch 0"), Animator.StringToHash("Punch 1"), Animator.StringToHash("Punch 2") };
        /// <summary>Where the jab, hook and elbow begin in their clips, in seconds: without most of the slow wind-up.</summary>
        static readonly float[] punchFrom = { 0.08f, 0.1f, 0.34f };
        /// <summary>A bench to sit on: how high it is, and how far its middle is behind the spot where the feet stand.</summary>
        public const float BenchHigh = 0.46f, BenchBehind = 0.56f;
        const float HipsOverBench = 0.1f, BiteTime = 1.5f;
        const float FlinchFor = 0.42f, KickFor = 0.16f;

        FitRig rig;
        float moving, running, offGround, lean;
        string worn;
        Vector3 flinchWay;
        float flinch, flinchLeft, kickLeft;
        CarController wheel;
        bool studio;
        float sunk, chewed;
        GameObject food;
        static Mesh bun;
        Vector3 size = Vector3.one; // not every model from Mixamo is as big as the others

        /// <summary>Metres per second, negative backwards.</summary>
        public float Speed { get; set; }
        public bool Jumping { get; set; }
        public bool Seated { get => seated; set => seated = value; }
        /// <summary>The pistol is out and aims ahead, standing or moving.</summary>
        public bool Armed { get; set; }
        /// <summary>Fists up. Only seen while standing.</summary>
        public bool Fighting { get; set; }
        /// <summary>Knocked out: falls down and stays there.</summary>
        public bool Down { get; set; }
        /// <summary>On a bench or a stool behind them, see BenchHigh and BenchBehind.</summary>
        public bool Sitting { get; set; }
        /// <summary>Something to eat in the right hand, sitting or standing.</summary>
        public bool Eating { get; set; }
        /// <summary>How far down the pistol points, in degrees.</summary>
        public float AimPitch { get; set; }
        /// <summary>The end of the barrel, or about where it would be.</summary>
        public Vector3 Muzzle => rig != null && rig.sidearm != null && rig.sidearm.activeInHierarchy ? rig.sidearm.transform.TransformPoint(FitRig.MuzzleAt) : transform.TransformPoint(new Vector3(0.12f, 1.42f, 0.6f));
        public bool Flinching => flinchLeft > 0f;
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
            bool bench = Sitting && !Down && !seated, sits = seated || bench;
            sunk = bench ? Mathf.MoveTowards(sunk, 1f, dt * 3f) : 0f;
            chewed = Eating ? chewed + dt : 0f;
            Pose = Down ? Pose.Down : seated ? Pose.Seated : bench ? Pose.Bench : Jumping ? Pose.Jump : speed < 0.15f ? Pose.Idle : speed < (WalkUntil + SprintFrom) / 2f ? Pose.Walk : Pose.Sprint;
            moving = Mathf.Lerp(moving, Mathf.Clamp01(speed / 0.9f), Ease(10f, dt));
            running = Mathf.Lerp(running, Mathf.InverseLerp(WalkUntil, SprintFrom, speed), Ease(9f, dt));
            lean = Mathf.Lerp(lean, Steer, Ease(8f, dt));
            Vector2 clips = Wearing.Female ? HerClipSpeeds : ClipSpeeds;
            // Feet that do not slide: the clip goes as fast as the ground. Walking backwards plays it backwards.
            float rate = Mathf.Clamp(speed / Mathf.Lerp(clips.x, clips.y, running), 0.6f, 1.9f) * (Speed < 0f ? -1f : 1f);
            Animator a = rig.animator;
            a.SetFloat(blendId, moving + running);
            a.SetFloat(rateId, moving < 0.05f ? 1f : rate);
            a.SetBool(jumpId, Jumping && !sits);
            a.SetBool(seatedId, sits);
            bool drawn = Armed && !sits && !Down && !Eating;
            a.SetBool(armedId, drawn && !Jumping);
            a.SetBool(fightId, Fighting && !drawn && !sits && !Down && !Eating);
            a.SetBool(downId, Down && !seated);
            if (rig.sidearm != null && rig.sidearm.activeSelf != drawn) rig.sidearm.SetActive(drawn);
            flinchLeft -= dt;
            kickLeft -= dt;
            rig.BagHidden = sits; // the back of a bench is a wall
        }

        /// <summary>Moves on by some time, without waiting for the game. Update does it by itself.</summary>
        public void Move(float dt)
        {
            Tell(dt);
            rig.animator.Update(dt);
            LateUpdate();
        }

        /// <summary>0 jab, 1 hook, 2 elbow.</summary>
        /// <param name="speed">Slower when out of breath.</param>
        public void Punch(int stage, float speed = 1f)
        {
            if (rig == null || !rig.animator.isActiveAndEnabled) return;
            rig.animator.SetFloat(swingId, speed);
            rig.animator.CrossFadeInFixedTime(punchIds[stage], 0.07f, 0, punchFrom[stage]);
        }

        /// <summary>Hit by something: the upper body snaps away from it and comes back.</summary>
        public void Flinch(Vector3 way, float strength = 1f)
        {
            if (flinchLeft > FlinchFor * 0.6f) return; // the same hit, heard twice
            (flinchWay, flinch, flinchLeft) = (new Vector3(way.x, 0f, way.z).normalized, strength, FlinchFor);
        }

        /// <summary>The pistol jumps up after a shot.</summary>
        public void Kick() => kickLeft = KickFor;

        /// <summary>0 taunt, 1 taunt with a wave of the hand. Only while standing. For the emotes of a later milestone.</summary>
        public void Emote(int which)
        {
            rig.animator.SetInteger(whichId, which);
            rig.animator.SetTrigger(emoteId);
        }

        void LateUpdate()
        {
            if (rig == null) return;
            ShowFood(Eating && !seated && !Down);
            // The car is a bit small for people. Nobody notices that whoever sits in it is too, and a cap stays under the roof.
            rig.transform.localScale = size * (seated ? SeatedSize : 1f);
            rig.transform.localRotation = Quaternion.Euler(seated ? -Recline : 0f, 0f, 0f);
            if (!seated)
            {
                rig.transform.localPosition = Vector3.up * rig.lift;
                if (Sitting && !Down) OnBench();
                else if (rig.skin.isVisible && !Down) Lean();
                if (Eating && !Down && rig.skin.isVisible) Bite();
                return;
            }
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

        // The clip sits in a car. On a bench the hips go on the wood, the feet on the ground and the hands on the knees.
        void OnBench()
        {
            Vector3 hips = transform.InverseTransformPoint(rig.hips.position) - rig.transform.localPosition, seat = new(0f, BenchHigh + HipsOverBench, -BenchBehind);
            rig.transform.localPosition = Vector3.Lerp(Vector3.up * rig.lift, seat - hips, Mathf.SmoothStep(0f, 1f, sunk));
            if (!rig.skin.isVisible) return;
            foreach (float side in new[] { -1f, 1f })
            {
                bool left = side < 0f;
                Transform foot = Of(left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot), toes = Of(left ? HumanBodyBones.LeftToes : HumanBodyBones.RightToes);
                Reach(Of(left ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg), Of(left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg), foot, transform.TransformPoint(new Vector3(side * 0.12f, 0.1f, -0.1f)), transform.forward + transform.up * 0.5f);
                if (toes != null) foot.rotation = Quaternion.FromToRotation(toes.position - foot.position, transform.TransformDirection(new Vector3(side * 0.15f, -0.45f, 1f))) * foot.rotation;
                Hand(left, new Vector3(side * 0.15f, BenchHigh + 0.17f, -0.22f));
            }
        }

        // The elbow points down and out.
        void Hand(bool left, Vector3 spot) => Reach(Of(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm), Of(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm), Of(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand),
            transform.TransformPoint(spot), transform.TransformDirection(new Vector3(left ? -0.6f : 0.6f, -1f, -0.3f)));

        // The right hand goes up to the mouth and down again, and the head comes to meet it.
        void Bite()
        {
            float up = Mathf.SmoothStep(0f, 1f, Mathf.Sin(chewed / BiteTime * Mathf.PI * 2f - Mathf.PI / 2f) * 0.9f + 0.5f);
            rig.head.Rotate(transform.right, 12f * up, Space.World);
            Vector3 mouth = transform.InverseTransformPoint(rig.head.position) + new Vector3(0.05f, -0.08f, 0.17f), chest = transform.InverseTransformPoint(rig.chest.position) + new Vector3(0.16f, -0.08f, 0.3f);
            Hand(false, Vector3.Lerp(chest, mouth, up));
            Transform hand = Of(HumanBodyBones.RightHand), finger = Of(HumanBodyBones.RightMiddleProximal);
            // The fingers point up and in, to the mouth.
            if (finger != null) hand.rotation = Quaternion.FromToRotation(finger.position - hand.position, transform.TransformDirection(new Vector3(-0.45f, 0.9f, 0.1f))) * hand.rotation;
            if (food != null) food.transform.SetPositionAndRotation(finger != null ? Vector3.LerpUnclamped(hand.position, finger.position, 1.15f) : hand.position, transform.rotation);
        }

        void ShowFood(bool show)
        {
            if (show && food == null)
            {
                food = new GameObject("Food", typeof(MeshFilter), typeof(MeshRenderer));
                food.transform.SetParent(transform, false);
                food.GetComponent<MeshFilter>().sharedMesh = bun != null ? bun : bun = MakeBun();
                food.GetComponent<MeshRenderer>().sharedMaterial = GearSet.Get.strap;
            }
            if (food != null && food.activeSelf != show) food.SetActive(show);
        }

        // A bun with something in it: three soft layers.
        static Mesh MakeBun()
        {
            const int around = 12;
            (float y, float wide, Color colour)[] rings = { (-0.035f, 0.03f, Crust), (-0.03f, 0.05f, Crust), (-0.01f, 0.055f, Crust), (-0.01f, 0.062f, Meat), (0.008f, 0.062f, Meat), (0.008f, 0.056f, Crust), (0.03f, 0.046f, Crust), (0.043f, 0.02f, Crust), (0.045f, 0.001f, Crust) };
            var points = new System.Collections.Generic.List<Vector3>();
            var ups = new System.Collections.Generic.List<Vector3>();
            var colours = new System.Collections.Generic.List<Color>();
            var faces = new System.Collections.Generic.List<int>();
            for (int r = 0; r < rings.Length; r++)
                for (int i = 0; i < around; i++)
                {
                    float a = i * Mathf.PI * 2f / around;
                    var p = new Vector3(Mathf.Cos(a) * rings[r].wide, rings[r].y, Mathf.Sin(a) * rings[r].wide);
                    points.Add(p);
                    ups.Add(new Vector3(p.x, p.y * 1.5f, p.z).normalized);
                    colours.Add(rings[r].colour);
                    if (r == 0) continue;
                    int here = r * around + i, next = r * around + (i + 1) % around;
                    faces.AddRange(new[] { here, next, here - around, next, next - around, here - around });
                }
            return new Mesh { name = "Bun", vertices = points.ToArray(), normals = ups.ToArray(), colors = colours.ToArray(), uv = new Vector2[points.Count], triangles = faces.ToArray() };
        }
        static readonly Color Crust = new(0.62f, 0.37f, 0.15f, 0.1f), Meat = new(0.24f, 0.11f, 0.06f, 0.1f);

        // On top of the clip: aiming up and down, the recoil, and flinching.
        void Lean()
        {
            if (Armed && AimPitch != 0f) rig.chest.Rotate(transform.right, Mathf.Clamp(AimPitch, -40f, 40f), Space.World);
            if (kickLeft > 0f)
            {
                float part = kickLeft / KickFor;
                rig.chest.Rotate(transform.right, -3f * part, Space.World);
                Of(HumanBodyBones.RightLowerArm).Rotate(transform.right, -11f * part, Space.World);
            }
            if (flinchLeft <= 0f || flinchWay == Vector3.zero) return;
            float gone = 1f - flinchLeft / FlinchFor, much = flinch * (gone < 0.2f ? gone / 0.2f : 1f - Mathf.SmoothStep(0f, 1f, (gone - 0.2f) / 0.8f));
            Vector3 axis = Vector3.Cross(Vector3.up, flinchWay);
            rig.chest.Rotate(axis, 24f * much, Space.World);
            rig.head.Rotate(axis, 18f * much, Space.World);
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
