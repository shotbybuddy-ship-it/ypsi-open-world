using System;
using System.Collections.Generic;
using LilYpsi.Combat;
using LilYpsi.Core;
using LilYpsi.Crime;
using LilYpsi.Net;
using LilYpsi.Player;
using LilYpsi.Sound;
using LilYpsi.Streaming;
using LilYpsi.Wayfinding;
using UnityEngine;

namespace LilYpsi.Zones
{
    /// <summary>
    /// The red zones in the game: higher pay, higher risk. A crew watches a crate in each. Beating them pays, the crate pays
    /// more, and robbing a house there pays extra. All of that money is carried until the player is out of the zone, and
    /// gone when they are knocked out or arrested first. In a session everybody sees the same crew: the game of one player
    /// moves it, and the relay decides who was first at the crate. The rules are in ZoneRules.
    /// </summary>
    [DefaultExecutionOrder(25)] // after the player moved and fought
    public class RedZoneManager : MonoBehaviour
    {
        [SerializeField] RedZones map;
        [SerializeField] GetInAndOut player;
        [SerializeField] ChunkStreamer streamer;
        [SerializeField] WantedManager wanted;
        [SerializeField] PoliceDispatch dispatch;
        [SerializeField] JailManager jail;
        [SerializeField] CrimeManager crime;
        [SerializeField] PlayerCombat combat;
        [SerializeField] Wallet wallet;
        [Tooltip("The light over the crate of the closest zone.")]
        [SerializeField] Renderer crateLight;
        [Tooltip("What is in the crate, for each zone. Gone when somebody took it.")]
        [SerializeField] GameObject[] goods;
        [SerializeField] Color watched = new(1f, 0.22f, 0.16f), open = new(0.98f, 0.79f, 0.25f);

        /// <summary>Metres from the crate at which its crew is there, and at which it is gone again.</summary>
        public const float CrewFrom = 150f, CrewUntil = 190f;
        /// <summary>Metres from the crate at which E takes what is in it.</summary>
        public const float CrateReach = 2.6f;
        const float LightFrom = 220f, SendEvery = 1f / 8f, QuietEvery = 1f, BlameFor = 6f, AlertEvery = 15f;
        const int FromTheCrew = 12;
        static readonly int Colour = Shader.PropertyToID("_Color");

        readonly List<Prey> prey = new();
        readonly List<CrewState> states = new();
        Rival[][] crews;
        GetInAndOut.Offer offer;
        MaterialPropertyBlock paint;
        float sendAt, blameUntil, alertAt;
        int blamed;

        public RedZones Map => map;
        public ZoneBoard Board { get; private set; }
        public RiskMoney Risk { get; } = new();
        /// <summary>The zone the player is in, or -1.</summary>
        public int Now => watch.Now;
        /// <summary>The zone whose crew is there, or -1.</summary>
        public int Close { get; private set; } = -1;
        /// <summary>The relay knows about the zones, so it decides.</summary>
        public bool Shared { get; private set; }
        /// <summary>Our number in the session.</summary>
        public int Me { get; private set; }
        /// <summary>Our game moves the crew that is close.</summary>
        public bool Ours => Close >= 0 && (!Shared || Board[Close].owner == Me);
        ZoneWatch watch;

        /// <summary>Into a zone, and out of one with this much money.</summary>
        public event Action Entered;
        public event Action<int> Left;

        // Put here by Multiplayer.
        public Action<ZoneNews> Send { get; set; } = _ => { };
        public Action<int, List<CrewState>> SendCrew { get; set; } = (_, _) => { };
        public Func<int, string> NameOf { get; set; } = _ => "Somebody";
        public IReadOnlyCollection<RemotePlayer> Others { get; set; } = Array.Empty<RemotePlayer>();

        void Awake()
        {
            watch = new ZoneWatch(map);
            Board = new ZoneBoard(map);
            crews = new Rival[map.zones.Length][];
            paint = new MaterialPropertyBlock();
            offer = new GetInAndOut.Offer { word = "Take", order = 2 };
            watch.Entered += _ => Entered?.Invoke();
            watch.Left += _ => Bank();
            Board.Back += zone => { if (crews[zone] != null) foreach (Rival r in crews[zone]) r.Stand(); };
            combat.InRedZone = spot => map.At(Gps.Flat(spot)) >= 0;
            crateLight.gameObject.SetActive(false);
        }

        void Start()
        {
            crime.Heist.Grabbed += Extra;
            combat.Health.WentDown += (police, _) => Lose(!police && Time.time < blameUntil ? blamed : 0);
            jail.Busted += (_, _, _, _) => Lose(0);
        }

