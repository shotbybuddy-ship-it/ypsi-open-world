using System.Collections;
using System.Linq;
using LilYpsi.Combat;
using LilYpsi.Core;
using LilYpsi.Crime;
using LilYpsi.MapData;
using LilYpsi.Net;
using LilYpsi.People;
using LilYpsi.Player;
using LilYpsi.Town;
using LilYpsi.UI;
using LilYpsi.Wayfinding;
using LilYpsi.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using Pose = LilYpsi.People.Pose;

namespace LilYpsi.Tests
{
    /// <summary>The two clothing shops: finding them, trying on, paying and keeping.</summary>
    public class YpsiClothingTests : TownTest
    {
        readonly MemoryClosetStore kept = new();
        protected override IClosetStore Clothes => kept;
        static ClothingShops Shops => The<ClothingShops>();
        static ClothingShopMenu Shop => The<ClothingShopMenu>();
        static PersonBody Me => The<WalkingPerson>().GetComponentInChildren<PersonBody>();

        [SetUp] public void EmptyCloset() => kept.Save(new string[0]);
        [TearDown] public void Afternoon() => CityClock.Set(Opening);

        [UnityTest]
        [Timeout(180000)]
        public IEnumerator BothShopsCanBeFoundAndEntered()
        {
            CollectionAssert.AreEqual(new[] { "Lil-Drip", "Lil-Threads" }, Shops.Shops.Select(s => s.name));
            foreach (CityPlaces.Shop s in Shops.Shops)
            {
                yield return StandAt(s.door, s.facing + 180f);
                Assert.AreEqual(s, Shops.Here, s.name);
                Assert.Less(Flat(Player.Current.position, s.door), 0.7f, s.name + " has room to stand");
                Assert.AreEqual("E  Clothing Shop", Hint);
                Assert.IsTrue(The<PlaceMarks>().Marks.Any(m => m.place.kind == CityMap.PlaceKind.Clothing && m.icon.gameObject.activeSelf), "on the minimap");
                Quaternion turn = Quaternion.Euler(0f, s.facing, 0f);
                foreach ((string when, float hour) in new[] { ("day", Opening), ("night", 22.5f) })
                {
                    CityClock.Set(hour);
                    yield return new WaitForSeconds(0.3f);
                    Look($"shop_{s.name}_{when}", s.middle + turn * new Vector3(-6f, 0f, 11f) + Vector3.up * 2.2f, s.middle + Vector3.up * 2f);
                }
                CityClock.Set(Opening);
                yield return Tap(Key.E);
                Assert.IsTrue(Shop.Open && Controls.InMenu, s.name);
                Assert.AreEqual(s.name, Shop.Title);
                PhotoOfScreen("shop_menu_" + s.name);
                Shop.Leave.onClick.Invoke();
                yield return null;
                Assert.IsFalse(Shop.Open || Controls.InMenu);
            }
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator TryOnPayWearAndKeep()
        {
            CityPlaces.Shop s = Shops.Shops[0];
            yield return StandAt(s.door, s.facing + 180f);
            yield return Tap(Key.E);
            Assert.IsFalse(Shop.Buy.interactable, "nothing chosen yet");

            // A backpack: looking is free.
            Shop.Show(Slot.Bag);
            Shop.Buttons[(int)Bag.Backpack].onClick.Invoke();
            yield return new WaitForSeconds(0.5f);
            PhotoOfScreen("shop_try");
            WearItem bag = Shop.Trying;
            Assert.AreEqual(((int)Bag.Backpack, 0, 1000), (Shop.Draft.bag, MyCharacter.Mine.bag, Wallet.Cash));
            StringAssert.Contains("$" + bag.Price, Shop.BuyWords);
            Shop.Buy.onClick.Invoke();
            Shop.Buy.onClick.Invoke(); // a double tap does not pay twice
            yield return null;
            Assert.AreEqual(((int)Bag.Backpack, 1000 - bag.Price), (MyCharacter.Mine.bag, Wallet.Cash));
            CollectionAssert.Contains(kept.Load(), bag.Id, "saved");

            // Looked at, not bought, and gone again.
            Shop.Show(Slot.Chain);
            Assert.IsTrue(Wallet.TryPay(Wallet.Cash - 50));
            Shop.Buttons[(int)Chain.Gold].onClick.Invoke();
            Assert.IsFalse(Shop.Buy.interactable);
            StringAssert.Contains("need $850 more", Shop.BuyWords);
            Assert.IsFalse(Shops.Buy(Wardrobe.Chains[(int)Chain.Gold]), "not without the cash");
            Assert.AreEqual((50, 0), (Wallet.Cash, MyCharacter.Mine.chain));

            // Something we own goes on with one tap. A hat colour comes with the cap to show it on.
            Shop.Show(Slot.HatColour);
            WearItem dye = Shop.Choices.First(i => !i.Free && i.Price <= 50);
            Shop.Buttons[dye.Number].onClick.Invoke();
            Shop.Buy.onClick.Invoke();
            Assert.AreEqual(((int)Hat.FittedCap, dye.Number, 50 - dye.Price), (MyCharacter.Mine.hat, MyCharacter.Mine.hatColour, Wallet.Cash));
            Shop.Show(Slot.Bag);
            Shop.Buttons[0].onClick.Invoke();
            Assert.AreEqual(0, MyCharacter.Mine.bag);
            Shop.Buttons[(int)Bag.Backpack].onClick.Invoke();
            Assert.AreEqual((int)Bag.Backpack, MyCharacter.Mine.bag, "ours, for nothing");
            yield return Tap(Key.Escape);
            Assert.IsFalse(Shop.Open);
            Assert.AreEqual((1, 0), (Me.Wearing.bag, Me.Wearing.chain), "walks out with it on");
            Assert.IsTrue(new Closet(kept).Owns(bag), "and has it on the next visit");
        }
    }

