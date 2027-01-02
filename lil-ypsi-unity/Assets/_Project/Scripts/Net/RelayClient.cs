using System;
using System.Collections.Generic;
using LilYpsi.Crime;
using LilYpsi.People;
using LilYpsi.Zones;
using UnityEngine;

namespace LilYpsi.Net
{
    /// <summary>Somebody else in the session.</summary>
    public class Peer
    {
        public int id;
        public bool staff;
        public CharacterProfile look;
        public readonly PlayerTrack track = new();
        /// <summary>The police that are after this player.</summary>
        public readonly CopTracks cops = new();
    }

    /// <summary>A house somebody is robbing, or robbed a while ago.</summary>
    public struct HouseNews
    {
        /// <summary>Who did something there (0 is nobody), and what: in, grab, alarm, out or state.</summary>
        public int who;
        public string act;
        public int house, loot;
        /// <summary>A bit for each thing that is gone.</summary>
        public int taken;
        public bool alarm;
        /// <summary>Seconds until it can be robbed again. 0 while it is open.</summary>
        public float wait;
    }

    /// <summary>
    /// Something in a red zone. To the relay: in and out (close to a crew or not), take (the crate), drop (money lost to
    /// somebody), strike (we hit one of a crew that another game moves), and from the one who moves the crew swing, shot, ouch, hit,
    /// alert and down. The relay answers with the whole state of the zone.
    /// </summary>
    public struct ZoneNews
    {
        /// <summary>Who did it, 0 is the relay. Only on the way in.</summary>
        public int who;
        public string act;
        public int zone, rival;
        /// <summary>Which player it is about: who was hit, who beat one of the crew, or who gets the money.</summary>
        public int to;
        /// <summary>A HitKind, or the stage of a swing.</summary>
        public int kind;
        public int cash;
        /// <summary>Which way a hit goes, or where a shot ends.</summary>
        public Vector3 spot;
        public float strength;
        // What the relay knows about the zone.
        public int beaten, owner;
        public bool taken;
        public float wait;
    }

    public enum Link { Solo, Connecting, Online }

    /// <summary>
    /// Talks with the relay (Server/relay.js): says hello, keeps the list of other players, and calls back for everything
    /// that happens. Without a relay the game is simply played alone, and it looks again now and then. No 3D in here.
    /// </summary>
    public class RelayClient
    {
        const double GiveUp = 6.0, FirstWait = 3.0, LongestWait = 45.0;

        readonly Func<ILine> connect;
        readonly Dictionary<int, Peer> peers = new();
        readonly List<string> mail = new();
        readonly List<CopState> cops = new();
        readonly List<CrewState> crew = new();
        ILine line;
        double tryAt, startedAt, wait = FirstWait;
        bool greeted, stopped;
        CharacterProfile look;

        /// <param name="connect">Makes a new connection. Null when there is no relay to look for: always alone.</param>
        public RelayClient(Func<ILine> connect, CharacterProfile look) => (this.connect, this.look) = (connect, look);

        public Link Link { get; private set; } = Link.Solo;
        public bool Online => Link == Link.Online;
        /// <summary>Our own number in the session.</summary>
        public int Id { get; private set; }
        /// <summary>The relay accepted our admin PIN.</summary>
        public bool Staff { get; private set; }
        public IReadOnlyDictionary<int, Peer> Peers => peers;
        /// <summary>Everybody in the session, with the player.</summary>
        public int Count => peers.Count + 1;

        public event Action LinkChanged;
        public event Action<Peer> Joined, Left, LookChanged;
        /// <summary>Who (0 is the game itself), name, staff, words.</summary>
        public event Action<int, string, bool, string> Said;
        /// <summary>Name and words.</summary>
        public event Action<string, string> Announced;
        /// <summary>Hour, day, and real seconds for each minute in the city.</summary>
        public event Action<float, int, float> ClockSet;
        public event Action<bool, string> LoginAnswered, AdminAnswered;
        /// <summary>Staff wants the player here: place, direction, and who asks.</summary>
        public event Action<Vector3, float, string> Brought;
        public event Action<string> Kicked;
        /// <summary>Somebody fights: who, and what they did. A hit is always one on us.</summary>
        public event Action<Peer, FightNews> Fought;