        // ---- Money ----

        void Bank()
        {
            int got = Risk.TakeAll();
            if (got > 0) wallet.Earn(got);
            Left?.Invoke(got);
        }

        void Lose(int to)
        {
            int lost = Risk.TakeAll();
            if (lost == 0) return;
            crime.Tell(to > 0 ? $"{NameOf(to)} got the ${lost} you carried" : $"You lost the ${lost} you carried", false);
            if (Shared && to > 0) Send(new ZoneNews { act = "drop", zone = Mathf.Max(Now, 0), to = to, cash = Mathf.Min(lost, ZoneBoard.MostDropped) });
        }

        void Extra(int which, Loot got)
        {
            if (map.At(Gps.Flat(player.Outside)) < 0) return;
            int more = Mathf.RoundToInt(got.value * ZoneBoard.HouseBonus);
            if (more <= 0) return;
            Risk.Add(more);
            crime.Tell(got.IsGoods ? $"Hot goods worth ${got.value}, and ${more} red zone bonus" : $"${got.value} cash, and ${more} red zone bonus", true);
        }

        void PayBounty(int zone, int who)
        {
            Risk.Add(ZoneBoard.Bounty);
            if (crews[zone] != null && crews[zone][who].HasPistol) combat.Pistol.Add(FromTheCrew);
            int left = Board[zone].Standing;
            crime.Tell(left > 0 ? $"${ZoneBoard.Bounty} bounty. {left} of the crew left" : $"${ZoneBoard.Bounty} bounty. The crew is down, get the stash!", true);
        }

        void TakeCrate()
        {
            if (Close < 0 || !Board[Close].CrateOpen) return;
            if (Shared) Send(new ZoneNews { act = "take", zone = Close }); // the answer gives it to us, or to whoever was first
            else if (Board.Take(Close)) Got(Close);
        }

        void Got(int zone)
        {
            RedZones.Zone z = map.zones[zone];
            Risk.Add(z.pay);
            crime.Tell($"${z.pay} from the stash. Get out of the red zone to keep it!", true);
            wanted.Offend(Offence.RedZoneStash, z.stash);
        }

        /// <summary>Another player hit us. Whoever did it last gets what we carry.</summary>
        internal void StruckBy(int id) => (blamed, blameUntil) = (id, Time.time + BlameFor);

        // ---- Every frame ----

        void Update()
        {
            bool run = wanted.Running;
            Board.Tick(Shared ? Time.unscaledDeltaTime : Time.deltaTime); // alone, the time stands still while the game is paused
            if (run)
            {
                Vector3 here = player.Outside;
                watch.Look(Gps.Flat(here));
                FindCrew(here);
            }
            if (Close >= 0) MoveCrew(run);
            player.Offers(this, run ? OfferNow() : null);
            ShowCrate(run);
        }

        void FindCrew(Vector3 here)
        {
            if (Close >= 0 && Away(Close, here) < CrewUntil) return;
            int now = Array.FindIndex(map.zones, z => Vector2.Distance(Gps.Flat(z.stash), Gps.Flat(here)) < CrewFrom);
            if (now == Close) return;
            if (Close >= 0)
            {
                if (crews[Close] != null) foreach (Rival r in crews[Close]) r.gameObject.SetActive(false);
                if (Shared) Send(new ZoneNews { act = "out", zone = Close });
            }
            Close = now;
            if (Close >= 0 && Shared) Send(new ZoneNews { act = "in", zone = Close });
        }

        float Away(int zone, Vector3 here) => Vector2.Distance(Gps.Flat(map.zones[zone].stash), Gps.Flat(here));

        void MoveCrew(bool run)
        {
            Rival[] crew = crews[Close];
            if (crew == null || !crew[0].gameObject.activeSelf)
            {
                // Not before there is ground to stand on.
                if (!run || !Array.TrueForAll(map.zones[Close].crew, at => streamer.ChunkAt(at) != null)) return;
                crew = Appear();
            }
            bool ours = Ours;
            foreach (Rival r in crew)
            {
                r.SetOurs(ours);
                r.SetDown(Board[Close].Beaten(r.Number));
                r.Hold(!run);
            }
            if (!run) return;
            double now = Time.realtimeSinceStartupAsDouble;
            if (!ours)
            {
                foreach (Rival r in crew) r.Show(now);
                return;
            }
            FindPrey();
            bool busy = false;
            foreach (Rival r in crew)
            {
                r.Think(Time.deltaTime, prey);
                busy |= r.Angry || Mathf.Abs(r.Body.Speed) > 0.1f;
            }
            if (!Shared || Time.unscaledTime < sendAt) return;
            // Also while nothing happens: the relay picks somebody else when it hears nothing.
            sendAt = Time.unscaledTime + (busy && Others.Count > 0 ? SendEvery : QuietEvery);
            states.Clear();
            foreach (Rival r in crew) states.Add(r.State());
            SendCrew(Close, states);
        }

