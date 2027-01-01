using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using LilYpsi.Admin;
using LilYpsi.Core;
using LilYpsi.Crime;
using LilYpsi.Net;
using LilYpsi.People;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Pose = LilYpsi.People.Pose;

namespace LilYpsi.Tests
{
    /// <summary>A pretend connection. The test says what the relay sends and looks at what the game sent.</summary>
    public class PretendLine : ILine
    {
        public readonly List<string> sent = new(), coming = new();
        public bool Open { get; set; }
        public bool Closed { get; set; }
        /// <summary>Answers the hello with these players, like the real one.</summary>
        public string[] Answer;
        public void Send(string text)
        {
            sent.Add(text);
            if (Answer != null && text.Contains("\"t\":\"hello\"")) Welcome(Answer);
        }
        public void Close() => (Open, Closed) = (false, true);
        public void Receive(List<string> to) { to.AddRange(coming); coming.Clear(); }

        public IEnumerable<string> Words => sent.Where(t => t[0] == '{');
        public bool Said(string part) => Words.Any(t => t.Contains(part));
        public static string Card(int id, CharacterProfile look, bool staff = false) => $"{{\"id\":{id},\"staff\":{(staff ? "true" : "false")},\"look\":{look.ToJson()}}}";
        public void Welcome(params string[] players) => coming.Add($"{{\"t\":\"welcome\",\"id\":7,\"hour\":21.5,\"day\":2,\"rate\":6,\"players\":[{string.Join(",", players)}]}}");
    }

    /// <summary>The rules of characters, multiplayer, chat and the admin PIN. No city needed, so these are quick.</summary>
    public class CharacterAndNetRulesTests
    {
        [TearDown]
        public void Alone() { CityClock.StopSharing(); Permissions.Grant(Role.Player); }

        // ---- The police of other players ----

        [Test]
        public void CopsGoOverTheLineAndNonsenseDoesNot()
        {
            var cops = new List<CopState>
            {
                new() { slot = 0, flags = CopState.Flag.Lights | CopState.Flag.Siren, at = new Vector3(10.25f, 2f, -3000.5f), turn = new Vector3(0f, 270f, 1f), speed = Vector3.right * 12f, steer = -0.5f },
                new() { slot = 2, flags = CopState.Flag.Lights | CopState.Flag.OfficerOut | CopState.Flag.Armed, uniform = 2, at = Vector3.one, feet = new Vector3(5f, 1f, 7f), feetYaw = 90f, feetSpeed = 5.5f },
            };
            string text = CopState.Encode(12.5, cops).Insert(2, "3|");
            var back = new List<CopState>();
            Assert.IsTrue(CopState.TryDecode(text, out int id, out double time, back));
            Assert.AreEqual((3, 12.5, 2), (id, time, back.Count));
            Assert.AreEqual((cops[0].flags, cops[0].at, -90f), (back[0].flags, back[0].at, back[0].turn.y));
            Assert.AreEqual((2, 2, cops[1].flags, cops[1].feet, 5.5f), (back[1].slot, back[1].uniform, back[1].flags, back[1].feet, back[1].feetSpeed));
            Assert.IsTrue(CopState.TryDecode("c|3|1000", out _, out _, back) && back.Count == 0, "the chase is over");
            foreach (string bad in new[] { null, "", "c|", "c|3", "c|x|1000", text + "|1", text.Replace("10.25", "NaN"), text.Replace("10.25", "1e9") }) Assert.IsFalse(CopState.TryDecode(bad, out _, out _, back), bad);

            var tracks = new CopTracks();
            tracks.Add(1.0, cops, 50.0);
            Assert.IsTrue(tracks.All[0].car != null && tracks.All[0].feet == null && tracks.All[1].car == null && tracks.All[2].feet != null);
            Assert.IsTrue(tracks.Any(53.0) && !tracks.Any(55.0), "gone after some silence");
            tracks.Add(1.1, new List<CopState>(), 50.1);
            Assert.IsTrue(tracks.All[0].car == null && tracks.All[2].feet == null);
        }

        // ---- Characters ----

