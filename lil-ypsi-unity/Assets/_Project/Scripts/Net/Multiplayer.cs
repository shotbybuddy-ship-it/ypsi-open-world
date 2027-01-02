using System;
using System.Collections.Generic;
using LilYpsi.Combat;
using LilYpsi.Core;
using LilYpsi.Crime;
using LilYpsi.MapData;
using LilYpsi.People;
using LilYpsi.Player;
using LilYpsi.Streaming;
using LilYpsi.UI;
using LilYpsi.Vehicles;
using LilYpsi.Wayfinding;
using LilYpsi.Zones;
using UnityEngine;

namespace LilYpsi.Net
{
    /// <summary>
    /// Brings the session into the game: sends where our player is, shows the others, and keeps the clock of the city the
    /// same for everybody. When there is no relay nothing of this happens and the game is the same as always.
    /// </summary>
    [DefaultExecutionOrder(-60)] // the shared time before DayNight shows it
    public class Multiplayer : MonoBehaviour
    {
        [SerializeField] GetInAndOut player;
        [SerializeField] CarController car;
        [SerializeField] WalkingPerson person;
        [SerializeField] ChunkStreamer streamer;
        [SerializeField] SpawnPicker picker;
        [SerializeField] Gps gps;
        [SerializeField] RemoteCar carPrefab;
        [SerializeField] Font font;

        const float SendEvery = 1f / 12f, StillEvery = 0.4f, CopsEvery = 1f / 8f, Room = 6f;

        /// <summary>Makes the connection. Null means always alone. The tests put a pretend one here.</summary>
        public static Func<ILine> MakeLine { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Begin()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            string address = WebLine.Address;
            MakeLine = string.IsNullOrEmpty(address) ? null : () => new WebLine(address);
#else
            // In the editor: start Server/relay.js and set this before pressing Play.
            string address = Environment.GetEnvironmentVariable("LILYPSI_RELAY");
            MakeLine = string.IsNullOrEmpty(address) ? null : () => new SocketLine(address);
#endif
        }

        readonly Dictionary<int, RemotePlayer> others = new();
        Rigidbody body;
        readonly List<CopState> cops = new();
        PoliceDispatch dispatch;
        PlayerCombat combat;
        Town.DinerManager diners;
        PlayerHealth health;
        RedZoneManager zones;
        float sendAt, stillAt, copsAt;
        bool copsOut;
        string sent;

        public RelayClient Relay { get; private set; }
        public bool Online => Relay.Online;
        public IReadOnlyDictionary<int, RemotePlayer> Others => others;

        void Awake()
        {
            // The game must go on in a window behind another one, or the others would see us freeze.
            Application.runInBackground = true;
            body = car.GetComponent<Rigidbody>();
            dispatch = FindAnyObjectByType<PoliceDispatch>(FindObjectsInactive.Include);
            Relay = new RelayClient(MakeLine, MyCharacter.Mine);
            Relay.Joined += Show;
            Relay.Left += p => { if (others.Remove(p.id, out RemotePlayer gone) && gone != null) Destroy(gone.gameObject); };
            Relay.LookChanged += p => { if (others.TryGetValue(p.id, out RemotePlayer there)) there.Refresh(); };
            Relay.ClockSet += CityClock.Share;
            Relay.LinkChanged += () => { if (!Relay.Online) CityClock.StopSharing(); };
            Relay.Brought += (at, yaw, who) => { if (!picker.Waiting) GoTo(Gps.Flat(at), yaw); };
            MyCharacter.Changed += SendLook;
            ShareFights();
            ShareHouses();
            ShareZones();
        }

        // The rooms are at the same place in everybody's game, so players in one house see each other by themselves. The
        // relay keeps what was taken there: two players can never take the same thing, and a robbed house is shut for all.
        void ShareHouses()
        {
            var crime = FindAnyObjectByType<CrimeManager>(FindObjectsInactive.Include);
            if (crime == null) return;
            HouseVisits visits = crime.Visits;
            visits.Did += (act, house) => Relay.SendHouse(act switch { HouseAct.In => "in", HouseAct.Alarm => "alarm", _ => "out" }, house);
            visits.Ask = (house, loot) => Relay.SendHouse("grab", house, loot);
            Relay.HouseChanged += n =>
            {
                bool ours = n.who != 0 && n.who == Relay.Id;
                // Somebody else's alarm rings here too, but it is them the police want.
                if (!ours && n.act == "alarm" && n.house >= 0 && n.house < crime.City.houses.Length && visits.House != n.house) crime.Ring(n.house);
                visits.Hear(n.house, n.taken, n.alarm, n.wait, ours && n.act == "grab" ? n.loot : -1);
            };
            // The line came back while we are in a house.
            Relay.LinkChanged += () => { if (Relay.Online && visits.Inside) Relay.SendHouse("in", visits.House); };
        }

