using LilYpsi.Core;
using LilYpsi.Jobs;
using LilYpsi.MapData;
using LilYpsi.Player;
using LilYpsi.Streaming;
using LilYpsi.UI;
using UnityEngine;

namespace LilYpsi.Travel
{
    /// <summary>
    /// Lil-YATA, the city bus: walk or pull up to a stop, press E, pay the fare and go to another neighborhood. A driver
    /// brings the car along. On foot you get off at the stop and your car waits just down the street.
    /// </summary>
    public class BusStops : MonoBehaviour
    {
        [SerializeField] CityHubs city;
        [Tooltip("For the transit center, a stop of its own.")]
        [SerializeField] CityPlaces places;
        [SerializeField] ChunkStreamer streamer;
        [SerializeField] GetInAndOut player;
        [SerializeField] Wallet wallet;
        [SerializeField] BusMenu menu;
        [SerializeField] YberJobs yber;
        [SerializeField] int fare = 5;
        [Tooltip("How close to the stop you must be on foot, in metres.")]
        [SerializeField] float walkReach = 4f;
        [Tooltip("How close the middle of the car must be to the bay, in metres.")]
        [SerializeField] float carReach = 6.5f;

        const float OtherLevel = 3f; // on a bridge over the stop does not count
        GetInAndOut.Offer offer;

        public CityHubs.Hub[] Hubs => city.hubs;
        public int Fare => fare;
        public Wallet Wallet => wallet;
        /// <summary>220 Pearl St. You get on here for every neighborhood. It is not on the list of places to go to.</summary>
        public CityHubs.Hub Center => places.transit;
        /// <summary>The stop the player is at, or null.</summary>
        public CityHubs.Hub Here { get; private set; }

        void Awake() => offer = new GetInAndOut.Offer { words = $"E  Lil-YATA   ${fare}", word = "Bus", accept = () => menu.Show(this) };

        void Update()
        {
            // A Yber passenger wants to go somewhere else, and nobody takes the bus away from the police.
            Here = streamer.Covered || yber.Shift.HasPassenger || yber.Blocked ? null : StopNear(player.Current.position, player.Walking);
            player.Offers(this, Here == null ? null : offer);
        }

        CityHubs.Hub StopNear(Vector3 at, bool walking)
        {
            foreach (CityHubs.Hub hub in city.hubs) if (Near(hub)) return hub;
            return Near(Center) ? Center : null;

            bool Near(CityHubs.Hub hub)
            {
                Vector3 away = (walking ? hub.stop : hub.bay) - at;
                float reach = walking ? walkReach : carReach;
                return Mathf.Abs(away.y) < OtherLevel && away.x * away.x + away.z * away.z < reach * reach;
            }
        }

        /// <summary>Pays and goes. False, and nothing happens, without a stop or enough cash.</summary>
        public bool Ride(CityHubs.Hub to)
        {
            if (Here == null || to == Here || !wallet.TryPay(fare)) return false;
            Go(to, player.Walking);
            return true;
        }

        /// <summary>Puts the player in a neighborhood for free, in the car or on foot at the stop.</summary>
        public void Go(CityHubs.Hub to, bool onFoot)
        {
            Here = null;
            player.Offers(this, null);
            var road = new MapManifest.Spot { name = to.name, x = to.car.x, y = to.car.y, z = to.car.z, facing = to.carFacing };
            // Off the bus you look down the street to your car. The shelter behind you would block the camera otherwise.
            if (onFoot) streamer.JumpOnFoot(road, to.stop, Quaternion.LookRotation(new Vector3(to.car.x - to.stop.x, 0f, to.car.z - to.stop.z)).eulerAngles.y);
            else streamer.Jump(road);
        }
    }
}
