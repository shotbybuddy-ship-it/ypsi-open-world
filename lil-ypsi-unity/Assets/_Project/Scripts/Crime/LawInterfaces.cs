using System;
using System.Collections.Generic;
using UnityEngine;

namespace LilYpsi.Crime
{
    // The police system talks through these. Now computer police use them; in multiplayer a real player in a
    // police car joins the dispatch as one more IPoliceUnit and hears the same calls.

    /// <summary>Something the police hear on the radio.</summary>
    public enum CallKind { HouseAlarm, BurglarySeen, Ramming, Evading, Jailbreak, MonitorPing, Sighting, Burglary, Fight, Shots }

    public struct DispatchCall
    {
        public CallKind kind;
        public Vector3 where;
        public int stars;
        /// <summary>The last ping of a monitor that was cut off.</summary>
        public bool last;
    }

    /// <summary>One police car on duty, driven by the computer or by a player.</summary>
    public interface IPoliceUnit
    {
        string Name { get; }
        /// <summary>A real player. The dispatch then sends one computer car less.</summary>
        bool IsPlayer { get; }
        bool OnDuty { get; }
        Vector3 Position { get; }
        Vector3 Forward { get; }
        /// <summary>It sees the suspect right now.</summary>
        bool SeesSuspect { get; }
        /// <summary>It is on its way to a call, with lights and siren.</summary>
        bool Responding { get; }
        void Hear(DispatchCall call);
    }

    /// <summary>The police radio: who is on duty, where the suspect was seen last, and every call.</summary>
    public interface IDispatch
    {
        IReadOnlyList<IPoliceUnit> Units { get; }
        bool InSight { get; }
        Vector3? LastKnown { get; }
        event Action<DispatchCall> Called;
        void Call(CallKind kind, Vector3 where, bool last = false);
        void Join(IPoliceUnit unit);
        void Leave(IPoliceUnit unit);
    }

    public interface IWanted
    {
        int Stars { get; }
        /// <summary>The police see the player right now.</summary>
        bool Seen { get; }
        /// <summary>0 to 1: how much of the current star has cooled down.</summary>
        float Cooling { get; }
        event Action Changed;
        void Offend(Offence what, Vector3 where);
        void Clear();
    }

    public interface ICrime
    {
        /// <summary>What the stolen things on the player are worth at a fence, in dollars.</summary>
        int HotGoods { get; }
        /// <summary>The police take all of it. Returns what it was worth.</summary>
        int Confiscate();
    }

    public interface IJail
    {
        Custody State { get; }
        void Arrest(int stars);
        bool PayBail();
        bool CutMonitor();
    }
}