        [Test]
        public void ACharacterIsKeptBetweenVisits([Values] Frame who)
        {
            const string key = "LilYpsi.Character.Test";
            try
            {
                PlayerPrefs.DeleteKey(key);
                var everything = new MemoryClosetStore(Enum.GetValues(typeof(Slot)).Cast<Slot>().SelectMany(Wardrobe.Of).Select(i => i.Id).ToArray());
                MyCharacter.Load(new LocalProfileStore(key), everything);
                Assert.IsFalse(MyCharacter.Made, "nobody made one yet");
                var made = new CharacterProfile { name = "Big Mo", frame = (int)who, fit = Wardrobe.Fits.Last(f => f.Frame == who).Number, colourway = 3, hat = (int)Hat.Skully, hatColour = 7, shades = (int)Shades.Rimless, chain = (int)Chain.Silver, bag = (int)Bag.Duffel };
                int changes = 0;
                MyCharacter.Changed += () => changes++;
                MyCharacter.Save(made);
                MyCharacter.Load(new LocalProfileStore(key), everything);
                Assert.IsTrue(MyCharacter.Made);
                Assert.AreEqual(made.ToJson(), MyCharacter.Mine.ToJson());
                Assert.AreEqual(2, changes);
                MyCharacter.Load(new LocalProfileStore(key));
                CharacterProfile bare = MyCharacter.Mine;
                Assert.AreEqual((0, 0, 0, 0, 0, "Big Mo"), (bare.hat, bare.chain, bare.bag, bare.colourway, bare.shades, bare.name), "nobody wears what they never bought");
                Assert.IsTrue(bare.Fit.Free);
            }
            finally
            {
                PlayerPrefs.DeleteKey(key);
                MyCharacter.Load(new MemoryProfileStore(new CharacterProfile()));
            }
        }

        [Test]
        public void NonsenseNeverBreaksACharacter()
        {
            Assert.IsNull(CharacterProfile.FromJson("not json"));
            Assert.IsNull(CharacterProfile.FromJson(""));
            CharacterProfile odd = CharacterProfile.FromJson("{\"name\":\"<size=99>\\u202e\",\"frame\":9,\"fit\":-4,\"hat\":999,\"colourway\":77,\"bag\":3}");
            Assert.AreEqual((0, 0, 0, 0, 0), (odd.frame, odd.fit, odd.hat, odd.colourway, odd.bag));
            CharacterProfile swapped = CharacterProfile.FromJson("{\"frame\":1,\"fit\":0}");
            Assert.AreEqual(Frame.Female, swapped.Fit.Frame, "a fit for somebody else becomes one that fits");
            Assert.AreEqual("size99", odd.name);
            Assert.AreEqual(CharacterProfile.UsualName, CharacterProfile.CleanName("  ! "));
            Assert.AreEqual("Mo D", CharacterProfile.CleanName("  Mo   D  "));
            Assert.AreEqual(CharacterProfile.LongestName, CharacterProfile.CleanName(new string('a', 99)).Length);
        }

        [Test]
        public void ACharacterFromBeforeTheNewFitsKeepsItsName()
        {
            var old = new MemoryProfileStore();
            MyCharacter.Load(old);
            CharacterProfile read = CharacterProfile.FromJson("{\"version\":1,\"name\":\"Big Mo\",\"frame\":1,\"skin\":4,\"hair\":9,\"hat\":5,\"top\":6}");
            Assert.AreEqual(("Big Mo", 1, 0, true), (read.name, read.frame, read.hat, read.Old), "the creator opens once more, with the name filled in");
            MyCharacter.Load(new MemoryProfileStore(new CharacterProfile()));
        }

        [Test]
        public void TheStarterSetIsSmallAndTheRestCostsMoney()
        {
            foreach (Frame who in Enum.GetValues(typeof(Frame))) Assert.That(Wardrobe.Fits.Count(f => f.Frame == who && f.Free), Is.InRange(2, 3), who + " starts with a few fits");
            foreach (Slot slot in Enum.GetValues(typeof(Slot)))
            {
                Assert.IsTrue(slot == Slot.Fit || Wardrobe.Of(slot)[0].Free, slot + " starts with something free");
                Assert.IsTrue(Wardrobe.Of(slot).Any(i => !i.Free), slot + " has something to buy");
                foreach (WearItem i in Wardrobe.Of(slot).Where(i => !i.Free)) Assert.That(i.Price, Is.InRange(5, 1000), i.Name);
            }
            Assert.IsTrue(Wardrobe.Of(Slot.Hat)[(int)Hat.FittedCap].Free, "the basic cap");
            Assert.IsFalse(Wardrobe.Chains[(int)Chain.Gold].Free || Wardrobe.Chains[(int)Chain.Silver].Free);
        }

