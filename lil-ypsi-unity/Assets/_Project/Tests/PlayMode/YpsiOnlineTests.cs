using System.Collections;
using System.Linq;
using LilYpsi.Admin;
using LilYpsi.Core;
using LilYpsi.Crime;
using LilYpsi.MapData;
using LilYpsi.Net;
using LilYpsi.People;
using LilYpsi.Player;
using LilYpsi.Streaming;
using LilYpsi.Town;
using LilYpsi.UI;
using LilYpsi.Wayfinding;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using Pose = LilYpsi.People.Pose;
using UnityEngine.UI;

namespace LilYpsi.Tests
{
    public abstract class OnlineTest : DrivingTest
    {
        protected override string SceneName => "YpsiStreets";

        protected static T The<T>() where T : Object => Object.FindAnyObjectByType<T>(FindObjectsInactive.Include);
        protected static AdminMenu Admin => The<AdminMenu>();
        protected static ChatBox Chat => The<ChatBox>();
        protected static CharacterCreator Creator => The<CharacterCreator>();
        protected static Multiplayer Net => The<Multiplayer>();
        protected static GetInAndOut Player => The<GetInAndOut>();

        protected IEnumerator Tap(Key key)
        {
            yield return Hold(0.1f, key);
            yield return Hold(0.1f);
        }

        protected static IEnumerator Type(string words)
        {
            foreach (char c in words)
            {
                InputSystem.QueueTextEvent(Keyboard.current, c);
                yield return null;
            }
            yield return null;
        }

        protected IEnumerator Unlock(string pin = AdminAccess.SoloPin)
        {
            yield return Tap(Key.F9);
            Assert.IsTrue(Admin.Open && !Admin.Unlocked, "asks for the PIN first");
            foreach (char c in pin) yield return Tap(c == '0' ? Key.Digit0 : Key.Digit1 + (c - '1'));
            yield return Tap(Key.Enter);
        }
    }

    /// <summary>The very first visit: the Character Creator comes before the neighborhood picker.</summary>
    public class YpsiFirstVisitTests : OnlineTest
    {
        // Everything in the closet, to see all of it on somebody.
        protected override IClosetStore Clothes => new MemoryClosetStore(System.Enum.GetValues(typeof(Slot)).Cast<Slot>().SelectMany(Wardrobe.Of).Select(i => i.Id).ToArray());
        protected override bool KeepPicker => true;
        protected override IProfileStore Looks => new MemoryProfileStore();

        [UnityTest]
        public IEnumerator MakesACharacterAndThenPicksANeighborhood()
        {
            CharacterCreator creator = Creator;
            var picker = The<SpawnPicker>();
            Assert.IsTrue(creator.Open && !picker.Open && Controls.InMenu, "the creator is first");
            yield return Tap(Key.Escape);
            Assert.IsTrue(creator.Open, "nothing to go back to");

            creator.Frames[(int)Frame.Female].onClick.Invoke();
            Assert.AreEqual(Frame.Female, creator.Draft.Fit.Frame, "her own clothes");
            creator.NameField.Begin();
            creator.NameField.Value = "";
            yield return Type("Tasha E1\b");
            Assert.IsTrue(creator.Open, "E is only a letter now");
            yield return Type("\r");
            Assert.AreEqual("Tasha E", creator.Draft.name);
            PhotoOfScreen("creator_me");

            foreach ((CharacterCreator.Page page, int style, int colour) in new[] { (CharacterCreator.Page.Fit, 1, 4), (CharacterCreator.Page.Hat, (int)Hat.FittedCap, 3), (CharacterCreator.Page.Shades, (int)Shades.Dark, -1), (CharacterCreator.Page.Chain, (int)Chain.Gold, -1), (CharacterCreator.Page.Bag, (int)Bag.Backpack, -1) })
            {
                creator.Tabs[(int)page].onClick.Invoke();
                creator.Buttons[style].onClick.Invoke();
                if (colour >= 0) creator.Colours[colour].onClick.Invoke();
                else Assert.IsFalse(creator.Colours[0].gameObject.activeSelf, "no colours here");
                yield return new WaitForSeconds(0.6f);
                PhotoOfScreen("creator_" + page);
            }
            string chosen = creator.Draft.ToJson();
            creator.Done.onClick.Invoke();
            yield return null;
            Assert.AreEqual(chosen, MyCharacter.Mine.ToJson());
            CharacterProfile mine = MyCharacter.Mine;
            Assert.AreEqual((1, 10, 4, 1, 3), (mine.frame, mine.fit, mine.colourway, mine.hat, mine.hatColour));
            Assert.AreEqual((1, 1, 1), (mine.shades, mine.chain, mine.bag));
            yield return new WaitForSeconds(0.3f);
            Assert.IsTrue(!creator.Open && picker.Open, "now the neighborhood");
            Assert.AreNotEqual(0, Camera.main.cullingMask, "the city is back");
            picker.Buttons[0].onClick.Invoke();
            yield return MapToLoad();
            Assert.IsFalse(Controls.InMenu);
            PersonBody driver = car.GetComponentInChildren<PersonBody>();
            Assert.AreEqual(("Tasha E", Pose.Seated), (driver.Wearing.name, driver.Pose), "sits in the car");
        }
    }

