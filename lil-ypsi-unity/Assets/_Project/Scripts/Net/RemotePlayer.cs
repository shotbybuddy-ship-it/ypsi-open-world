using LilYpsi.Combat;
using LilYpsi.Crime;
using LilYpsi.People;
using LilYpsi.Vehicles;
using UnityEngine;
using UnityEngine.UI;

namespace LilYpsi.Net
{
    /// <summary>
    /// Another player in our city: their character, their car, and their name over it. It only shows what comes in over
    /// the line. It has no physics, so a bad connection can never push our car around.
    /// </summary>
    public class RemotePlayer : MonoBehaviour, ITarget
    {
        const float SeeFrom = 450f, SameHouse = 25f, NameFrom = 70f, ClosestName = 9f;
        static readonly Color Plain = new(1f, 1f, 1f, 0.95f), StaffGold = new(0.98f, 0.79f, 0.25f, 1f);

        Peer peer;
        PersonBody body, driver;
        RemoteCar car;
        RemotePolice cops;
        Transform sign, eye;
        Text words;
        bool down;
        float struckAt = -100f;

        public Peer Peer => peer;
        public PersonBody Body => body;
        public PersonBody Driver => driver;
        public RemoteCar Car => car;
        public RemotePolice Cops => cops;
        public string NameShown => words.text;
        public bool Driving { get; private set; }
        /// <summary>In a house. Only somebody in the same one sees them.</summary>
        public bool Inside { get; private set; }
        /// <summary>Where this player is now, feet or car.</summary>
        public Vector3 Position { get; private set; }

        public Vector3 Feet => Position;
        public float Tall => body.Height;
        public bool CanBeHit => body.gameObject.activeInHierarchy && !Driving && !down;
        /// <summary>Our player hit this one. Their own game decides what it does to them.</summary>
        public event System.Action<HitKind, Vector3, float> Struck;

        public void Take(HitKind kind, Vector3 way, float strength)
        {
            struckAt = Time.time;
            body.Flinch(way, kind == HitKind.Elbow ? 1.4f : 1f);
            Struck?.Invoke(kind, way, strength);
        }

        void OnEnable() => Targets.Add(this);
        void OnDisable() => Targets.Remove(this);

        /// <summary>Shows what this player or an officer after them just did.</summary>
        internal void Fight(FightNews news, CombatEffects effects)
        {
            if (!body.gameObject.activeInHierarchy) return;
            Vector3 chest = Position + Vector3.up * 1.3f;
            switch (news.what)
            {
                case FightNews.What.Punch:
                    body.Punch(news.number);
                    effects.Play(Sound.SoundBank.Swing, chest, 0.5f);
                    break;
                case FightNews.What.Shot:
                    body.Kick();
                    effects.Shot(body.Armed ? body.Muzzle : news.from, news.to);
                    break;
                case FightNews.What.CopShot:
                    cops.Kick(news.number);
                    effects.Shot(news.from, news.to);
                    break;
                case FightNews.What.Reload: effects.Play(Sound.SoundBank.Reload, chest, 0.7f); break;
                case FightNews.What.WasHit:
                    body.Flinch(news.way, news.kind == HitKind.Elbow ? 1.4f : 1f);
                    if (news.kind != HitKind.Bullet && Time.time - struckAt > 0.6f) effects.Blow(chest, news.kind == HitKind.Elbow); // ours was shown already
                    break;
            }
        }

        public static RemotePlayer Make(Peer peer, RemoteCar carPrefab, Font font, PoliceCar cruiser = null)
        {
            var made = new GameObject("Player " + peer.id).AddComponent<RemotePlayer>();
            made.peer = peer;
            made.body = PersonBody.Make(made.transform, peer.look);
            made.car = Instantiate(carPrefab, made.transform, false);
            made.driver = PersonBody.Make(made.car.transform, peer.look);
            made.driver.transform.localPosition = PersonBody.Seat;
            made.driver.Seated = true;
            made.cops = new GameObject("Police").AddComponent<RemotePolice>();
            made.cops.transform.SetParent(made.transform, false);
            made.cops.Begin(peer, cruiser);
            made.MakeSign(font);
            made.Refresh();
            made.Show(false, false);
            return made;
        }

