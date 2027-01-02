using System;
using UnityEngine;

namespace LilYpsi.Zones
{
    /// <summary>
    /// Which red zone the player is in. Going in counts at the line, and going out a few metres past it, so somebody who
    /// walks along the line does not hear it over and over.
    /// </summary>
    public class ZoneWatch
    {
        public const float OutAfter = 8f;
        readonly RedZones map;

        public ZoneWatch(RedZones map) => this.map = map;

        /// <summary>The zone, or -1.</summary>
        public int Now { get; private set; } = -1;
        public event Action<int> Entered, Left;

        public void Look(Vector2 at)
        {
            int there = map.At(at);
            if (there == Now || there < 0 && ZoneEdge.Away(map.zones[Now].edge, at) < OutAfter) return;
            int old = Now;
            Now = there;
            if (old >= 0) Left?.Invoke(old);
            if (there >= 0) Entered?.Invoke(there);
        }
    }

    /// <summary>Money made in a red zone. It is only ours once we are out of there.</summary>
    public class RiskMoney
    {
        public int Carried { get; private set; }
        public void Add(int amount) => Carried += Mathf.Max(0, amount);
        /// <summary>Out of the zone, or lost: how much it was. Nothing is left after it.</summary>
        public int TakeAll()
        {
            int all = Carried;
            Carried = 0;
            return all;
        }
    }

    /// <summary>The crew and the crate of one zone.</summary>
    public class Turf
    {
        public int crew;
        /// <summary>A bit for each of the crew who is on the ground.</summary>
        public int beaten;
        /// <summary>Somebody has what was in the crate.</summary>
        public bool taken;
        /// <summary>Seconds until the crew is back with a full crate. 0 when nothing happened.</summary>
        public float wait;
        /// <summary>The player whose game moves the crew. 0 is nobody.</summary>
        public int owner;

        public bool Beaten(int who) => (beaten & 1 << who) != 0;
        public bool AllBeaten => beaten == (1 << crew) - 1;
        /// <summary>The crew is down and the crate is still full.</summary>
        public bool CrateOpen => AllBeaten && !taken;
        public int Standing
        {
            get
            {
                int left = crew;
                for (int i = 0; i < crew; i++) if (Beaten(i)) left--;
                return left;
            }
        }
    }

    /// <summary>
    /// The rules of the red zones, without anything 3D. Alone, this decides. In a session the relay does, with the same rules
    /// (Server/world.js), and this only remembers what it said.
    /// </summary>
    public class ZoneBoard
    {
        /// <summary>Seconds the crew stays away after the last thing that happened. Also in world.js.</summary>
        public const float QuietFor = 300f;
        /// <summary>For each of the crew who goes down, for whoever did it.</summary>
        public const int Bounty = 60;
        /// <summary>What a robbed house pays on top in a red zone: this part of the loot.</summary>
        public const float HouseBonus = 0.5f;
        /// <summary>More than this cannot change hands at once. Also in world.js.</summary>
        public const int MostDropped = 3000;
        // Our clock must not be faster than the one of the relay.
        const float Slack = 0.5f;

        readonly Turf[] all;

        public ZoneBoard(RedZones map) => all = Array.ConvertAll(map.zones, z => new Turf { crew = z.crew.Length });

        public int Count => all.Length;
        public Turf this[int zone] => all[zone];
        /// <summary>The crew of a zone is back.</summary>
        public event Action<int> Back;

        public void Tick(float dt)
        {
            for (int i = 0; i < all.Length; i++)
            {
                Turf t = all[i];
                if (t.wait <= 0f || (t.wait -= dt) > 0f) continue;
                (t.wait, t.beaten, t.taken) = (0f, 0, false);
                Back?.Invoke(i);
            }
        }

        /// <summary>One of the crew goes down. False when they were down already.</summary>
        public bool Beat(int zone, int who)
        {
            Turf t = all[zone];
            if (who < 0 || who >= t.crew || t.Beaten(who)) return false;
            (t.beaten, t.wait) = (t.beaten | 1 << who, QuietFor);
            return true;
        }

        /// <summary>Takes what is in the crate. False when the crew still watches it, or it is empty.</summary>
        public bool Take(int zone)
        {
            Turf t = all[zone];
            if (!t.CrateOpen) return false;
            (t.taken, t.wait) = (true, QuietFor);
            return true;
        }

        /// <summary>What the relay says.</summary>
        public void Hear(int zone, int beaten, bool taken, float wait, int owner)
        {
            Turf t = all[zone];
            bool was = t.beaten != 0;
            (t.beaten, t.taken, t.wait, t.owner) = (beaten & (1 << t.crew) - 1, taken, wait > 0f ? wait + Slack : 0f, owner);
            if (was && t.beaten == 0) Back?.Invoke(zone);
        }
    }
}
