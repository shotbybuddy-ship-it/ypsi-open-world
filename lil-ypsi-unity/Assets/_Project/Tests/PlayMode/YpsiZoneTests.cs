using System.Collections;
using System.Linq;
using LilYpsi.Combat;
using LilYpsi.Core;
using LilYpsi.Crime;
using LilYpsi.MapData;
using LilYpsi.Net;
using LilYpsi.People;
using LilYpsi.Travel;
using LilYpsi.UI;
using LilYpsi.Wayfinding;
using LilYpsi.Zones;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace LilYpsi.Tests
{
    /// <summary>The red zones in the real city, alone.</summary>
    public class YpsiZoneTests : CrimeTest
    {
        static RedZoneManager Zones => The<RedZoneManager>();
        static ZoneHud Bar => The<ZoneHud>();
        static PlayerCombat Combat => The<PlayerCombat>();

        // Beside the crate, where the crew sees us.
        IEnumerator Visit(int zone, float away = 1.8f)
        {
            RedZones.Zone z = Zones.Map.zones[zone];
            yield return StandAt(z.stash + Quaternion.Euler(0f, z.stashFacing, 0f) * Vector3.forward * away);
            yield return Until(() => Zones.Crew.Count > 0, 5f, "no crew");
        }

        static void Beat(Rival r) { for (int i = 0; i < 9 && !r.Downed; i++) r.Take(HitKind.Elbow, Vector3.forward, 1f); }

        // A metre past the line, going in or out, on a road.
        static Vector3 AtEdge(int zone, float outside)
        {
            Vector2[] edge = Zones.Map.zones[zone].edge;
            Vector2 a = edge[0], b = edge[1], along = (b - a).normalized, outward = new(-along.y, along.x);
            Vector2 p = (a + b) / 2f + outward * outside;
            return new Vector3(p.x, 0f, p.y);
        }

        [UnityTest]
        [Timeout(180000)]
        public IEnumerator TheZonesMakeSense()
        {
            RedZones map = Zones.Map;
            CollectionAssert.AreEqual(new[] { 4, 3, 3 }, map.zones.Select(z => z.crew.Length), "as CREWS in Server/world.js");
            CityHubs.Hub[] stops = Object.FindAnyObjectByType<BusStops>().Hubs.ToArray();
            for (int i = 0; i < map.zones.Length; i++)
            {
                RedZones.Zone z = map.zones[i];
                Assert.IsTrue(z.crew.Append(z.stash).All(p => map.At(Gps.Flat(p)) == i), "the crew is in its zone");
                Assert.Greater(z.pay, 400);
                Assert.Greater(stops.Min(h => Vector3.Distance(h.stop, z.stash)), 150f, "nobody starts in the middle of a fight");
                yield return Visit(i);
                foreach (Vector3 p in z.crew.Append(z.stash))
                {
                    RaycastHit ground = SurfaceAt(Gps.Flat(p) + Vector2.one * (p == z.stash ? 1.4f : 0f));
                    Assert.AreEqual(p.y, ground.point.y, 0.35f, $"{z.area}: on the ground");
                }
                Assert.IsTrue(Zones.Crew.All(r => r.Body.Rig != null), "the characters of the wardrobe");
                PhotoOfScreen("zone_" + i);
            }
            Assert.AreEqual(1, Crime.City.houses.Count(h => map.At(Gps.Flat(h.door)) == 1), "a house to rob on the South Side");
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator GoingInAndOutShowsAndPays()
        {
            Assert.AreEqual((-1, "", ""), (Zones.Now, Bar.Strip, Bar.Banner));
            Vector3 inside = AtEdge(1, -12f), outside = AtEdge(1, 14f);
            yield return StandAt(Ground(outside));
            Assert.AreEqual(-1, Zones.Now);
            yield return StandAt(Ground(inside));
            Assert.AreEqual(1, Zones.Now);
            StringAssert.StartsWith("RED ZONE", Bar.Banner);
            StringAssert.Contains("Crew 3", Bar.Strip);
            Assert.AreEqual(3, Bar.Small.Drawn, "on the minimap");
            PhotoOfScreen("zone_enter");

            // On the big map.
            FullMap full = The<FullMap>();
            full.Show();
            yield return null;
            yield return null;
            Assert.AreEqual(3, Bar.Large.Drawn);
            Assert.IsTrue(Bar.Crates(1).All(c => c.gameObject.activeSelf));
            PhotoOfScreen("zone_map");
            full.Tap(Gps.Flat(Zones.Map.zones[1].stash) + Vector2.one * 5f);
            Assert.AreEqual(Gps.Flat(Zones.Map.zones[1].stash), The<Gps>().Waypoint, "the route goes right there");
            yield return Tap(Key.M);

            Zones.Risk.Add(200);
            int before = Wallet.Cash;
            yield return null;
            StringAssert.Contains("$200", Bar.Strip);
            yield return StandAt(Ground(outside));
            Assert.AreEqual((-1, 0, before + 200, ""), (Zones.Now, Zones.Risk.Carried, Wallet.Cash, Bar.Strip));
            StringAssert.Contains("$200 is yours", Bar.Banner);
            PhotoOfScreen("zone_leave");
        }

        static Vector3 Ground(Vector3 p)
        {
            RaycastHit hit = SurfaceAt(Gps.Flat(p));
            return hit.collider != null ? hit.point : new Vector3(p.x, Zones.Map.zones[1].stash.y + 1f, p.z);
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator TheCrewFightsAndTheStashIsOnlyOursOutside()
        {
            yield return Visit(1);
            Assert.AreEqual(3, Zones.Crew.Count);
            Assert.AreEqual($"Beat the crew first: 3 left", Player.Nearby.words);
            Assert.IsNull(Player.Nearby.accept);
            float hp = Combat.Health.Level;
            yield return Until(() => Zones.Crew.All(r => r.Angry), 4f, "they all come");
            yield return Until(() => Combat.Health.Level < hp, 10f, "they hit");
            Assert.AreEqual(0, Wanted.Stars, "nobody calls the police");
            PhotoOfScreen("zone_fight");
            Combat.Health.Heal(100f);

            // With the real fists: no stars in here.
            Rival close = Zones.Crew.Where(r => !r.Downed).OrderBy(r => Vector3.Distance(r.Feet, Player.Current.position)).First();
            float before = close.Health.Level;
            for (int i = 0; i < 8 && close.Health.Level >= before; i++)
            {
                Player.WalkFrom(close.Feet - close.transform.forward * -1f, close.transform.eulerAngles.y + 180f);
                yield return null;
                Combat.Attack();
                yield return new WaitForSeconds(0.45f);
                Combat.Health.Heal(100f);
            }
            Assert.Less(close.Health.Level, before, "our punch lands");
            Assert.AreEqual(0, Wanted.Stars);

            int cash = Wallet.Cash;
            foreach (Rival r in Zones.Crew) Beat(r);
            Assert.AreEqual((3 * ZoneBoard.Bounty, true, cash), (Zones.Risk.Carried, Zones.Board[1].CrateOpen, Wallet.Cash));
            Combat.Health.Heal(100f);
            RedZones.Zone z = Zones.Map.zones[1];
            Player.WalkFrom(z.stash + Quaternion.Euler(0f, z.stashFacing, 0f) * Vector3.forward * 1.5f, z.stashFacing + 180f);
            yield return new WaitForSeconds(0.8f);
            Assert.AreEqual(("Take", $"E  Take the stash   ${z.pay}"), (Player.UseWord, Player.Nearby.words));
            PhotoOfScreen("zone_open");
            yield return Tap(Key.E);
            Assert.AreEqual((3 * ZoneBoard.Bounty + z.pay, true, cash), (Zones.Risk.Carried, Zones.Board[1].taken, Wallet.Cash));
            Assert.AreEqual(2, Wanted.Stars, "now they come");
            StringAssert.StartsWith("Empty", Player.Nearby.words);
            StringAssert.Contains("Empty", Bar.Strip);

            yield return StandAt(Ground(AtEdge(1, 16f)));
            Assert.AreEqual((cash + 3 * ZoneBoard.Bounty + z.pay, 0), (Wallet.Cash, Zones.Risk.Carried));

            Zones.Board.Tick(ZoneBoard.QuietFor + 1f);
            yield return Visit(1);
            Assert.IsTrue(Zones.Crew.All(r => r.CanBeHit) && !Zones.Board[1].taken, "back again");
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator KnockedOutOrBustedLosesIt()
        {
            yield return Visit(2);
            Zones.Risk.Add(500);
            int cash = Wallet.Cash;
            Combat.Health.Damage(500f);
            Assert.AreEqual(0, Zones.Risk.Carried);
            yield return Until(() => !Combat.Health.Down, 10f, "never woke up");
            yield return MapToLoad();
            Assert.LessOrEqual(Wallet.Cash, cash);

            yield return Visit(2);
            Zones.Risk.Add(500);
            cash = Wallet.Cash;
            yield return GoToJail(1);
            Assert.AreEqual(0, Zones.Risk.Carried);
            Assert.LessOrEqual(Wallet.Cash, cash);
            Assert.AreEqual(-1, Zones.Now);
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator AHouseInAZonePaysMore()
        {
            int house = System.Array.FindIndex(Crime.City.houses, h => Zones.Map.At(Gps.Flat(h.door)) == 1);
            Crime.Heist.Dice = () => 0.99f;
            yield return GoIn(house);
            Assert.AreEqual(1, Zones.Now, "the porch counts, not the room under the map");
            yield return Grab(0);
            Assert.AreEqual(Mathf.RoundToInt(Crime.Heist[0].value * ZoneBoard.HouseBonus), Zones.Risk.Carried);
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator ShotsThereAreOneStarAndCarsAreLeftAlone()
        {
            RedZones.Zone z = Zones.Map.zones[1];
            RoadGraph roads = The<Gps>().Roads;
            RoadGraph.OnRoad on = roads.Snap(Gps.Flat(z.stash));
            yield return ParkAt(new Vector3(on.spot.x, z.stash.y + 1f, on.spot.y), roads.WayOf(on));
            yield return Until(() => Zones.Crew.Count > 0, 5f, "no crew");
            yield return new WaitForSeconds(2f);
            Assert.IsFalse(Zones.Crew.Any(r => r.Angry), "not after a car");
            yield return StandAt(Ground(AtEdge(1, -25f)));
            Combat.Equip(true);
            yield return new WaitForSeconds(0.6f);
            Combat.Attack();
            yield return new WaitForSeconds(0.2f);
            Assert.AreEqual(1, Wanted.Stars);
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator NothingIsCoveredOnADesktop()
        {
            yield return Visit(0, 30f);
            Crime.Tell("The crew saw you!", false);
            Zones.Risk.Add(1234);
            yield return null;
            foreach ((int w, int h) in new[] { (1024, 768), (1280, 720), (1280, 800), (1920, 1080) })
                InWindow(w, h, () => { YpsiZonePhoneTests.Apart(new[] { "Zone banner", "Toast", "Minimap", "Cash", "Yber duty", "Clock", "Health", "Gear", "Gauge" }, $"at {w} x {h}"); Photo($"zone_desktop_{w}", null, w, h); });
        }
    }

    /// <summary>The same with thumbs, upright and on the side.</summary>
    public class YpsiZonePhoneTests : CrimeTest
    {
        protected override bool OnPhone => true;
        static RedZoneManager Zones => The<RedZoneManager>();

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator NothingIsCoveredOnAPhone()
        {
            RedZones.Zone z = Zones.Map.zones[0];
            yield return StandAt(z.stash + Vector3.right * 1.9f);
            yield return Until(() => Zones.Crew.Count > 0, 5f, "no crew");
            foreach (Rival r in Zones.Crew) for (int i = 0; i < 9; i++) r.Take(HitKind.Elbow, Vector3.forward, 1f);
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual("Take", Player.UseWord);
            The<PlayerCombat>().Equip(true);
            Crime.Tell("The crew is down, get the stash!", true);
            yield return null;
            StringAssert.Contains("$240", The<ZoneHud>().Strip);
            string[] parts = { "Zone banner", "Minimap", "Toast", "Health", "Gauge", "E", "Jump", "Stick", "Attack", "Swap", "Reload", "Chat button", "Chat log", "Cash", "Yber duty", "Clock", "Gear" }; // the toast has always been over the clock on a phone
            foreach ((int w, int h) in new[] { (568, 320), (667, 375), (780, 360), (844, 390), (932, 430), (1180, 820), (390, 844), (360, 640), (430, 932) })
                InWindow(w, h, () => { Apart(parts.Except(new[] { "Toast" }).ToArray(), $"at {w} x {h}"); Apart(parts.Except(new[] { "Clock" }).ToArray(), $"at {w} x {h}"); Photo($"zone_phone_{w}x{h}", null, w, h); });
            // With the stars of the stash.
            yield return Tap(Key.E);
            yield return null;
            foreach ((int w, int h) in new[] { (568, 320), (844, 390), (390, 844) })
                InWindow(w, h, () => Apart(parts.Except(new[] { "Zone banner", "Clock" }).Append("Wanted stars").ToArray(), $"with stars at {w} x {h}"));
        }

        public static void Apart(string[] names, string where)
        {
            (string name, Rect at)[] places = names.Select(n => (n, Place(n))).ToArray();
            foreach ((string name, Rect at) in places) Assert.IsTrue(at.xMin > -0.001f && at.yMin > -0.001f && at.xMax < 1.001f && at.yMax < 1.001f, $"{name} is cut off {where}");
            for (int i = 0; i < places.Length; i++)
                for (int j = 0; j < i; j++) Assert.IsFalse(places[i].at.Overlaps(places[j].at), $"{places[i].name} covers {places[j].name} {where}");
        }

        static Rect Place(string name)
        {
            RectTransform part = Object.FindObjectsByType<RectTransform>().FirstOrDefault(r => r.name == name && r.gameObject.activeInHierarchy);
            Assert.IsNotNull(part, name + " does not show");
            var corners = new Vector3[4];
            part.GetWorldCorners(corners);
            Vector2 low = Camera.main.WorldToViewportPoint(corners[0]), high = Camera.main.WorldToViewportPoint(corners[2]);
            return Rect.MinMaxRect(low.x, low.y, high.x, high.y);
        }
    }

    /// <summary>The red zones in a session, with a pretend relay. We are number 7, and Tasha is 3.</summary>
    public class YpsiZoneOnlineTests : CrimeTest
    {
        PretendLine line;
        protected override System.Func<ILine> Line => () => line = new PretendLine { Open = true, Answer = new[] { PretendLine.Card(3, new CharacterProfile { name = "Tasha", frame = 1, fit = 10 }) } };
        static RedZoneManager Zones => The<RedZoneManager>();
        static PlayerHealth HP => The<PlayerCombat>().Health;

        void Say(string act, int id = 0, int owner = 3, int beaten = 0, int taken = 0, int rival = 0, int to = 0, int kind = 0, int cash = 0, float wait = 0f) =>
            line.coming.Add($"{{\"t\":\"zone\",\"id\":{id},\"act\":\"{act}\",\"zone\":1,\"owner\":{owner},\"beaten\":{beaten},\"taken\":{taken},\"rival\":{rival},\"to\":{to},\"kind\":{kind},\"cash\":{cash},\"wait\":{wait.ToString(System.Globalization.CultureInfo.InvariantCulture)},\"x\":1,\"y\":0,\"z\":0,\"strength\":1}}");

        bool Sent(string act, string more = "") => line.Words.Any(t => t.Contains("\"t\":\"zone\"") && t.Contains($"\"act\":\"{act}\"") && t.Contains(more));

        IEnumerator Arrive(int owner)
        {
            yield return null;
            Say("state", owner: 0);
            yield return null;
            RedZones.Zone z = Zones.Map.zones[1];
            yield return StandAt(z.stash + Quaternion.Euler(0f, z.stashFacing, 0f) * Vector3.forward * 1.8f);
            Assert.IsTrue(Zones.Shared && Sent("in", "\"zone\":1"));
            Say("state", owner: owner);
            yield return Until(() => Zones.Crew.Count == 3, 5f, "no crew");
            yield return null;
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator SomebodyElseMovesTheCrew()
        {
            yield return Arrive(3);
            Assert.IsFalse(Zones.Ours);
            Rival one = Zones.Crew[0];
            Vector3 home = one.Feet, there = home + Vector3.right * 2f;
            var crew = new System.Collections.Generic.List<CrewState> { new() { number = 0, flags = CrewState.Flag.Fighting, at = there, yaw = 90f } };
            for (float end = Time.time + 0.8f; Time.time < end;)
            {
                line.coming.Add(CrewState.Encode(Time.realtimeSinceStartupAsDouble, 1, crew).Insert(2, "3|"));
                yield return new WaitForSeconds(0.1f);
            }
            Assert.Less(Vector3.Distance(there, one.Feet), 0.05f, "where the other game says");
            Assert.IsTrue(one.Angry && one.Body.Fighting);
            Assert.AreEqual(100f, HP.Level, "nobody is hit here unless the relay says so");
            Assert.IsFalse(line.sent.Any(t => t[0] == 'z'), "we tell nothing about them");

            // We hit one: that game decides.
            one.Take(HitKind.Hook, Vector3.right, 1f);
            Assert.IsTrue(Sent("strike", "\"kind\":1"));
            Assert.AreEqual((Rival.Tough, false), (one.Health.Level, one.Downed));
            Say("hit", id: 3, rival: 0, to: 7, kind: 0);
            yield return null;
            yield return null;
            Assert.AreEqual(100f - Rival.PunchHurts, HP.Level);

            // We get the bounty for the one we put down, and not for hers.
            Say("down", beaten: 1, rival: 0, to: 7, wait: 300f);
            Say("down", beaten: 3, rival: 1, to: 3, wait: 300f);
            yield return null;
            yield return null;
            Assert.AreEqual((ZoneBoard.Bounty, true, 1), (Zones.Risk.Carried, one.Downed, Zones.Board[1].Standing));
            Say("down", beaten: 7, rival: 2, to: 3, wait: 300f);
            yield return new WaitForSeconds(0.3f);
            yield return Tap(Key.E);
            Assert.IsTrue(Sent("take"));
            Assert.AreEqual(ZoneBoard.Bounty, Zones.Risk.Carried, "not before the relay says who was first");
            Say("take", id: 3, beaten: 7, taken: 1, wait: 300f);
            yield return null;
            yield return null;
            Assert.AreEqual((ZoneBoard.Bounty, true, 0), (Zones.Risk.Carried, Zones.Board[1].taken, Wanted.Stars), "she was");

            // Everything is new for everybody, and then she is gone and it is our turn.
            Say("state", owner: 7);
            yield return null;
            yield return null;
            Assert.IsTrue(Zones.Ours && Zones.Crew.All(r => r.Ours && r.CanBeHit));
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator OurGameMovesTheCrewForEverybody()
        {
            yield return Arrive(7);
            Assert.IsTrue(Zones.Ours);
            yield return new WaitForSeconds(1.5f);
            string last = line.sent.Last(t => t[0] == 'z');
            Assert.IsTrue(CrewState.TryDecode(last.Insert(2, "7|"), out _, out _, out int zone, new System.Collections.Generic.List<CrewState>()));
            Assert.AreEqual(1, zone);

            // Tasha hits one, and puts him down.
            float before = Zones.Crew[1].Health.Level;
            Say("strike", id: 3, owner: 7, rival: 1, kind: 2);
            yield return null;
            yield return null;
            Assert.AreEqual(before - Hits.Damage(HitKind.Elbow), Zones.Crew[1].Health.Level, 1f);
            for (int i = 0; i < 4; i++) Say("strike", id: 3, owner: 7, rival: 1, kind: 2);
            yield return null;
            yield return null;
            Assert.IsTrue(Zones.Crew[1].Downed && Sent("down", "\"to\":3"), "it is her bounty");
            Assert.AreEqual(0, Zones.Risk.Carried);

            // She knocks us out with money on us.
            Zones.Risk.Add(700);
            line.coming.Add("f|3|h|2|0|1|1");
            yield return null;
            yield return null;
            HP.Damage(500f);
            Assert.IsTrue(Sent("drop", "\"to\":3") && Sent("drop", "\"cash\":700"));
            Assert.AreEqual(0, Zones.Risk.Carried);
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator WhatSomebodyDropsIsOursAndTheLineMayBreak()
        {
            yield return Arrive(3);
            Say("drop", id: 3, to: 7, cash: 300);
            yield return null;
            yield return null;
            Assert.AreEqual(300, Zones.Risk.Carried);
            line.Open = false;
            line.Closed = true;
            yield return Until(() => !Zones.Shared, 15f, "still waits for the relay");
            Assert.IsTrue(Zones.Ours, "the game goes on alone");
        }
    }
}