        // World size, so houses hide it, but it grows with the distance to stay readable.
        void MakeSign(Font font)
        {
            var canvas = new GameObject("Name", typeof(Canvas)).GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            sign = canvas.transform;
            sign.SetParent(transform, false);
            ((RectTransform)sign).sizeDelta = new Vector2(400f, 60f);
            words = new GameObject("Words", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text)).GetComponent<Text>();
            words.transform.SetParent(sign, false);
            (words.font, words.fontSize, words.fontStyle, words.alignment, words.raycastTarget, words.supportRichText) = (font, 40, FontStyle.Bold, TextAnchor.MiddleCenter, false, false);
            (words.horizontalOverflow, words.verticalOverflow) = (HorizontalWrapMode.Overflow, VerticalWrapMode.Overflow);
            var dark = words.gameObject.AddComponent<Outline>();
            (dark.effectColor, dark.effectDistance) = (new Color(0f, 0f, 0f, 0.8f), new Vector2(2f, -2f));
        }

        void Start() => eye = Camera.main.transform;

        /// <summary>After a new look or a new role.</summary>
        public void Refresh()
        {
            body.Wear(peer.look);
            driver.Wear(peer.look);
            words.text = peer.look.name;
            words.color = peer.staff ? StaffGold : Plain;
        }

        void Show(bool walking, bool withCar)
        {
            if (body.gameObject.activeSelf != walking) body.gameObject.SetActive(walking);
            if (car.gameObject.activeSelf != withCar) car.gameObject.SetActive(withCar);
        }

        void Update() => ShowAt(Time.realtimeSinceStartupAsDouble);

        /// <summary>Puts everything where it is at a moment.</summary>
        public void ShowAt(double now)
        {
            if (peer.track.Count == 0) return;
            PlayerState s = peer.track.At(now);
            (Driving, Position, down) = (s.driving, s.at, (s.flags & PlayerState.Flag.Down) != 0);
            if (eye == null) eye = Camera.main.transform;
            Inside = (s.flags & PlayerState.Flag.Inside) != 0;
            float from = Inside ? SameHouse : SeeFrom;
            bool near = (eye.position - s.at).sqrMagnitude < from * from;
            Show(near && !s.driving, s.driving ? near : (eye.position - s.carAt).sqrMagnitude < SeeFrom * SeeFrom);
            if (s.driving) car.Place(s.at, s.Rotation, s.speed, s.steer, (s.flags & PlayerState.Flag.Braking) != 0);
            else
            {
                body.transform.SetPositionAndRotation(s.at, Quaternion.Euler(0f, s.turn.y, 0f));
                body.Speed = Vector3.Dot(s.speed, body.transform.forward);
                body.Jumping = (s.flags & PlayerState.Flag.InAir) != 0;
                body.Armed = (s.flags & PlayerState.Flag.Pistol) != 0;
                body.Fighting = (s.flags & PlayerState.Flag.Fighting) != 0;
                body.Down = (s.flags & PlayerState.Flag.Down) != 0;
                body.Sitting = (s.flags & PlayerState.Flag.Sitting) != 0;
                body.Eating = (s.flags & PlayerState.Flag.Eating) != 0;
                body.AimPitch = s.turn.x;
                car.Place(s.carAt, Quaternion.Euler(0f, s.carYaw, 0f), Vector3.zero, 0f, false);
            }
            if (driver.gameObject.activeSelf != s.driving) driver.gameObject.SetActive(s.driving);
            driver.Steer = s.steer;
        }

        void LateUpdate()
        {
            if (peer.track.Count == 0 || eye == null) { if (sign.gameObject.activeSelf) sign.gameObject.SetActive(false); return; }
            Vector3 over = Position + Vector3.up * (Driving ? 1.35f : body.Height + 0.28f);
            float away = Vector3.Distance(eye.position, over);
            bool show = away < (Inside ? SameHouse : NameFrom);
            if (sign.gameObject.activeSelf != show) sign.gameObject.SetActive(show);
            if (!show) return;
            sign.SetPositionAndRotation(over, eye.rotation);
            sign.localScale = Vector3.one * (0.0042f * Mathf.Max(1f, away / ClosestName));
        }
    }
}
