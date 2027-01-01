using System;
using LilYpsi.Core;
using LilYpsi.Net;

namespace LilYpsi.Admin
{
    /// <summary>
    /// Opens the staff menu with a PIN. In a session the relay checks it (Server/config.json) and also checks every command
    /// for other players itself. Playing alone there is nobody to protect, so the PIN below is enough.
    /// </summary>
    public class AdminAccess
    {
        /// <summary>The PIN for playing alone. The relay has its own, see Server/config.json.</summary>
        public const string SoloPin = "1823";
        public const int Shortest = 4, Longest = 8, MostTries = 5;
        public const double LockedFor = 60.0;

        readonly RelayClient relay;
        readonly Func<double> clock;
        int wrong;
        double lockedUntil;
        bool solo, waiting;

        /// <summary>Opened or closed.</summary>
        public event Action Changed;
        /// <summary>Why the PIN did not work.</summary>
        public event Action<string> Refused;

        public AdminAccess(RelayClient relay, Func<double> clock)
        {
            (this.relay, this.clock) = (relay, clock);
            relay.LoginAnswered += (ok, why) =>
            {
                if (!waiting) return;
                waiting = false;
                if (ok) Opened(); else Refused?.Invoke(why);
            };
            // A PIN that was good alone says nothing to a relay, and the other way round it has to be typed again too.
            relay.LinkChanged += () => { if (relay.Link != Link.Connecting && !Ready) Close(); };
        }

        public bool Ready => relay.Online ? relay.Staff : solo;
        public bool Waiting => waiting;

        public void Try(string pin)
        {
            if (Ready || waiting) return;
            if (relay.Online)
            {
                waiting = relay.Login(pin);
                return;
            }
            if (clock() < lockedUntil) { Refused?.Invoke("Too many wrong tries. Wait a minute."); return; }
            if (pin == SoloPin)
            {
                (solo, wrong) = (true, 0);
                Opened();
                return;
            }
            if (++wrong >= MostTries) (wrong, lockedUntil) = (0, clock() + LockedFor);
            Refused?.Invoke("Wrong PIN");
        }

        void Opened()
        {
            Permissions.Grant(Role.Admin);
            Changed?.Invoke();
        }

        void Close()
        {
            (solo, waiting) = (false, false);
            if (Permissions.Mine == Role.Admin) Permissions.Grant(Role.Player); // an Owner from ?admin on localhost stays
            Changed?.Invoke();
        }
    }
}