        [Test]
        public void BoughtClothesStayInTheBrowser()
        {
            const string key = "LilYpsi.Closet.Test";
            try
            {
                PlayerPrefs.DeleteKey(key);
                new Closet(new LocalClosetStore(key)).Unlock(Wardrobe.Chains[1]);
                var later = new Closet(new LocalClosetStore(key));
                Assert.IsTrue(later.Owns(Wardrobe.Chains[1]));
                Assert.IsFalse(later.Owns(Wardrobe.Chains[2]));
            }
            finally { PlayerPrefs.DeleteKey(key); }
        }

        [Test]
        public void AStoreCanSellAnythingInTheWardrobe()
        {
            WearItem[] all = Enum.GetValues(typeof(Slot)).Cast<Slot>().SelectMany(Wardrobe.Of).ToArray();
            Assert.AreEqual(all.Length, all.Select(i => i.Id).Distinct().Count(), "every id once");
            foreach (Slot slot in Enum.GetValues(typeof(Slot))) for (int i = 0; i < Wardrobe.Of(slot).Count; i++) Assert.AreEqual((slot, i), (Wardrobe.Of(slot)[i].Slot, Wardrobe.Of(slot)[i].Number));
            foreach (Frame who in Enum.GetValues(typeof(Frame))) Assert.IsTrue(Wardrobe.FirstFit(who).Free, "nobody starts without clothes");

            WearItem fresh = Wardrobe.Chains[1].ForSale();
            var kept = new MemoryClosetStore();
            var closet = new Closet(kept);
            IWalletStore before = Wallet.Store;
            Wallet Purse(int cash) { Wallet.Store = new MemoryWalletStore(cash); return new GameObject("Purse").AddComponent<Wallet>(); }
            Wallet wallet = Purse(1000), poor = Purse(899);
            Wallet.Store = before;
            int changes = 0;
            closet.Changed += () => changes++;
            Assert.IsFalse(closet.Owns(fresh));
            Assert.IsTrue(closet.TryBuy(fresh, wallet));
            Assert.AreEqual((true, 100, 1), (closet.Owns(fresh), wallet.Cash, changes));
            Assert.IsFalse(closet.TryBuy(fresh, wallet), "not twice");
            Assert.AreEqual(100, wallet.Cash);
            Assert.IsTrue(new Closet(kept).Owns(fresh), "still there after a visit");
            Assert.IsFalse(new Closet(new MemoryClosetStore()).TryBuy(fresh, poor), "not without the cash");
            UnityEngine.Object.DestroyImmediate(wallet.gameObject);
            UnityEngine.Object.DestroyImmediate(poor.gameObject);
        }

        static PersonBody Somebody(WearItem fit, int hat = 0, int shades = 0, int chain = 0, int bag = 0)
        {
            PersonBody body = PersonBody.Make(null, new CharacterProfile { frame = (int)fit.Frame, fit = fit.Number, hat = hat, shades = shades, chain = chain, bag = bag });
            body.Rig.animator.cullingMode = AnimatorCullingMode.AlwaysAnimate; // there is no camera that sees them
            return body;
        }

        static Vector3[] PointsOf(SkinnedMeshRenderer skin)
        {
            var now = new Mesh();
            skin.BakeMesh(now, true);
            Vector3[] at = now.vertices.Select(skin.transform.TransformPoint).ToArray();
            UnityEngine.Object.DestroyImmediate(now);
            return at;
        }

