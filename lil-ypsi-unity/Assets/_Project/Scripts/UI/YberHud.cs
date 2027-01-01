using LilYpsi.Core;
using LilYpsi.Jobs;
using LilYpsi.MapData;
using LilYpsi.Wayfinding;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LilYpsi.UI
{
    /// <summary>The Yber button beside the cash, and the card under it with the offer, the ride or the pay. Short messages show in the middle for a moment.</summary>
    public class YberHud : MonoBehaviour
    {
        [SerializeField] YberJobs jobs;
        [SerializeField] Button duty, accept, refuse;
        [SerializeField] Text dutyWords, refuseWords, title, first, second, third;
        [SerializeField] GameObject card, toast;
        [SerializeField] Text toastWords;
        [SerializeField] Color off = new(0.125f, 0.19f, 0.275f), on = new(0.1f, 0.45f, 0.27f), quiet = new(0.98f, 0.79f, 0.25f), bad = new(1f, 0.55f, 0.45f), good = new(0.56f, 0.93f, 0.58f);

        const float RefreshEvery = 0.2f, NewsFor = 5f, ToastFor = 3.5f, Mile = 1609.34f, Near = 40f;
        public const string GetBack = "Get back in your car to continue the Lil-Yber fare";
        float refreshAt, newsUntil, toastUntil, pickupAway;
        string newsTitle, newsLine, newsMore;
        RideRequest offered;

        public bool CardOpen => card.activeSelf;
        public string Title => title.text;
        public Color TitleColour => title.color;
        /// <summary>The short message in the middle, or nothing.</summary>
        /// <summary>Show the news although the controls are off, such as during a meal.</summary>
        public bool OverMenus { get; set; }
        public string Toast => toast.activeSelf ? toastWords.text : "";
        /// <summary>Everything on the card, one line after another.</summary>
        public string Card => string.Join("\n", title.text, first.text, second.text, third.text);
        public Button Duty => duty;
        public Button AcceptButton => accept;
        public Button RefuseButton => refuse;

        void Start()
        {
            duty.onClick.AddListener(() => Clicked(jobs.Switch));
            accept.onClick.AddListener(() => Clicked(jobs.Accept));
            refuse.onClick.AddListener(() => Clicked(jobs.Cancel));
            jobs.Shift.Changed += Refresh;
            jobs.Shift.Paid += Thank;
            jobs.Shift.Ended += Explain;
            jobs.Said += Tell;
            Refresh();
        }

        static void Clicked(System.Action action)
        {
            action();
            // Otherwise the button stays lit.
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        void Update()
        {
            if (Time.unscaledTime >= refreshAt) Refresh();
            Show(toast, Time.unscaledTime < toastUntil && (!Controls.InMenu || OverMenus));
        }

        /// <summary>A short message in the middle. Other parts of the game use it too.</summary>
        public void Tell(string words, bool happy)
        {
            Say(toastWords, words);
            toastWords.color = happy ? good : bad;
            toastUntil = Time.unscaledTime + ToastFor;
            Refresh();
        }

        void Thank(Receipt paid)
        {
            toastUntil = 0f;
            string why = paid.bumps > 1 ? "That was a bumpy ride" : paid.bumps == 1 ? "One bump, but we made it" : paid.speedTip > 0 ? "Quick and smooth!" : "A smooth ride";
            News($"Ride done:  + ${paid.Total}", paid.Tip > 0 ? $"${paid.ride.fare} fare and ${paid.Tip} tip" : $"${paid.ride.fare} fare, no tip this time", why);
        }

        void Explain(RideRequest ride, RideEnd how)
        {
            switch (how)
            {
                case RideEnd.TimedOut: News("Request missed", $"{ride.rider} found another driver"); break;
                case RideEnd.Cancelled: News("Ride cancelled", "No pay for this one"); break;
                case RideEnd.CarWasMoved: News("Ride over", "The car was moved", $"{ride.rider} did not come along"); break;
                case RideEnd.RiderGaveUp: News("Ride over", $"{ride.rider} does not need a ride any more"); break;
                default: newsUntil = 0f; break;
            }
        }

        void News(string headline, string line, string more = "")
        {
            (newsTitle, newsLine, newsMore, newsUntil) = (headline, line, more, Time.unscaledTime + NewsFor);
            Refresh();
        }

        void Refresh()
        {
            refreshAt = Time.unscaledTime + RefreshEvery;
            YberShift shift = jobs.Shift;
            Say(dutyWords, shift.OnDuty ? "Y  Lil-Yber: On Duty" : jobs.Blocked ? "Lil-Yber: not now" : jobs.CanSwitch ? "Y  Lil-Yber: Off Duty" : "Lil-Yber: get in a car");
            Color colour = shift.OnDuty ? on : off;
            if (duty.image.color != colour) duty.image.color = colour;
            if (duty.interactable != jobs.CanSwitch) duty.interactable = jobs.CanSwitch;

            RideRequest ride = shift.Ride;
            bool offer = shift.Stage == YberStage.OfferPending;
            bool news = ride == null && Time.unscaledTime < newsUntil;
            // Between two rides there is only the news of the last one. "Looking" is only for when it really looks.
            Show(card, ride != null || news || shift.Stage == YberStage.Searching);
            Show(accept.gameObject, offer);
            Show(refuse.gameObject, ride != null);
            if (ride != null) Say(refuseWords, offer ? "N  Decline" : "N  Cancel ride");
            Color headline = shift.Busy ? jobs.WaypointColour : quiet;
            if (title.color != headline) title.color = headline;
            if (!card.activeSelf) return;

            if (news) Write(newsTitle, newsLine, newsMore, "");
            else if (ride == null) Write("Looking for riders", "The next request comes in soon", "", "");
            else if (offer)
            {
                if (offered != ride) (offered, pickupAway) = (ride, jobs.RoadTo(ride.pickup.road)); // worked out once
                Write($"New ride request   {Mathf.CeilToInt(shift.TimeLeft)}s", "Pickup: " + Place(ride.pickup), "Drop-off: " + Place(ride.dropoff),
                      $"${ride.fare}   {Miles(ride.Length)} trip, {Miles(pickupAway)} away");
            }
            else if (jobs.LeftTheCar) Write(shift.HasPassenger ? $"{ride.rider} is waiting in the car" : $"{ride.rider} is waiting", GetBack, "", "");
            else if (shift.Boarding) Write($"{ride.rider} is getting in", "Wait a moment", "", "");
            else
            {
                CityRideSpots.Spot goal = shift.HasPassenger ? ride.dropoff : ride.pickup;
                Write(shift.HasPassenger ? $"Drop off {ride.rider} at {goal.area}" : $"Pick up {ride.rider} at {goal.area}", goal.street == "" ? "" : "On " + goal.street,
                      jobs.Away(goal.road) < Near ? "Stop inside the light" : Gps.Words(jobs.RoadLeft) + " to drive",
                      shift.HasPassenger ? $"${ride.fare} + ${shift.TipSoFar} tip" + (shift.Smooth < 1f ? ", drive smoothly" : " so far") : $"${ride.fare} and a tip for a quick, smooth ride");
            }
        }

        static string Place(CityRideSpots.Spot spot) => spot.street == "" ? spot.area : $"{spot.area}, {spot.street}";
        static string Miles(float metres) => (metres / Mile).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " mi";

        void Write(string a, string b, string c, string d) { Say(title, a); Say(first, b); Say(second, c); Say(third, d); }

        // Only when something changed, because a changed text makes Unity draw the screen again.
        static void Say(Text text, string words) { if (text.text != words) text.text = words; }
        static void Show(GameObject thing, bool show) { if (thing.activeSelf != show) thing.SetActive(show); }
    }
}