    /// <summary>Playing alone: nothing of multiplayer gets in the way, and the staff menu works with the PIN of the game.</summary>
    public class YpsiSoloTests : OnlineTest
    {
        [UnityTest]
        public IEnumerator SettingsOpensTheCreator([Values(false, true)] bool fingers)
        {
            GameSettings.TouchControls = fingers;
            var settings = The<SettingsMenu>();
            settings.Show();
            yield return null;
            PhotoOfScreen("settings_" + fingers);
            settings.CustomizeButton.onClick.Invoke();
            yield return new WaitForSeconds(0.3f);
            Assert.IsTrue(Creator.Open && !settings.Open && Controls.Paused);
            foreach (CharacterCreator.Page page in System.Enum.GetValues(typeof(CharacterCreator.Page)))
            {
                Creator.Show(page);
                yield return null;
                foreach ((int w, int h) in new[] { (1280, 720), (844, 390), (720, 1280) }) InWindow(w, h, () => Tidy(Creator.transform, $"creator {page} {w}x{h}"));
            }
            InWindow(844, 390, () => Photo("creator_phone_" + fingers, null, 844, 390));
            string before = MyCharacter.Mine.ToJson();
            Creator.Random.onClick.Invoke();
            yield return Tap(Key.Escape);
            Assert.AreEqual((false, before, false), (Creator.Open, MyCharacter.Mine.ToJson(), Controls.Paused), "Esc changes nothing");

            settings.Show();
            settings.CustomizeButton.onClick.Invoke();
            yield return null;
            Creator.Tabs[(int)CharacterCreator.Page.Hat].onClick.Invoke();
            yield return Tap(Key.Digit3);
            Assert.AreEqual(0, Creator.Draft.hat, "the skully is not ours");
            StringAssert.Contains("Skully is $20 at the Clothing Shop", Creator.Hint);
            InWindow(390, 844, () => Photo("creator_locked_" + fingers, null, 390, 844));
            yield return Tap(Key.Digit2);
            Creator.Colours[4].onClick.Invoke();
            Assert.AreEqual(0, Creator.Draft.hatColour, "nor is this colour");
            StringAssert.Contains("Clothing Shop", Creator.Hint);
            Creator.Done.onClick.Invoke();
            yield return null;
            Assert.AreEqual((int)Hat.FittedCap, MyCharacter.Mine.hat);
            Player.WalkFrom(car.transform.position + Vector3.left * 3f, 0f);
            yield return null;
            Assert.AreEqual((int)Hat.FittedCap, The<WalkingPerson>().GetComponentInChildren<PersonBody>().Wearing.hat);
            Assert.IsFalse(car.GetComponentsInChildren<PersonBody>().Any(), "nobody at the wheel while walking");
        }

        [UnityTest]
        public IEnumerator WorksWithoutAnybodyElse()
        {
            Assert.AreEqual(("Solo", 0), (Chat.Online, Net.Others.Count));
            Vector3 from = car.transform.position;
            yield return Hold(1.5f, Key.W);
            Press();
            Assert.Greater(Vector3.Distance(from, car.transform.position), 2f, "drives as always");

            yield return Tap(Key.T);
            Assert.IsTrue(Chat.Typing && Controls.Typing);
            yield return Type("hi me\r");
            Assert.IsFalse(Chat.Typing || Controls.Typing || Controls.InMenu);
            StringAssert.Contains("hi me", Chat.Lines);
            StringAssert.Contains("solo", Chat.Lines);
            yield return Tap(Key.Enter);
            yield return Type("no\u001b");
            Assert.IsFalse(Chat.Typing || Chat.Lines.Contains("> no"));
            PhotoOfScreen("chat_solo");
        }

