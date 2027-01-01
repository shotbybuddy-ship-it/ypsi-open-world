using System.Collections.Generic;
using LilYpsi.Crime;
using LilYpsi.People;
using UnityEngine;

namespace LilYpsi.Net
{
    /// <summary>What came in about the police after one player. A smooth track for each cruiser and for each officer. No 3D in here.</summary>
    public class CopTracks
    {
        /// <summary>After this many seconds without news they are gone.</summary>
        public const double Silence = 4.0;

        public class One
        {
            public CopState last;
            /// <summary>Null when the cruiser is not there, and when the officer is in the car.</summary>
            public PlayerTrack car, feet;
        }

        readonly One[] all = { new(), new(), new() };
        double heardAt = double.MinValue;

        public IReadOnlyList<One> All => all;
        public bool Any(double now) => now - heardAt < Silence;

        public void Add(double time, List<CopState> cops, double now)
        {
            heardAt = now;
            for (int i = 0; i < all.Length; i++)
            {
                One one = all[i];
                int found = cops.FindIndex(c => c.slot == i);
                if (found < 0) { (one.car, one.feet) = (null, null); continue; }
                CopState c = one.last = cops[found];
                (one.car ??= new PlayerTrack()).Add(new PlayerState { time = time, driving = true, at = c.at, turn = c.turn, speed = c.speed, steer = c.steer }, now);
                if (!c.Has(CopState.Flag.OfficerOut)) { one.feet = null; continue; }
                (one.feet ??= new PlayerTrack()).Add(new PlayerState { time = time, driving = true, at = c.feet, turn = new Vector3(0f, c.feetYaw, 0f), speed = Quaternion.Euler(0f, c.feetYaw, 0f) * Vector3.forward * c.feetSpeed }, now);
            }
        }
    }

    /// <summary>
    /// The cruisers and officers that are after another player. They are made when there is a chase for the first time, and
    /// only show what comes in: nothing here can push or arrest anybody in our own game.
    /// </summary>
    public class RemotePolice : MonoBehaviour
    {
        const float SeeFrom = 450f, OfficerFrom = 220f;
        readonly RemoteCruiser[] cars = new RemoteCruiser[CopState.Most];
        readonly PersonBody[] officers = new PersonBody[CopState.Most];
        readonly bool[] wasHurt = new bool[CopState.Most];
        Peer peer;
        PoliceCar cruiser;
        Transform eye;

        public IReadOnlyList<RemoteCruiser> Cars => cars;
        public IReadOnlyList<PersonBody> Officers => officers;

        internal void Begin(Peer peer, PoliceCar cruiser) => (this.peer, this.cruiser) = (peer, cruiser);

        internal void Kick(int number) { if (officers[number] != null) officers[number].Kick(); }

        void Update()
        {
            if (cruiser == null) return;
            double now = Time.realtimeSinceStartupAsDouble;
            bool any = peer.cops.Any(now);
            if (eye == null) { if (Camera.main == null) return; eye = Camera.main.transform; }
            for (int i = 0; i < cars.Length; i++)
            {
                CopTracks.One one = peer.cops.All[i];
                bool car = any && one.car != null && Near(one.last.at, SeeFrom), feet = any && one.feet != null && Near(one.last.feet, OfficerFrom);
                if (car && cars[i] == null) cars[i] = PoliceCar.MakeRemote(cruiser, transform);
                if (feet && officers[i] == null) officers[i] = PersonBody.MakeOfficer(transform, one.last.uniform);
                if (cars[i] != null && cars[i].gameObject.activeSelf != car) cars[i].gameObject.SetActive(car);
                if (officers[i] != null && officers[i].gameObject.activeSelf != feet) officers[i].gameObject.SetActive(feet);
                if (car)
                {
                    PlayerState s = one.car.At(now);
                    cars[i].Place(s.at, s.Rotation, s.speed, s.steer, one.last.flags);
                }
                if (!feet) continue;
                PlayerState f = one.feet.At(now);
                PersonBody who = officers[i];
                who.WearUniform(one.last.uniform);
                who.transform.SetPositionAndRotation(f.at, Quaternion.Euler(0f, f.turn.y, 0f));
                who.Speed = Vector3.Dot(f.speed, who.transform.forward);
                who.Jumping = one.last.Has(CopState.Flag.InAir);
                who.Armed = one.last.Has(CopState.Flag.Armed);
                who.Down = one.last.Has(CopState.Flag.Down);
                bool hurt = one.last.Has(CopState.Flag.Hurt);
                if (hurt && !wasHurt[i]) who.Flinch(-who.transform.forward);
                wasHurt[i] = hurt;
            }
        }

        bool Near(Vector3 spot, float reach) => (eye.position - spot).sqrMagnitude < reach * reach;
    }
}