        [UnityTest]
        public IEnumerator EveryFitStandsOnTheGroundAndWearsEverything()
        {
            foreach (WearItem fit in Wardrobe.Fits)
                for (int i = 1; i <= 2; i++)
                {
                    PersonBody body = Somebody(fit, i, i, i, i);
                    FitRig rig = body.Rig;
                    body.Move(0.5f);
                    Vector3[] at = PointsOf(rig.skin);
                    Assert.That(at.Min(p => p.y), Is.InRange(-0.03f, 0.03f), $"{fit.Name}: soles on the ground");
                    Assert.That(rig.height, Is.InRange(1.74f, 1.83f), $"{fit.Name}: as tall as a real person");
                    Assert.IsTrue(rig.animator.isHuman && !rig.animator.applyRootMotion);
                    Assert.IsTrue(rig.skin.sharedMaterials.All(m => m != null && m.shader.name == "LilYpsi/Fit" && m.mainTexture != null), $"{fit.Name}: no pink");
                    Assert.Less(rig.skin.sharedMaterials.Max(m => m.GetFloat("_Smoothness")), 0.35f, $"{fit.Name}: no plastic");
                    Assert.AreEqual((rig.head, rig.head, rig.chest), (rig.HatOn.transform.parent, rig.ShadesOn.transform.parent, rig.BagOn.transform.parent));
                    Assert.IsNotNull(rig.ChainOn);

                    // At a sprint everything is still where it belongs.
                    body.Speed = 6f;
                    for (int f = 0; f < 30; f++) body.Move(1f / 30f);
                    Vector3 face = rig.head.position;
                    Assert.Less(Vector3.Distance(rig.HatOn.GetComponent<Renderer>().bounds.center, face), 0.27f, $"{fit.Name}: hat");
                    Assert.Less(Vector3.Distance(rig.ShadesOn.GetComponent<Renderer>().bounds.center, face), 0.2f, $"{fit.Name}: shades");
                    Vector3[] cloth = PointsOf(rig.skin), links = PointsOf(rig.ChainOn.GetComponent<SkinnedMeshRenderer>());
                    for (int k = 0; k < links.Length; k += 97) Assert.Less(cloth.Min(p => (p - links[k]).sqrMagnitude), 0.045f * 0.045f, $"{fit.Name}: the chain lies on the clothes");

                    body.Seated = true;
                    body.Move(0.1f);
                    Assert.IsFalse(rig.BagOn.activeSelf, "no bag between driver and seat");
                    Assert.AreEqual(0.28f, body.transform.InverseTransformPoint(rig.hips.position).y, 0.01f, $"{fit.Name}: hips on the seat");
                    Assert.Less(rig.HatOn.GetComponent<MeshFilter>().sharedMesh.vertices.Max(p => rig.HatOn.transform.TransformPoint(p).y) - body.transform.position.y, 1.04f, $"{fit.Name}: the cap stays under the roof");
                    UnityEngine.Object.Destroy(body.gameObject);
                    yield return null;
                }
        }