        Rival[] Appear()
        {
            Rival[] crew = crews[Close];
            if (crew == null)
            {
                crew = crews[Close] = new Rival[map.zones[Close].crew.Length];
                for (int i = 0; i < crew.Length; i++) crew[i] = Rival.Make(this, dispatch, Close, i);
            }
            else foreach (Rival r in crew) { r.gameObject.SetActive(true); r.Stand(); }
            return crew;
        }

        // Everybody on foot and on their feet.
        void FindPrey()
        {
            prey.Clear();
            if (player.Walking && player.Porch == null && combat.Health.CanBeHurt && jail.State != Custody.Jailed)
                prey.Add(new Prey { id = 0, at = player.Current.position, speed = dispatch.Suspect.velocity });
            foreach (RemotePlayer other in Others)
                if (other != null && other.CanBeHit && !other.Inside) prey.Add(new Prey { id = other.Peer.id, at = other.Position, speed = other.Peer.track.Latest.speed });
        }

        /// <summary>The crew that is close, for the maps and the tests. Empty while there is none.</summary>
        public IReadOnlyList<Rival> Crew => Close >= 0 && crews[Close] != null && crews[Close][0].gameObject.activeSelf ? crews[Close] : Array.Empty<Rival>();

        /// <summary>How many other players are in a zone.</summary>
        public int OthersIn(int zone)
        {
            int count = 0;
            foreach (RemotePlayer other in Others)
                if (other != null && other.Peer.track.Count > 0 && !other.Inside && ZoneEdge.Inside(map.zones[zone].edge, Gps.Flat(other.Position))) count++;
            return count;
        }

        GetInAndOut.Offer OfferNow()
        {
            if (Close < 0 || !player.Walking || combat.Health.Down || !CrimeManager.Near(player.Current.position, map.zones[Close].stash, CrateReach)) return null;
            Turf t = Board[Close];
            offer.words = t.CrateOpen ? $"E  Take the stash   ${map.zones[Close].pay}" : t.taken ? $"Empty. The crew is back in {Mathf.CeilToInt(t.wait / 60f)} min" : $"Beat the crew first: {t.Standing} left";
            offer.accept = t.CrateOpen ? TakeCrate : null;
            return offer;
        }

        void ShowCrate(bool run)
        {
            for (int i = 0; i < goods.Length; i++) if (goods[i].activeSelf == Board[i].taken) goods[i].SetActive(!Board[i].taken);
            bool show = run && Close >= 0 && !Board[Close].taken && Away(Close, player.Outside) < LightFrom;
            if (crateLight.gameObject.activeSelf != show) crateLight.gameObject.SetActive(show);
            if (!show) return;
            crateLight.transform.position = map.zones[Close].stash;
            crateLight.transform.localScale = new Vector3(1f, Away(Close, player.Outside) < 20f ? 0.02f : 1f, 1f);
            paint.SetColor(Colour, Board[Close].CrateOpen ? open : watched);
            crateLight.SetPropertyBlock(paint);
        }

        // ---- What the crew does. The others hear of it. ----

        void Tell(Rival r, string act, int to = 0, int kind = 0, Vector3 spot = default, float strength = 1f)
        {
            if (Shared) Send(new ZoneNews { act = act, zone = r.Zone, rival = r.Number, to = to, kind = kind, spot = spot, strength = strength });
        }

        internal void AskToStrike(Rival r, HitKind kind, Vector3 way, float strength) => Tell(r, "strike", 0, (int)kind, way, strength);

        internal void WasStruck(Rival r, HitKind kind, Vector3 way, int by)
        {
            Tell(r, "ouch", 0, (int)kind, way);
            Shout(r, by);
            if (!r.Health.Down) return;
            r.SetDown(true);
            if (!Board.Beat(r.Zone, r.Number)) return;
            if (Shared) Tell(r, "down", by == 0 ? Me : by); // the bounty comes with the answer
            else PayBounty(r.Zone, r.Number);
        }