        /// <summary>Something happened in a house, or the relay tells what happened before we came.</summary>
        public event Action<HouseNews> HouseChanged;

        /// <summary>Something happened in a red zone. The first one tells that this relay knows them at all.</summary>
        public event Action<ZoneNews> ZoneChanged;
        /// <summary>Where a crew is, from the one whose game moves it: who, zone, the crew, and the time on their clock.</summary>
        public event Action<int, int, List<CrewState>, double> CrewMoved;

        /// <summary>Call this every frame with a clock that always goes on.</summary>
        public void Update(double now)
        {
            if (connect == null || stopped) return;
            if (line == null)
            {
                if (now < tryAt) return;
                (line, startedAt, greeted) = (connect(), now, false);
                SetLink(Link.Connecting);
            }
            if (line.Open && !greeted)
            {
                greeted = true;
                line.Send(JsonUtility.ToJson(new HelloMessage { look = look }));
            }
            mail.Clear();
            line.Receive(mail);
            foreach (string text in mail)
            {
                Read(text, now);
                if (line == null) return; // kicked
            }
            if (line.Closed || !Online && now - startedAt > GiveUp) Drop(now);
        }

        void Drop(double now)
        {
            line.Close();
            line = null;
            tryAt = now + wait;
            wait = Math.Min(wait * 1.6, LongestWait);
            Alone();
        }

        void Alone()
        {
            Staff = false;
            Id = 0;
            foreach (Peer p in new List<Peer>(peers.Values)) Remove(p);
            SetLink(Link.Solo);
        }

        void Remove(Peer p) { if (peers.Remove(p.id)) Left?.Invoke(p); }

        void SetLink(Link now)
        {
            if (Link == now) return;
            Link = now;
            LinkChanged?.Invoke();
        }

        /// <summary>Leaves for good, such as when the scene closes or after a kick.</summary>
        public void Stop()
        {
            stopped = true;
            line?.Close();
            line = null;
            Alone();
        }

        /// <summary>The scene closes: hangs up without telling anybody, because the listeners may be gone already.</summary>
        public void End()
        {
            LinkChanged = null;
            Joined = Left = LookChanged = null;
            Fought = null;
            HouseChanged = null;
            ZoneChanged = null;
            CrewMoved = null;
            Stop();
        }

        void Read(string text, double now)
        {
            if (string.IsNullOrEmpty(text)) return;
            if (text[0] == 's')
            {
                if (PlayerState.TryDecode(text, out int id, out PlayerState state) && peers.TryGetValue(id, out Peer who)) who.track.Add(state, now);
                return;
            }
            if (text[0] == 'c')
            {
                if (CopState.TryDecode(text, out int id, out double time, cops) && peers.TryGetValue(id, out Peer chased)) chased.cops.Add(time, cops, now);
                return;
            }
            if (text[0] == 'f')
            {
                if (FightNews.TryDecode(text, out int id, out FightNews news) && peers.TryGetValue(id, out Peer fighter)) Fought?.Invoke(fighter, news);
                return;
            }
            if (text[0] == 'z')
            {
                if (CrewState.TryDecode(text, out int id, out double time, out int zone, crew) && peers.ContainsKey(id)) CrewMoved?.Invoke(id, zone, crew, time);
                return;
            }
            Incoming m;
            try { m = JsonUtility.FromJson<Incoming>(text); }
            catch (ArgumentException) { return; }
            if (m == null) return;
            switch (m.t)
            {
                case "welcome":
                    Id = m.id;
                    wait = FirstWait;
                    SetLink(Link.Online);
                    ClockSet?.Invoke(m.hour, m.day, m.rate);
                    if (m.players != null) foreach (PlayerCard card in m.players) Add(card);
                    break;
                case "join": Add(m.player); break;
                case "left": if (peers.TryGetValue(m.id, out Peer gone)) Remove(gone); break;
                case "look":
                    if (!peers.TryGetValue(m.id, out Peer changed)) break;
                    changed.look = m.look.Tidy();
                    LookChanged?.Invoke(changed);
                    break;
                case "staff":
                    if (!peers.TryGetValue(m.id, out Peer boss)) break;
                    boss.staff = true;
                    LookChanged?.Invoke(boss);
                    break;
                case "house": HouseChanged?.Invoke(new HouseNews { who = m.id, act = m.act ?? "state", house = m.house, loot = m.loot, taken = m.taken, alarm = m.alarm, wait = m.wait }); break;
                case "zone":
                    ZoneChanged?.Invoke(new ZoneNews { who = m.id, act = m.act ?? "state", zone = m.zone, rival = m.rival, to = m.to, kind = m.kind, cash = m.cash, spot = new Vector3(m.x, m.y, m.z), strength = m.strength, beaten = m.beaten, owner = m.owner, taken = m.taken != 0, wait = m.wait });
                    break;
                case "clock": ClockSet?.Invoke(m.hour, m.day, m.rate); break;
                case "chat": Said?.Invoke(m.id, CharacterProfile.CleanName(m.name), m.staff, ChatText.Clean(m.text)); break;
                case "say": Said?.Invoke(0, "", false, ChatText.Clean(m.text)); break;
                case "announce": Announced?.Invoke(CharacterProfile.CleanName(m.name), ChatText.Clean(m.text, ChatText.LongestNews)); break;
                case "login":
                    Staff |= m.ok;
                    LoginAnswered?.Invoke(m.ok, m.ok ? "" : ChatText.Clean(m.reason));
                    break;
                case "admin": AdminAnswered?.Invoke(m.ok, ChatText.Clean(m.reason)); break;
                case "bring": Brought?.Invoke(new Vector3(m.x, m.y, m.z), m.yaw, CharacterProfile.CleanName(m.name)); break;
                case "kicked":
                    string why = ChatText.Clean(m.reason);
                    Stop(); // no coming back by itself. Loading the page again does
                    Kicked?.Invoke(why);
                    break;
            }
        }