    /// <summary>Food gives HP back, on a bench when there is one.</summary>
    public class YpsiDinerHealthTests : TownTest
    {
        static PlayerHealth Health => The<PlayerCombat>().Health;
        static PersonBody Me => The<WalkingPerson>().GetComponentInChildren<PersonBody>();

        [UnityTest]
        [Timeout(180000)]
        public IEnumerator SitsEatsAndHeals()
        {
            foreach (CityPlaces.Diner d in City.diners)
            {
                Assert.IsNotEmpty(d.seats, d.name);
                yield return StandAt(d.windows[0], d.facing + 180f);
                Health.Damage(Health.Level - 20f);
                int cash = Wallet.Cash;
                yield return Tap(Key.E);
                StringAssert.Contains("+55 HP", string.Join(" ", Menu.Buttons.SelectMany(b => b.GetComponentsInChildren<UnityEngine.UI.Text>()).Select(t => t.text)));
                StringAssert.Contains("20 / 100", Menu.Cash);
                yield return Tap(Key.Digit3);
                Assert.AreEqual(cash - 18, Wallet.Cash);
                Assert.IsTrue(Diners.Sitting && Diners.Eating, d.name + " has a seat close by");
                StringAssert.Contains("+55 HP", News);
                yield return new WaitForSeconds(1.9f);
                Assert.AreEqual(Pose.Bench, Me.Pose);
                Assert.Less(d.seats.Min(s => Flat(s.at, Player.Current.position)), 0.3f, d.name);
                Vector3 hips = Me.GetComponentInChildren<FitRig>().hips.position - Player.Current.position;
                Assert.That(hips.y, Is.InRange(0.45f, 0.75f), "sits on the wood");
                Assert.Greater(Health.Level, 20f, "better with every bite");
                Transform p = Player.Current;
                // Bones only move for somebody who was seen in the frame before, and a test draws nothing by itself: so more than one.
                for (int i = 0; i < 3; i++)
                {
                    PhotoOfScreen("eat_" + d.kind);
                    yield return null;
                    for (int j = 0; j < 3; j++)
                    {
                        Look($"eat_side_{d.kind}_{i}", p.position + p.forward * 1.4f + p.right * 1.1f + Vector3.up * 1.2f, p.position - p.forward * 0.3f + Vector3.up * 0.75f, 50f);
                        yield return null;
                    }
                    yield return new WaitForSeconds(0.3f);
                }
                yield return Until(() => !Diners.Eating, 6f, "never finished");
                Assert.AreEqual(75f, Health.Level, 0.1f);
                Assert.IsFalse(Diners.Sitting || Controls.InMenu);
                yield return Hold(0.8f, Key.W);
                Press();
                Assert.AreNotEqual(Pose.Bench, Me.Pose, "up and away");
                Health.Heal(100f);
            }
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator AHitEndsTheMealAndThePoliceMakeItToGo()
        {
            CityPlaces.Diner d = City.diners[2];
            yield return StandAt(d.windows[0], d.facing + 180f);
            Health.Damage(90f);
            yield return Tap(Key.E);
            yield return Tap(Key.Digit2);
            Assert.IsTrue(Diners.Sitting);
            Health.Damage(5f);
            yield return null;
            Assert.IsFalse(Diners.Eating || Controls.InMenu, "on their feet at once");
            Assert.AreEqual(35f, Health.Level, 0.1f, "what is paid for still works");

            yield return new WaitForSeconds(0.3f);
            yield return StandAt(d.windows[0], d.facing + 180f);
            The<WantedManager>().Offend(Offence.Fighting, d.middle);
            yield return Tap(Key.E);
            yield return Tap(Key.Digit4);
            Assert.AreEqual((false, 100f), (Diners.Eating, Health.Level), "food to go");
        }
    }