        /// <summary>One of them saw or felt somebody: now all of them know.</summary>
        internal void Shout(Rival from, int about)
        {
            foreach (Rival r in crews[from.Zone]) if (r != from && !r.Downed && !r.Angry) r.Anger(about);
        }

        internal void Alert(Rival r, int about)
        {
            if (about == 0) Alert(); else Tell(r, "alert", about);
        }

        void Alert()
        {
            if (Time.time < alertAt) return;
            alertAt = Time.time + AlertEvery;
            crime.Tell("The crew saw you!", false);
        }

        internal void Swings(Rival r, int stage)
        {
            combat.Effects.Play(SoundBank.Swing, r.Feet + Vector3.up * 1.3f, 0.5f);
            Tell(r, "swing", 0, stage);
        }

        internal void Shoots(Rival r, Vector3 from, Vector3 end)
        {
            combat.Effects.Shot(from, end);
            Tell(r, "shot", 0, 0, end);
        }

        internal void Aims(Rival r, Vector3 at, float part) => combat.Effects.TakeAim(CombatEffects.CrewAims + r.Number, r.Body.Muzzle, at, part);

        internal void Hit(Rival r, int who, HitKind kind, Vector3 way, Vector3 feet)
        {
            if (kind != HitKind.Bullet) combat.Effects.Blow(feet + Vector3.up * 1.3f, false);
            if (who == 0) Hurt(kind, way); else Tell(r, "hit", who, (int)kind, way);
        }

        void Hurt(HitKind kind, Vector3 way)
        {
            blameUntil = 0f;
            combat.Health.Take(kind, way, 1f, false, kind == HitKind.Bullet ? Rival.ShotHurts : Rival.PunchHurts);
        }

        // ---- What the relay says ----

        internal void Hear(ZoneNews n, int me)
        {
            if (n.zone < 0 || n.zone >= Board.Count || n.kind < 0 || n.kind > (int)HitKind.Bullet) return;
            Me = me;
            switch (n.act)
            {
                case "state": case "down": case "take": Know(n); return;
                case "drop":
                    if (n.to != Me || n.cash <= 0) return;
                    int cash = Mathf.Min(n.cash, ZoneBoard.MostDropped);
                    if (Now >= 0) Risk.Add(cash); else wallet.Earn(cash);
                    crime.Tell($"{NameOf(n.who)} dropped ${cash}. It is yours now", true);
                    return;
                case "hit":
                    if (n.to != Me) return;
                    Hurt((HitKind)n.kind, new Vector3(n.spot.x, 0f, n.spot.z).normalized);
                    return;
                case "alert": if (n.to == Me) Alert(); return;
            }
            // The rest is about one of the crew, and only to see or for whoever moves it.
            if (n.zone != Close || n.rival < 0 || n.rival >= Crew.Count) return;
            Rival r = Crew[n.rival];
            var way = new Vector3(n.spot.x, 0f, n.spot.z);
            switch (n.act)
            {
                case "strike": if (Ours) r.Suffer((HitKind)n.kind, way.normalized, n.strength, n.who); break;
                case "swing":
                    r.Body.Punch(Mathf.Min(n.kind, 1));
                    combat.Effects.Play(SoundBank.Swing, r.Feet + Vector3.up * 1.3f, 0.5f);
                    break;
                case "shot":
                    r.Body.Kick();
                    combat.Effects.Shot(r.Body.Muzzle, n.spot);
                    break;
                case "ouch": r.Body.Flinch(way); break;
            }
        }

        void Know(ZoneNews n)
        {
            Board.Hear(n.zone, n.beaten, n.taken, n.wait, n.owner);
            if (!Shared)
            {
                Shared = true;
                if (Close >= 0) Send(new ZoneNews { act = "in", zone = Close });
            }
            if (n.act == "down" && n.to == Me && n.rival >= 0 && n.rival < Board[n.zone].crew) PayBounty(n.zone, n.rival);
            if (n.act != "take") return;
            if (n.who == Me) Got(n.zone); else crime.Tell($"{NameOf(n.who)} took a red zone stash", false);
        }

        /// <summary>Where the crew is, from whoever moves it.</summary>
        internal void Hear(int who, int zone, List<CrewState> crew, double time, double now)
        {
            if (!Shared || zone != Close || Ours || who != Board[zone].owner) return;
            IReadOnlyList<Rival> there = Crew;
            foreach (CrewState s in crew) if (s.number < there.Count) there[s.number].Hear(s, time, now);
        }

        /// <summary>The line is gone: the game goes on alone.</summary>
        internal void Alone() => (Shared, Me) = (false, 0);
    }
}