        void Add(PlayerCard card)
        {
            if (card == null || card.id <= 0 || card.id == Id || peers.ContainsKey(card.id)) return;
            var peer = new Peer { id = card.id, staff = card.staff, look = (card.look ?? new CharacterProfile()).Tidy() };
            peers[card.id] = peer;
            Joined?.Invoke(peer);
        }

        // ---- What the player does ----

        bool Tell(object message)
        {
            if (!Online) return false;
            line.Send(JsonUtility.ToJson(message));
            return true;
        }

        public void SendState(PlayerState state) { if (Online) line.Send(state.Encode()); }

        public void SendFight(FightNews news) { if (Online) line.Send(news.Encode()); }

        /// <summary>In, grab, alarm or out. False when nobody can hear it.</summary>
        public bool SendHouse(string act, int house, int loot = 0) => Tell(new HouseMessage { act = act, house = house, loot = loot });

        public bool SendZone(ZoneNews n) => Tell(new ZoneMessage { act = n.act, zone = n.zone, rival = n.rival, to = n.to, cash = n.cash, kind = n.kind, x = Round(n.spot.x), y = Round(n.spot.y), z = Round(n.spot.z), strength = n.strength });
        static float Round(float f) => Mathf.Round(f * 100f) / 100f;

        /// <summary>The crew our game moves.</summary>
        public void SendCrew(double time, int zone, List<CrewState> crew) { if (Online) line.Send(CrewState.Encode(time, zone, crew)); }

        /// <summary>The cruisers and officers after us. An empty list when the case is closed.</summary>
        public void SendCops(double time, List<CopState> cops) { if (Online) line.Send(CopState.Encode(time, cops)); }

        public void SetLook(CharacterProfile now)
        {
            look = now;
            Tell(new LookMessage { look = now });
        }

        /// <summary>False when nobody can hear it. The relay sends it back to us too, so all see the same order.</summary>
        public bool Say(string words)
        {
            words = ChatText.Clean(words);
            return words.Length > 0 && Tell(new ChatMessage { text = words });
        }

        public bool Login(string pin) => Tell(new LoginMessage { pin = pin });
        public bool SetTime(float hour) => Tell(new AdminMessage { action = "time", hour = hour });
        public bool Announce(string words) => Tell(new AdminMessage { action = "announce", text = ChatText.Clean(words, ChatText.LongestNews) });
        public bool Bring(int id) => Tell(new AdminMessage { action = "bring", target = id });
        public bool Kick(int id) => Tell(new AdminMessage { action = "kick", target = id });
    }
}