    /// <summary>New clothes and lunch, as the other players see them.</summary>
    public class YpsiShopOnlineTests : OnlineTest
    {
        PretendLine line;
        protected override IWalletStore Savings => new MemoryWalletStore(1000);
        protected override System.Func<ILine> Line => () => line = new PretendLine { Open = true, Answer = new[] { PretendLine.Card(3, new CharacterProfile { name = "Tasha", frame = 1, fit = 10 }) } };

        IEnumerator StandAt(Vector3 feet, float facing)
        {
            Player.WalkFrom(feet, facing);
            streamer.JumpOnFoot(new Streaming.MapManifest.Spot { x = feet.x, y = feet.y + 1f, z = feet.z + 8f }, feet + Vector3.up * 0.05f, facing);
            yield return MapToLoad();
            yield return new WaitForSeconds(0.5f);
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator OthersSeeNewClothesAndLunch()
        {
            yield return null;
            Assert.IsTrue(Net.Online);
            var shops = The<ClothingShops>();
            yield return StandAt(shops.Shops[0].door, shops.Shops[0].facing + 180f);
            Assert.IsNotNull(shops.Here);
            Assert.IsTrue(shops.Buy(Wardrobe.Chains[(int)Chain.Gold]));
            yield return null;
            Assert.IsTrue(line.Words.Any(t => t.Contains("\"t\":\"look\"") && t.Contains("\"chain\":1")), "the new chain was not sent");

            var diners = The<DinerManager>();
            CityPlaces.Diner d = diners.Diners[2];
            yield return StandAt(d.windows[0], d.facing + 180f);
            Assert.IsTrue(diners.Buy(Dish.MenuOf(d.kind)[0]));
            yield return new WaitForSeconds(0.6f);
            Assert.IsTrue(PlayerState.TryDecode(line.sent.Last(t => t[0] == 's').Insert(2, "1|"), out _, out PlayerState mine));
            Assert.AreEqual(PlayerState.Flag.Sitting | PlayerState.Flag.Eating, mine.flags & (PlayerState.Flag.Sitting | PlayerState.Flag.Eating));

            // Tasha takes the other seat.
            CityPlaces.Seat other = d.seats.OrderByDescending(s => Vector3.Distance(s.at, Player.Current.position)).First();
            for (float from = Time.time, next = from; Time.time - from < 1.5f;)
            {
                if (Time.time >= next)
                {
                    next += 1f / 12f;
                    line.coming.Add(new PlayerState { time = Time.realtimeSinceStartupAsDouble, at = other.at, turn = new Vector3(0f, other.facing, 0f), flags = PlayerState.Flag.Sitting | PlayerState.Flag.Eating, carAt = other.at + Vector3.forward * 30f }.Encode().Insert(2, "3|"));
                }
                yield return null;
            }
            PersonBody her = Net.Others[3].Body;
            Assert.AreEqual((Pose.Bench, true), (her.Pose, her.Eating));
            for (int i = 0; i < 3; i++) { PhotoOfScreen("net_lunch"); yield return null; }
        }
    }