        // One game moves the crew of a zone for everybody close to it. The relay picks whose, and it alone decides who gets the crate.
        void ShareZones()
        {
            zones = FindAnyObjectByType<RedZoneManager>(FindObjectsInactive.Include);
            if (zones == null) return;
            zones.Send = n => Relay.SendZone(n);
            zones.SendCrew = (zone, crew) => Relay.SendCrew(Time.realtimeSinceStartupAsDouble, zone, crew);
            zones.NameOf = id => Relay.Peers.TryGetValue(id, out Peer p) ? p.look.name : "Somebody";
            zones.Others = others.Values;
            Relay.ZoneChanged += n => zones.Hear(n, Relay.Id);
            Relay.CrewMoved += (who, zone, crew, time) => zones.Hear(who, zone, crew, time, Time.realtimeSinceStartupAsDouble);
            Relay.LinkChanged += () => { if (!Relay.Online) zones.Alone(); };
        }

        void Show(Peer p)
        {
            RemotePlayer other = others[p.id] = RemotePlayer.Make(p, carPrefab, font, dispatch != null ? dispatch.Cruiser : null);
            other.Struck += (kind, way, strength) => Relay.SendFight(FightNews.Hit(p.id, kind, way, strength));
        }

        // What our player and the officers after us do in a fight, and what the others do. Everybody takes care of their own HP.
        void ShareFights()
        {
            diners = FindAnyObjectByType<Town.DinerManager>(FindObjectsInactive.Include);
            (combat, health) = (FindAnyObjectByType<PlayerCombat>(FindObjectsInactive.Include), FindAnyObjectByType<PlayerHealth>(FindObjectsInactive.Include));
            if (combat == null || health == null) return;
            combat.Swung += stage => Relay.SendFight(FightNews.Punch(stage));
            combat.Shot += (from, to) => Relay.SendFight(FightNews.Shot(from, to));
            combat.Reloaded += () => Relay.SendFight(FightNews.Reload());
            health.Hurt += (kind, way) => Relay.SendFight(FightNews.WasHit(kind, way));
            if (dispatch != null) dispatch.Fired += (cruiser, from, to, _) => Relay.SendFight(FightNews.CopShot(cruiser, from, to));
            Relay.Fought += (who, news) =>
            {
                if (news.what == FightNews.What.Hit)
                {
                    if (zones != null) zones.StruckBy(who.id);
                    health.Take(news.kind, news.way, news.strength);
                    if (news.kind != HitKind.Bullet && player.Walking) combat.Effects.Blow(person.transform.position + Vector3.up * 1.3f, news.kind == HitKind.Elbow);
                }
                else if (others.TryGetValue(who.id, out RemotePlayer there)) there.Fight(news, combat.Effects);
            };
        }

        void OnDestroy()
        {
            MyCharacter.Changed -= SendLook;
            Relay.End();
            CityClock.StopSharing();
        }

        void SendLook() => Relay.SetLook(MyCharacter.Mine);

        void Update()
        {
            Relay.Update(Time.realtimeSinceStartupAsDouble);
            SendCops();
            if (!Relay.Online || picker.Waiting || streamer.Covered || Time.unscaledTime < sendAt) return;
            sendAt = Time.unscaledTime + SendEvery;
            PlayerState now = Mine();
            string same = Same(now);
            // Standing still needs few messages.
            if (same == sent && Time.unscaledTime < stillAt) return;
            (sent, stillAt) = (same, Time.unscaledTime + StillEvery);
            Relay.SendState(now);

            static string Same(PlayerState s) { s.time = 0; return s.Encode(); }
        }