        [UnityTest]
        public IEnumerator TheStaffMenuNeedsThePin()
        {
            yield return Unlock("9999");
            Assert.IsFalse(Admin.Unlocked || Permissions.IsAdmin);
            Assert.AreEqual("Wrong PIN", Admin.Status);
            PhotoOfScreen("admin_pin");
            int cash = The<Wallet>().Cash;
            Admin.Deeds[0].onClick.Invoke();
            Assert.AreEqual(cash, The<Wallet>().Cash, "nothing works without it");
            yield return Tap(Key.Digit1);
            yield return Tap(Key.Backspace);
            foreach (char c in AdminAccess.SoloPin) yield return Tap(Key.Digit1 + (c - '1'));
            yield return Tap(Key.Enter);
            Assert.IsTrue(Admin.Unlocked && Permissions.IsAdmin);
            yield return Tap(Key.F9);
            Assert.IsFalse(Admin.Open);
            The<SettingsMenu>().Show();
            The<SettingsMenu>().StaffButton.onClick.Invoke();
            yield return null;
            Assert.IsTrue(Admin.Open && Admin.Unlocked, "the button in Settings, and no PIN twice");
        }

        [UnityTest]
        public IEnumerator PlayerAndWorldActions()
        {
            yield return Unlock();
            AdminActions act = Admin.Actions;
            var wallet = The<Wallet>();
            var supplies = The<Supplies>();
            var wanted = The<WantedManager>();
            int cash = wallet.Cash;
            Admin.Deeds[0].onClick.Invoke();
            Assert.AreEqual(cash + 1000, wallet.Cash);

            supplies.Tank.Burn(5000f, 1f, 30f, 30f);
            Assert.IsTrue(supplies.Tank.Dry);
            Admin.Deeds[1].onClick.Invoke();
            Assert.AreEqual(100, supplies.Tank.Percent);
            Admin.Deeds[2].onClick.Invoke();
            Assert.IsTrue(act.InfiniteFuel);
            supplies.Energy.Tick(500f, true);
            Assert.IsTrue(supplies.Energy.Winded);
            Admin.Deeds[3].onClick.Invoke();
            Assert.IsTrue(supplies.Energy.Level == Energy.Full && !supplies.Energy.Winded);

            foreach (int stars in new[] { 1, 3, 2, 0 }) { Admin.Stars[stars].onClick.Invoke(); Assert.AreEqual(stars, wanted.Stars); }
            PhotoOfScreen("admin_player");
            foreach (bool fingers in new[] { false, true })
            {
                GameSettings.TouchControls = fingers;
                yield return null;
                for (int i = 0; i < 3; i++) { Admin.Tabs[i].onClick.Invoke(); foreach ((int w, int h) in new[] { (1280, 720), (844, 390) }) InWindow(w, h, () => Tidy(Admin.transform, $"admin page {i} {w}x{h}")); }
            }
            InWindow(844, 390, () => Photo("admin_phone", null, 844, 390));
            GameSettings.TouchControls = false;

            for (int i = 0; i < 4; i++)
            {
                Admin.Times[i].onClick.Invoke();
                Assert.AreEqual(AdminActions.Moments[i].hour, CityClock.Hour, 0.05f);
            }
            Admin.Tabs[1].onClick.Invoke();
            PhotoOfScreen("admin_world");

            car.transform.SetPositionAndRotation(car.transform.position + Vector3.up, Quaternion.Euler(0f, 30f, 180f));
            Admin.Deeds[4].onClick.Invoke();
            Assert.Greater(car.transform.up.y, 0.99f);
            yield return Tap(Key.F9);
            yield return Hold(3f, Key.W);
            Press();
            Assert.AreEqual(100f, supplies.Tank.Level, 0.001f, "nothing burned");
            Assert.Greater(car.transform.up.y, 0.9f);
        }

