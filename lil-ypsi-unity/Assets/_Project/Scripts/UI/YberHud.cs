using LilYpsi.Core;
using LilYpsi.Jobs;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LilYpsi.UI
{
    /// <summary>The Yber button beside the cash, and the card under it with the offer, the ride or the pay.</summary>
    public class YberHud : MonoBehaviour
    {
        [SerializeField] YberJobs jobs;
        [SerializeField] Button duty, accept, refuse;
        [SerializeField] Text dutyWords, refuseWords, title, first, second, third;
        [SerializeField] GameObject card;
        [SerializeField] Color off = new(0.125f, 0.19f, 0.275f), on = new(0.1f, 0.45f, 0.27f);

        const float RefreshEvery = 0.2f, NewsFor = 5f, Mile = 1609.34f, Near = 40f;
        float refreshAt, newsUntil;
        string newsTitle, newsLine, newsMore;

        public bool CardOpen => card.activeSelf;
        public string Title => title.text;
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
        }

        void Thank(Receipt paid)
        {
            string why = paid.bumps > 0 ? paid.speedTip > 0 ? "Quick, but bumpy" : "That was a bumpy ride" : paid.speedTip > 0 ? "Quick and smooth!" : "A smooth ride";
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
            Say(dutyWords, shift.OnDuty ? "Y  Yber: On Duty" : jobs.CanSwitch ? "Y  Yber: Off Duty" : "Yber: get in a car");
            Color colour = shift.OnDuty ? on : off;
            if (duty.image.color != colour) duty.image.color = colour;
            if (duty.interactable != jobs.CanSwitch) duty.interactable = jobs.CanSwitch;

            RideRequest ride = shift.Ride;
            bool offer = shift.Stage == YberStage.Offer;
            bool news = ride == null && Time.unscaledTime < newsUntil;
            Show(card, shift.OnDuty || news);
            Show(accept.gameObject, offer);
            Show(refuse.gameObject, ride != null);
            if (ride != null) Say(refuseWords, offer ? "N  Decline" : "N  Cancel ride");
            if (!card.activeSelf) return;

            if (news) Write(newsTitle, newsLine, newsMore, "");
            else if (ride == null) Write("Looking for riders", "The next request comes in soon", "", "");
            else if (offer)
                Write($"New ride request   {Mathf.CeilToInt(shift.TimeLeft)}s", "Pickup: " + ride.pickup.area, "Drop-off: " + ride.dropoff.area,
                      $"${ride.fare}   {Miles(ride.Length)} trip, {Miles(jobs.Away(ride.pickup.road))} away");
            else if (shift.Stage == YberStage.Boarding) Write($"{ride.rider} is getting in", "Wait a moment", "", "");
            else
            {
                Vector3 goal = jobs.Waypoint.Value;
                bool near = jobs.Away(goal) < Near;
                Write(shift.HasPassenger ? $"Drop off {ride.rider}" : $"Pick up {ride.rider}", (shift.HasPassenger ? "Drop-off: " : "Pickup: ") + (shift.HasPassenger ? ride.dropoff : ride.pickup).area,
                      near ? "Stop inside the light" : Miles(jobs.Away(goal)) + " away", $"${ride.fare} and a tip for a quick, smooth ride");
            }
        }

        static string Miles(float metres) => (metres / Mile).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " mi";

        void Write(string a, string b, string c, string d) { Say(title, a); Say(first, b); Say(second, c); Say(third, d); }

        // Only when something changed, because a changed text makes Unity draw the screen again.
        static void Say(Text text, string words) { if (text.text != words) text.text = words; }
        static void Show(GameObject thing, bool show) { if (thing.activeSelf != show) thing.SetActive(show); }
    }
}