        [UnityTest]
        public IEnumerator AColourwayIsForClothesOnly()
        {
            foreach (WearItem fit in Wardrobe.Fits)
            {
                PersonBody body = Somebody(fit);
                Color32[] marks = body.Rig.skin.sharedMesh.colors32;
                Assert.Greater(marks.Count(c => c.r > 0), 800, $"{fit.Name}: a top");
                Assert.Greater(marks.Count(c => c.g > 0), 400, $"{fit.Name}: bottoms");
                Assert.IsFalse(marks.Any(c => c.r > 0 && c.g > 0));
                BoneWeight[] bones = body.Rig.skin.sharedMesh.boneWeights;
                int head = Array.IndexOf(body.Rig.skin.bones, body.Rig.head);
                // The edge of a hood moves with the head. That is cloth too, but it is never in front of the face.
                Vector3[] at = PointsOf(body.Rig.skin);
                float chin = body.Rig.head.position.y + 0.03f, front = body.Rig.head.position.z + 0.07f;
                Assert.AreEqual(0, Enumerable.Range(0, marks.Length).Count(i => bones[i].boneIndex0 == head && marks[i].r + marks[i].g > 0 && at[i].y > chin && at[i].z > front), $"{fit.Name}: never the face");
                UnityEngine.Object.Destroy(body.gameObject);
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator ABodyStandsWalksSprintsJumpsAndSits()
        {
            PersonBody body = Somebody(Wardrobe.Fits[0]);
            yield return null;
            foreach ((float speed, bool jumping, bool seated, Pose pose) in new[] { (0f, false, false, Pose.Idle), (1.6f, false, false, Pose.Walk), (5.5f, false, false, Pose.Sprint), (2f, true, false, Pose.Jump), (0f, false, true, Pose.Seated) })
            {
                (body.Speed, body.Jumping, body.Seated) = (speed, jumping, seated);
                float leg = 0f, lastLeg = body.Of(HumanBodyBones.LeftUpperLeg).localEulerAngles.x;
                for (int i = 0; i < 60; i++)
                {
                    body.Move(1f / 60f);
                    leg += Mathf.Abs(Mathf.DeltaAngle(lastLeg, lastLeg = body.Of(HumanBodyBones.LeftUpperLeg).localEulerAngles.x));
                }
                Assert.AreEqual(pose, body.Pose);
                if (pose is Pose.Walk or Pose.Sprint) Assert.Greater(leg, 40f, "the legs move");
            }
            UnityEngine.Object.Destroy(body.gameObject);
        }

        // ---- What goes over the line ----

        static PlayerState Driving(double time, Vector3 at, Vector3 speed) => new() { time = time, driving = true, at = at, speed = speed, turn = new Vector3(1.5f, 90f, -2f), steer = -0.5f, flags = PlayerState.Flag.Braking | PlayerState.Flag.Headlights };

        [Test]
        public void APositionSurvivesTheTrip()
        {
            PlayerState car = Driving(12.345, new Vector3(-1234.56f, 231.07f, 4321.12f), new Vector3(0.5f, -0.1f, 22.22f));
            string text = car.Encode();
            Assert.Less(text.Length, 120);
            Assert.IsTrue(PlayerState.TryDecode(text.Insert(2, "42|"), out int id, out PlayerState back));
            Assert.AreEqual(42, id);
            Assert.AreEqual(car.time, back.time, 0.001);
            Assert.IsTrue(back.driving);
            Assert.Less(Vector3.Distance(car.at, back.at), 0.02f);
            Assert.Less(Vector3.Distance(car.speed, back.speed), 0.02f);
            Assert.Less(Quaternion.Angle(car.Rotation, back.Rotation), 0.1f);
            Assert.AreEqual((car.flags, car.steer), (back.flags, back.steer));

            var feet = new PlayerState { time = 1, at = Vector3.one, turn = new Vector3(0f, 350f, 0f), flags = PlayerState.Flag.InAir, carAt = new Vector3(9f, 8f, 7f), carYaw = 181f };
            Assert.IsTrue(PlayerState.TryDecode(feet.Encode().Insert(2, "1|"), out _, out back));
            Assert.AreEqual((false, feet.carAt), (back.driving, back.carAt));
            Assert.AreEqual(0f, Mathf.DeltaAngle(181f, back.carYaw), 0.01f);
            Assert.AreEqual(0f, Mathf.DeltaAngle(350f, back.turn.y), 0.01f);
        }

        [Test]
        public void ABrokenPositionIsIgnored([Values(null, "", "s|", "s|1|2|1|NaN|0|0|0|0|0|0|0|0|0|0", "s|1|2|1|1|2|3", "s|1|2|7|0|0|0|0|0|0|0|0|0|0|0", "s|x|2|1|0|0|0|0|0|0|0|0|0|0|0", "s|1|2|0|0|0|0|0|0|0|0|0|0|0|0", "s|1|2|1|1e30|0|0|0|0|0|0|0|0|0|0")] string text) =>
            Assert.IsFalse(PlayerState.TryDecode(text, out _, out _));

        // ---- Smooth motion ----

        [Test]
        public void PositionsInBetweenAreSmooth()
        {
            var track = new PlayerTrack();
            const float speed = 20f, every = 1f / 12f;
            // Round a bend of 40 m. Their clock is way off ours and messages come up to 40 ms late.
            Vector3 On(double t) => new(Mathf.Cos((float)t * speed / 40f) * 40f, 0f, Mathf.Sin((float)t * speed / 40f) * 40f);
            Vector3 Going(double t) => new Vector3(-Mathf.Sin((float)t * speed / 40f), 0f, Mathf.Cos((float)t * speed / 40f)) * speed;
            var luck = new System.Random(4);
            var coming = Enumerable.Range(0, 60).Select(i => (t: i * every, here: i * every + 500.0 + luck.NextDouble() * 0.04)).ToList();
            Vector3? last = null;
            double worst = 0;
            for (double now = 500.0; now < 504.8; now += 1.0 / 60)
            {
                while (coming.Count > 0 && coming[0].here <= now) { track.Add(new PlayerState { time = coming[0].t, driving = true, at = On(coming[0].t), speed = Going(coming[0].t) }, now); coming.RemoveAt(0); }
                if (track.Count < 4) continue;
                PlayerState s = track.At(now);
                worst = Math.Max(worst, Mathf.Abs(s.at.magnitude - 40f));
                if (last is Vector3 before) Assert.That(Vector3.Distance(before, s.at), Is.InRange(speed / 60f * 0.5f, speed / 60f * 1.6f), $"no jerk at {now:0.00}");
                last = s.at;
            }
            Assert.Less(worst, 0.05, "stays on the bend");
        }

        [Test]
        public void LateNewsGoesOnForAMomentAndThenWaits()
        {
            var track = new PlayerTrack();
            for (int i = 0; i < 10; i++) track.Add(Driving(i * 0.1, Vector3.forward * i, Vector3.forward * 10f), 50 + i * 0.1);
            double end = 50.9 + PlayerTrack.Delay;
            Assert.AreEqual(9f, track.At(end).at.z, 0.05f);
            Assert.AreEqual(10f, track.At(end + 0.1).at.z, 0.05f);
            Assert.AreEqual(9f + 10f * (float)PlayerTrack.Ahead, track.At(end + 60).at.z, 0.05f, "does not drive off forever");
        }

        [Test]
        public void ATeleportIsNotAFlightAcrossTheCity()
        {
            var track = new PlayerTrack();
            track.Add(Driving(0.0, Vector3.zero, Vector3.zero), 10);
            track.Add(Driving(0.1, Vector3.right * 900f, Vector3.zero), 10.1);
            for (double t = 10; t < 10.5; t += 0.01) Assert.That(track.At(t).at.x, Is.EqualTo(0f).Or.EqualTo(900f));
            track.Add(Driving(0.05, Vector3.right * 5f, Vector3.zero), 10.2);
            Assert.AreEqual(900f, track.Latest.at.x, "an old message that comes late changes nothing");
        }

        // ---- The client ----

        static (RelayClient, PretendLine) Online(params string[] players)
        {
            var line = new PretendLine();
            var client = new RelayClient(() => line, new CharacterProfile { name = "Me" });
            client.Update(0);
            line.Open = true;
            client.Update(0.1);
            line.Welcome(players);
            client.Update(0.2);
            return (client, line);
        }

        [Test]
        public void SaysHelloAndKnowsEverybody()
        {
            var her = new CharacterProfile { name = "Tasha", frame = 1, fit = 10, chain = 1, hat = 2, hatColour = 6, bag = 1 }.Tidy();
            (RelayClient client, PretendLine line) = Online(PretendLine.Card(3, her, true));
            Assert.IsTrue(line.Said("\"t\":\"hello\"") && line.Said("\"name\":\"Me\""));
            Assert.AreEqual((Link.Online, 7, 2), (client.Link, client.Id, client.Count));
            Assert.AreEqual(her.ToJson(), client.Peers[3].look.ToJson());
            Assert.IsTrue(client.Peers[3].staff);

            line.coming.Add($"{{\"t\":\"join\",\"player\":{PretendLine.Card(4, new CharacterProfile { name = "Dre" })}}}");
            line.coming.Add(Driving(1, Vector3.one, Vector3.zero).Encode().Insert(2, "4|"));
            line.coming.Add("{\"t\":\"look\",\"id\":3,\"look\":{\"name\":\"Tash\",\"hat\":2}}");
            line.coming.Add("garbage");
            client.Update(0.3);
            Assert.AreEqual((3, 1, "Tash"), (client.Count, client.Peers[4].track.Count, client.Peers[3].look.name));
            line.coming.Add("{\"t\":\"left\",\"id\":3}");
            client.Update(0.4);
            Assert.AreEqual(2, client.Count);
        }

        [Test]
        public void WithoutARelayThePlayerIsSimplyAlone()
        {
            var never = new RelayClient(null, new CharacterProfile());
            never.Update(0);
            Assert.AreEqual((Link.Solo, 1), (never.Link, never.Count));
            Assert.IsFalse(never.Say("hello") || never.Login("1823") || never.Kick(1));

            int tries = 0;
            var client = new RelayClient(() => { tries++; return new PretendLine { Closed = true }; }, new CharacterProfile());
            for (int t = 0; t < 120; t++) client.Update(t);
            Assert.AreEqual(Link.Solo, client.Link);
            Assert.That(tries, Is.InRange(3, 12), "looks again, but less and less often");
        }

        [Test]
        public void LosingTheRelayGoesOnAlone()
        {
            (RelayClient client, PretendLine line) = Online(PretendLine.Card(3, new CharacterProfile()));
            bool gone = false;
            client.Left += _ => gone = true;
            line.Close();
            client.Update(1);
            Assert.AreEqual((Link.Solo, 1, true), (client.Link, client.Count, gone));
        }

        [Test]
        public void AfterAKickItDoesNotComeBack()
        {
            (RelayClient client, PretendLine line) = Online();
            string why = null;
            client.Kicked += w => why = w;
            line.coming.Add("{\"t\":\"kicked\",\"reason\":\"Staff removed you\"}");
            client.Update(1);
            for (int t = 2; t < 200; t++) client.Update(t);
            Assert.AreEqual(("Staff removed you", Link.Solo), (why, client.Link));
        }

        [Test]
        public void TheSharedClockWinsOverOurOwn()
        {
            CityClock.Set(8f);
            CityClock.Share(21.5f, 3, 6f);
            CityClock.Held = true; // the menus hold our own clock, never the shared one
            CityClock.Tick(60f);
            CityClock.Held = false;
            Assert.AreEqual(21.5f + 10f / 60f, CityClock.Hour, 0.001f);
            Assert.AreEqual(3, CityClock.Day);
            CityClock.StopSharing();
            Assert.IsFalse(CityClock.Shared);
        }

        // ---- Chat ----

        [Test]
        public void ChatIsPlainWords()
        {
            Assert.AreEqual("color=redhi/color there", ChatText.Clean("  <color=red>hi</color>\n\u202e  there\u0007 "));
            Assert.AreEqual(ChatText.Longest, ChatText.Clean(new string('x', 999)).Length);
            Assert.AreEqual("", ChatText.Clean(" \t\n\u200b "));
            Assert.AreEqual("", ChatText.Clean(null));
            Assert.AreEqual("caf\u00e9 \ud83d\ude97", ChatText.Clean("caf\u00e9 \ud83d\ude97"));
            Assert.AreEqual("ab", ChatText.Clean("ab\ud83d\ude97", 3), "never half a sign");

            (RelayClient client, PretendLine line) = Online();
            Assert.IsFalse(client.Say(" <> "));
            Assert.IsTrue(client.Say("yo <b>Ypsi</b>"));
            Assert.IsTrue(line.Said("\"text\":\"yo bYpsi/b\""));
            (int, string, bool, string) heard = default;
            client.Said += (id, name, staff, words) => heard = (id, name, staff, words);
            line.coming.Add("{\"t\":\"chat\",\"id\":3,\"name\":\"<i>Dre\",\"staff\":false,\"text\":\"<size=90>hey\"}"); // a bad relay cannot break the screen either
            client.Update(1);
            Assert.AreEqual((3, "iDre", false, "size=90hey"), heard);
        }

        // ---- The PIN ----

        [Test]
        public void TheSoloPinOpensAndLocks()
        {
            double now = 0;
            var access = new AdminAccess(new RelayClient(null, new CharacterProfile()), () => now);
            string no = null;
            access.Refused += w => no = w;
            for (int i = 0; i < AdminAccess.MostTries; i++) access.Try("0000");
            Assert.AreEqual("Wrong PIN", no);
            access.Try(AdminAccess.SoloPin);
            Assert.IsFalse(access.Ready, "locked after too many tries");
            StringAssert.Contains("Too many", no);
            now = AdminAccess.LockedFor + 1;
            access.Try(AdminAccess.SoloPin);
            Assert.IsTrue(access.Ready && Permissions.IsAdmin);
        }

        [Test]
        public void InASessionOnlyTheRelayDecides()
        {
            (RelayClient client, PretendLine line) = Online();
            var access = new AdminAccess(client, () => 0);
            access.Try(AdminAccess.SoloPin);
            Assert.IsFalse(access.Ready, "the relay has not answered");
            Assert.IsTrue(line.Said("\"t\":\"login\""));
            line.coming.Add("{\"t\":\"login\",\"ok\":false,\"reason\":\"Wrong PIN\"}");
            client.Update(1);
            Assert.IsFalse(access.Ready || Permissions.IsAdmin);
            access.Try("4455");
            line.coming.Add("{\"t\":\"login\",\"ok\":true}");
            client.Update(2);
            Assert.IsTrue(access.Ready && Permissions.IsAdmin);
            line.Close();
            client.Update(3);
            Assert.IsFalse(access.Ready || Permissions.IsAdmin, "alone again it asks again");
        }

        // ---- The real relay. Start Server/relay.js and set LILYPSI_TEST_RELAY to its address and LILYPSI_ADMIN_PIN ----

        [UnityTest]
        public IEnumerator TwoPlayersMeetOnTheRealRelay()
        {
            string address = Environment.GetEnvironmentVariable("LILYPSI_TEST_RELAY");
            if (string.IsNullOrEmpty(address)) Assert.Ignore("needs a relay");
            var ann = new RelayClient(() => new SocketLine(address), new CharacterProfile { name = "Ann", frame = 1, fit = 10, colourway = 4, hat = 1, hatColour = 9, shades = 2, chain = 1, bag = 2 });
            var bo = new RelayClient(() => new SocketLine(address), new CharacterProfile { name = "Bo" });
            string heard = null, kicked = null;
            float hour = -1f;
            bo.Said += (_, name, _, words) => heard ??= name + ": " + words;
            bo.Kicked += w => kicked = w;
            bo.ClockSet += (h, _, _) => hour = h;
            IEnumerator Until(Func<bool> done, string what)
            {
                for (double end = Time.realtimeSinceStartupAsDouble + 8; !done() && Time.realtimeSinceStartupAsDouble < end;) { ann.Update(Time.realtimeSinceStartupAsDouble); bo.Update(Time.realtimeSinceStartupAsDouble); yield return null; }
                Assert.IsTrue(done(), what);
            }
            yield return Until(() => ann.Count == 2 && bo.Count == 2, "they see each other");
            Peer her = bo.Peers.Values.First();
            Assert.AreEqual(("Ann", 1, 10, 4, 1, 9), (her.look.name, her.look.frame, her.look.fit, her.look.colourway, her.look.hat, her.look.hatColour));
            Assert.AreEqual((2, 1, 2), (her.look.shades, her.look.chain, her.look.bag));
            ann.SendState(Driving(5, new Vector3(1f, 2f, 3f), Vector3.forward));
            ann.Say("hey <Bo>");
            yield return Until(() => her.track.Count == 1 && heard != null, "moving and talking");
            Assert.AreEqual(("Ann: hey Bo", 3f), (heard, her.track.Latest.at.z));
            ann.Kick(bo.Id);
            ann.Login(Environment.GetEnvironmentVariable("LILYPSI_ADMIN_PIN") ?? AdminAccess.SoloPin);
            yield return Until(() => ann.Staff, "the PIN is right");
            Assert.IsNull(kicked, "not before the PIN");
            ann.SetTime(6.5f);
            yield return Until(() => Mathf.Abs(hour - 6.5f) < 0.05f, "the same time for both");
            ann.Kick(bo.Id);
            yield return Until(() => kicked != null && ann.Count == 1, "kicked");
            ann.Stop();
        }
    }
}
