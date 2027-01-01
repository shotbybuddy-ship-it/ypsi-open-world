using System;
using LilYpsi.Core;
using LilYpsi.MapData;
using LilYpsi.Player;
using LilYpsi.Streaming;
using LilYpsi.Vehicles;
using LilYpsi.Wayfinding;
using UnityEngine;

namespace LilYpsi.Jobs
{
    /// <summary>
    /// The Yber job in the game: Y goes on and off duty, F accepts and N says no. It feeds the car to the
    /// rules (YberShift), pays into the wallet, tells the GPS where to go, and moves the beacon and the passenger.
    /// </summary>
    public class YberJobs : MonoBehaviour
    {
        [SerializeField] CityRideSpots city;
        [SerializeField] ChunkStreamer streamer;
        [SerializeField] GetInAndOut player;
        [SerializeField] CarController car;
        [SerializeField] Wallet wallet;
        [SerializeField] Gps gps;
        [SerializeField] Passenger passenger;
        [SerializeField] Renderer beacon;
        [SerializeField] Color pickupColour = new(1f, 0.78f, 0.15f), dropoffColour = new(0.2f, 0.95f, 0.45f);
        [Tooltip("Losing this much speed at once, in metres per second, is a crash.")]
        [SerializeField] float bump = 3f;

        const float BumpGap = 1f;
        static readonly int Colour = Shader.PropertyToID("_Color");
        static readonly string[] Shouts = { "Hey, easy!", "Whoa! Watch the road!", "Ouch! Slow down, please!", "Are you OK to drive?" };

        Rigidbody body;
        Vector3 lastVelocity;
        float bumpAt;
        int shouts;
        MaterialPropertyBlock paint;

        public YberShift Shift { get; private set; }
        public CityRideSpots.Spot[] Spots => city.spots;
        public Passenger Passenger => passenger;
        public Transform Beacon => beacon.transform;
        /// <summary>Only a driver can go on duty. Going off duty has to wait until the ride is finished or cancelled.</summary>
        public bool CanSwitch => !Blocked && !Shift.Busy && (Shift.OnDuty || !player.Walking);
        /// <summary>The police want the player. Yber does not hire them now.</summary>
        public bool Blocked { get; set; }
        /// <summary>The player left the car in the middle of a ride. The ride waits.</summary>
        public bool LeftTheCar => Shift.Busy && player.Walking;
        /// <summary>Where to drive now, or null.</summary>
        public Vector3? Waypoint => Shift.Stage switch
        {
            YberStage.EnRouteToPickup => Shift.Ride.pickup.road,
            YberStage.PassengerOnBoard => Shift.Ride.dropoff.road,
            _ => null,
        };
        public Color WaypointColour => Shift.HasPassenger ? dropoffColour : pickupColour;
        /// <summary>Metres from the car to a spot, in a straight line.</summary>
        public float Away(Vector3 spot) => Vector3.Distance(spot, car.transform.position);
        /// <summary>Metres still to drive in this ride. While the GPS shows the way to something else, a guess.</summary>
        public float RoadLeft => Waypoint is not Vector3 goal ? 0f : gps.ToWaypoint || gps.Route == null ? Away(goal) * 1.3f : gps.Left;
        /// <summary>Metres to drive from the car to a spot.</summary>
        public float RoadTo(Vector3 spot) => gps.RoadDistance(car.transform.position, spot);
        /// <summary>A short message for the driver, and whether it is good news.</summary>
        public event Action<string, bool> Said;

        void Awake()
        {
            body = car.GetComponent<Rigidbody>();
            paint = new MaterialPropertyBlock();
            Shift = new YberShift(new AiRides(city.spots, null, gps.RoadDistance));
            Shift.Changed += Show;
            Shift.Paid += receipt => wallet.Earn(receipt.Total);
            Shift.Paid += receipt => passenger.GetOut(car.transform, receipt.ride);
            Shift.Shaken += ride => Said?.Invoke($"{ride.rider}: \"{Shouts[shouts++ % Shouts.Length]}\"  Tip down to ${Shift.TipSoFar}", false);
            Show();
        }

        public void Switch()
        {
            if (Controls.InMenu) return;
            if (Blocked) { Said?.Invoke("Lil-Yber: not with the YPD after you", false); return; }
            if (Shift.Busy) { Said?.Invoke("Finish this ride first, or cancel it (N)", false); return; }
            if (!CanSwitch) return;
            if (Shift.OnDuty) Shift.GoOffDuty(); else Shift.GoOnDuty();
        }

        // The buttons on the screen come through here too.
        public void Accept() { if (!Controls.InMenu) Shift.Accept(); }
        public void Cancel() { if (!Controls.InMenu) Shift.Cancel(); }

        void Update()
        {
            if (streamer.Covered || Controls.Paused) return;
            if (Controls.Yber.WasPressedThisFrame()) Switch();
            if (Controls.AcceptRide.WasPressedThisFrame()) Accept();
            if (Controls.RefuseRide.WasPressedThisFrame()) Cancel();
            bool riding = Shift.HasPassenger;
            Shift.Tick(Time.deltaTime, new DriverNow { car = car.transform.position, speed = body.linearVelocity.magnitude, inCar = !player.Walking });
            if (!riding && Shift.HasPassenger) Said?.Invoke($"{Shift.Ride.rider} is in the car. Next stop: {Shift.Ride.dropoff.area}", true);
        }

        void FixedUpdate()
        {
            if (body.isKinematic) return; // held still by a menu
            Vector3 change = body.linearVelocity - lastVelocity;
            lastVelocity = body.linearVelocity;
            change.y = 0f; // a hill or a curb is not a crash
            if (change.sqrMagnitude < bump * bump || Time.time < bumpAt) return;
            bumpAt = Time.time + BumpGap;
            // Being put back on the road is not a crash.
            if (body.linearVelocity == Vector3.zero && Vector3.Distance(body.position, car.StartPosition) < 1f) return;
            Shift.Bump(change.magnitude);
        }

        void Show()
        {
            Vector3? spot = Waypoint;
            beacon.gameObject.SetActive(spot != null);
            if (spot is Vector3 at)
            {
                beacon.transform.position = at;
                paint.SetColor(Colour, WaypointColour);
                beacon.SetPropertyBlock(paint);
                gps.SetJob(at, WaypointColour);
            }
            else gps.ClearJob();
            switch (Shift.Stage)
            {
                case YberStage.EnRouteToPickup:
                    if (Shift.Boarding) passenger.GetIn(car.transform, YberShift.BoardingTime); else passenger.WaitFor(Shift.Ride);
                    break;
                case YberStage.PassengerOnBoard: case YberStage.OffDuty: passenger.Hide(); break;
                default: if (passenger.Waiting) passenger.Hide(); break;
            }
        }
    }
}
