using System;
using LilYpsi.Core;
using LilYpsi.Jobs;
using LilYpsi.Player;
using LilYpsi.Streaming;
using LilYpsi.UI;
using LilYpsi.Vehicles;
using UnityEngine;

namespace LilYpsi.Crime
{
    /// <summary>
    /// The wanted stars in the game. It tells the rules (WantedLevel) what the police see, calls the police
    /// for every offence, notices when a cruiser has the player, and keeps the player from slipping away
    /// with Start Over or a Yber shift while the police are after them.
    /// </summary>
    public class WantedManager : MonoBehaviour, IWanted
    {
        [SerializeField] SpawnPicker picker;
        [SerializeField] ChunkStreamer streamer;
        [SerializeField] GetInAndOut player;
        [SerializeField] CarController car;
        [SerializeField] YberJobs yber;
        [SerializeField] PoliceDispatch dispatch;
        [SerializeField] JailManager jail;

        const float SafeEvery = 0.5f;
        readonly ArrestClock arrest = new();
        (Vector3 at, Quaternion turn)? home;
        float safeAt;

        public WantedLevel Level { get; } = new();
        public int Stars => Level.Stars;
        public bool Seen => Level.Seen;
        public float Cooling => Level.Cooling;
        /// <summary>0 to 1: how close the police are to having the player.</summary>
        public float Arresting => arrest.Progress;
        /// <summary>The player is knocked out: no offences and no arrest until they are back on their feet.</summary>
        public bool KnockedOut { get; set; }
        /// <summary>The player flies the Drone Cam. The chase goes on for the picture, but nobody gets handcuffs.</summary>
        public bool Filming { get; set; }
        /// <summary>The player has trouble with the law: no bus, no Yber, no starting over.</summary>
        public bool InTrouble => Stars > 0 || jail.State != Custody.Free || jail.Arriving;
        /// <summary>The game goes on: a neighborhood was picked, the map is there and nothing is paused.</summary>
        public bool Running => !picker.Waiting && !streamer.Covered && !Controls.Paused;
        public event Action Changed;
        /// <summary>Good or bad news for the player.</summary>
        public event Action<string, bool> Said;

        void Awake()
        {
            Level.Changed += () => Changed?.Invoke();
            Level.Evaded += () => dispatch.Call(CallKind.Evading, player.Outside);
        }

        public void Offend(Offence what, Vector3 where)
        {
            if (KnockedOut || jail.State == Custody.Jailed || jail.Arriving || !Level.Offend(what)) return;
            OffDuty();
            dispatch.Call(what switch
            {
                Offence.HouseAlarm or Offence.AlarmedBurglary => CallKind.HouseAlarm, Offence.BurglarySeen => CallKind.BurglarySeen, Offence.Burglary or Offence.RedZoneStash => CallKind.Burglary, Offence.RammedCruiser => CallKind.Ramming,
                Offence.Jailbreak => CallKind.Jailbreak, Offence.Fighting => CallKind.Fight, Offence.GunFire or Offence.HitOfficer or Offence.OfficerDown or Offence.RedZoneShots => CallKind.Shots, _ => CallKind.Evading,
            }, where);
            if (what == Offence.RammedCruiser) Said?.Invoke("You rammed a YPD cruiser!", false);
        }

        /// <summary>A criminal does not drive for Yber. The rider hears that the driver went off duty.</summary>
        public void OffDuty()
        {
            if (!yber.Shift.OnDuty) return;
            yber.Shift.GoOffDuty();
            Said?.Invoke("Lil-Yber: you are off duty now", false);
        }

        public void Clear()
        {
            home = null; // jail puts the car at its own curb
            Level.Clear();
            arrest.Reset();
        }

        void Update()
        {
            bool trouble = InTrouble;
            bool inside = player.Porch != null;
            player.MayStartOver = !trouble && !inside;
            yber.Blocked = trouble || inside;
            KeepSafeSpot();
            if (!Running || KnockedOut || jail.State == Custody.Jailed || jail.Arriving) return;
            Suspect suspect = dispatch.Suspect;
            // They stand outside the house and wait: nothing cools down in there.
            if (dispatch.StakeOut != null)
            {
                Level.Tick(0f, false, 0f);
                Level.Reveal(WantedLevel.CoolTime);
                arrest.Reset();
                return;
            }
            int before = Stars;
            Level.Tick(Time.deltaTime, dispatch.InSight, suspect.velocity.magnitude);
            if (Stars == 0)
            {
                arrest.Reset();
                if (before > 0) Said?.Invoke("You lost the YPD!", true);
                return;
            }
            if (Filming) { arrest.Reset(); return; }
            // Nobody walks up to an armed player with handcuffs: first they have to put the pistol away.
            if (arrest.Tick(Time.deltaTime, dispatch.Danger ? float.MaxValue : dispatch.ClosestGap(), suspect.velocity.magnitude, suspect.onFoot)) jail.Arrest(Stars);
        }

        // In a chase, R and the river put the car back where it was a moment ago, not across the city.
        void KeepSafeSpot()
        {
            if (Stars == 0)
            {
                if (home is not (Vector3, Quaternion) old) return;
                if (jail.State == Custody.Free && !jail.Arriving) car.SetStart(old.Item1, old.Item2);
                home = null;
                return;
            }
            home ??= (car.StartPosition, car.StartRotation);
            if (!Running || player.Walking || Time.time < safeAt || car.WheelsOnGround < 4 || car.transform.up.y < 0.95f || streamer.ChunkAt(car.transform.position) == null) return;
            safeAt = Time.time + SafeEvery;
            car.SetStart(car.transform.position + Vector3.up * 0.2f, Quaternion.Euler(0f, car.transform.eulerAngles.y, 0f));
        }
    }
}