        [UnityTest]
        public IEnumerator TeleportsToPlacesAndThePin()
        {
            yield return Unlock();
            AdminActions act = Admin.Actions;
            var gps = The<Gps>();
            Assert.Greater(act.Places.Count, 12);
            Assert.AreEqual(act.Places.Count, act.Places.Select(p => p.name).Distinct().Count());
            Admin.PlaceButtons[1].onClick.Invoke();
            Assert.IsFalse(Admin.Open, "out of the way");
            yield return Landed(act.Places[1].at, 80f);
            int tower = act.Places.ToList().FindIndex(p => p.name.Contains("Tower"));
            Assert.Greater(tower, 0);
            act.Teleport(tower);
            yield return Landed(act.Places[tower].at, 150f);
            Assert.IsFalse(act.TeleportToPin(), "no pin yet");
            Vector2 pin = act.Places[3].at;
            gps.SetWaypoint(pin);
            Assert.IsTrue(act.TeleportToPin());
            yield return Landed(pin, 80f);
        }

        IEnumerator Landed(Vector2 near, float within)
        {
            yield return MapToLoad();
            yield return new WaitForSeconds(1.5f);
            Vector3 at = car.transform.position;
            Assert.Less(Vector2.Distance(Gps.Flat(at), near), within);
            Assert.IsFalse(Player.Walking);
            Assert.Greater(car.transform.up.y, 0.9f, "on its wheels");
            Assert.AreEqual(4, car.WheelsOnGround, $"on the ground at {at}");
            Assert.AreEqual(SurfaceAt(Gps.Flat(at)).point.y, at.y, 1.2f);
        }

        [UnityTest]
        public IEnumerator ClearsJailAndTheMonitor()
        {
            yield return Unlock();
            yield return Tap(Key.F9);
            var jail = The<JailManager>();
            AdminActions act = Admin.Actions;
            Assert.IsFalse(act.ClearJail(), "nothing to clear");
            jail.Arrest(2);
            yield return new WaitForSeconds(4.5f);
            yield return MapToLoad();
            Assert.AreEqual(Custody.Jailed, jail.State);
            Assert.IsFalse(act.SetStars(2), "no stars in jail");
            Assert.IsTrue(act.ClearJail());
            yield return null;
            Assert.AreEqual(Custody.Free, jail.State);
            Assert.IsFalse(jail.InYard(Player.Current.position));
            jail.Sentence.Book(2);
            jail.Sentence.BreakOut();
            Assert.AreEqual(Custody.OnTheRun, jail.State);
            Assert.IsTrue(act.ClearJail());
            Assert.AreEqual((Custody.Free, 0), (jail.State, The<WantedManager>().Stars));
        }

        // Every visible button is on the screen, big enough, and not under another one.
        public static void Tidy(Transform screen, string where)
        {
            Button[] all = screen.GetComponentsInChildren<Button>().Where(b => b.isActiveAndEnabled).ToArray();
            Rect[] at = all.Select(b => Place((RectTransform)b.transform)).ToArray();
            for (int i = 0; i < all.Length; i++)
            {
                Assert.IsTrue(at[i].xMin > -0.002f && at[i].yMin > -0.002f && at[i].xMax < 1.002f && at[i].yMax < 1.002f, $"{all[i].name} is cut off, {where}");
                for (int j = 0; j < i; j++) Assert.IsFalse(at[i].Overlaps(at[j]), $"{all[i].name} covers {all[j].name}, {where}");
            }
        }

        // In parts of the screen.
        static Rect Place(RectTransform r)
        {
            var c = new Vector3[4];
            r.GetWorldCorners(c);
            Vector3 a = Camera.main.WorldToViewportPoint(c[0]), b = Camera.main.WorldToViewportPoint(c[2]);
            return Rect.MinMaxRect(a.x, a.y, b.x, b.y);
        }
    }

    /// <summary>In a session, with a pretend relay.</summary>
    public class YpsiSessionTests : OnlineTest
    {
        PretendLine line;
        protected override System.Func<ILine> Line => () => line = new PretendLine { Open = true, Answer = new[] { PretendLine.Card(3, tasha) } };
        static readonly CharacterProfile tasha = new() { name = "Tasha", frame = 1, fit = 10, colourway = 4, hat = 1, hatColour = 7, shades = 1, chain = 1, bag = 1 };

        IEnumerator Join()
        {
            yield return null;
            Assert.IsTrue(Net.Online);
        }

