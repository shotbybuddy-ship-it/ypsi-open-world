using LilYpsi.Core;
using LilYpsi.MapData;
using LilYpsi.Player;
using LilYpsi.Streaming;
using LilYpsi.Vehicles;
using UnityEngine;

namespace LilYpsi.Jobs
{
    /// <summary>
    /// The Yber job in the game: Y goes on and off duty, F accepts and N says no. It feeds the car to the
    /// rules (YberShift), pays into the wallet, and moves the beacon and the passenger.
    /// </summary>
    public class YberJobs : MonoBehaviour
    {
        [SerializeField] CityRideSpots city;
        [SerializeField] ChunkStreamer streamer;
        [SerializeField] GetInAndOut player;
        [SerializeField] CarController car;
        [SerializeField] Wallet wallet;
        [SerializeField] Passenger passenger;
        [SerializeField] Renderer beacon;
        [SerializeField] Color pickupColour = new(1f, 0.78f, 0.15f), dropoffColour = new(0.2f, 0.95f, 0.45f);
        [Tooltip("Losing this much speed at once, in metres per second, is a bump.")]
        [SerializeField] float bump = 3f;

        const float BumpGap = 1f;
        static readonly int Colour = Shader.PropertyToID("_Color");

        Rigidbody body;
        Vector3 lastVelocity;
        float bumpAt;
        MaterialPropertyBlock paint;

        public YberShift Shift { get; private set; }
        public CityRideSpots.Spot[] Spots => city.spots;
        public Passenger Passenger => passenger;
        public Transform Beacon => beacon.transform;
        /// <summary>Only a driver can go on duty. Anybody can go off duty.</summary>
        public bool CanSwitch => Shift.OnDuty || !player.Walking;
        /// <summary>Where to drive now, or null.</summary>
        public Vector3? Waypoint => Shift.Stage switch
        {
            YberStage.ToPickup or YberStage.Boarding => Shift.Ride.pickup.road,
            YberStage.ToDropoff => Shift.Ride.dropoff.road,
            _ => null,
        };
        public Color WaypointColour => Shift.HasPassenger ? dropoffColour : pickupColour;
        /// <summary>Metres from the car to a spot, in a straight line.</summary>
        public float Away(Vector3 spot) => Vector3.Distance(spot, car.transform.position);

        void Awake()
        {
            body = car.GetComponent<Rigidbody>();
            paint = new MaterialPropertyBlock();
            Shift = new YberShift(new AiRides(city.spots));
            Shift.Changed += Show;
            Shift.Paid += receipt => wallet.Earn(receipt.Total);
            Shift.Paid += receipt => passenger.GetOut(car.transform, receipt.ride);
            Show();
        }

        public void Switch()
        {
            if (Controls.InMenu || !CanSwitch) return;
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
            Shift.Tick(Time.deltaTime, new DriverNow { car = car.transform.position, speed = body.linearVelocity.magnitude, inCar = !player.Walking });
        }

        void FixedUpdate()
        {
            Vector3 change = body.linearVelocity - lastVelocity;
            lastVelocity = body.linearVelocity;
            change.y = 0f; // a hill or a curb is not a crash
            if (change.sqrMagnitude < bump * bump || Time.time < bumpAt) return;
            bumpAt = Time.time + BumpGap;
            Shift.Bump();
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
            }
            switch (Shift.Stage)
            {
                case YberStage.ToPickup: passenger.WaitFor(Shift.Ride); break;
                case YberStage.Boarding: passenger.GetIn(car.transform, YberShift.BoardingTime); break;
                case YberStage.ToDropoff: case YberStage.OffDuty: passenger.Hide(); break;
                default: if (passenger.Waiting) passenger.Hide(); break;
            }
        }
    }
}
