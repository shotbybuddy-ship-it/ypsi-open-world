using System;
using UnityEngine;

namespace LilYpsi.Crime
{
    public enum Offence { HouseAlarm, BurglarySeen, AlarmedBurglary, RammedCruiser, Evading, Jailbreak, Burglary, Fighting, GunFire, HitOfficer, OfficerDown, RedZoneShots, RedZoneStash }

    /// <summary>
    /// The rules of the wanted stars, without anything 3D. Stars go up with offences. While the police see
    /// the player nothing cools down. Out of sight one star after another goes away, and being seen again
    /// starts that over. An ankle monitor keeps a lowest number of stars.
    /// </summary>
    public class WantedLevel
    {
        public const int Most = 3;
        /// <summary>Seconds out of sight for each star, after a first wait.</summary>
        public const float CoolTime = 14f;
        public const float LongChase = 40f, FleeTime = 12f;
        const float AfterOffence = 14f, AfterSeen = 1.5f, FleeSpeed = 6f, RamGap = 3f, ShotGap = 1.5f;
        const int Repeated = 3, RepeatedViolence = 4;

        float wait, cooled, fleeing, sinceRam = RamGap, sinceShot = ShotGap;
        bool saidEvading, brokeOut, violent;

        public int Stars { get; private set; }
        public int Lowest { get; private set; }
        public bool Seen { get; private set; }
        public int Offences { get; private set; }
        /// <summary>Seconds in sight of the police in this chase.</summary>
        public float Chase { get; private set; }
        public float Cooling => Stars > Lowest ? cooled / CoolTime : 0f;
        /// <summary>Out of sight, and the stars are on their way down.</summary>
        public bool Hiding => Stars > 0 && !Seen;

        public event Action Changed;
        /// <summary>The player drove away from the police for a while.</summary>
        public event Action Evaded;

        static int StarsFor(Offence what) => what switch { Offence.HouseAlarm or Offence.BurglarySeen or Offence.Burglary or Offence.Fighting or Offence.RedZoneShots => 1, Offence.OfficerDown => Most, _ => 2 };

        /// <summary>False when it does not count, like the second bump of one crash.</summary>
        public bool Offend(Offence what)
        {
            if (what == Offence.RammedCruiser)
            {
                if (sinceRam < RamGap) return false;
                sinceRam = 0f;
            }
            if (what is Offence.GunFire or Offence.RedZoneShots)
            {
                // A whole magazine at once is one offence, but shooting on is another.
                if (sinceShot < ShotGap) return false;
                sinceShot = 0f;
            }
            violent |= what is Offence.GunFire or Offence.HitOfficer or Offence.OfficerDown;
            Offences += what == Offence.Jailbreak ? 2 : 1;
            brokeOut |= what == Offence.Jailbreak;
            (wait, cooled) = (Mathf.Max(wait, AfterOffence), 0f);
            Set(Mathf.Max(Stars, StarsFor(what)));
            Escalate();
            return true;
        }

        // The third star: a long chase in which the player keeps going, anything more after a jailbreak, or a shootout that goes on.
        void Escalate()
        {
            if (Stars == 2 && (Offences >= Repeated && (brokeOut || Chase >= LongChase) || violent && Offences >= RepeatedViolence)) Set(Most);
        }

        /// <param name="seen">Any police car sees the player.</param>
        /// <param name="speed">How fast the player goes, in metres per second.</param>
        public void Tick(float dt, bool seen, float speed)
        {
            sinceRam += dt;
            sinceShot += dt;
            if (Stars == 0) { Seen = false; return; }
            if (Seen != seen)
            {
                Seen = seen;
                if (seen) (fleeing, saidEvading) = (0f, false);
                Changed?.Invoke();
            }
            if (seen)
            {
                (wait, cooled) = (Mathf.Max(wait - dt, AfterSeen), 0f);
                Chase += dt;
                if (speed > FleeSpeed) fleeing += dt;
                if (fleeing >= FleeTime && !saidEvading)
                {
                    saidEvading = true;
                    Offend(Offence.Evading);
                    Evaded?.Invoke();
                }
                Escalate();
                return;
            }
            if (wait > 0f) { wait -= dt; return; }
            if (Stars <= Lowest) { cooled = 0f; return; }
            cooled += dt;
            if (cooled < CoolTime) return;
            cooled = 0f;
            if (Stars == 1) Clear(); else Set(Stars - 1);
        }

        /// <summary>The police know again where the player is, without seeing them.</summary>
        public void Reveal(float hold)
        {
            if (Stars == 0) return;
            (wait, cooled) = (Mathf.Max(wait, hold), 0f);
        }

        /// <summary>Stars cannot go below this. 0 lets them cool down again.</summary>
        public void KeepAtLeast(int stars)
        {
            Lowest = Mathf.Clamp(stars, 0, Most);
            if (Stars < Lowest) Set(Lowest);
        }

        public void Clear()
        {
            (Offences, Chase, wait, cooled, fleeing, saidEvading, brokeOut, violent, Seen) = (0, 0f, 0f, 0f, 0f, false, false, false, false);
            Set(Lowest);
        }

        public void Restore(int stars)
        {
            wait = AfterOffence;
            Set(Mathf.Clamp(stars, Lowest, Most));
        }

        void Set(int stars)
        {
            if (stars == Stars) return;
            Stars = stars;
            Changed?.Invoke();
        }
    }

    /// <summary>
    /// When the police have the player: a car that stands still beside a cruiser for a moment, or a person
    /// a cruiser stays close to. Moving away in time undoes it.
    /// </summary>
    public class ArrestClock
    {
        public const float InCar = 3f, OnFoot = 1.6f, CarReach = 7.5f, FootReach = 2.4f, FootKeep = 3.2f, Still = 1.6f, Pushed = 3.2f;

        /// <summary>0 to 1.</summary>
        public float Progress { get; private set; }

        /// <summary>True in the moment of the arrest.</summary>
        /// <param name="gap">Metres to the closest cruiser that sees the player, or to the closest officer for somebody on foot.</param>
        public bool Tick(float dt, float gap, float speed, bool onFoot)
        {
            // Once they have the car, a push from a cruiser does not set it free. Driving off does.
            bool held = onFoot ? gap < (Progress > 0.15f ? FootKeep : FootReach) : gap < CarReach && speed < (Progress > 0.15f ? Pushed : Still);
            Progress = Mathf.Clamp01(Progress + (held ? dt / (onFoot ? OnFoot : InCar) : -dt * 0.8f));
            if (Progress < 1f) return false;
            Progress = 0f;
            return true;
        }

        public void Reset() => Progress = 0f;
    }
}