        // The police that are after us, so the others see the same chase. Nothing is sent while nobody is after us.
        void SendCops()
        {
            if (!Relay.Online) { copsOut = false; return; }
            if (dispatch == null || Time.unscaledTime < copsAt) return;
            copsAt = Time.unscaledTime + CopsEvery;
            dispatch.Report(cops);
            if (cops.Count == 0 && !copsOut) return;
            copsOut = cops.Count > 0;
            Relay.SendCops(Time.realtimeSinceStartupAsDouble, cops);
        }

        /// <summary>What the others get to know about our player.</summary>
        public PlayerState Mine()
        {
            var s = new PlayerState { time = Time.realtimeSinceStartupAsDouble, driving = !player.Walking };
            if (CityClock.DarkInCity) s.flags |= PlayerState.Flag.Headlights;
            if (player.Walking)
            {
                Transform feet = person.transform;
                (s.at, s.turn, s.speed) = (feet.position, feet.eulerAngles, feet.forward * person.Speed);
                if (!person.OnGround) s.flags |= PlayerState.Flag.InAir;
                if (player.Porch != null) s.flags |= PlayerState.Flag.Inside;
                if (health != null && health.Down) s.flags |= PlayerState.Flag.Down;
                if (diners != null && diners.Sitting) s.flags |= PlayerState.Flag.Sitting;
                if (diners != null && diners.Eating) s.flags |= PlayerState.Flag.Eating;
                if (combat != null && combat.FistsUp) s.flags |= PlayerState.Flag.Fighting;
                if (combat != null && combat.Armed)
                {
                    s.flags |= PlayerState.Flag.Pistol;
                    s.turn.x = Mathf.Round(combat.AimPitch / 3f) * 3f; // how far down the pistol points. In steps, or standing still would never be quiet
                }
                (s.carAt, s.carYaw) = (car.transform.position, car.transform.eulerAngles.y);
                return s;
            }
            (s.at, s.turn, s.speed, s.steer) = (car.transform.position, car.transform.eulerAngles, body.isKinematic ? Vector3.zero : body.linearVelocity, car.Steering);
            if (car.Braking) s.flags |= PlayerState.Flag.Braking;
            return s;
        }

        // ---- Places ----

        /// <summary>A spot on the road with no other player's car on it, as close as possible.</summary>
        public Vector2 FreeSpot(Vector2 at, Vector2 way)
        {
            if (!Taken(at)) return at;
            for (int i = 1; i < 12; i++)
            {
                Vector2 next = gps.Roads.Snap(at + way.normalized * ((i % 2 == 0 ? 1 : -1) * ((i + 1) / 2) * (Room + 1.5f)), way).spot;
                if (!Taken(next)) return next;
            }
            return at;
        }

        bool Taken(Vector2 spot)
        {
            foreach (RemotePlayer other in others.Values)
            {
                if (other.Peer.track.Count == 0) continue;
                PlayerState s = other.Peer.track.Latest;
                if (Vector2.Distance(Gps.Flat(s.driving ? s.at : s.carAt), spot) < Room) return true;
            }
            return false;
        }

        /// <summary>In the car, on the road closest to a place, and not on top of anybody.</summary>
        public void GoTo(Vector2 place, float? facing = null)
        {
            Vector2 heading = facing is float yaw ? new Vector2(Mathf.Sin(yaw * Mathf.Deg2Rad), Mathf.Cos(yaw * Mathf.Deg2Rad)) : default;
            RoadGraph.OnRoad on = gps.Roads.Snap(place, heading);
            Vector2 way = gps.Roads.WayOf(on);
            if (Vector2.Dot(way, heading) < 0f) way = -way;
            streamer.JumpTo(FreeSpot(on.spot, way), Mathf.Atan2(way.x, way.y) * Mathf.Rad2Deg);
        }

        /// <summary>After picking a neighborhood: one car length further when somebody already stands there.</summary>
        public void MakeRoom(CityHubs.Hub hub)
        {
            var at = new Vector2(hub.car.x, hub.car.z);
            if (Taken(at)) streamer.JumpTo(FreeSpot(at, new Vector2(Mathf.Sin(hub.carFacing * Mathf.Deg2Rad), Mathf.Cos(hub.carFacing * Mathf.Deg2Rad))), hub.carFacing);
        }
    }
}