        // Tasha says where she is for a while.
        IEnumerator Moves(float seconds, bool driving, System.Func<float, Vector3> at, Vector3 speed, PlayerState.Flag flags = 0, Vector3 carAt = default)
        {
            float from = Time.time, next = 0f;
            while (Time.time - from < seconds)
            {
                float t = Time.time - from;
                if (t >= next)
                {
                    next += 1f / 12f;
                    float yaw = speed == Vector3.zero ? 90f : Quaternion.LookRotation(speed).eulerAngles.y;
                    line.coming.Add(new PlayerState { time = Time.realtimeSinceStartupAsDouble, driving = driving, at = at(t), speed = speed, turn = new Vector3(0f, yaw, 0f), flags = flags, carAt = carAt, carYaw = 20f }.Encode().Insert(2, "3|"));
                }
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator ShowsAnotherPlayerWalkingAndDriving()
        {
            yield return Join();
            Assert.AreEqual("Players Online: 2", Chat.Online);
            RemotePlayer her = Net.Others[3];
            Assert.AreEqual(("Tasha", tasha.ToJson()), (her.NameShown, her.Body.Wearing.ToJson()));
            Vector3 right = car.transform.right, ahead = car.transform.forward, start = car.transform.position + ahead * 7f - right * 2f, parked = car.transform.position + ahead * 12f + right * 3.5f;
            start.y = SurfaceAt(Gps.Flat(start)).point.y;
            yield return Moves(1.6f, false, t => start + right * (1.5f * t), right * 1.5f, 0, parked);
            Assert.IsTrue(her.Body.gameObject.activeSelf && !her.Driving && !her.Driver.gameObject.activeSelf);
            Assert.AreEqual(Pose.Walk, her.Body.Pose);
            Assert.Less(Vector3.Distance(her.Position, start + right * 2.2f), 0.5f);
            Assert.Less(Vector3.Distance(her.Car.transform.position, parked), 0.05f, "her car is where she left it");
            PhotoOfScreen("net_walking");

            float z = her.Car.Wheel(0).localEulerAngles.x;
            yield return Moves(1.2f, true, t => parked + ahead * (8f * t), ahead * 8f, PlayerState.Flag.Braking);
            Assert.IsTrue(her.Driving && her.Driver.gameObject.activeSelf && !her.Body.gameObject.activeSelf);
            Assert.AreEqual(Pose.Seated, her.Driver.Pose);
            Assert.IsTrue(her.Car.Lights.BrakeLightsOn);
            Assert.AreNotEqual(z, her.Car.Wheel(0).localEulerAngles.x, "the wheels roll");
            Assert.IsEmpty(her.GetComponentsInChildren<Collider>(true), "cannot push anybody");
            PhotoOfScreen("net_driving");

            line.coming.Add("{\"t\":\"look\",\"id\":3,\"look\":{\"name\":\"Tash\",\"frame\":1,\"hat\":2}}");
            yield return null;
            yield return null;
            Assert.AreEqual(("Tash", 2), (her.NameShown, her.Body.Wearing.hat));
            line.coming.Add("{\"t\":\"left\",\"id\":3}");
            yield return null;
            yield return null;
            Assert.AreEqual((0, "Players Online: 1"), (Net.Others.Count, Chat.Online));
            Assert.IsTrue(her == null, "gone from the street");
            StringAssert.Contains("Tash left", Chat.Lines);
        }

        [UnityTest]
        public IEnumerator ShowsThePoliceAfterAnotherPlayer()
        {
            yield return Join();
            Vector3 right = car.transform.right, ahead = car.transform.forward, start = car.transform.position + ahead * 11f, feet = car.transform.position + ahead * 7f - right * 2f;
            feet.y = SurfaceAt(Gps.Flat(feet)).point.y;
            float yaw = Quaternion.LookRotation(right).eulerAngles.y;
            IEnumerator Chase(float seconds, bool stands)
            {
                float from = Time.time, next = 0f;
                for (float t = 0f; t < seconds; t = Time.time - from)
                {
                    if (t >= next)
                    {
                        next += 1f / 8f;
                        var c = new CopState { slot = 1, flags = CopState.Flag.Lights | CopState.Flag.OfficerOut | (stands ? CopState.Flag.Armed : 0), at = start, turn = new Vector3(0f, yaw, 0f), feet = stands ? feet + right * 4f : feet + right * (4f * t / seconds), feetYaw = yaw, feetSpeed = stands ? 0f : 4f / seconds };
                        line.coming.Add(CopState.Encode(Time.realtimeSinceStartupAsDouble, new System.Collections.Generic.List<CopState> { c }).Insert(2, "3|"));
                    }
                    yield return null;
                }
            }
            yield return Moves(0.3f, false, _ => feet + right * 6f, Vector3.zero, 0, start + ahead * 9f);
            yield return Chase(1f, false);
            RemotePolice police = Net.Others[3].Cops;
            RemoteCruiser cruiser = police.Cars[1];
            PersonBody officer = police.Officers[1];
            Assert.IsTrue(cruiser.gameObject.activeSelf && officer.gameObject.activeSelf && police.Cars[0] == null);
            Assert.Less(Vector3.Distance(cruiser.transform.position, start), 0.05f);
            Assert.IsTrue(cruiser.Bar.Red || cruiser.Bar.Blue);
            Assert.IsFalse(cruiser.Bar.SirenOn, "the officer stepped out");
            Assert.Greater(officer.Speed, 2f);
            Assert.IsEmpty(police.GetComponentsInChildren<Collider>(true), "cannot push anybody");
            Assert.IsEmpty(police.GetComponentsInChildren<Rigidbody>(true));
            Assert.AreEqual(0, The<WantedManager>().Stars, "they are not after us");
            yield return Chase(0.9f, true);
            Assert.IsTrue(officer.Armed && officer.Pose == Pose.Idle);
            PhotoOfScreen("net_police");
            line.coming.Add("c|3|" + (long)(Time.realtimeSinceStartupAsDouble * 1000));
            yield return null;
            yield return null;
            Assert.IsFalse(cruiser.gameObject.activeSelf || officer.gameObject.activeSelf, "the chase is over");
        }

        /// <summary>Two players and one house: who takes what, who sees whom, and the door that is shut afterwards.</summary>
        [UnityTest]
        [Timeout(120000)]
        public IEnumerator HousesAreSharedWithEverybody()
        {
            yield return Join();
            var crime = The<CrimeManager>();
            HouseVisits visits = crime.Visits;
            var wanted = The<WantedManager>();
            void News(int who, string act, int house, int loot, int taken, bool alarm, float wait) =>
                line.coming.Add($"{{\"t\":\"house\",\"id\":{who},\"act\":\"{act}\",\"house\":{house},\"loot\":{loot},\"taken\":{taken},\"alarm\":{(alarm ? "true" : "false")},\"wait\":{wait}}}");
            Vector3 door = crime.City.houses[0].door;
            RoadGraph.OnRoad on = The<Gps>().Roads.Snap(Gps.Flat(door));
            Player.WalkFrom(door + Vector3.up * 0.05f, 0f);
            streamer.JumpOnFoot(new MapManifest.Spot { x = on.spot.x, y = door.y + 1f, z = on.spot.y }, door + Vector3.up * 0.05f, 0f);
            yield return MapToLoad();
            yield return new WaitForSeconds(0.4f);

            // She is in there already, and was quicker with the cash. From the porch nobody sees her.
            Vector3 floor = visits.FloorOf(0);
            yield return Moves(0.6f, false, _ => floor + new Vector3(-1f, 0f, 3.9f), Vector3.zero, PlayerState.Flag.Inside);
            RemotePlayer her = Net.Others[3];
            Assert.IsTrue(her.Inside);
            Assert.IsFalse(her.Body.gameObject.activeSelf, "a ghost under the street");
            yield return Tap(Key.E);
            for (float end = Time.time + 3f; (!visits.Inside || visits.Fading) && Time.time < end;) yield return null;
            Assert.IsTrue(visits.Inside);
            Assert.IsTrue(line.Words.Any(t => t.Contains("\"t\":\"house\"") && t.Contains("\"act\":\"in\"") && t.Contains("\"house\":0")));
            News(0, "state", 0, 0, 1, false, 0);
            yield return Moves(0.8f, false, _ => floor + new Vector3(-1f, 0f, 3.9f), Vector3.zero, PlayerState.Flag.Inside);
            Assert.IsTrue(her.Body.gameObject.activeSelf, "in the same room we see her");
            Assert.Less(Vector3.Distance(her.Position, floor + new Vector3(-1f, 0f, 3.9f)), 0.3f);
            Assert.IsTrue(crime.Heist[0].taken);
            Assert.IsFalse(visits.Room.loot[0].thing.activeSelf);
            PhotoOfScreen("net_house");
            Assert.IsTrue(PlayerState.TryDecode(line.sent.Last(t => t[0] == 's').Insert(2, "1|"), out _, out PlayerState mine));
            Assert.AreNotEqual((PlayerState.Flag)0, mine.flags & PlayerState.Flag.Inside);

            // We ask, and only the answer puts it in the bag.
            Player.WalkFrom(visits.Room.transform.TransformPoint(visits.Room.loot[1].at), 0f);
            yield return new WaitForSeconds(0.25f);
            yield return Tap(Key.E);
            Assert.IsTrue(line.Words.Last().Contains("\"act\":\"grab\"") && line.Words.Last().Contains("\"loot\":1"));
            Assert.IsFalse(crime.Heist[1].taken, "not before the answer");
            News(7, "grab", 0, 1, 3, false, 0);
            yield return null;
            yield return null;
            Assert.IsTrue(crime.Heist[1].taken);
            int goods = crime.HotGoods;
            Assert.Greater(goods, 0);
            // The next one she gets.
            Player.WalkFrom(visits.Room.transform.TransformPoint(visits.Room.loot[2].at), 0f);
            yield return new WaitForSeconds(0.25f);
            yield return Tap(Key.E);
            News(3, "grab", 0, 2, 7, false, 0);
            yield return new WaitForSeconds(1.3f);
            Assert.AreEqual(goods, crime.HotGoods, "never both");
            Assert.IsTrue(crime.Heist[2].taken);
            // An old relay that does not answer: then it is ours after a second.
            int cash = The<Wallet>().Cash;
            Player.WalkFrom(visits.Room.transform.TransformPoint(visits.Room.loot[3].at), 0f);
            yield return new WaitForSeconds(0.25f);
            yield return Tap(Key.E);
            yield return new WaitForSeconds(1.1f);
            Assert.Greater(The<Wallet>().Cash, cash);
            Assert.IsTrue(line.Said("\"act\":\"alarm\""));
            Assert.AreEqual(1, wanted.Stars);

            Player.WalkFrom(visits.Room.transform.TransformPoint(new Vector3(0f, 0.05f, 0.7f)), 180f);
            yield return new WaitForSeconds(0.25f);
            yield return Tap(Key.E);
            for (float end = Time.time + 3f; visits.Inside && Time.time < end;) yield return null;
            Assert.IsTrue(line.Said("\"act\":\"out\""));
            yield return Moves(0.6f, false, _ => floor + new Vector3(-1f, 0f, 3.9f), Vector3.zero, PlayerState.Flag.Inside);
            Assert.IsFalse(her.Body.gameObject.activeSelf, "out of the house, out of sight");

            // Her own robbery somewhere else: it rings there, that door is shut here too, and nobody is after us for it.
            int stars = wanted.Stars;
            News(3, "alarm", 5, 0, 8, true, 0);
            News(3, "out", 5, 0, 8, false, 300);
            News(3, "out", 999, 0, 8, false, 300);
            yield return null;
            yield return null;
            Assert.IsFalse(crime.Heist.IsOpen(5));
            Assert.AreEqual(stars, wanted.Stars);
        }

        [UnityTest]
        public IEnumerator SendsWhereWeAreAndWhoWeAre()
        {
            yield return Join();
            PlayerState Last() { Assert.IsTrue(PlayerState.TryDecode(line.sent.Last(t => t[0] == 's').Insert(2, "1|"), out _, out PlayerState s)); return s; }
            int before = line.sent.Count;
            yield return Hold(2f, Key.W);
            Assert.That(line.sent.Count - before, Is.InRange(14, 28), "about twelve a second");
            PlayerState s = Last();
            Assert.IsTrue(s.driving);
            Assert.Greater(s.speed.magnitude, 2f);
            Assert.Less(Vector3.Distance(s.at, car.transform.position), 3f);
            Press();
            Player.WalkFrom(car.transform.position - car.transform.right * 3f, 40f);
            yield return new WaitForSeconds(1f);
            s = Last();
            Assert.IsFalse(s.driving);
            Assert.Less(Vector3.Distance(s.carAt, car.transform.position), 1f);
            yield return new WaitForSeconds(3f); // the car rolls to a stop by itself
            before = line.sent.Count;
            yield return new WaitForSeconds(2f);
            Assert.Less(line.sent.Count - before, 9, "standing still is quiet");
            MyCharacter.Save(new CharacterProfile { name = "New Name", hat = 2 });
            Assert.IsTrue(line.Said("\"t\":\"look\"") && line.Said("New Name"));
        }

        [UnityTest]
        public IEnumerator ChatClockAndStaffWork()
        {
            yield return Join();
            Assert.AreEqual(21.5f, CityClock.Hour, 0.1f, "the relay's time");
            line.coming.Add("{\"t\":\"clock\",\"hour\":6.5,\"day\":3,\"rate\":6}");
            line.coming.Add("{\"t\":\"chat\",\"id\":3,\"name\":\"Tasha\",\"text\":\"meet me at the <b>Water Tower</b>\"}");
            line.coming.Add("{\"t\":\"announce\",\"name\":\"Boss\",\"text\":\"Car meet in 5\"}");
            yield return null;
            yield return null;
            Assert.AreEqual(6.5f, CityClock.Hour, 0.05f);
            StringAssert.Contains("Tasha:</b></color> meet me at the bWater Tower/b", Chat.Lines);
            Assert.AreEqual("Car meet in 5", Chat.Announcement);
            yield return new WaitForSeconds(1f);
            PhotoOfScreen("net_chat");
            GameSettings.TouchControls = true;
            yield return new WaitForSeconds(0.2f);
            InWindow(844, 390, () => { YpsiSoloTests.Tidy(GameObject.Find("HUD").transform, "HUD on a phone"); ApartFromThumbs(); Photo("net_phone", null, 844, 390); });
            Chat.Button.onClick.Invoke();
            yield return null;
            Assert.IsTrue(Chat.Typing && Controls.InMenu, "the Chat button");
            yield return Type("on my way\r");
            Assert.IsTrue(line.Said("on my way"));
            GameSettings.TouchControls = false;

            yield return Unlock("4455");
            Assert.IsTrue(line.Said("\"pin\":\"4455\""));
            Assert.IsFalse(Admin.Unlocked, "only the relay can say yes");
            line.coming.Add("{\"t\":\"login\",\"ok\":true}");
            yield return null;
            yield return null;
            Assert.IsTrue(Admin.Unlocked);
            Admin.Times[3].onClick.Invoke();
            Assert.IsTrue(line.Said("\"action\":\"time\""));
            Assert.AreEqual(6.5f, CityClock.Hour, 0.1f, "waits for the relay");

            Vector3 there = car.transform.position + car.transform.forward * 90f;
            yield return Moves(0.3f, true, _ => there, Vector3.zero);
            Admin.Tabs[2].onClick.Invoke();
            PhotoOfScreen("admin_players");
            Button[] three = Admin.Rows[0].GetComponentsInChildren<Button>();
            three[1].onClick.Invoke();
            Assert.IsTrue(line.Said("\"action\":\"bring\",\"target\":3"));
            three[2].onClick.Invoke();
            Assert.IsFalse(line.Said("\"action\":\"kick\""), "asks once more");
            three[2].onClick.Invoke();
            Assert.IsTrue(line.Said("\"action\":\"kick\",\"target\":3"));
            Admin.AnnouncementField.Value = "Hello <Ypsi>";
            Admin.AnnounceButton.onClick.Invoke();
            Assert.IsTrue(line.Said("\"text\":\"Hello Ypsi\""));
            three[0].onClick.Invoke();
            yield return MapToLoad();
            yield return new WaitForSeconds(1f);
            Assert.That(Vector3.Distance(car.transform.position, there), Is.InRange(5f, 30f), "beside Tasha, not on top");

            line.coming.Add("{\"t\":\"kicked\",\"reason\":\"Staff removed you from the session.\"}");
            yield return null;
            yield return null;
            Assert.IsFalse(Net.Online || CityClock.Shared || Net.Others.Count > 0, "goes on alone");
            Assert.AreEqual("Solo", Chat.Online);
        }

        static void ApartFromThumbs()
        {
            Rect At(Component r)
            {
                var c = new Vector3[4];
                ((RectTransform)r.transform).GetWorldCorners(c);
                Vector3 a = Camera.main.WorldToViewportPoint(c[0]), b = Camera.main.WorldToViewportPoint(c[2]);
                return Rect.MinMaxRect(a.x, a.y, b.x, b.y);
            }
            Rect[] chat = { At(Chat.Button), At(GameObject.Find("Chat log").transform) };
            foreach (var thumb in The<TouchControls>().GetComponentsInChildren<UnityEngine.InputSystem.OnScreen.OnScreenControl>())
                foreach (Rect r in chat) Assert.IsFalse(r.Overlaps(At(thumb)), $"the chat is under {thumb.name}");
        }
    }
}