    /// <summary>The clothing shop on phones, upright and on their side.</summary>
    public class YpsiShopTouchTests : TownTest
    {
        protected override bool OnPhone => true;

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator TheShopFitsEveryPhone()
        {
            var shops = The<ClothingShops>();
            var menu = The<ClothingShopMenu>();
            yield return StandAt(shops.Shops[0].door, shops.Shops[0].facing + 180f);
            Assert.AreEqual("Shop", Player.UseWord);
            menu.Show(shops);
            yield return null;
            Assert.IsFalse(The<TouchControls>().Visible, "no stick over a menu");
            foreach (Slot slot in new[] { Slot.Fit, Slot.HatColour })
            {
                menu.Show(slot);
                yield return new WaitForSeconds(0.3f);
                foreach ((int w, int h) in new[] { (568, 320), (667, 375), (844, 390), (932, 430), (1024, 768), (1280, 720), (360, 640), (390, 844), (430, 932) })
                    InWindow(w, h, () =>
                    {
                        string where = $"{slot} at {w} x {h}";
                        var list = (RectTransform)menu.Scroll.transform;
                        RectTransform[] parts = menu.Tabs.Append(menu.Buy).Append(menu.Leave).Select(b => (RectTransform)b.transform).Append(list).ToArray();
                        Rect[] at = parts.Select(Place).ToArray();
                        for (int i = 0; i < parts.Length; i++)
                        {
                            Assert.IsTrue(at[i].xMin > -0.002f && at[i].yMin > -0.002f && at[i].xMax < 1.002f && at[i].yMax < 1.002f, $"{parts[i].name} is cut off, {where}");
                            for (int j = 0; j < i; j++) Assert.IsFalse(at[i].Overlaps(at[j]), $"{parts[i].name} covers {parts[j].name}, {where}");
                        }
                        if (h > w) Assert.Greater(at[^2].height * h, 40f, "big enough for a thumb, " + where);
                        Photo($"shop_phone_{slot}_{w}x{h}", null, w, h);
                    });
            }
            Assert.Greater(menu.Scroll.content.rect.height, ((RectTransform)menu.Scroll.transform).rect.height, "there is something to scroll");
            menu.Scroll.verticalNormalizedPosition = 0f;
            yield return null;
            Canvas.ForceUpdateCanvases();
            menu.Buttons[menu.Choices.Length - 1].onClick.Invoke();
            Assert.IsNotNull(menu.Trying, "the last one can be reached too");
        }

        static Rect Place(RectTransform r)
        {
            var c = new Vector3[4];
            r.GetWorldCorners(c);
            Vector3 a = Camera.main.WorldToViewportPoint(c[0]), b = Camera.main.WorldToViewportPoint(c[2]);
            return Rect.MinMaxRect(a.x, a.y, b.x, b.y);
        }
    }
}
