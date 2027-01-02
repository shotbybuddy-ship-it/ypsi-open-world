using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LilYpsi.Admin;
using LilYpsi.Combat;
using LilYpsi.Core;
using LilYpsi.Creator;
using LilYpsi.Crime;
using LilYpsi.Jobs;
using LilYpsi.MapData;
using LilYpsi.Net;
using LilYpsi.People;
using LilYpsi.Player;
using LilYpsi.Streaming;
using LilYpsi.Town;
using LilYpsi.Travel;
using LilYpsi.Sound;
using LilYpsi.UI;
using LilYpsi.Vehicles;
using LilYpsi.Wayfinding;
using LilYpsi.World;
using LilYpsi.Zones;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem.OnScreen;
using UnityEngine.Rendering;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace LilYpsi.EditorTools
{
    /// <summary>
    /// Menu: Lil Ypsi > Build The Menus And Minimap. Draws the icons and puts the neighborhood picker, bus
    /// menu, cash and minimap in the YpsiStreets scene, with the bus stops. Run it again after changing it;
    /// it replaces what it made before and leaves the rest of the scene alone.
    /// </summary>
    public static class ScreenMaker
    {
        const string ScenePath = "Assets/_Project/Scenes/YpsiStreets.unity", Icons = "Assets/_Project/Materials/UI/";
        static readonly string[] Mine = { "Game", "Yber", "HUD", "Bus menu", "Diner menu", "Clothing shop", "Settings menu", "City map", "Touch controls", "Spawn picker", "YpsiBusStops", "Crime", "YpsiJail", "Busted", "House fade", "City look", "Sounds", "YpsiTown", "Town", "Multiplayer", "Character creator", "Chat", "Admin menu", "Combat", "Knocked out", "Red zones", "YpsiRedZones", "Drone cam" };

        static readonly Color Dark = new(0.045f, 0.065f, 0.095f, 0.94f), Card = new(0.125f, 0.19f, 0.275f), Soft = new(0.68f, 0.76f, 0.84f), Gold = new(0.98f, 0.79f, 0.25f), Cash = new(0.56f, 0.93f, 0.58f);
        static Font font;
        static Sprite round;

        [MenuItem("Lil Ypsi/Build The Menus And Minimap")]
        public static void Build()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            round = Icon("Round", 32, 10f, p => (Shapes.Box(p, Vector2.zero, Vector2.one * 0.98f, 0.6f), Color.white));
            Sprite arrow = Icon("Arrow", 64, 0f, Shapes.Arrow), busIcon = Icon("BusStop", 64, 0f, Shapes.Bus), pin = Icon("Pin", 64, 0f, Shapes.Pin), gearIcon = Icon("Gear", 64, 0f, Shapes.Gear), circle = Icon("Circle", 128, 0f, Shapes.Circle);
            foreach ((string name, Func<Vector2, (float, Color)> shape) in new (string, Func<Vector2, (float, Color)>)[] { ("TurnStraight", Shapes.Straight), ("TurnSlight", Shapes.Slight), ("TurnRight", Shapes.Right), ("TurnAround", Shapes.Around), ("TurnFlag", Shapes.Flag), ("Car", Shapes.Car), ("Landmark", Shapes.Star), ("Police", Shapes.Badge), ("House", Shapes.House), ("Fence", Shapes.Bag), ("CutOff", Shapes.Broken), ("WantedStar", Shapes.PlainStar), ("Ring", Shapes.Ring), ("Gas", Shapes.Gas), ("Diner", Shapes.Diner), ("Clothing", Shapes.Hanger), ("Transit", Shapes.Transit), ("Drop", Shapes.Drop), ("Bolt", Shapes.Bolt), ("Stash", Shapes.Crate) }) Icon(name, 64, 0f, shape);
            Icon("Cone", 128, 0f, Shapes.Cone);
            Icon("Edges", 128, 0f, Shapes.Edges);

            EditorSceneManager.OpenScene(ScenePath);
            foreach (GameObject old in EditorSceneManager.GetActiveScene().GetRootGameObjects().Where(o => Mine.Contains(o.name))) Object.DestroyImmediate(old);
            var streamer = Object.FindAnyObjectByType<ChunkStreamer>();
            var player = Object.FindAnyObjectByType<GetInAndOut>();
            var city = AssetDatabase.LoadAssetAtPath<CityHubs>(BusStopMaker.HubsPath);
            PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(BusStopMaker.PrefabPath));
            PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(TownMaker.PrefabPath));
            var places = AssetDatabase.LoadAssetAtPath<CityPlaces>(TownMaker.PlacesPath);

            var game = new GameObject("Game");
            var wallet = game.AddComponent<Wallet>();
            var bus = game.AddComponent<BusStops>();
            BusMenu menu = MakeBusMenu(city.hubs.Length, busIcon);
            Set(bus, ("city", city), ("places", places), ("streamer", streamer), ("player", player), ("wallet", wallet), ("menu", menu));
            var driver = Object.FindAnyObjectByType<CarController>();
            var gps = game.AddComponent<Gps>();
            Set(gps, ("cityMap", AssetDatabase.LoadAssetAtPath<TextAsset>(CityMapMaker.Path)), ("streamer", streamer), ("player", player));

            YberJobs yber = YberMaker.AddToScene();
            Set(yber, ("streamer", streamer), ("player", player), ("car", driver), ("wallet", wallet), ("gps", gps));
            Set(bus, ("yber", yber));

            CanvasGroup hud = MakeHud(streamer, player, bus, yber, gps, wallet, city.hubs.Length, arrow, busIcon, pin);
            MakeCityMap(hud.transform.Find("Minimap").GetComponent<Button>(), streamer, player, driver, bus, yber, gps, arrow, busIcon, pin);
            SpawnPicker picker = MakePicker(streamer, bus, wallet, hud, city.hubs.Length);
            (CrimeManager crime, WantedManager wanted, PoliceDispatch dispatch, JailManager jail) = CrimeMaker.AddToScene();
            Set(crime, ("player", player), ("car", driver), ("wallet", wallet));
            // Black while walking through a front door. Under the menus, over the game.
            Transform dark = Screen("House fade", 9, false);
            Fill(Picture(dark, "Black", null, Color.black).rectTransform, 0f);
            Set(crime.GetComponent<HouseVisits>(), ("player", player), ("followCamera", Object.FindAnyObjectByType<FollowCamera>()), ("gps", gps), ("fade", dark.gameObject.AddComponent<CanvasGroup>()));
            Set(wanted, ("picker", picker), ("streamer", streamer), ("player", player), ("car", driver), ("yber", yber));
            Set(dispatch, ("streamer", streamer), ("player", player), ("playerCar", driver), ("gps", gps));
            Set(jail, ("streamer", streamer), ("player", player), ("car", driver), ("wallet", wallet), ("gps", gps));
            MakeCrime(hud.transform, crime, wanted, dispatch, jail);
            FuelManager fuel = new GameObject("Town").AddComponent<FuelManager>();
            var supplies = fuel.gameObject.AddComponent<Supplies>();
            var diners = fuel.gameObject.AddComponent<DinerManager>();
            MakeTown(hud.transform, fuel, diners, player, gps);
            MakeTouch(streamer, player, yber, fuel, circle);
            PlayerCombat combat = MakeCombat(hud.transform, player, streamer, diners, wallet, city, wanted, dispatch, jail);
            MakeZones(hud.transform, player, streamer, wallet, crime, wanted, dispatch, jail, combat);
            MakeFightButtons(GameObject.Find("Touch controls").transform, combat, jail, circle);
            var net = new GameObject("Multiplayer").AddComponent<Multiplayer>();
            Set(net, ("player", player), ("car", driver), ("person", Object.FindAnyObjectByType<WalkingPerson>(FindObjectsInactive.Include)), ("streamer", streamer), ("picker", picker), ("gps", gps), ("carPrefab", RemoteCarMaker.Make()), ("font", font));
            var staff = net.gameObject.AddComponent<AdminActions>();
            Set(staff, ("net", net), ("car", driver), ("gps", gps), ("wallet", wallet), ("wanted", wanted), ("jail", jail), ("fuel", fuel), ("supplies", supplies), ("city", city));
            DroneCam drone = MakeDrone(staff, player, streamer, net, dispatch, wanted, jail, combat.Health);
            Set(staff, ("drone", drone), ("feed", drone.GetComponent<CleanFeed>()));
            CharacterCreator creator = MakeCreator(picker);
            Set(picker, ("creator", creator), ("net", net));
            MakeChat(hud.transform, net);
            Button test = MakeSettings(hud.transform, player, gearIcon, creator, MakeAdmin(staff, hud.GetComponentInChildren<YberHud>(true)));
            MakeLook();
            var sounds = new GameObject("Sounds").AddComponent<GameSounds>();
            Set(sounds, ("jobs", yber), ("player", player), ("car", driver), ("testButton", test));
            Set(fuel, ("city", places), ("player", player), ("car", driver), ("streamer", streamer), ("wallet", wallet), ("supplies", supplies), ("jail", jail), ("sounds", sounds));
            Set(diners, ("city", places), ("player", player), ("person", Object.FindAnyObjectByType<WalkingPerson>(FindObjectsInactive.Include)), ("streamer", streamer), ("wallet", wallet), ("supplies", supplies), ("menu", MakeDinerMenu()), ("sounds", sounds),
                ("body", Object.FindAnyObjectByType<WalkingPerson>(FindObjectsInactive.Include).GetComponentInChildren<PersonBody>(true)), ("health", combat.Health), ("combat", combat), ("wanted", wanted), ("followCamera", Object.FindAnyObjectByType<FollowCamera>()));
            Set(fuel.gameObject.AddComponent<ClothingShops>(), ("city", places), ("player", player), ("streamer", streamer), ("wallet", wallet), ("menu", MakeClothingShop()), ("sounds", sounds), ("news", hud.GetComponentInChildren<YberHud>(true)));
            var preset = game.AddComponent<GraphicsPreset>();
            Set(preset, ("streamer", streamer), ("scenery", Object.FindAnyObjectByType<SceneryDrawer>()));
            foreach (CanvasScaler scaler in Object.FindObjectsByType<CanvasScaler>())
                if (scaler.name != "Spawn picker") FitNarrow(scaler);
            foreach (string bigger in new[] { "HUD", "Screen", "Place names", "Bus menu", "Diner menu", "Clothing shop", "Settings menu", "City map", "Touch controls", "Busted", "Character creator", "Chat", "Admin menu", "Knocked out", "Drone cam" }) ForFingers(GameObject.Find(bigger));

            var jump = Object.FindAnyObjectByType<JumpMenu>();
            GameObject hint = jump.transform.Find("Jump hint").gameObject;
            hint.GetComponent<Text>().text = "F8  Jump around the map (Admin)";
            EditorUtility.SetDirty(hint.GetComponent<Text>());
            hint.GetComponent<RectTransform>().anchoredPosition = new Vector2(22f, -52f); // below the players online
            EditorUtility.SetDirty(hint.GetComponent<RectTransform>());
            Set(jump, ("hint", hint));
            GameObject useHint = GameObject.Find("Hint");
            if (useHint.GetComponent<RaiseWhenNarrow>() == null) useHint.AddComponent<RaiseWhenNarrow>();
            // With touch controls it goes over the handbrake.
            var raise = new SerializedObject(useHint.GetComponent<RaiseWhenNarrow>());
            raise.FindProperty("touch").floatValue = 176f;
            raise.FindProperty("high").floatValue = 326f;
            raise.ApplyModifiedPropertiesWithoutUndo();
            // Below the clock and the Yber button, which reaches the middle in a narrow window.
            var mouseHint = GameObject.Find("Mouse hint").GetComponent<RectTransform>();
            mouseHint.anchoredPosition = new Vector2(0f, -112f);
            EditorUtility.SetDirty(mouseHint);

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
            Debug.Log($"[Screens] Menus and minimap built, {city.hubs.Length} neighborhoods");
        }

        // ---- The three screens ----

        static CanvasGroup MakeHud(ChunkStreamer streamer, GetInAndOut player, BusStops bus, YberJobs yber, Gps gps, Wallet wallet, int hubs, Sprite arrow, Sprite busIcon, Sprite pinIcon)
        {
            Transform screen = Screen("HUD", 4, true);
            var group = screen.gameObject.AddComponent<CanvasGroup>();
            group.interactable = group.blocksRaycasts = false;

            RectTransform purse = Box(screen, "Cash", new(1f, 1f), new(-22f, -18f), new(132f, 46f), new Color(Dark.r, Dark.g, Dark.b, 0.78f));
            Text cash = Words(purse, "Amount", "$100", 28, Cash, TextAnchor.MiddleCenter, FontStyle.Bold);
            Fill(cash.rectTransform, 0f);
            Text change = Words(purse, "Change", "", 22, Color.white, TextAnchor.MiddleRight, FontStyle.Bold);
            Put(change.rectTransform, new(1f, 0f), new(1f, 1f), new(-8f, -1f), new(116f, 24f));
            Shade(change);
            Set(purse.gameObject.AddComponent<CashHud>(), ("wallet", wallet), ("cash", cash), ("change", change));

            MakeYber(screen, yber);

            // The time, under the Yber button and beside the stars.
            RectTransform watch = Box(screen, "Clock", new(1f, 1f), new(-164f, -69f), new(108f, 34f), new Color(Dark.r, Dark.g, Dark.b, 0.78f));
            Text hour = Words(watch, "Time", "4:30 PM", 20, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            Fill(hour.rectTransform, 0f);
            Set(watch.gameObject.AddComponent<ClockHud>(), ("time", hour));
            screen.Find("Toast").SetAsLastSibling(); // on a phone it reaches the clock, and its words must win

            RectTransform frame = Box(screen, "Minimap", Vector2.zero, new(22f, 62f), new(268f, 188f), new Color(0.02f, 0.03f, 0.045f, 0.92f));
            Image back = frame.GetComponent<Image>();
            back.raycastTarget = true;
            var open = frame.gameObject.AddComponent<Button>();
            (open.targetGraphic, open.navigation) = (back, new Navigation { mode = Navigation.Mode.None });
            // A canvas of its own: when the map turns, only the map is worked out again and not every text.
            var window = new GameObject("Window", typeof(RectTransform), typeof(Canvas), typeof(RectMask2D)).GetComponent<RectTransform>();
            window.SetParent(frame, false);
            Fill(window, 5f);
            Image ground = Picture(window, "Ground", null, new Color(0.115f, 0.15f, 0.14f));
            Fill(ground.rectTransform, 0f);
            var map = new GameObject("Roads", typeof(RectTransform), typeof(CanvasRenderer), typeof(MapDrawing)).GetComponent<MapDrawing>();
            map.transform.SetParent(window, false);
            map.raycastTarget = false;
            RouteLine route = MakeLine<RouteLine>(map.transform, "Route");
            RectTransform[] stops = Enumerable.Range(1, hubs).Select(i =>
            {
                Image icon = Picture(window, "Stop " + i, busIcon, Color.white);
                icon.rectTransform.sizeDelta = Vector2.one * 23f;
                return icon.rectTransform;
            }).ToArray();
            Image pin = Picture(window, "Yber pin", pinIcon, Color.white);
            pin.rectTransform.sizeDelta = Vector2.one * 30f;
            pin.gameObject.SetActive(false);
            Image waypoint = Picture(window, "Waypoint pin", pinIcon, Color.white);
            waypoint.rectTransform.sizeDelta = Vector2.one * 30f;
            waypoint.gameObject.SetActive(false);
            Image me = Picture(window, "Arrow", arrow, Color.white);
            me.rectTransform.sizeDelta = Vector2.one * 25f;
            Image north = Picture(window, "North", round, new Color(0.02f, 0.03f, 0.045f, 0.9f));
            north.type = Image.Type.Sliced;
            north.rectTransform.sizeDelta = Vector2.one * 20f;
            Fill(Words(north.transform, "N", "N", 14, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold).rectTransform, 0f);

            var minimap = frame.gameObject.AddComponent<Minimap>();
            Set(minimap, ("streamer", streamer), ("player", player), ("bus", bus), ("yber", yber), ("gps", gps), ("route", route), ("waypoint", waypoint), ("pin", pin), ("eye", Camera.main.transform), ("window", window), ("arrow", me.rectTransform), ("north", north.rectTransform), ("map", map));
            SetList(minimap, "stops", stops);

            // The next turn, over the minimap.
            RectTransform banner = Box(screen, "Turn banner", Vector2.zero, new(22f, 258f), new(268f, 60f), new Color(Dark.r, Dark.g, Dark.b, 0.88f));
            Image turnArrow = Picture(banner, "Arrow", IconOf("TurnRight"), Color.white);
            Put(turnArrow.rectTransform, new(0f, 0.5f), new(0.5f, 0.5f), new(30f, 0f), new(42f, 42f));
            Text turn = Words(banner, "Turn", "", 18, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold), street = Words(banner, "Street name", "", 15, Soft, TextAnchor.MiddleLeft, FontStyle.Normal), left = Words(banner, "Left", "", 14, Gold, TextAnchor.MiddleRight, FontStyle.Bold);
            Put(turn.rectTransform, new(0f, 1f), new(0f, 1f), new(58f, -6f), new(204f, 26f));
            Put(street.rectTransform, Vector2.zero, Vector2.zero, new(58f, 5f), new(142f, 24f));
            Put(left.rectTransform, new(1f, 0f), new(1f, 0f), new(-10f, 5f), new(56f, 24f));
            foreach (Text t in new[] { turn, street }) Shrink(t);
            var says = new GameObject("Turn by turn", typeof(RectTransform)).AddComponent<TurnBanner>();
            says.transform.SetParent(screen, false);
            Set(says, ("gps", gps), ("banner", banner.gameObject), ("arrow", turnArrow), ("turn", turn), ("street", street), ("left", left),
                ("straight", IconOf("TurnStraight")), ("slight", IconOf("TurnSlight")), ("right", IconOf("TurnRight")), ("around", IconOf("TurnAround")), ("flag", IconOf("TurnFlag")));
            banner.gameObject.SetActive(false);
            return group;
        }

        static Sprite IconOf(string name) => AssetDatabase.LoadAssetAtPath<Sprite>(Icons + name + ".png");

        static T MakeLine<T>(Transform parent, string name) where T : MaskableGraphic
        {
            var line = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(T)).GetComponent<T>();
            line.transform.SetParent(parent, false);
            line.raycastTarget = false;
            return line;
        }

        // A long name gets smaller instead of running out of its box.
        static void Shrink(Text text)
        {
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.resizeTextForBestFit = true;
            (text.resizeTextMinSize, text.resizeTextMaxSize) = (10, text.fontSize);
        }

        // The map of the whole city, over everything but the Settings menu and the picker.
        static void MakeCityMap(Button minimap, ChunkStreamer streamer, GetInAndOut player, CarController car, BusStops bus, YberJobs yber, Gps gps, Sprite arrow, Sprite busIcon, Sprite pinIcon)
        {
            Transform screen = Screen("City map", 13, true);
            Image sea = Picture(screen, "Panel", null, new Color(0.055f, 0.075f, 0.09f));
            sea.raycastTarget = true;
            Fill(sea.rectTransform, 0f);
            var touch = sea.gameObject.AddComponent<MapTouch>();

            // A canvas of its own: sliding it is cheap, because nothing in it has to be drawn again.
            var world = new GameObject("World", typeof(RectTransform), typeof(Canvas)).GetComponent<RectTransform>();
            world.SetParent(sea.transform, false);
            world.sizeDelta = Vector2.zero;
            CityDrawing land = Layer("Land", CityDrawing.Layer.Land);
            var water = new GameObject("Water", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage)).GetComponent<RawImage>();
            water.transform.SetParent(world, false);
            (water.raycastTarget, water.color, water.material) = (false, new Color(0.17f, 0.36f, 0.5f), WaterMaterial());
            CityDrawing streets = Layer("Streets", CityDrawing.Layer.Streets), main = Layer("Main roads", CityDrawing.Layer.MainRoads);
            RouteLine route = MakeLine<RouteLine>(world, "Route");

            var marks = new GameObject("Marks", typeof(RectTransform), typeof(Canvas)).GetComponent<RectTransform>();
            marks.SetParent(sea.transform, false);
            Fill(marks, 0f);
            Text streetName = Words(marks, "Street", "", 13, new Color(0.93f, 0.95f, 0.97f), TextAnchor.MiddleCenter, FontStyle.Normal), areaName = Words(marks, "Area", "", 17, new Color(0.98f, 0.9f, 0.68f), TextAnchor.MiddleCenter, FontStyle.Bold);
            foreach (Text t in new[] { streetName, areaName })
            {
                var edge = t.gameObject.AddComponent<Outline>();
                (edge.effectColor, edge.effectDistance) = (new Color(0.02f, 0.03f, 0.05f, 0.9f), new Vector2(1.2f, -1.2f));
                t.gameObject.SetActive(false);
            }
            RectTransform stop = Mark("Bus stop", busIcon, 24f, null), landmark = Mark("Landmark", IconOf("Landmark"), 26f, ""), police = Mark("Police", IconOf("Police"), 28f, ""), gas = Mark("Gas", IconOf("Gas"), 28f, ""), diner = Mark("Diner", IconOf("Diner"), 28f, ""), transit = Mark("Transit", IconOf("Transit"), 32f, ""), clothing = Mark("Clothing", IconOf("Clothing"), 28f, "");
            RectTransform parked = Mark("Your car", IconOf("Car"), 32f, null), job = Mark("Yber pin", pinIcon, 72f, null), waypoint = Mark("Waypoint", pinIcon, 72f, null), me = Mark("You", arrow, 34f, null);
            me.gameObject.SetActive(true);

            RectTransform bar = Box(sea.transform, "Bar", new(0.5f, 1f), new(0f, -14f), new(330f, 40f), new Color(Dark.r, Dark.g, Dark.b, 0.88f));
            Text status = Words(bar, "Status", "", 18, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            Fill(status.rectTransform, 0f);

            Button bigger = Side("Bigger", "+", 66f), smaller = Side("Smaller", "-", 0f), find = Side("Find me", "", -66f);
            Image picture = Picture(find.transform, "Icon", arrow, Color.white);
            Fill(picture.rectTransform, 14f);
            Button clear = MakeButton(sea.transform, "Clear waypoint", new(0.5f, 0f), new(0f, 16f), new(180f, 48f)), close = MakeButton(sea.transform, "Close", Vector2.one, new(-16f, -14f), new(116f, 48f));
            clear.image.color = new Color(0.4f, 0.2f, 0.58f);
            Fill(Words(clear.transform, "Words", "Clear waypoint", 18, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold).rectTransform, 0f);
            Fill(Words(close.transform, "Words", "M  Close", 18, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold).rectTransform, 0f);

            RectTransform key = Box(sea.transform, "Legend", Vector2.zero, new(14f, 14f), new(148f, 310f), new Color(Dark.r, Dark.g, Dark.b, 0.82f));
            var lines = new[] { ("You", arrow, Color.white), ("Your car", IconOf("Car"), Color.white), ("Lil-YATA", busIcon, Color.white), ("Transit Center", IconOf("Transit"), Color.white), ("Lil-Fill gas", IconOf("Gas"), Color.white), ("Diner", IconOf("Diner"), Color.white), ("Clothing Shop", IconOf("Clothing"), Color.white), ("Landmark", IconOf("Landmark"), Color.white), ("Lil-Yber", pinIcon, new Color(1f, 0.78f, 0.15f)), ("Waypoint", pinIcon, new Color(0.72f, 0.36f, 1f)), ("House to rob", IconOf("House"), Color.white), ("Shady Fence", IconOf("Fence"), Color.white), ("Monitor cut-off", IconOf("CutOff"), Color.white), ("Red zone stash", IconOf("Stash"), Color.white) };
            for (int i = 0; i < lines.Length; i++)
            {
                Image icon = Picture(key, lines[i].Item1 + " icon", lines[i].Item2, lines[i].Item3);
                bool half = lines[i].Item2 == pinIcon; // a pin only fills the top of its picture
                Put(icon.rectTransform, new(0f, 1f), new(0.5f, 0.5f), new(22f, -16f - i * 22f - (half ? 9f : 0f)), Vector2.one * (half ? 38f : 20f));
                Put(Words(key, lines[i].Item1, lines[i].Item1, 14, Color.white, TextAnchor.MiddleLeft, FontStyle.Normal).rectTransform, new(0f, 1f), new(0f, 0.5f), new(42f, -16f - i * 22f), new(100f, 20f));
            }

            var full = screen.gameObject.AddComponent<FullMap>();
            Set(full, ("panel", sea.gameObject), ("streamer", streamer), ("player", player), ("car", car.transform), ("bus", bus), ("yber", yber), ("gps", gps), ("minimap", minimap), ("touch", touch), ("view", sea.rectTransform), ("world", world),
                ("land", land), ("streets", streets), ("mainRoads", main), ("water", water), ("route", route), ("me", me), ("parked", parked), ("jobPin", job.GetComponent<Image>()), ("waypointPin", waypoint.GetComponent<Image>()),
                ("areaName", areaName), ("streetName", streetName), ("landmark", landmark), ("police", police), ("gas", gas), ("diner", diner), ("transit", transit), ("clothing", clothing), ("stop", stop), ("status", status));
            SetList(full, "buttons", new Object[] { bigger, smaller, find, clear, close });
            sea.gameObject.SetActive(false);

            CityDrawing Layer(string name, CityDrawing.Layer which)
            {
                CityDrawing layer = MakeLine<CityDrawing>(world, name);
                var fields = new SerializedObject(layer);
                fields.FindProperty("layer").enumValueIndex = (int)which;
                fields.ApplyModifiedPropertiesWithoutUndo();
                return layer;
            }

            RectTransform Mark(string name, Sprite sprite, float size, string label)
            {
                Image icon = Picture(marks, name, sprite, Color.white);
                icon.rectTransform.sizeDelta = Vector2.one * size;
                icon.gameObject.SetActive(false);
                if (label == null) return icon.rectTransform;
                Text words = Words(icon.transform, "Label", label, 14, Color.white, TextAnchor.UpperCenter, FontStyle.Bold);
                Put(words.rectTransform, new(0.5f, 0f), new(0.5f, 1f), new(0f, 1f), new(160f, 20f));
                words.gameObject.AddComponent<Outline>().effectColor = new Color(0.02f, 0.03f, 0.05f, 0.95f);
                return icon.rectTransform;
            }

            Button Side(string name, string sign, float y)
            {
                Button b = MakeButton(sea.transform, name, new(1f, 0.5f), new(-16f, y), Vector2.one * 58f);
                Fill(Words(b.transform, "Words", sign, 34, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold).rectTransform, 0f);
                return b;
            }

            static Material WaterMaterial()
            {
                const string path = "Assets/_Project/Materials/UI/MapWater.mat";
                var there = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (there != null) return there;
                var made = new Material(AssetDatabase.LoadAssetAtPath<Shader>("Assets/_Project/Materials/MapWater.shader"));
                AssetDatabase.CreateAsset(made, path);
                return made;
            }
        }

        // The duty button beside the cash, and the card under them.
        static void MakeYber(Transform screen, YberJobs jobs)
        {
            Button duty = MakeButton(screen, "Yber duty", Vector2.one, new(-164f, -18f), new(192f, 46f));
            Text dutyWords = Words(duty.transform, "Words", "Y  Lil-Yber: Off Duty", 19, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            Fill(dutyWords.rectTransform, 5f);
            Shrink(dutyWords);

            const float wide = 336f;
            RectTransform card = Box(screen, "Yber card", Vector2.one, new(-22f, -104f), new(wide, 184f), new Color(Dark.r, Dark.g, Dark.b, 0.86f));
            Text title = Line("Title", -12f, 21, Gold, FontStyle.Bold), first = Line("First", -44f, 19, Color.white, FontStyle.Normal), second = Line("Second", -70f, 19, Color.white, FontStyle.Normal), third = Line("Third", -98f, 18, Cash, FontStyle.Normal);
            Button accept = MakeButton(card, "Accept", Vector2.zero, new(16f, 14f), new(146f, 38f)), refuse = MakeButton(card, "Refuse", new(1f, 0f), new(-16f, 14f), new(146f, 38f));
            accept.image.color = new Color(0.1f, 0.45f, 0.27f);
            Fill(Words(accept.transform, "Words", "F  Accept", 18, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold).rectTransform, 0f);
            Text refuseWords = Words(refuse.transform, "Words", "N  Decline", 18, Color.white, TextAnchor.MiddleCenter, FontStyle.Normal);
            Fill(refuseWords.rectTransform, 0f);

            RectTransform toast = Box(screen, "Toast", new(0.5f, 1f), new(0f, -118f), new(430f, 42f), new Color(Dark.r, Dark.g, Dark.b, 0.9f));
            Text toastWords = Words(toast, "Words", "", 18, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            Fill(toastWords.rectTransform, 6f);
            Shrink(toastWords);
            toast.gameObject.AddComponent<ToastPlace>();
            toast.gameObject.SetActive(false);

            var hud = duty.gameObject.AddComponent<YberHud>();
            Set(hud, ("jobs", jobs), ("duty", duty), ("accept", accept), ("refuse", refuse), ("dutyWords", dutyWords), ("refuseWords", refuseWords), ("title", title), ("first", first), ("second", second), ("third", third), ("card", card.gameObject), ("toast", toast.gameObject), ("toastWords", toastWords));
            card.gameObject.SetActive(false);

            Text Line(string name, float top, int size, Color colour, FontStyle style)
            {
                Text t = Words(card, name, "", size, colour, TextAnchor.MiddleLeft, style);
                Put(t.rectTransform, new(0f, 1f), new(0f, 1f), new(16f, top), new(wide - 32f, 26f));
                t.horizontalOverflow = HorizontalWrapMode.Wrap;
                t.resizeTextForBestFit = true; // a long neighborhood name gets a little smaller
                (t.resizeTextMinSize, t.resizeTextMaxSize) = (12, size);
                t.verticalOverflow = VerticalWrapMode.Truncate; // or it takes two lines
                return t;
            }
        }

        // In a window that is taller than wide everything gets smaller, so the corners do not run into each other.
        static void FitNarrow(CanvasScaler scaler)
        {
            scaler.referenceResolution = TouchLayout.Normal;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            EditorUtility.SetDirty(scaler);
        }

        // The wanted stars, the cards of jail and the monitor, and the marks of crime on both maps.
        static void MakeCrime(Transform hud, CrimeManager crime, WantedManager wanted, PoliceDispatch dispatch, JailManager jail)
        {
            Image flash = Picture(hud, "Red edges", IconOf("Edges"), Color.red);
            Fill(flash.rectTransform, 0f);
            flash.transform.SetAsFirstSibling();

            RectTransform row = Box(hud, "Wanted stars", Vector2.one, new(-22f, -69f), new(132f, 34f), new Color(Dark.r, Dark.g, Dark.b, 0.78f));
            Image[] stars = Enumerable.Range(0, 3).Select(i =>
            {
                Image star = Picture(row, "Star " + (i + 1), IconOf("WantedStar"), Color.white);
                Put(star.rectTransform, new(0.5f, 0.5f), new(0.5f, 0.5f), new((i - 1) * 38f, 1f), Vector2.one * 30f);
                return star;
            }).ToArray();
            Image cooling = Picture(row, "Cooling", null, Gold);
            Put(cooling.rectTransform, new(0.5f, 0f), new(0.5f, 0f), new(0f, 1f), new(112f, 3f));

            Button goods = MakeButton(hud, "Hot goods", Vector2.one, new(-164f, -69f), new(192f, 34f));
            goods.image.color = new Color(0.5f, 0.27f, 0.05f, 0.95f);
            Text goodsWords = Words(goods.transform, "Words", "", 18, new Color(1f, 0.86f, 0.55f), TextAnchor.MiddleCenter, FontStyle.Bold);
            Fill(goodsWords.rectTransform, 5f);
            Shrink(goodsWords);

            RectTransform bar = Box(hud, "Crime bar", new(0.5f, 0.5f), new(0f, -92f), new(330f, 46f), new Color(Dark.r, Dark.g, Dark.b, 0.88f));
            Text barWords = Words(bar, "Words", "", 17, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            Put(barWords.rectTransform, new(0.5f, 1f), new(0.5f, 1f), new(0f, -4f), new(320f, 24f));
            Image track = Picture(bar, "Track", null, new Color(1f, 1f, 1f, 0.15f));
            Put(track.rectTransform, new(0.5f, 0f), new(0.5f, 0f), new(0f, 6f), new(306f, 10f));
            Image fill = Picture(track.transform, "Part", null, Gold);
            Fill(fill.rectTransform, 0f);

            // Inside a house: how long it stays quiet. At the top beside the health, so the room can be seen, and clear of the gear also in a 4:3 window.
            RectTransform clock = Box(hud, "House clock", new(0f, 1f), new(208f, -16f), new(330f, 46f), new Color(Dark.r, Dark.g, Dark.b, 0.88f));
            Text clockWords = Words(clock, "Words", "", 18, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            Put(clockWords.rectTransform, new(0.5f, 1f), new(0.5f, 1f), new(0f, -4f), new(320f, 25f));
            Shrink(clockWords);
            Image clockTrack = Picture(clock, "Track", null, new Color(1f, 1f, 1f, 0.15f));
            Put(clockTrack.rectTransform, new(0.5f, 0f), new(0.5f, 0f), new(0f, 6f), new(306f, 9f));
            Image clockFill = Picture(clockTrack.transform, "Part", null, Gold);
            Fill(clockFill.rectTransform, 0f);

            RectTransform card = Box(hud, "Crime card", Vector2.one, new(-22f, -112f), new(336f, 150f), new Color(Dark.r, Dark.g, Dark.b, 0.88f));
            Text title = Line("Title", -8f, 21, new Color(1f, 0.55f, 0.45f), FontStyle.Bold), line = Line("Line", -38f, 17, Color.white, FontStyle.Normal), more = Line("More", -63f, 15, Soft, FontStyle.Normal);
            Button act = MakeButton(card, "Crime button", new(0.5f, 0f), new(0f, 10f), new(304f, 44f));
            act.image.color = new Color(0.1f, 0.45f, 0.27f);
            Text actWords = Words(act.transform, "Words", "", 18, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            Fill(actWords.rectTransform, 0f);

            RectTransform banner = Box(hud, "Crime banner", new(0.5f, 1f), new(0f, -170f), new(540f, 66f), Color.red);
            Text bannerWords = Words(banner, "Words", "", 25, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            Fill(bannerWords.rectTransform, 10f);
            Shrink(bannerWords);

            // BUSTED goes over everything but the menus.
            Transform over = Screen("Busted", 11, false);
            Image shade = Picture(over, "Shade", null, new Color(0.16f, 0f, 0.02f, 0.72f));
            Fill(shade.rectTransform, 0f);
            Text big = Words(shade.transform, "Big", "BUSTED", 118, new Color(1f, 0.2f, 0.16f), TextAnchor.MiddleCenter, FontStyle.Bold);
            Put(big.rectTransform, Vector2.one / 2f, Vector2.one / 2f, new(0f, 34f), new(690f, 140f));
            Shade(big);
            Text why = Words(shade.transform, "Why", "", 24, Color.white, TextAnchor.MiddleCenter, FontStyle.Normal);
            Put(why.rectTransform, Vector2.one / 2f, Vector2.one / 2f, new(0f, -62f), new(660f, 70f));
            why.horizontalOverflow = HorizontalWrapMode.Wrap;

            var show = row.parent.gameObject.AddComponent<CrimeHud>();
            Set(show, ("crime", crime), ("wanted", wanted), ("jail", jail), ("news", hud.GetComponentInChildren<YberHud>(true)), ("starRow", row.gameObject), ("goods", goods.gameObject), ("bar", bar.gameObject), ("card", card.gameObject), ("banner", banner.gameObject), ("busted", shade.gameObject),
                ("cooling", cooling.rectTransform), ("barFill", fill.rectTransform), ("flash", flash), ("barColour", fill), ("bannerBack", banner.GetComponent<Image>()), ("goodsWords", goodsWords), ("barWords", barWords), ("title", title), ("line", line), ("more", more), ("buttonWords", actWords), ("bannerWords", bannerWords), ("bustedWords", why),
                ("goodsButton", goods), ("cardButton", act), ("house", clock.gameObject), ("houseFill", clockFill.rectTransform), ("houseColour", clockFill), ("houseWords", clockWords));
            SetList(show, "stars", stars);
            SetList(hud.GetComponentInChildren<CashHud>(true), "under", new Object[] { row, (RectTransform)goods.transform });
            foreach (GameObject o in new[] { flash.gameObject, row.gameObject, goods.gameObject, bar.gameObject, clock.gameObject, card.gameObject, banner.gameObject, shade.gameObject }) o.SetActive(false);

            // The maps. The marks go under the pins and the player.
            Minimap mini = hud.GetComponentInChildren<Minimap>(true);
            var full = Object.FindAnyObjectByType<FullMap>();
            Transform window = mini.Window, big2 = full.transform.Find("Panel/Marks"), panel = full.transform.Find("Panel");
            var marks = crime.gameObject.AddComponent<CrimeMarks>();
            SetList(marks, "house", Pair("House", 15f, 19f, null));
            SetList(marks, "fence", Pair("Fence", 24f, 28f, "Shady Fence"));
            SetList(marks, "cutOff", Pair("CutOff", 24f, 28f, "Back-Alley Cut-Off"));
            SetList(marks, "ring", Pair("Ring", 60f, 60f, null));
            SetList(marks, "police", new[] { Blip(window, 13f), Blip(big2, 15f) });
            Button filter = MakeButton(panel, "Crime filter", Vector2.zero, new(14f, 330f), new(148f, 40f));
            Text filterWords = Words(filter.transform, "Words", "Crime spots: On", 15, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            Fill(filterWords.rectTransform, 0f);
            Set(marks, ("crime", crime), ("dispatch", dispatch), ("jail", jail), ("wanted", wanted), ("minimap", mini), ("full", full), ("filter", filter), ("filterWords", filterWords));

            Object[] Pair(string icon, float small, float large, string label) => new Object[] { MapMark(window, window.Find("Yber pin"), icon, small, null), MapMark(big2, big2.Find("Your car"), icon, large, label) };

            RectTransform MapMark(Transform parent, Transform under, string icon, float size, string label)
            {
                Image mark = Picture(parent, icon, IconOf(icon), Color.white);
                mark.rectTransform.sizeDelta = Vector2.one * size;
                mark.transform.SetSiblingIndex(under.GetSiblingIndex());
                if (label != null)
                {
                    Text words = Words(mark.transform, "Label", label, 13, Color.white, TextAnchor.UpperCenter, FontStyle.Bold);
                    Put(words.rectTransform, new(0.5f, 0f), new(0.5f, 1f), new(0f, 1f), new(150f, 18f));
                    words.gameObject.AddComponent<Outline>().effectColor = new Color(0.02f, 0.03f, 0.05f, 0.95f);
                }
                mark.gameObject.SetActive(false);
                return mark.rectTransform;
            }

            RectTransform Blip(Transform parent, float size)
            {
                var blip = new GameObject("Police car", typeof(RectTransform)).GetComponent<RectTransform>();
                blip.SetParent(parent, false);
                blip.SetSiblingIndex(parent.Find(parent == window ? "Yber pin" : "Your car").GetSiblingIndex());
                blip.sizeDelta = Vector2.zero;
                Picture(blip, "Cone", IconOf("Cone"), Color.white);
                Image dot = Picture(blip, "Dot", IconOf("Circle"), Color.white);
                dot.rectTransform.sizeDelta = Vector2.one * size;
                dot.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.8f);
                blip.gameObject.SetActive(false);
                return blip;
            }

            Text Line(string name, float top, int size, Color colour, FontStyle style)
            {
                Text t = Words(card, name, "", size, colour, TextAnchor.MiddleLeft, style);
                Put(t.rectTransform, new(0f, 1f), new(0f, 1f), new(16f, top), new(306f, 26f));
                Shrink(t);
                return t;
            }
        }

        // The gauge under the minimap, the bar at the pump, and the signs on the minimap.
        static void MakeTown(Transform hud, FuelManager fuel, DinerManager diners, GetInAndOut player, Gps gps)
        {
            Button gauge = MakeButton(hud, "Gauge", Vector2.zero, new(22f, 18f), new(268f, 38f));
            gauge.image.color = new Color(Dark.r, Dark.g, Dark.b, 0.82f);
            Image icon = Picture(gauge.transform, "Icon", IconOf("Drop"), Color.white);
            Put(icon.rectTransform, new(0f, 1f), new(0f, 1f), new(7f, -4f), new(20f, 20f));
            Text words = Words(gauge.transform, "Words", "", 16, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold), more = Words(gauge.transform, "More", "", 14, Gold, TextAnchor.MiddleRight, FontStyle.Bold);
            Put(words.rectTransform, new(0f, 1f), new(0f, 1f), new(32f, -3f), new(110f, 22f));
            Put(more.rectTransform, Vector2.one, Vector2.one, new(-9f, -3f), new(150f, 22f));
            Image track = Picture(gauge.transform, "Track", null, new Color(1f, 1f, 1f, 0.16f));
            (track.rectTransform.anchorMin, track.rectTransform.anchorMax, track.rectTransform.offsetMin, track.rectTransform.offsetMax) = (Vector2.zero, new(1f, 0f), new(8f, 5f), new(-8f, 11f));
            Image part = Picture(track.transform, "Part", null, Gold);
            Fill(part.rectTransform, 0f);

            RectTransform bar = Box(hud, "Pump bar", new(0.5f, 0.5f), new(0f, -92f), new(330f, 46f), new Color(Dark.r, Dark.g, Dark.b, 0.88f));
            Text pumpWords = Words(bar, "Words", "", 19, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            Put(pumpWords.rectTransform, new(0.5f, 1f), new(0.5f, 1f), new(0f, -3f), new(320f, 26f));
            Image pumpTrack = Picture(bar, "Track", null, new Color(1f, 1f, 1f, 0.15f));
            Put(pumpTrack.rectTransform, new(0.5f, 0f), new(0.5f, 0f), new(0f, 6f), new(306f, 10f));
            Image pumpPart = Picture(pumpTrack.transform, "Part", null, Gold);
            Fill(pumpPart.rectTransform, 0f);
            bar.gameObject.SetActive(false);

            var show = gauge.gameObject.AddComponent<GaugeHud>();
            Set(show, ("fuel", fuel), ("diners", diners), ("player", player), ("news", hud.GetComponentInChildren<YberHud>(true)), ("button", gauge), ("icon", icon), ("part", part), ("gasIcon", IconOf("Drop")), ("energyIcon", IconOf("Bolt")),
                ("words", words), ("more", more), ("pumpBar", bar.gameObject), ("pumpPart", pumpPart.rectTransform), ("pumpWords", pumpWords));

            Minimap mini = hud.GetComponentInChildren<Minimap>(true);
            var marks = fuel.gameObject.AddComponent<PlaceMarks>();
            Set(marks, ("gps", gps), ("minimap", mini), ("fuel", fuel), ("player", player), ("gas", Mark("Gas", 23f)), ("diner", Mark("Diner", 23f)), ("transit", Mark("Transit", 26f)), ("clothing", Mark("Clothing", 24f)));

            RectTransform Mark(string name, float size)
            {
                Image mark = Picture(mini.Window, name, IconOf(name), Color.white);
                mark.rectTransform.sizeDelta = Vector2.one * size;
                mark.transform.SetSiblingIndex(mini.Window.Find("Yber pin").GetSiblingIndex());
                mark.gameObject.SetActive(false);
                return mark.rectTransform;
            }
        }

        static DinerMenu MakeDinerMenu()
        {
            Transform screen = Screen("Diner menu", 12, true);
            const float wide = 470f, row = 64f, gap = 6f;
            RectTransform panel = Box(screen, "Panel", new(0.5f, 0.5f), Vector2.zero, new(wide, 112f + 4f * (row + gap) + 62f), Dark);
            panel.GetComponent<Image>().raycastTarget = true;
            Image icon = Picture(panel, "Icon", IconOf("Diner"), Color.white);
            Put(icon.rectTransform, new(0f, 1f), new(0f, 1f), new(22f, -18f), new(58f, 58f));
            Text title = Line("Name", -14f, 30, Color.white, FontStyle.Bold), about = Line("About", -50f, 17, Gold, FontStyle.Normal), cash = Line("Cash", -76f, 17, Cash, FontStyle.Normal);
            Button[] rows = Enumerable.Range(0, 4).Select(i =>
            {
                Button b = MakeButton(panel, "Dish " + (i + 1), new(0.5f, 1f), new(0f, -112f - i * (row + gap)), new(wide - 32f, row));
                Text name = Words(b.transform, "Name", "", 22, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold), does = Words(b.transform, "Does", "", 15, Soft, TextAnchor.MiddleLeft, FontStyle.Normal), price = Words(b.transform, "Price", "", 26, Gold, TextAnchor.MiddleRight, FontStyle.Bold);
                Put(name.rectTransform, new(0f, 1f), new(0f, 1f), new(44f, -7f), new(300f, 28f));
                Put(does.rectTransform, Vector2.zero, Vector2.zero, new(44f, 7f), new(320f, 24f));
                Shrink(name);
                Shrink(does);
                Put(price.rectTransform, new(1f, 0.5f), new(1f, 0.5f), new(-18f, 0f), new(80f, row));
                Put(Words(b.transform, "Key", Controls.RowNames[i], 17, new Color(1f, 1f, 1f, 0.5f), TextAnchor.MiddleLeft, FontStyle.Normal).rectTransform, new(0f, 0.5f), new(0f, 0.5f), new(18f, 0f), new(24f, row));
                return b;
            }).ToArray();
            Button close = MakeButton(panel, "Close", new(0.5f, 0f), new(0f, 10f), new(230f, 46f));
            Fill(Words(close.transform, "Words", "E  Close", 19, Color.white, TextAnchor.MiddleCenter, FontStyle.Normal).rectTransform, 0f);
            var menu = screen.gameObject.AddComponent<DinerMenu>();
            Set(menu, ("panel", panel.gameObject), ("title", title), ("about", about), ("cash", cash), ("close", close));
            SetList(menu, "buttons", rows);
            Set(screen.gameObject.AddComponent<SheetLayout>(), ("sheet", panel));
            panel.gameObject.SetActive(false);
            return menu;

            Text Line(string name, float top, int size, Color colour, FontStyle style)
            {
                Text t = Words(panel, name, "", size, colour, TextAnchor.MiddleLeft, style);
                Put(t.rectTransform, new(0f, 1f), new(0f, 1f), new(94f, top), new(wide - 112f, size + 8f));
                Shrink(t);
                return t;
            }
        }

        static SpawnPicker MakePicker(ChunkStreamer streamer, BusStops bus, Wallet wallet, CanvasGroup hud, int hubs)
        {
            Transform screen = Screen("Spawn picker", 15, true);
            Image back = Picture(screen, "Panel", null, new Color(0.02f, 0.024f, 0.03f, 0.42f)); // the street behind it is worth seeing
            back.raycastTarget = true;
            Fill(back.rectTransform, 0f);
            // PickerLayout gives the cards and lines their places.
            RectTransform panel = new GameObject("Content", typeof(RectTransform)).GetComponent<RectTransform>();
            panel.SetParent(back.transform, false);
            Row(panel, "Title", "LIL YPSI", 64, Color.white, -4f, 76f, FontStyle.Bold);
            Row(panel, "Question", "Pick your starting neighborhood", 26, Gold, -84f, 36f, FontStyle.Normal);

            const float wide = PickerLayout.Wide, high = 112f;
            Button[] cards = Enumerable.Range(0, hubs).Select(i =>
            {
                Button card = MakeButton(panel, "Card " + (i + 1), new(0f, 1f), Vector2.zero, new(wide, high));
                card.image.color = new Color(Card.r, Card.g, Card.b, 0.60f); // the car shows through
                Text name = Words(card.transform, "Name", "", 24, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
                Put(name.rectTransform, new(0f, 1f), new(0f, 1f), new(20f, -20f), new(wide - 36f, 34f));
                Text about = Words(card.transform, "About", "", 17, Soft, TextAnchor.MiddleLeft, FontStyle.Normal);
                Put(about.rectTransform, new(0f, 1f), new(0f, 1f), new(20f, -58f), new(wide - 36f, 28f));
                Text key = Words(card.transform, "Key", "", 15, new Color(1f, 1f, 1f, 0.45f), TextAnchor.UpperRight, FontStyle.Normal);
                Put(key.rectTransform, new(1f, 1f), new(1f, 1f), new(-12f, -8f), new(30f, 22f));
                return card;
            }).ToArray();

            Text start = Bottom(Words(panel, "Start", "You start with $100 and your old beater car. Drive for Lil-Yber (Y) to earn more, or take the Lil-YATA for $5.", 18, Soft, TextAnchor.MiddleCenter, FontStyle.Normal));
            Text credits = Bottom( Words(panel, "Credits", "Map data: SEMCOG, \u00A9 OpenStreetMap contributors (ODbL), U.S. Geological Survey", 14, new Color(1f, 1f, 1f, 0.85f), TextAnchor.MiddleCenter, FontStyle.Normal));
            foreach (Text text in panel.GetComponentsInChildren<Text>())
            {
                if (text.color == Soft) text.color = new Color(0.88f, 0.91f, 0.94f);
                var dark = text.gameObject.AddComponent<Shadow>(); // easy to read in front of any street
                (dark.effectColor, dark.effectDistance) = (new Color(0f, 0f, 0f, 0.85f), new Vector2(1.5f, -1.5f));
            }
            var layout = back.gameObject.AddComponent<PickerLayout>();
            Set(layout, ("content", panel), ("start", start.rectTransform), ("credits", credits.rectTransform));
            SetList(layout, "cards", cards.Select(c => (Object)c.GetComponent<RectTransform>()).ToArray());

            var picker = screen.gameObject.AddComponent<SpawnPicker>();
            Set(picker, ("view", Object.FindAnyObjectByType<FollowCamera>()), ("streamer", streamer), ("bus", bus), ("wallet", wallet), ("start", start), ("hud", hud), ("panel", back.gameObject));
            SetList(picker, "buttons", cards);
            back.gameObject.SetActive(false);
            return picker;

            // Along the bottom of the content. Long lines wrap in a narrow window.
            static Text Bottom(Text text)
            {
                RectTransform r = text.rectTransform;
                r.anchorMin = Vector2.zero;
                r.anchorMax = new Vector2(1f, 0f);
                r.pivot = new Vector2(0.5f, 0f);
                text.horizontalOverflow = HorizontalWrapMode.Wrap;
                return text;
            }
        }

        static BusMenu MakeBusMenu(int hubs, Sprite busIcon)
        {
            Transform screen = Screen("Bus menu", 12, true);
            const float row = BusLayout.Row, gap = BusLayout.Gap, wide = BusLayout.Wide + 2f * BusLayout.Side;
            float high = BusLayout.High(hubs);
            RectTransform panel = Box(screen, "Panel", new(0.5f, 0.5f), Vector2.zero, new(wide, high), Dark);
            panel.GetComponent<Image>().raycastTarget = true;
            Image icon = Picture(panel, "Icon", busIcon, Color.white);
            Put(icon.rectTransform, new(0f, 1f), new(0f, 1f), new(24f, -20f), new(56f, 56f));
            Text name = Words(panel, "Name", "Lil-YATA Bus Routes", 28, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            Put(name.rectTransform, new(0f, 1f), new(0f, 1f), new(94f, -16f), new(wide - 118f, 36f));
            Text title = Words(panel, "From", "", 19, Gold, TextAnchor.MiddleLeft, FontStyle.Normal);
            Put(title.rectTransform, new(0f, 1f), new(0f, 1f), new(94f, -50f), new(wide - 118f, 28f));
            Text cash = Words(panel, "Cash", "", 18, Cash, TextAnchor.MiddleLeft, FontStyle.Normal);
            Put(cash.rectTransform, new(0f, 1f), new(0f, 1f), new(24f, -86f), new(wide - 48f, 28f));

            Button[] rows = Enumerable.Range(0, hubs).Select(i =>
            {
                Button b = MakeButton(panel, "Route " + (i + 1), new(0.5f, 1f), new(0f, -122f - i * (row + gap)), new(wide - 48f, row));
                b.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 1f);
                Text place = Words(b.transform, "Name", "", 20, Color.white, TextAnchor.MiddleLeft, FontStyle.Normal);
                Put(place.rectTransform, new(0f, 0.5f), new(0f, 0.5f), new(46f, 0f), new(290f, row));
                Text fare = Words(b.transform, "Fare", "", 18, Gold, TextAnchor.MiddleRight, FontStyle.Normal);
                Put(fare.rectTransform, new(1f, 0.5f), new(1f, 0.5f), new(-16f, 0f), new(130f, row));
                Text key = Words(b.transform, "Key", Controls.RowNames[i], 16, new Color(1f, 1f, 1f, 0.5f), TextAnchor.MiddleLeft, FontStyle.Normal);
                Put(key.rectTransform, new(0f, 0.5f), new(0f, 0.5f), new(18f, 0f), new(24f, row));
                return b;
            }).ToArray();
            Button close = MakeButton(panel, "Close", new(0.5f, 0f), new(0f, 18f), new(170f, 38f));
            close.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 0f);
            Fill(Words(close.transform, "Words", "E  Close", 18, Color.white, TextAnchor.MiddleCenter, FontStyle.Normal).rectTransform, 0f);

            var menu = screen.gameObject.AddComponent<BusMenu>();
            Set(menu, ("panel", panel.gameObject), ("title", title), ("cash", cash), ("close", close));
            SetList(menu, "buttons", rows);
            var layout = panel.gameObject.AddComponent<BusLayout>();
            Set(layout, ("panel", panel));
            SetList(layout, "rows", rows.Select(r => (Object)r.GetComponent<RectTransform>()).ToArray());
            panel.gameObject.SetActive(false);
            return menu;
        }

        // ---- Settings and touch ----

        // The gear beside the Yber button, and the menu it opens.
        static Button MakeSettings(Transform hud, GetInAndOut player, Sprite gearIcon, CharacterCreator creator, AdminMenu admin)
        {
            Button gear = MakeButton(hud, "Gear", Vector2.one, new(-366f, -18f), new(46f, 46f));
            Image picture = Picture(gear.transform, "Icon", gearIcon, Color.white);
            Fill(picture.rectTransform, 9f);

            Transform screen = Screen("Settings menu", 14, true);
            Image shade = Picture(screen, "Panel", null, new Color(0f, 0f, 0f, 0.45f));
            shade.raycastTarget = true;
            Fill(shade.rectTransform, 0f);
            // Two columns, so it also fits a phone on its side: the picture and the controls left, sound right.
            const float wide = 686f, high = 458f, side = 20f, middle = 22f, gap = 8f, column = (wide - 2f * side - middle) / 2f, right = side + column + middle;
            RectTransform box = Box(shade.transform, "Box", new(0.5f, 0.5f), Vector2.zero, new(wide, high), Dark);
            Row(box, "Title", "Settings", 28, Color.white, -10f, 36f, FontStyle.Bold);

            Heading("Graphics", side, -44f);
            const float third = (column - 2f * gap) / 3f, half = (column - gap) / 2f;
            Button[] buttons = Cards(-68f, 62f, ("Performance", "Fastest,\nfor phones"), ("Balanced", "Good looks\nand speed"), ("High", "Best, for\nstrong PCs"));
            Heading("Day Speed", side, -136f);
            Button[] days = Cards(-160f, 48f, ("GTA 6", "2 h 24 min"), ("GTA 5", "48 min"), ("Fast", "12 min"));

            Heading("Controls", side, -214f);
            Button touch = OnOff("Show Touch Controls", side, -238f, out Text state);
            Button[] styles = new[] { "Steer: Buttons", "Steer: Thumbstick" }.Select((words, i) =>
            {
                Button b = MakeButton(box, words, new(0f, 1f), new(side + i * (half + gap), -286f), new(half, 40f));
                Fill(Words(b.transform, "Words", words, 16, Color.white, TextAnchor.MiddleCenter, FontStyle.Normal).rectTransform, 0f);
                return b;
            }).ToArray();
            Slider slider = Level("Steering", side, -332f, GameSettings.LeastSensitive, GameSettings.MostSensitive, out Text percent);

            Heading("Audio", right, -44f);
            Slider master = Level("Master", right, -68f, 0, 100, out Text masterWords), sfx = Level("SFX & Driving", right, -114f, 0, 100, out Text sfxWords), sirens = Level("Sirens & Alarms", right, -160f, 0, 100, out Text sirenWords);
            Button mute = OnOff("Mute All", right, -214f, out Text muteWords);
            Button test = MakeButton(box, "Test sound", new(0f, 1f), new(right, -262f), new(column, 40f));
            Fill(Words(test.transform, "Words", "Test Sound", 17, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold).rectTransform, 0f);

            Heading("Character", right, -310f);
            Button customize = MakeButton(box, "Customize Character", new(0f, 1f), new(right, -334f), new(column - 90f, 42f)), staff = MakeButton(box, "Admin", new(0f, 1f), new(right + column - 82f, -334f), new(82f, 42f));
            Fill(Words(customize.transform, "Words", "Customize Character", 17, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold).rectTransform, 0f);
            Fill(Words(staff.transform, "Words", "Admin", 15, Soft, TextAnchor.MiddleCenter, FontStyle.Normal).rectTransform, 0f);

            const float foot = (wide - 2f * side - gap) / 2f;
            Button startOver = MakeButton(box, "Start over", Vector2.zero, new(side, 18f), new(foot, 48f));
            Fill(Words(startOver.transform, "Words", "Put my car back", 19, Color.white, TextAnchor.MiddleCenter, FontStyle.Normal).rectTransform, 0f);
            Button close = MakeButton(box, "Close", new(1f, 0f), new(-side, 18f), new(foot, 48f));
            Fill(Words(close.transform, "Words", "Back to the game", 19, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold).rectTransform, 0f);

            var menu = screen.gameObject.AddComponent<SettingsMenu>();
            Set(menu, ("panel", shade.gameObject), ("gear", gear), ("close", close), ("startOver", startOver), ("touchWords", state), ("sensitivity", slider), ("sensitivityWords", percent), ("mouseLook", Object.FindAnyObjectByType<MouseLook>()), ("player", player),
                ("master", master), ("sfx", sfx), ("sirens", sirens), ("masterWords", masterWords), ("sfxWords", sfxWords), ("sirenWords", sirenWords), ("mute", mute), ("muteWords", muteWords), ("test", test), ("customize", customize), ("staff", staff), ("creator", creator), ("admin", admin));
            SetList(menu, "buttons", buttons.Append(touch).Concat(styles).ToArray());
            SetList(menu, "days", days);
            shade.gameObject.SetActive(false);
            return test;

            Button[] Cards(float top, float tall, params (string name, string about)[] cards) => cards.Select((p, i) =>
            {
                Button b = MakeButton(box, p.name, new(0f, 1f), new(side + i * (third + gap), top), new(third, tall));
                int lines = p.about.Contains('\n') ? 2 : 1;
                Row(b.transform, "Name", p.name, 15, Color.white, -4f, 22f, FontStyle.Bold);
                Text about = Words(b.transform, "About", p.about, 12, Soft, TextAnchor.MiddleCenter, FontStyle.Normal);
                Put(about.rectTransform, new(0.5f, 0f), new(0.5f, 0f), new(0f, 4f), new(third - 6f, 15f * lines));
                return b;
            }).ToArray();

            Button OnOff(string words, float left, float top, out Text says)
            {
                Button b = MakeButton(box, words, new(0f, 1f), new(left, top), new(column, 40f));
                Put(Words(b.transform, "Name", words, 17, Color.white, TextAnchor.MiddleLeft, FontStyle.Normal).rectTransform, new(0f, 0.5f), new(0f, 0.5f), new(16f, 0f), new(220f, 36f));
                says = Words(b.transform, "State", "Off", 17, Color.white, TextAnchor.MiddleRight, FontStyle.Bold);
                Put(says.rectTransform, new(1f, 0.5f), new(1f, 0.5f), new(-16f, 0f), new(60f, 36f));
                return b;
            }

            Slider Level(string words, float left, float top, int least, int most, out Text says)
            {
                Put(Words(box, words, words, 16, Color.white, TextAnchor.MiddleLeft, FontStyle.Normal).rectTransform, new(0f, 1f), new(0f, 1f), new(left + 2f, top), new(118f, 44f));
                says = Words(box, words + " percent", "100%", 16, Color.white, TextAnchor.MiddleRight, FontStyle.Bold);
                Put(says.rectTransform, new(0f, 1f), new(0f, 1f), new(left + column - 50f, top), new(48f, 44f));
                Slider made = MakeSlider(box, new(left + 122f, top), new(column - 176f, 44f));
                (made.name, made.minValue, made.maxValue) = (words + " slider", least, most);
                return made;
            }

            void Heading(string words, float left, float top) =>
                Put(Words(box, words, words, 16, Gold, TextAnchor.MiddleLeft, FontStyle.Normal).rectTransform, new(0f, 1f), new(0f, 1f), new(left, top), new(column, 24f));
        }

        static Slider MakeSlider(Transform parent, Vector2 at, Vector2 size)
        {
            // The whole height can be touched, the line is thin.
            Image area = Picture(parent, "Sensitivity slider", null, Color.clear);
            area.raycastTarget = true;
            Put(area.rectTransform, new(0f, 1f), new(0f, 1f), at, size);
            Image line = Picture(area.transform, "Line", round, Card);
            line.type = Image.Type.Sliced;
            (line.rectTransform.anchorMin, line.rectTransform.anchorMax, line.rectTransform.sizeDelta) = (new(0f, 0.5f), new(1f, 0.5f), new(0f, 10f));
            var room = new GameObject("Room", typeof(RectTransform)).GetComponent<RectTransform>();
            room.SetParent(area.transform, false);
            Fill(room, 0f);
            (room.offsetMin, room.offsetMax) = (new(14f, 0f), new(-14f, 0f));
            Image knob = Picture(room, "Knob", IconOf("Circle"), Color.white);
            knob.rectTransform.sizeDelta = new Vector2(30f, -18f);
            var made = area.gameObject.AddComponent<Slider>();
            (made.targetGraphic, made.handleRect, made.minValue, made.maxValue, made.value) = (knob, knob.rectTransform, GameSettings.LeastSensitive, GameSettings.MostSensitive, 100f);
            return made;
        }

        // The time of day, street lamps and film colours.
        static void MakeLook()
        {
            var look = new GameObject("City look");
            Light sun = Object.FindObjectsByType<Light>().First(l => l.type == LightType.Directional);
            Set(look.AddComponent<DayNight>(), ("sun", sun));
            look.AddComponent<NightLights>();
            var volume = look.AddComponent<Volume>();
            (volume.isGlobal, volume.priority) = (true, 10f);
            volume.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(QualityMaker.BalancedLook);
            Set(look.AddComponent<LookOfPreset>(), ("balanced", volume.sharedProfile), ("high", AssetDatabase.LoadAssetAtPath<VolumeProfile>(QualityMaker.HighLook)), ("phone", AssetDatabase.LoadAssetAtPath<VolumeProfile>(QualityMaker.PhoneLook)),
                ("studio", AssetDatabase.LoadAssetAtPath<VolumeProfile>(QualityMaker.StudioLook)), ("corners", QualityMaker.Corners), ("drone", Object.FindAnyObjectByType<DroneCam>()));
        }

        // Under the other screens, so their buttons go first.
        static void MakeTouch(ChunkStreamer streamer, GetInAndOut player, YberJobs yber, FuelManager fuel, Sprite circle)
        {
            Transform screen = Screen("Touch controls", 3, true);
            RectTransform all = Group(screen, "All"), pedals = Group(all, "Pedals");

            Image pad = Picture(all, "Look", null, Color.clear);
            pad.raycastTarget = true;
            pad.rectTransform.anchorMin = new Vector2(0.3f, 0f);
            pad.rectTransform.anchorMax = Vector2.one;
            pad.rectTransform.offsetMin = pad.rectTransform.offsetMax = Vector2.zero;
            pad.transform.SetAsFirstSibling();
            var look = pad.gameObject.AddComponent<LookPad>();

            // The whole circle can be touched. The knob inside follows the finger.
            const float ring = 148f, knob = 66f;
            Image back = Picture(all, "Stick", circle, new Color(Dark.r, Dark.g, Dark.b, 0.42f));
            // From its middle, because OnScreenStick measures from there.
            Put(back.rectTransform, Vector2.zero, Vector2.one / 2f, new Vector2(26f, 22f) + Vector2.one * (ring / 2f), Vector2.one * ring);
            Image handle = Picture(back.transform, "Handle", null, Color.clear);
            handle.raycastTarget = true;
            handle.rectTransform.sizeDelta = Vector2.one * ring;
            Picture(handle.transform, "Knob", circle, new Color(1f, 1f, 1f, 0.55f)).rectTransform.sizeDelta = Vector2.one * knob;
            var stick = handle.gameObject.AddComponent<OnScreenStick>();
            stick.controlPath = Controls.TouchStick;
            stick.behaviour = OnScreenStick.Behaviour.ExactPositionWithStaticOrigin;
            stick.movementRange = (ring - knob) / 2f + 10f;

            // Left and Right: two pictures, one area to touch that is a bit bigger.
            Image area = Picture(all, "Steering pads", null, Color.clear);
            area.raycastTarget = true;
            Put(area.rectTransform, Vector2.zero, Vector2.zero, new(8f, 8f), new(284f, 148f));
            Image Pad(string name, bool right)
            {
                Image pad = Picture(area.transform, name, round, new Color(Dark.r, Dark.g, Dark.b, 0.5f));
                pad.type = Image.Type.Sliced;
                Put(pad.rectTransform, new(0.5f, 0.5f), new(right ? 0f : 1f, 0.5f), new(right ? 4f : -4f, 0f), new(130f, 132f));
                Image sign = Picture(pad.transform, "Arrow", IconOf("TurnStraight"), new Color(1f, 1f, 1f, 0.85f));
                sign.rectTransform.sizeDelta = Vector2.one * 58f;
                sign.rectTransform.localRotation = Quaternion.Euler(0f, 0f, right ? -90f : 90f);
                return pad;
            }
            Image leftPad = Pad("Left", false), rightPad = Pad("Right", true);
            var pads = area.gameObject.AddComponent<SteerPads>();
            pads.controlPath = Controls.TouchSteer;
            Set(pads, ("left", leftPad), ("right", rightPad));

            OnScreenButton gas = Press(pedals, "Gas", round, new(-20f, 66f), new(112f, 144f), Controls.TouchGas, new Color(0.1f, 0.45f, 0.27f, 0.55f), out _);
            OnScreenButton brake = Press(pedals, "Brake", round, new(-140f, 66f), new(108f, 108f), Controls.TouchBrake, new Color(0.55f, 0.15f, 0.13f, 0.55f), out Text brakeWord);
            brakeWord.text = "Brake\nReverse";
            Color dark = new(Dark.r, Dark.g, Dark.b, 0.55f);
            OnScreenButton hand = Press(pedals, "Handbrake", circle, new(-256f, 66f), Vector2.one * 88f, Controls.TouchHandbrake, new Color(0.5f, 0.36f, 0.08f, 0.6f), out Text handWord);
            (handWord.text, handWord.fontSize) = ("Hand\nbrake", 16);
            OnScreenButton jump = Press(all, "Jump", circle, new(-24f, 70f), Vector2.one * 116f, Controls.TouchJump, new Color(0.13f, 0.32f, 0.55f, 0.6f), out _);
            OnScreenButton use = Press(all, "E", circle, new(-28f, 220f), Vector2.one * 84f, Controls.TouchUse, dark, out Text useWord);
            OnScreenButton duty = Press(all, "Y", circle, new(-126f, 220f), Vector2.one * 84f, Controls.TouchYber, dark, out Text dutyWord);
            WithLetter(useWord, "E");
            WithLetter(dutyWord, "Y");
            dutyWord.text = "Lil-Yber";
            OnScreenButton can = Press(all, "G", circle, new(-224f, 220f), Vector2.one * 84f, Controls.TouchGasCan, new Color(0.5f, 0.36f, 0.08f, 0.7f), out Text canWord);
            canWord.fontSize = 16;

            var touch = screen.gameObject.AddComponent<TouchControls>();
            Set(touch, ("streamer", streamer), ("player", player), ("yber", yber), ("fuel", fuel), ("can", can), ("canWord", canWord), ("all", all.gameObject), ("pedals", pedals.gameObject), ("stickRing", back.gameObject), ("pads", pads), ("handbrake", hand), ("jump", jump), ("stick", stick), ("gas", gas), ("brake", brake), ("use", use), ("duty", duty), ("look", look), ("useWord", useWord));
            all.gameObject.SetActive(false);

            static RectTransform Group(Transform parent, string name)
            {
                var group = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
                group.SetParent(parent, false);
                Fill(group, 0f);
                return group;
            }

            static void WithLetter(Text word, string letter)
            {
                word.fontSize = 15;
                word.rectTransform.offsetMax = new Vector2(0f, -36f);
                Text big = Words(word.transform.parent, "Letter", letter, 28, new Color(1f, 1f, 1f, 0.95f), TextAnchor.MiddleCenter, FontStyle.Bold);
                Fill(big.rectTransform, 0f);
                big.rectTransform.offsetMin = new Vector2(0f, 22f);
            }
        }

        static OnScreenButton Press(Transform parent, string name, Sprite shape, Vector2 at, Vector2 size, string path, Color colour, out Text word)
        {
            Button look = MakeButton(parent, name, new(1f, 0f), at, size);
            look.image.sprite = shape;
            look.image.type = shape == round ? Image.Type.Sliced : Image.Type.Simple;
            look.image.color = colour;
            look.navigation = new Navigation { mode = Navigation.Mode.None };
            ColorBlock colours = look.colors;
            colours.highlightedColor = colours.selectedColor = Color.white;
            colours.pressedColor = new Color(1.7f, 1.7f, 1.7f, 1.4f);
            look.colors = colours;
            word = Words(look.transform, "Word", name, 18, new Color(1f, 1f, 1f, 0.9f), TextAnchor.MiddleCenter, FontStyle.Bold);
            Fill(word.rectTransform, 0f);
            var button = look.gameObject.AddComponent<OnScreenButton>();
            button.controlPath = path;
            return button;
        }

        static void MakeFightButtons(Transform screen, PlayerCombat combat, JailManager jail, Sprite circle)
        {
            Transform all = screen.Find("All");
            Color dark = new(Dark.r, Dark.g, Dark.b, 0.6f);
            OnScreenButton attack = Press(all, "Attack", circle, Vector2.zero, Vector2.one * 96f, Controls.TouchAttack, new Color(0.6f, 0.14f, 0.12f, 0.62f), out Text attackWord);
            OnScreenButton swap = Press(all, "Swap", circle, Vector2.zero, Vector2.one * 58f, Controls.TouchSwap, dark, out Text swapWord), reload = Press(all, "Reload", circle, Vector2.zero, Vector2.one * 58f, Controls.TouchReload, dark, out Text reloadWord);
            Set(all.gameObject.AddComponent<CombatButtons>(), ("combat", combat), ("jail", jail), ("attack", attack), ("swap", swap), ("reload", reload), ("attackWord", attackWord), ("swapWord", swapWord), ("reloadWord", reloadWord));
        }

        // HP, the pistol, the crosshair, and everything behind them.
        static PlayerCombat MakeCombat(Transform hud, GetInAndOut player, ChunkStreamer streamer, DinerManager diners, Wallet wallet, CityHubs city, WantedManager wanted, PoliceDispatch dispatch, JailManager jail)
        {
            var root = new GameObject("Combat");
            var person = Object.FindAnyObjectByType<WalkingPerson>(FindObjectsInactive.Include);
            var body = person.GetComponentInChildren<PersonBody>(true);
            var health = root.AddComponent<PlayerHealth>();
            Set(health, ("player", player), ("person", person), ("body", body), ("streamer", streamer), ("wanted", wanted), ("dispatch", dispatch), ("jail", jail), ("wallet", wallet), ("city", city));
            const string shot = "Assets/_Project/Materials/ShotGlow.mat";
            var glow = AssetDatabase.LoadAssetAtPath<Material>(shot);
            if (glow == null) AssetDatabase.CreateAsset(glow = new Material(Shader.Find("LilYpsi/Glow")), shot);
            var effects = new GameObject("Effects").AddComponent<CombatEffects>();
            effects.transform.SetParent(root.transform, false);
            Set(effects, ("glow", glow));
            var combat = root.AddComponent<PlayerCombat>();
            Set(combat, ("player", player), ("person", person), ("body", body), ("mouse", Object.FindAnyObjectByType<MouseLook>()), ("followCamera", Object.FindAnyObjectByType<FollowCamera>()), ("diners", diners), ("wanted", wanted), ("dispatch", dispatch), ("jail", jail), ("health", health), ("effects", effects));

            Image edges = Picture(hud, "Hurt edges", IconOf("Edges"), Color.red);
            Fill(edges.rectTransform, 0f);
            edges.transform.SetAsFirstSibling();

            // Top left, below the players online and the jump hint.
            RectTransform bar = Box(hud, "Health", Vector2.up, new(22f, -82f), new(168f, 38f), new Color(Dark.r, Dark.g, Dark.b, 0.82f));
            Text words = Words(bar, "Words", "", 16, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            (words.rectTransform.anchorMin, words.rectTransform.anchorMax, words.rectTransform.offsetMin, words.rectTransform.offsetMax) = (new(0f, 1f), Vector2.one, new(4f, -25f), new(-4f, -3f));
            Image track = Picture(bar, "Track", null, new Color(1f, 1f, 1f, 0.16f));
            (track.rectTransform.anchorMin, track.rectTransform.anchorMax, track.rectTransform.offsetMin, track.rectTransform.offsetMax) = (Vector2.zero, new(1f, 0f), new(8f, 5f), new(-8f, 11f));
            Image part = Picture(track.transform, "Part", null, Color.red);
            Fill(part.rectTransform, 0f);
            RectTransform weapon = Box(hud, "Weapon", Vector2.up, new(22f, -126f), new(168f, 28f), new Color(Dark.r, Dark.g, Dark.b, 0.82f));
            Text rounds = Words(weapon, "Words", "", 16, Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            Fill(rounds.rectTransform, 0f);

            var cross = new GameObject("Crosshair", typeof(RectTransform)).GetComponent<RectTransform>();
            cross.SetParent(hud, false);
            Put(cross, Vector2.one / 2f, Vector2.one / 2f, Vector2.zero, Vector2.one * 40f);
            var ticks = new List<Object>();
            foreach ((Vector2 at, Vector2 size) in new[] { (Vector2.zero, Vector2.one * 3f), (Vector2.up * 12f, new Vector2(2.5f, 9f)), (Vector2.down * 12f, new Vector2(2.5f, 9f)), (Vector2.left * 12f, new Vector2(9f, 2.5f)), (Vector2.right * 12f, new Vector2(9f, 2.5f)) })
            {
                Image tick = Picture(cross, "Tick", null, Color.white);
                Put(tick.rectTransform, Vector2.one / 2f, Vector2.one / 2f, at, size);
                var dark = tick.gameObject.AddComponent<Outline>();
                (dark.effectColor, dark.effectDistance) = (new Color(0f, 0f, 0f, 0.55f), Vector2.one);
                ticks.Add(tick);
            }

            // Like BUSTED, over everything but the menus.
            Transform over = Screen("Knocked out", 11, false);
            Image shade = Picture(over, "Shade", null, new Color(0.05f, 0.01f, 0.03f, 0.55f));
            Fill(shade.rectTransform, 0f);
            Text big = Words(shade.transform, "Big", "KNOCKED OUT", 84, new Color(1f, 0.27f, 0.2f), TextAnchor.MiddleCenter, FontStyle.Bold);
            Put(big.rectTransform, Vector2.one / 2f, Vector2.one / 2f, new(0f, 130f), new(690f, 110f));
            Shade(big);
            Text why = Words(shade.transform, "Why", "", 24, Color.white, TextAnchor.MiddleCenter, FontStyle.Normal);
            Put(why.rectTransform, Vector2.one / 2f, Vector2.one / 2f, new(0f, 48f), new(660f, 70f));
            Shade(why);

            var show = bar.gameObject.AddComponent<CombatHud>();
            Set(show, ("combat", combat), ("player", player), ("news", hud.GetComponentInChildren<YberHud>(true)), ("part", part), ("edges", edges), ("words", words), ("rounds", rounds), ("weapon", weapon.gameObject), ("crosshair", cross.gameObject), ("knockedOut", shade.gameObject), ("big", big), ("why", why));
            SetList(show, "ticks", ticks.ToArray());
            foreach (GameObject o in new[] { edges.gameObject, weapon.gameObject, cross.gameObject, shade.gameObject }) o.SetActive(false);
            return combat;
        }

        // The red zones: a strip in the minimap, a banner, and both maps.
        static void MakeZones(Transform hud, GetInAndOut player, ChunkStreamer streamer, Wallet wallet, CrimeManager crime, WantedManager wanted, PoliceDispatch dispatch, JailManager jail, PlayerCombat combat)
        {
            RedZoneManager zones = RedZoneMaker.AddToScene();
            Set(zones, ("player", player), ("streamer", streamer), ("wanted", wanted), ("dispatch", dispatch), ("jail", jail), ("crime", crime), ("combat", combat), ("wallet", wallet));
            Minimap mini = hud.GetComponentInChildren<Minimap>(true);
            var full = Object.FindAnyObjectByType<FullMap>();
            Transform window = mini.Window, big = full.transform.Find("Panel/Marks");

            Image strip = Picture(mini.transform, "Zone strip", null, new Color(0.78f, 0.09f, 0.07f));
            RectTransform at = strip.rectTransform;
            (at.anchorMin, at.anchorMax, at.pivot, at.offsetMin, at.offsetMax) = (new(0f, 1f), Vector2.one, new(0.5f, 1f), new(4f, -32f), new(-4f, -4f));
            Text stripWords = Words(strip.transform, "Words", "RED ZONE", 20, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            Fill(stripWords.rectTransform, 2f);
            Shrink(stripWords);

            Transform crimeBanner = hud.Find("Crime banner");
            RectTransform banner = Box(hud, "Zone banner", new(0.5f, 1f), new(0f, -170f), new(540f, 66f), Color.red);
            banner.SetSiblingIndex(crimeBanner.GetSiblingIndex());
            Text bannerWords = Words(banner, "Words", "", 26, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            Fill(bannerWords.rectTransform, 5f);

            ZoneShape small = Shape(mini.Map.transform, 0), large = Shape(full.transform.Find("Panel/World"), full.transform.Find("Panel/World/Route").GetSiblingIndex());
            var show = strip.canvas.rootCanvas.gameObject.AddComponent<ZoneHud>();
            Image dot = Picture(window, "Crew", IconOf("Circle"), new Color(1f, 0.25f, 0.2f));
            dot.rectTransform.sizeDelta = Vector2.one * 10f;
            dot.transform.SetSiblingIndex(window.Find("Yber pin").GetSiblingIndex());
            Set(show, ("zones", zones), ("minimap", mini), ("full", full), ("marks", crime.GetComponent<CrimeMarks>()), ("strip", strip.gameObject), ("banner", banner.gameObject), ("crimeBanner", crimeBanner.gameObject), ("stripWords", stripWords), ("bannerWords", bannerWords),
                ("frame", mini.GetComponent<Image>()), ("bannerBack", banner.GetComponent<Image>()), ("small", small), ("large", large), ("rival", dot.rectTransform));
            SetList(show, "crate", new Object[] { Crate(window, "Yber pin", 24f, false), Crate(big, "Your car", 28f, true) });
            foreach (GameObject o in new[] { strip.gameObject, banner.gameObject, dot.gameObject }) o.SetActive(false);

            ZoneShape Shape(Transform parent, int order)
            {
                ZoneShape shape = MakeLine<ZoneShape>(parent, "Red zones");
                shape.transform.SetSiblingIndex(order);
                shape.color = new Color(1f, 0.16f, 0.12f, 0.1f);
                return shape;
            }

            RectTransform Crate(Transform parent, string under, float size, bool named)
            {
                Image mark = Picture(parent, "Stash", IconOf("Stash"), Color.white);
                mark.rectTransform.sizeDelta = Vector2.one * size;
                mark.transform.SetSiblingIndex(parent.Find(under).GetSiblingIndex());
                if (named)
                {
                    Text words = Words(mark.transform, "Label", "Red Zone", 13, new Color(1f, 0.62f, 0.56f), TextAnchor.UpperCenter, FontStyle.Bold);
                    Put(words.rectTransform, new(0.5f, 0f), new(0.5f, 1f), new(0f, 1f), new(150f, 18f));
                    words.gameObject.AddComponent<Outline>().effectColor = new Color(0.02f, 0.03f, 0.05f, 0.95f);
                }
                mark.gameObject.SetActive(false);
                return mark.rectTransform;
            }
        }

        // Bigger with touch controls. The minimap and the Yber card go up, to make room for the thumbs.
        static void ForFingers(GameObject screen)
        {
            if (!screen.TryGetComponent(out TouchLayout layout)) layout = screen.AddComponent<TouchLayout>();
            if (screen.name is not ("HUD" or "Chat")) return;
            // The chat goes to the top, because the keyboard of a phone covers the lower half.
            var spots = screen.name == "Chat" ? new (string what, Vector2 corner, Vector2 at, Vector2 size, float scale)[]
            {
                ("Typing", new(0.5f, 1f), new(0f, -12f), new(520f, 46f), 1f),
                ("Announcement", new(0.5f, 1f), new(40f, -132f), new(560f, 54f), 0.7f),
            } : new (string what, Vector2 corner, Vector2 at, Vector2 size, float scale)[]
            {
                ("Players online", Vector2.up, new(190f, -106f), new(150f, 24f), 0.8f),
                ("Chat log", Vector2.zero, new(300f, 58f), new(276f, 160f), 0.68f) /* ends below the hint, which is at 176 */,
                ("Minimap", Vector2.up, new(14f, -10f), new(268f, 188f), 0.63f),
                ("Turn banner", Vector2.up, new(190f, -10f), new(268f, 60f), 0.82f),
                ("Gauge", Vector2.up, new(190f, -64f), new(82f, 36f), 1f),
                ("Pump bar", new(0.5f, 0f), new(0f, 214f), new(330f, 46f), 0.66f),
                ("Toast", new(0.5f, 1f), new(95f, -74f), new(430f, 42f), 0.72f) /* beside the HP */,
                ("Health", Vector2.up, new(278f, -64f), new(74f, 36f), 1f),
                ("Yber card", Vector2.up, new(14f, -134f), new(336f, 194f), 0.86f),
                ("Wanted stars", Vector2.one, new(-22f, -69f), new(132f, 34f), 1f),
                ("Hot goods", Vector2.one, new(-22f, -106f), new(132f, 34f), 1f),
                ("Crime card", Vector2.up, new(14f, -134f), new(336f, 158f), 0.86f),
                ("Crime card/Crime button", new(0.5f, 0f), new(0f, 8f), new(312f, 54f), 1f),
                ("Crime banner", new(0.5f, 1f), new(84f, -116f), new(540f, 66f), 0.62f),
                ("Zone banner", new(0.5f, 1f), new(84f, -116f), new(540f, 66f), 0.62f) /* only while there is no crime banner */,
                ("House clock", new(0.5f, 1f), new(84f, -162f), new(330f, 46f), 0.74f),
                ("Yber card/Accept", Vector2.zero, new(12f, 8f), new(152f, 56f), 1f),
                ("Yber card/Refuse", Vector2.right, new(-12f, 8f), new(152f, 56f), 1f),
            };
            var fields = new SerializedObject(layout);
            SerializedProperty list = fields.FindProperty("touch");
            list.arraySize = spots.Length;
            for (int i = 0; i < spots.Length; i++)
            {
                SerializedProperty spot = list.GetArrayElementAtIndex(i);
                spot.FindPropertyRelative("what").objectReferenceValue = screen.transform.Find(spots[i].what);
                spot.FindPropertyRelative("corner").vector2Value = spots[i].corner;
                spot.FindPropertyRelative("at").vector2Value = spots[i].at;
                spot.FindPropertyRelative("size").vector2Value = spots[i].size;
                spot.FindPropertyRelative("scale").floatValue = spots[i].scale;
            }
            fields.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---- Characters, chat and staff ----

        static void Label(Button on, string words, int size, FontStyle style = FontStyle.Bold)
        {
            Text text = Words(on.transform, "Words", words, size, Color.white, TextAnchor.MiddleCenter, style);
            Fill(text.rectTransform, 3f);
            Shrink(text);
        }

        static TypeField Field(Transform parent, string name, Vector2 corner, Vector2 at, Vector2 size, int most, string hint)
        {
            Image back = Box(parent, name, corner, at, size, new Color(0.09f, 0.135f, 0.2f)).GetComponent<Image>();
            back.raycastTarget = true;
            Text words = Words(back.transform, "Typed", "", 18, Color.white, TextAnchor.MiddleLeft, FontStyle.Normal);
            Fill(words.rectTransform, 4f);
            words.rectTransform.offsetMin = new Vector2(12f, 4f);
            Shrink(words);
            var field = back.gameObject.AddComponent<TypeField>();
            var fields = new SerializedObject(field);
            (fields.FindProperty("words").objectReferenceValue, fields.FindProperty("most").intValue, fields.FindProperty("hint").stringValue) = (words, most, hint);
            fields.ApplyModifiedPropertiesWithoutUndo();
            return field;
        }

        static GameObject Group(Transform parent, string name)
        {
            var group = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            group.SetParent(parent, false);
            Fill(group, 0f);
            return group.gameObject;
        }

        // Like the creator: the character on the left, and on the right a list to scroll and one big button. Upright the list goes below.
        static ClothingShopMenu MakeClothingShop()
        {
            Transform screen = Screen("Clothing shop", 12, true);
            const float wide = 420f, high = 454f, side = 12f, inner = wide - 2f * side, gap = 5f, row = ClothingShopMenu.RowStep - gap;
            Image back = Picture(screen, "Panel", null, new Color(0.02f, 0.026f, 0.035f));
            back.raycastTarget = true;
            Fill(back.rectTransform, 0f);
            var view = new GameObject("Character view", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage)).GetComponent<RawImage>();
            view.transform.SetParent(back.transform, false);
            Fill(view.rectTransform, 0f);
            view.rectTransform.offsetMax = new Vector2(-(wide + 12f), 0f);
            view.raycastTarget = true;
            var turn = view.gameObject.AddComponent<TurnPad>();
            Put(Words(view.transform, "Help", "Drag to turn", 15, Soft, TextAnchor.LowerCenter, FontStyle.Normal).rectTransform, new(0.5f, 0f), new(0.5f, 0f), new(0f, 10f), new(200f, 22f));

            RectTransform box = Box(back.transform, "Choices", new(1f, 0.5f), new(-8f, 0f), new(wide, high), Dark);
            box.GetComponent<Image>().raycastTarget = true;
            Image icon = Picture(box, "Icon", IconOf("Clothing"), Color.white);
            Put(icon.rectTransform, Vector2.up, Vector2.up, new(side, -8f), new(34f, 34f));
            Text title = Words(box, "Name", "", 24, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold), cash = Words(box, "Cash", "", 24, Cash, TextAnchor.MiddleRight, FontStyle.Bold);
            Put(title.rectTransform, Vector2.up, Vector2.up, new(side + 42f, -8f), new(210f, 34f));
            Put(cash.rectTransform, Vector2.one, Vector2.one, new(-side - 2f, -8f), new(130f, 34f));
            Shrink(title);
            Shrink(cash);

            float tab = (inner - 3f * gap) / 4f;
            Button[] tabs = ClothingShopMenu.TabNames.Select((name, i) =>
            {
                Button b = MakeButton(box, name + " tab", Vector2.up, new(side + i % 4 * (tab + gap), -48f - i / 4 * (38f + gap)), new(tab, 38f));
                Label(b, name, 15);
                return b;
            }).ToArray();
            Text note = Words(box, "Note", "", 15, Gold, TextAnchor.MiddleLeft, FontStyle.Normal);
            Put(note.rectTransform, Vector2.up, Vector2.up, new(side + 2f, -134f), new(inner - 4f, 22f));
            Shrink(note);

            // The list. It scrolls with a finger, the wheel or by dragging.
            const float top = 160f, bottom = 68f;
            var window = new GameObject("List", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(RectMask2D), typeof(ScrollRect));
            window.transform.SetParent(box, false);
            Put(window.GetComponent<RectTransform>(), Vector2.up, Vector2.up, new(side, -top), new(inner, high - top - bottom));
            window.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.02f); // catches the finger between the rows
            var list = new GameObject("Rows", typeof(RectTransform)).GetComponent<RectTransform>();
            list.SetParent(window.transform, false);
            (list.anchorMin, list.anchorMax, list.pivot, list.anchoredPosition, list.sizeDelta) = (Vector2.up, Vector2.one, new(0.5f, 1f), Vector2.zero, new(0f, 500f));
            var scroll = window.GetComponent<ScrollRect>();
            (scroll.content, scroll.viewport, scroll.horizontal, scroll.movementType, scroll.scrollSensitivity) = (list, window.GetComponent<RectTransform>(), false, ScrollRect.MovementType.Elastic, 28f);
            int most = Enum.GetValues(typeof(Slot)).Cast<Slot>().Max(s => Wardrobe.Of(s).Count);
            Button[] rows = Enumerable.Range(0, most).Select(i =>
            {
                Button b = MakeButton(list, "Item " + (i + 1), Vector2.up, new(0f, -i * ClothingShopMenu.RowStep), new(inner - 12f, row));
                Text name = Words(b.transform, "Name", "", 19, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold), price = Words(b.transform, "Price", "", 18, Gold, TextAnchor.MiddleRight, FontStyle.Bold);
                Put(name.rectTransform, new(0f, 0.5f), new(0f, 0.5f), new(46f, 0f), new(220f, row));
                Put(price.rectTransform, new(1f, 0.5f), new(1f, 0.5f), new(-12f, 0f), new(100f, row));
                Shrink(name);
                Image dot = Picture(b.transform, "Swatch", round, Color.white);
                dot.type = Image.Type.Sliced;
                Put(dot.rectTransform, new(0f, 0.5f), new(0f, 0.5f), new(10f, 0f), new(27f, 27f));
                dot.gameObject.AddComponent<Outline>().effectColor = new Color(1f, 1f, 1f, 0.35f);
                return b;
            }).ToArray();
            // A thin bar that shows how far down the list is.
            Image track = Picture(window.transform, "Bar", null, new Color(1f, 1f, 1f, 0.08f));
            (track.rectTransform.anchorMin, track.rectTransform.anchorMax, track.rectTransform.pivot, track.rectTransform.anchoredPosition, track.rectTransform.sizeDelta) = (new(1f, 0f), Vector2.one, new(1f, 0.5f), Vector2.zero, new(6f, 0f));
            Image grip = Picture(track.transform, "Grip", null, new Color(1f, 1f, 1f, 0.45f));
            Fill(grip.rectTransform, 0f);
            var bar = track.gameObject.AddComponent<Scrollbar>();
            (bar.handleRect, bar.direction, bar.targetGraphic, bar.navigation) = (grip.rectTransform, Scrollbar.Direction.BottomToTop, grip, new Navigation { mode = Navigation.Mode.None });
            (scroll.verticalScrollbar, scroll.verticalScrollbarVisibility) = (bar, ScrollRect.ScrollbarVisibility.AutoHide);

            Button leave = MakeButton(box, "Leave", Vector2.zero, new(side, 10f), new(inner * 0.28f, 50f)), buy = MakeButton(box, "Buy", Vector2.right, new(-side, 10f), new(inner * 0.72f - gap, 50f));
            Label(leave, "Leave", 18);
            Label(buy, "", 20);
            buy.image.color = new Color(0.1f, 0.5f, 0.28f);

            var menu = screen.gameObject.AddComponent<ClothingShopMenu>();
            Set(menu, ("panel", back.gameObject), ("view", view), ("turn", turn), ("scroll", scroll), ("title", title), ("cash", cash), ("note", note), ("buy", buy), ("leave", leave));
            SetList(menu, "buttons", rows);
            SetList(menu, "tabs", tabs);
            Set(screen.gameObject.AddComponent<SheetLayout>(), ("sheet", box), ("view", view.rectTransform));
            back.gameObject.SetActive(false);
            return menu;
        }

        // The character on the left, the choices on the right. Fits a phone on its side.
        static CharacterCreator MakeCreator(SpawnPicker picker)
        {
            Transform screen = Screen("Character creator", 16, true);
            const float wide = 420f, high = 446f, side = 12f, inner = wide - 2f * side, gap = 6f;
            Image back = Picture(screen, "Panel", null, new Color(0.02f, 0.026f, 0.035f));
            back.raycastTarget = true;
            Fill(back.rectTransform, 0f);
            var view = new GameObject("Character view", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage)).GetComponent<RawImage>();
            view.transform.SetParent(back.transform, false);
            Fill(view.rectTransform, 0f);
            view.rectTransform.offsetMax = new Vector2(-(wide + 12f), 0f);
            view.raycastTarget = true;
            var turn = view.gameObject.AddComponent<TurnPad>();
            Text title = Words(view.transform, "Title", "Create your character", 26, Color.white, TextAnchor.UpperLeft, FontStyle.Bold), help = Words(view.transform, "Help", "Drag to turn", 15, Soft, TextAnchor.LowerCenter, FontStyle.Normal);
            Put(title.rectTransform, Vector2.up, Vector2.up, new(20f, -14f), new(300f, 34f));
            Put(help.rectTransform, new(0.5f, 0f), new(0.5f, 0f), new(0f, 10f), new(200f, 22f));
            Shade(title);

            RectTransform box = Box(back.transform, "Choices", new(1f, 0.5f), new(-8f, 0f), new(wide, high), Dark);
            string[] names = Enum.GetNames(typeof(CharacterCreator.Page));
            float tab = (inner - 5f * 4f) / 6f;
            Button[] tabs = names.Select((name, i) =>
            {
                Button b = MakeButton(box, name + " tab", Vector2.up, new(side + i * (tab + 4f), -10f), new(tab, 40f));
                Label(b, name, 15);
                return b;
            }).ToArray();

            GameObject me = Group(box, "Me page"), style = Group(box, "Style page");
            Caption(me.transform, "Display name", -58f);
            TypeField field = Field(me.transform, "Name field", Vector2.up, new(side, -82f), new(inner, 44f), CharacterProfile.LongestName, "Your name");
            Caption(me.transform, "Body", -136f);
            Button[] frames = CharacterProfile.FrameNames.Select((name, i) =>
            {
                Button b = MakeButton(me.transform, name, Vector2.up, new(side + i * ((inner + gap) / 2f), -160f), new((inner - gap) / 2f, 48f));
                Label(b, name, 19);
                return b;
            }).ToArray();
            Text tip = Words(me.transform, "Tip", "Pick a full fit and its colorway, then add a hat, shades, a chain or a bag. You can change all of it later in Settings.", 16, Soft, TextAnchor.UpperLeft, FontStyle.Normal);
            Put(tip.rectTransform, Vector2.up, Vector2.up, new(side + 2f, -226f), new(inner - 4f, 70f));
            tip.horizontalOverflow = HorizontalWrapMode.Wrap;

            Button[] options = Enumerable.Range(0, 12).Select(i =>
            {
                float third = (inner - 2f * gap) / 3f;
                Button b = MakeButton(style.transform, "Style " + (i + 1), Vector2.up, new(side + i % 3 * (third + gap), -60f - i / 3 * 44f), new(third, 38f));
                Label(b, "", 16);
                Shrink(b.GetComponentInChildren<Text>());
                return b;
            }).ToArray();
            Text colourName = Words(style.transform, "Colour name", "", 15, Gold, TextAnchor.MiddleLeft, FontStyle.Normal);
            Put(colourName.rectTransform, Vector2.up, Vector2.up, new(side + 2f, -240f), new(inner - 4f, 24f));
            Button[] colours = Swatches(style.transform, "Colour", Math.Max(Wardrobe.Colourways.Count, Wardrobe.HatColours.Length), 7, -268f, 50f);

            Text hint = Words(style.transform, "Shop hint", "", 15, Cash, TextAnchor.MiddleLeft, FontStyle.Normal);
            Put(hint.rectTransform, Vector2.up, Vector2.up, new(side + 2f, -192f), new(inner - 4f, 42f));
            hint.horizontalOverflow = HorizontalWrapMode.Wrap;

            Button random = MakeButton(box, "Random", Vector2.zero, new(side, 10f), new(inner * 0.36f, 48f)), done = MakeButton(box, "Done", Vector2.right, new(-side, 10f), new(inner * 0.64f - gap, 48f));
            Label(random, "Random", 18);
            Label(done, "Done", 20);
            done.image.color = new Color(0.1f, 0.45f, 0.27f);

            var creator = screen.gameObject.AddComponent<CharacterCreator>();
            Set(creator, ("panel", back.gameObject), ("mePage", me), ("stylePage", style), ("nameField", field), ("random", random), ("done", done), ("view", view), ("turn", turn), ("picker", picker), ("colourName", colourName), ("hint", hint));
            SetList(creator, "buttons", options);
            SetList(creator, "tabs", tabs);
            SetList(creator, "frames", frames);
            SetList(creator, "colours", colours);
            back.gameObject.SetActive(false);
            Set(screen.gameObject.AddComponent<SheetLayout>(), ("sheet", box), ("view", view.rectTransform));
            return creator;

            void Caption(Transform on, string words, float top) => Put(Words(on, words, words, 15, Gold, TextAnchor.MiddleLeft, FontStyle.Normal).rectTransform, Vector2.up, Vector2.up, new(side + 2f, top), new(200f, 22f));

            // A colour each, with a white frame around the chosen one.
            Button[] Swatches(Transform on, string name, int count, int across, float top, float tall) => Enumerable.Range(0, count).Select(i =>
            {
                float each = (inner - (across - 1) * gap) / across;
                Button b = MakeButton(on, name + " " + (i + 1), Vector2.up, new(side + i % across * (each + gap), top - i / across * (tall + gap)), new(each, tall));
                Image ring = Picture(b.transform, "Chosen", round, Color.white);
                ring.type = Image.Type.Sliced;
                ring.fillCenter = false;
                Fill(ring.rectTransform, 0f);
                ring.gameObject.SetActive(false);
                Text price = Words(b.transform, "Price", "", 14, Color.white, TextAnchor.LowerCenter, FontStyle.Bold);
                Fill(price.rectTransform, 2f);
                price.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.9f);
                return b;
            }).ToArray();
        }

        // The count of players and the lines of the chat on the HUD, and the line to type in over everything.
        static void MakeChat(Transform hud, Multiplayer net)
        {
            RectTransform pill = Box(hud, "Players online", Vector2.up, new(22f, -18f), new(168f, 28f), new Color(Dark.r, Dark.g, Dark.b, 0.6f));
            Text online = Words(pill, "Words", "Solo", 15, Soft, TextAnchor.MiddleCenter, FontStyle.Normal);
            Fill(online.rectTransform, 2f);

            RectTransform log = Box(hud, "Chat log", Vector2.zero, new(22f, 372f), new(310f, 150f), new Color(Dark.r, Dark.g, Dark.b, 0.5f));
            log.gameObject.AddComponent<RectMask2D>();
            var fade = log.gameObject.AddComponent<CanvasGroup>();
            (fade.alpha, fade.blocksRaycasts, fade.interactable) = (0f, false, false);
            Text lines = Words(log, "Lines", "", 16, Color.white, TextAnchor.LowerLeft, FontStyle.Normal);
            Fill(lines.rectTransform, 8f);
            lines.horizontalOverflow = HorizontalWrapMode.Wrap;
            Shade(lines);

            // Between the steering pads and the handbrake. Only with touch controls.
            Button button = MakeButton(hud, "Chat button", Vector2.zero, new(300f, 10f), new(70f, 42f));
            button.image.color = new Color(Dark.r, Dark.g, Dark.b, 0.6f);
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            Label(button, "Chat", 16);
            button.gameObject.SetActive(false);

            Transform screen = Screen("Chat", 10, true);
            TypeField field = Field(screen, "Typing", Vector2.zero, new(22f, 326f), new(310f, 40f), ChatText.Longest, "");
            RectTransform banner = Box(screen, "Announcement", new(0.5f, 1f), new(0f, -244f), new(560f, 54f), new Color(0.36f, 0.26f, 0.04f, 0.94f));
            Text says = Words(banner, "Words", "", 20, new Color(1f, 0.93f, 0.72f), TextAnchor.MiddleCenter, FontStyle.Bold);
            Fill(says.rectTransform, 6f);
            Shrink(says);
            var chat = screen.gameObject.AddComponent<ChatBox>();
            Set(chat, ("net", net), ("news", hud.GetComponentInChildren<YberHud>(true)), ("button", button), ("log", fade), ("lines", lines), ("online", online), ("announcement", says), ("typing", field.gameObject), ("banner", banner.gameObject), ("field", field));
            field.gameObject.SetActive(false);
            banner.gameObject.SetActive(false);
        }

        // The Drone Cam: a small bar at the bottom with the speed, who it follows, and the way out.
        static DroneCam MakeDrone(AdminActions staff, GetInAndOut player, ChunkStreamer streamer, Multiplayer net, PoliceDispatch dispatch, WantedManager wanted, JailManager jail, PlayerHealth health)
        {
            Transform screen = Screen("Drone cam", 12, true);
            RectTransform bar = Box(screen, "Panel", new(0.5f, 0f), new(0f, 16f), new(640f, 92f), new Color(Dark.r, Dark.g, Dark.b, 0.82f));
            bar.GetComponent<Image>().raycastTarget = true;
            Put(Words(bar, "Title", "DRONE CAM", 16, Gold, TextAnchor.MiddleLeft, FontStyle.Bold).rectTransform, Vector2.up, Vector2.up, new(16f, -8f), new(110f, 24f));
            Text target = Words(bar, "Target", "", 16, Cash, TextAnchor.MiddleLeft, FontStyle.Bold);
            Put(target.rectTransform, Vector2.up, Vector2.up, new(132f, -8f), new(320f, 24f));
            Shrink(target);
            Slider speed = MakeSlider(bar, new(12f, -32f), new(230f, 32f));
            speed.name = "Drone speed slider";
            Text pace = Words(bar, "Speed", "", 16, Color.white, TextAnchor.MiddleLeft, FontStyle.Normal);
            Put(pace.rectTransform, Vector2.up, Vector2.up, new(254f, -32f), new(216f, 32f));
            Shrink(pace);
            Text help = Words(bar, "Help", "", 13, Soft, TextAnchor.MiddleCenter, FontStyle.Normal);
            Put(help.rectTransform, new(0.5f, 0f), new(0.5f, 0f), new(0f, 4f), new(616f, 22f));
            Shrink(help);
            Button exit = MakeButton(bar, "Exit Drone", Vector2.one, new(-12f, -10f), new(146f, 50f));
            exit.image.color = new Color(0.5f, 0.16f, 0.13f);
            exit.navigation = new Navigation { mode = Navigation.Mode.None };
            speed.navigation = new Navigation { mode = Navigation.Mode.None };
            Label(exit, "Exit Drone", 18);

            var drone = screen.gameObject.AddComponent<DroneCam>();
            Set(drone, ("player", player), ("followCamera", Object.FindAnyObjectByType<FollowCamera>()), ("mouseLook", Object.FindAnyObjectByType<MouseLook>()), ("streamer", streamer), ("net", net), ("dispatch", dispatch), ("wanted", wanted), ("jail", jail), ("health", health),
                ("panel", bar.gameObject), ("speed", speed), ("speedWords", pace), ("targetWords", target), ("helpWords", help), ("exit", exit));
            Set(screen.gameObject.AddComponent<CleanFeed>(), ("actions", staff), ("jump", Object.FindAnyObjectByType<JumpMenu>()));
            bar.gameObject.SetActive(false);
            return drone;
        }

        // The PIN, and behind it three pages.
        static AdminMenu MakeAdmin(AdminActions actions, YberHud news)
        {
            Transform screen = Screen("Admin menu", 17, true);
            const float wide = 686f, high = 450f, side = 16f, inner = wide - 2f * side, gap = 8f;
            Image shade = Picture(screen, "Panel", null, new Color(0f, 0f, 0f, 0.45f));
            shade.raycastTarget = true;
            Fill(shade.rectTransform, 0f);
            RectTransform box = Box(shade.transform, "Box", new(0.5f, 0.5f), Vector2.zero, new(wide, high), Dark);
            Put(Words(box, "Title", "Staff", 24, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold).rectTransform, Vector2.up, Vector2.up, new(side + 4f, -12f), new(80f, 40f));
            Button close = MakeButton(box, "Close", Vector2.one, new(-side, -12f), new(96f, 40f));
            Label(close, "Close", 17);
            Text status = Words(box, "Status", "", 17, Cash, TextAnchor.MiddleCenter, FontStyle.Bold);
            Put(status.rectTransform, new(0.5f, 0f), new(0.5f, 0f), new(0f, 8f), new(inner, 26f));
            Shrink(status);

            GameObject pin = Group(box, "PIN page"), main = Group(box, "Main page");
            Text dots = Words(pin.transform, "Dots", "", 26, Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            Put(dots.rectTransform, new(0.5f, 1f), new(0.5f, 1f), new(0f, -56f), new(300f, 40f));
            Button Key(string words, int column, int row)
            {
                Button b = MakeButton(pin.transform, "Key " + words, new(0.5f, 1f), new((column - 1) * 108f, -104f - row * 72f), new(100f, 64f));
                Label(b, words, 24);
                return b;
            }
            Button[] keys = Enumerable.Range(0, 9).Select(i => Key((i + 1).ToString(), i % 3, i / 3)).Append(Key("0", 1, 3)).ToArray();
            Button erase = Key("Erase", 0, 3), enter = Key("OK", 2, 3);
            enter.image.color = new Color(0.1f, 0.45f, 0.27f);

            string[] names = { "Player", "World", "Players" };
            Button[] tabs = names.Select((name, i) =>
            {
                Button b = MakeButton(main.transform, name + " tab", Vector2.up, new(106f + i * 146f, -12f), new(138f, 40f));
                Label(b, name, 17);
                return b;
            }).ToArray();
            GameObject[] pages = names.Select(name => Group(main.transform, name + " page")).ToArray();

            // Player and testing.
            const float third = (inner - 2f * gap) / 3f, quarter = (inner - 3f * gap) / 4f;
            Transform one = pages[0].transform;
            Button[] deeds = new[] { "Give $1,000", "Refill Gas", "Infinite Gas: Off", "Refill Stamina", "Repair / Unflip Car", "Clear Jail & Monitor" }.Select((words, i) => Cell(one, words, i % 3, -62f - i / 3 * 50f, third, 42f)).ToArray();
            Put(Words(one, "Stars", "Wanted stars", 16, Gold, TextAnchor.MiddleLeft, FontStyle.Normal).rectTransform, Vector2.up, Vector2.up, new(side + 2f, -164f), new(120f, 40f));
            Button[] stars = Enumerable.Range(0, 4).Select(i =>
            {
                Button b = MakeButton(one, "Stars " + i, Vector2.up, new(side + 132f + i * 66f, -164f), new(58f, 40f));
                Label(b, i.ToString(), 20);
                return b;
            }).ToArray();
            Put(Words(one, "Teleport", "Teleport to", 16, Gold, TextAnchor.MiddleLeft, FontStyle.Normal).rectTransform, Vector2.up, Vector2.up, new(side + 2f, -214f), new(120f, 38f));
            Button toPin = MakeButton(one, "To pin", Vector2.up, new(side + 132f, -214f), new(190f, 38f)), before = MakeButton(one, "Places before", Vector2.one, new(-side - 66f, -214f), new(58f, 38f)), after = MakeButton(one, "Places after", Vector2.one, new(-side, -214f), new(58f, 38f));
            toPin.image.color = new Color(0.4f, 0.2f, 0.58f);
            Label(toPin, "My GPS Pin", 16);
            Label(before, "<", 20);
            Label(after, ">", 20);
            Button[] places = Enumerable.Range(0, 9).Select(i =>
            {
                Button b = Cell(one, "", i % 3, -260f - i / 3 * 48f, third, 40f);
                b.name = "Place " + (i + 1);
                return b;
            }).ToArray();

            // World.
            Transform two = pages[1].transform;
            Text world = Words(two, "World words", "", 18, Color.white, TextAnchor.MiddleCenter, FontStyle.Normal);
            Put(world.rectTransform, new(0.5f, 1f), new(0.5f, 1f), new(0f, -58f), new(inner, 28f));
            Button[] times = AdminActions.Moments.Select((m, i) => Cell(two, m.name, i, -90f, quarter, 46f)).ToArray();
            Text Head(string words, float top)
            {
                Text t = Words(two, words, words, 16, Gold, TextAnchor.MiddleLeft, FontStyle.Normal);
                Put(t.rectTransform, Vector2.up, Vector2.up, new(side + 2f, top), new(inner, 24f));
                return t;
            }
            const float half = (inner - gap) / 2f;
            Head("Film light, only on your screen", -148f);
            Slider filmTime = MakeSlider(two, new(side, -174f), new(inner - 100f, 44f));
            (filmTime.name, filmTime.minValue, filmTime.maxValue) = ("Film time slider", 0f, 24f);
            Text filmWords = Words(two, "Film time", "", 18, Color.white, TextAnchor.MiddleRight, FontStyle.Bold);
            Put(filmWords.rectTransform, Vector2.one, Vector2.one, new(-side - 4f, -174f), new(92f, 44f));
            Button freeze = Cell(two, "Freeze Time: Off", 0, -222f, half, 46f), cityTime = Cell(two, "Back to City Time", 1, -222f, half, 46f);
            Head("Camera", -284f);
            Button fly = Cell(two, "Drone Cam", 0, -310f, half, 58f), feed = Cell(two, "Clean Feed (H): Off", 1, -310f, half, 58f);

            // Everybody else.
            Transform three = pages[2].transform;
            Text count = Words(three, "Count", "", 16, Soft, TextAnchor.MiddleLeft, FontStyle.Normal);
            Put(count.rectTransform, Vector2.up, Vector2.up, new(side + 2f, -58f), new(inner - 140f, 36f));
            Button earlier = MakeButton(three, "Players before", Vector2.one, new(-side - 66f, -58f), new(58f, 36f)), later = MakeButton(three, "Players after", Vector2.one, new(-side, -58f), new(58f, 36f));
            Label(earlier, "<", 20);
            Label(later, ">", 20);
            GameObject[] rows = Enumerable.Range(0, 5).Select(i =>
            {
                RectTransform row = Box(three, "Player " + (i + 1), Vector2.up, new(side, -100f - i * 50f), new(inner, 44f), new Color(1f, 1f, 1f, 0.05f));
                Put(Words(row, "Who", "", 18, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold).rectTransform, new(0f, 0.5f), new(0f, 0.5f), new(14f, 0f), new(300f, 40f));
                string[] does = { "Goto", "Bring", "Kick" };
                for (int k = 0; k < 3; k++)
                {
                    Button b = MakeButton(row, does[k] + " " + (i + 1), new(1f, 0.5f), new(-4f - (2 - k) * 96f, 0f), new(90f, 38f));
                    Label(b, does[k], 16);
                    if (k == 2) b.image.color = new Color(0.45f, 0.14f, 0.12f);
                }
                row.gameObject.SetActive(false);
                return row.gameObject;
            }).ToArray();
            TypeField news2 = Field(three, "Announcement field", Vector2.zero, new(side, 42f), new(inner - 148f, 44f), ChatText.LongestNews, "Server announcement for everybody");
            Button announce = MakeButton(three, "Announce", Vector2.right, new(-side, 42f), new(140f, 44f));
            Label(announce, "Announce", 17);

            var menu = screen.gameObject.AddComponent<AdminMenu>();
            Set(menu, ("panel", shade.gameObject), ("actions", actions), ("news", news), ("pinPage", pin), ("mainPage", main), ("dots", dots), ("status", status), ("erase", erase), ("enter", enter), ("close", close), ("toPin", toPin), ("lastPlaces", before), ("nextPlaces", after),
                ("worldWords", world), ("filmTime", filmTime), ("filmWords", filmWords), ("freeze", freeze), ("cityTime", cityTime), ("drone", fly), ("feed", feed), ("lastPlayers", earlier), ("nextPlayers", later), ("playersWords", count), ("announcement", news2), ("announce", announce));
            SetList(menu, "buttons", keys);
            SetList(menu, "tabs", tabs);
            SetList(menu, "pages", pages);
            SetList(menu, "deeds", deeds);
            SetList(menu, "stars", stars);
            SetList(menu, "places", places);
            SetList(menu, "times", times);
            SetList(menu, "rows", rows);
            main.SetActive(false);
            shade.gameObject.SetActive(false);
            return menu;

            Button Cell(Transform on, string words, int column, float top, float size, float tall)
            {
                Button b = MakeButton(on, words, Vector2.up, new(side + column * (size + gap), top), new(size, tall));
                Label(b, words, 17);
                return b;
            }
        }

        // ---- Small building blocks ----

        static Transform Screen(string name, int order, bool clicks)
        {
            var screen = new GameObject(name, typeof(Canvas), typeof(CanvasScaler));
            var canvas = screen.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            var scaler = screen.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 1f;
            if (clicks) screen.AddComponent<GraphicRaycaster>();
            return screen.transform;
        }

        static Image Picture(Transform parent, string name, Sprite sprite, Color colour)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(parent, false);
            image.sprite = sprite;
            image.color = colour;
            image.raycastTarget = false;
            return image;
        }

        // A rounded box hanging from a corner or the middle of its parent.
        static RectTransform Box(Transform parent, string name, Vector2 corner, Vector2 at, Vector2 size, Color colour)
        {
            Image image = Picture(parent, name, round, colour);
            image.type = Image.Type.Sliced;
            Put(image.rectTransform, corner, corner, at, size);
            return image.rectTransform;
        }

        static Button MakeButton(Transform parent, string name, Vector2 corner, Vector2 at, Vector2 size)
        {
            var image = Box(parent, name, corner, at, size, Card).GetComponent<Image>();
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.colors = new ColorBlock
            {
                normalColor = Color.white, highlightedColor = new Color(1.5f, 1.5f, 1.5f), selectedColor = new Color(1.5f, 1.5f, 1.5f), pressedColor = new Color(0.8f, 0.8f, 0.8f),
                disabledColor = new Color(0.6f, 0.6f, 0.6f, 0.55f), colorMultiplier = 1f, fadeDuration = 0.08f,
            };
            return button;
        }

        static Text Words(Transform parent, string name, string words, int size, Color colour, TextAnchor place, FontStyle style)
        {
            var text = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text)).GetComponent<Text>();
            text.transform.SetParent(parent, false);
            (text.font, text.text, text.fontSize, text.color, text.alignment, text.fontStyle, text.raycastTarget) = (font, words, size, colour, place, style, false);
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        // A line of text across the whole screen.
        static void Row(Transform parent, string name, string words, int size, Color colour, float top, float high, FontStyle style)
        {
            RectTransform r = Words(parent, name, words, size, colour, TextAnchor.MiddleCenter, style).rectTransform;
            r.anchorMin = new Vector2(0f, 1f);
            r.anchorMax = Vector2.one;
            r.pivot = new Vector2(0.5f, 1f);
            r.anchoredPosition = new Vector2(0f, top);
            r.sizeDelta = new Vector2(0f, high);
        }

        static void Shade(Text text)
        {
            var shadow = text.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.8f);
            shadow.effectDistance = new Vector2(2f, -2f);
        }

        static void Put(RectTransform r, Vector2 anchor, Vector2 pivot, Vector2 at, Vector2 size)
        {
            r.anchorMin = r.anchorMax = anchor;
            r.pivot = pivot;
            r.anchoredPosition = at;
            r.sizeDelta = size;
        }

        static void Fill(RectTransform r, float gap)
        {
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = Vector2.one * gap;
            r.offsetMax = Vector2.one * -gap;
        }

        static void Set(Object on, params (string field, Object value)[] links)
        {
            var fields = new SerializedObject(on);
            foreach ((string field, Object value) in links)
            {
                if (value == null) throw new Exception($"Nothing to put in {field} of {on.name}");
                fields.FindProperty(field).objectReferenceValue = value;
            }
            fields.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetList(Object on, string field, Object[] values)
        {
            var fields = new SerializedObject(on);
            SerializedProperty list = fields.FindProperty(field);
            list.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            fields.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---- The icons ----

        // Paints a small picture with smooth edges. The shape says how much is filled (0 or 1) and the colour, from -1 to 1.
        static Sprite Icon(string name, int size, float border, Func<Vector2, (float fill, Color colour)> shape)
        {
            const int fine = 6;
            var picture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int j = 0; j < size; j++)
                for (int i = 0; i < size; i++)
                {
                    float filled = 0f;
                    Color sum = Color.clear;
                    for (int k = 0; k < fine * fine; k++)
                    {
                        Vector2 p = new Vector2(i + (k % fine + 0.5f) / fine, j + (k / fine + 0.5f) / fine) / size * 2f - Vector2.one;
                        (float fill, Color colour) = shape(p);
                        filled += fill;
                        sum += colour * fill;
                    }
                    Color c = filled > 0f ? sum / filled : Color.white;
                    c.a = filled / (fine * fine);
                    picture.SetPixel(i, j, c);
                }
            Directory.CreateDirectory(Icons);
            string path = Icons + name + ".png";
            File.WriteAllBytes(path, picture.EncodeToPNG());
            Object.DestroyImmediate(picture);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spriteBorder = Vector4.one * border;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = border == 0f;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        static class Shapes
        {
            static readonly Color Ink = new(0.03f, 0.05f, 0.08f), Blue = new(0.13f, 0.42f, 0.86f);

            /// <summary>1 inside a box with round corners.</summary>
            public static float Box(Vector2 p, Vector2 middle, Vector2 half, float corner)
            {
                Vector2 q = p - middle;
                q = new Vector2(Mathf.Abs(q.x), Mathf.Abs(q.y)) - half + Vector2.one * corner;
                return Vector2.Max(q, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) <= corner ? 1f : 0f;
            }

            public static (float, Color) Circle(Vector2 p) => (p.magnitude < 0.97f ? 1f : 0f, Color.white);

            /// <summary>A wheel with eight teeth and a hole.</summary>
            public static (float, Color) Gear(Vector2 p)
            {
                float d = p.magnitude, tooth = Mathf.Cos(Mathf.Atan2(p.y, p.x) * 8f);
                return (d > 0.32f && d < Mathf.Lerp(0.7f, 0.95f, Mathf.Clamp01(tooth * 2f + 0.5f)) ? 1f : 0f, Color.white);
            }

            public static (float, Color) Arrow(Vector2 p) => In(p * 1.02f) ? In(p * 1.36f + Vector2.up * 0.02f) ? (1f, Color.white) : (1f, Ink) : (0f, Color.white);

            static bool In(Vector2 p)
            {
                float x = Mathf.Abs(p.x);
                // Under the slanted side, and above the notch at the back.
                return p.y <= 0.98f - x * 2.45f && p.y >= -0.55f - x * 0.52f;
            }

            // Lines with round ends, for the arrows of the GPS.
            static bool Stroke(Vector2 p, float half, params Vector2[] line)
            {
                for (int i = 1; i < line.Length; i++)
                {
                    Vector2 a = line[i - 1], way = line[i] - a;
                    if ((a + way * Mathf.Clamp01(Vector2.Dot(p - a, way) / way.sqrMagnitude) - p).magnitude < half) return true;
                }
                return false;
            }

            // The point of an arrow, going a certain way.
            static bool Tip(Vector2 p, Vector2 at, Vector2 way)
            {
                Vector2 q = p - at;
                float along = Vector2.Dot(q, way), side = Mathf.Abs(way.x * q.y - way.y * q.x);
                return along < 0f && along > -0.52f && side < -along * 0.85f;
            }

            static (float, Color) White(bool inside) => (inside ? 1f : 0f, Color.white);
            public static (float, Color) Straight(Vector2 p) => White(Stroke(p, 0.13f, new(0f, -0.8f), new(0f, 0.5f)) || Tip(p, new(0f, 0.95f), Vector2.up));
            public static (float, Color) Slight(Vector2 p) => White(Stroke(p, 0.13f, new(-0.35f, -0.8f), new(-0.35f, -0.1f), new(0.2f, 0.45f)) || Tip(p, new(0.6f, 0.85f), new Vector2(1f, 1f).normalized));
            public static (float, Color) Right(Vector2 p) => White(Stroke(p, 0.13f, new(-0.5f, -0.8f), new(-0.5f, 0.3f), new(0.45f, 0.3f)) || Tip(p, new(0.95f, 0.3f), Vector2.right));
            public static (float, Color) Around(Vector2 p) => White(Stroke(p, 0.13f, new(-0.5f, -0.8f), new(-0.5f, 0.4f), new(-0.3f, 0.65f), new(0.25f, 0.65f), new(0.45f, 0.4f), new(0.45f, -0.1f)) || Tip(p, new(0.45f, -0.6f), Vector2.down));
            public static (float, Color) Flag(Vector2 p) => White(Stroke(p, 0.08f, new(-0.5f, -0.85f), new(-0.5f, 0.85f)) || p.x > -0.5f && p.x < 0.75f && p.y > -0.05f && p.y < 0.85f && ((Mathf.FloorToInt((p.x + 0.5f) / 0.3125f) + Mathf.FloorToInt((p.y + 0.05f) / 0.3f)) & 1) == 0);

            /// <summary>A car from above in a round sign.</summary>
            public static (float, Color) Car(Vector2 p)
            {
                if (p.magnitude > 0.96f) return (0f, Color.white);
                bool body = Box(p, Vector2.zero, new(0.34f, 0.64f), 0.18f) > 0f, glass = Box(p, new(0f, 0.2f), new(0.24f, 0.12f), 0.05f) + Box(p, new(0f, -0.38f), new(0.22f, 0.09f), 0.05f) > 0f;
                return (1f, p.magnitude > 0.84f || body && !glass ? Color.white : new Color(0.75f, 0.2f, 0.16f));
            }

            /// <summary>A crate in a red round sign.</summary>
            public static (float, Color) Crate(Vector2 p)
            {
                if (p.magnitude > 0.96f) return (0f, Color.white);
                bool box = Box(p, Vector2.zero, new(0.52f, 0.46f), 0.05f) > 0f, gap = box && (Mathf.Abs(Mathf.Abs(p.y) - 0.17f) < 0.045f || Mathf.Abs(Mathf.Abs(p.x) - 0.34f) < 0.035f);
                return (1f, p.magnitude > 0.84f || box && !gap ? Color.white : new Color(0.75f, 0.1f, 0.08f));
            }

            /// <summary>A gold star in a dark round sign.</summary>
            public static (float, Color) Star(Vector2 p)
            {
                if (p.magnitude > 0.96f) return (0f, Color.white);
                float angle = Mathf.Repeat(Mathf.Atan2(p.x, p.y), Mathf.PI * 0.4f) - Mathf.PI * 0.2f; // five points
                bool star = p.magnitude * Mathf.Cos(Mathf.PI * 0.2f - Mathf.Abs(angle)) + p.magnitude * Mathf.Sin(Mathf.PI * 0.2f - Mathf.Abs(angle)) * 1.35f < 0.72f;
                return (1f, star ? new Color(0.98f, 0.79f, 0.25f) : p.magnitude > 0.85f ? Color.white : Ink);
            }

            /// <summary>A blue shield with a star. Our own, not a real badge.</summary>
            public static (float, Color) Badge(Vector2 p)
            {
                bool In(float grow) => p.y < 0.85f * grow && Mathf.Abs(p.x) < 0.78f * grow * (p.y > 0f ? 1f : Mathf.Sqrt(Mathf.Clamp01(1f + p.y / (0.95f * grow))));
                if (!In(1f)) return (0f, Color.white);
                (_, Color inside) = Star(p * 1.5f);
                return (1f, !In(0.84f) ? Color.white : p.magnitude < 0.5f && inside.r > 0.9f && inside.b < 0.5f ? Color.white : Blue);
            }

            /// <summary>A house in an amber sign.</summary>
            public static (float, Color) House(Vector2 p)
            {
                if (p.magnitude > 0.96f) return (0f, Color.white);
                bool roof = p.y > 0.02f && p.y < 0.62f && Mathf.Abs(p.x) < (0.62f - p.y) * 1.05f, wall = Box(p, new(0f, -0.24f), new(0.42f, 0.28f), 0.02f) > 0f, door = Box(p, new(0f, -0.34f), new(0.12f, 0.18f), 0.02f) > 0f;
                return (1f, (roof || wall) && !door ? Ink : p.magnitude > 0.86f ? Ink : new Color(1f, 0.66f, 0.15f));
            }

            /// <summary>A money bag in a green sign.</summary>
            public static (float, Color) Bag(Vector2 p)
            {
                if (p.magnitude > 0.96f) return (0f, Color.white);
                bool sack = new Vector2(p.x, (p.y + 0.18f) * 1.08f).magnitude < 0.5f, neck = Box(p, new(0f, 0.36f), new(0.13f, 0.12f), 0.02f) > 0f, top = p.y > 0.42f && p.y < 0.64f && Mathf.Abs(p.x) < 0.12f + (p.y - 0.42f) * 0.8f;
                bool coin = Mathf.Abs(new Vector2(p.x, p.y + 0.18f).magnitude - 0.24f) < 0.06f;
                return (1f, p.magnitude > 0.86f || (sack || neck || top) && !coin ? Color.white : new Color(0.09f, 0.5f, 0.27f));
            }

            /// <summary>A ring with a piece cut out, in a red sign.</summary>
            public static (float, Color) Broken(Vector2 p)
            {
                if (p.magnitude > 0.96f) return (0f, Color.white);
                bool ring = Mathf.Abs(p.magnitude - 0.46f) < 0.12f && !(p.x > 0f && Mathf.Abs(p.y) < 0.2f), box = Box(p, new(-0.46f, 0f), new(0.17f, 0.24f), 0.05f) > 0f;
                return (1f, p.magnitude > 0.86f || ring || box ? Color.white : new Color(0.72f, 0.12f, 0.14f));
            }

            /// <summary>A gas pump in a teal sign, not to mix up with the car.</summary>
            public static (float, Color) Gas(Vector2 p)
            {
                if (p.magnitude > 0.96f) return (0f, Color.white);
                bool pump = Box(p, new(-0.12f, -0.02f), new(0.3f, 0.5f), 0.07f) > 0f, glass = Box(p, new(-0.12f, 0.24f), new(0.19f, 0.15f), 0.03f) > 0f, foot = Box(p, new(-0.12f, -0.54f), new(0.4f, 0.07f), 0.02f) > 0f;
                bool hose = Stroke(p, 0.055f, new(0.18f, -0.1f), new(0.34f, -0.1f), new(0.34f, -0.38f), new(0.5f, -0.38f), new(0.5f, 0.2f), new(0.32f, 0.42f));
                return (1f, p.magnitude > 0.86f || (pump || foot || hose) && !glass ? Color.white : new Color(0.02f, 0.52f, 0.5f));
            }

            /// <summary>A burger in an orange sign.</summary>
            public static (float, Color) Diner(Vector2 p)
            {
                if (p.magnitude > 0.96f) return (0f, Color.white);
                bool top = p.y > 0.1f && new Vector2(p.x, (p.y - 0.1f) * 1.35f).magnitude < 0.56f, meat = Box(p, new(0f, -0.06f), new(0.6f, 0.09f), 0.08f) > 0f, low = Box(p, new(0f, -0.33f), new(0.55f, 0.12f), 0.1f) > 0f;
                return (1f, p.magnitude > 0.86f || top || low ? Color.white : meat ? new Color(0.35f, 0.14f, 0.06f) : new Color(0.93f, 0.47f, 0.1f));
            }

            /// <summary>A clothes hanger in a pink sign.</summary>
            public static (float, Color) Hanger(Vector2 p)
            {
                if (p.magnitude > 0.96f) return (0f, Color.white);
                bool hook = Mathf.Abs((p - new Vector2(0f, 0.42f)).magnitude - 0.15f) < 0.055f && !(p.x < 0f && p.y < 0.42f) || Stroke(p, 0.055f, new(0f, 0.27f), new(0f, 0.12f));
                bool bow = Stroke(p, 0.065f, new(0f, 0.12f), new(-0.6f, -0.3f), new(0.6f, -0.3f), new(0f, 0.12f));
                return (1f, p.magnitude > 0.86f || hook || bow ? Color.white : new Color(0.78f, 0.18f, 0.5f));
            }

            /// <summary>The bus sign with a golden ring: the transit center.</summary>
            public static (float, Color) Transit(Vector2 p)
            {
                if (p.magnitude > 0.98f) return (0f, Color.white);
                if (p.magnitude > 0.8f) return (1f, new Color(0.98f, 0.79f, 0.25f));
                (float fill, Color colour) = Bus(p * 1.45f);
                return (1f, fill > 0f && Box(p * 1.45f, Vector2.zero, Vector2.one * 0.84f, 0.24f) > 0f ? colour : Blue);
            }

            public static (float, Color) Drop(Vector2 p)
            {
                Vector2 q = p - new Vector2(0f, -0.25f);
                return White(q.magnitude < 0.58f || p.y > -0.1f && p.y < 0.95f && Mathf.Abs(p.x) < (0.95f - p.y) * 0.56f);
            }

            public static (float, Color) Bolt(Vector2 p) => White(Edge(p, new(0.2f, 0.95f), new(-0.5f, -0.12f), new(0.05f, -0.12f)) || Edge(p, new(-0.2f, -0.95f), new(0.5f, 0.12f), new(-0.05f, 0.12f)));

            // Inside a triangle, whichever way round its corners go.
            static bool Edge(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
            {
                float Side(Vector2 m, Vector2 n) => (n.x - m.x) * (p.y - m.y) - (n.y - m.y) * (p.x - m.x);
                (float x, float y, float z) = (Side(a, b), Side(b, c), Side(c, a));
                return x >= 0f && y >= 0f && z >= 0f || x <= 0f && y <= 0f && z <= 0f;
            }

            public static (float, Color) PlainStar(Vector2 p)
            {
                float angle = Mathf.Abs(Mathf.Repeat(Mathf.Atan2(p.x, p.y) + Mathf.PI * 0.2f, Mathf.PI * 0.4f) - Mathf.PI * 0.2f); // from the closest point
                Vector2 tip = new(0f, 0.98f), notch = new Vector2(Mathf.Sin(Mathf.PI * 0.2f), Mathf.Cos(Mathf.PI * 0.2f)) * 0.42f, q = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * p.magnitude, side = notch - tip;
                return White(side.x * (q.y - tip.y) - side.y * (q.x - tip.x) <= 0f);
            }

            public static (float, Color) Ring(Vector2 p) => White(Mathf.Abs(p.magnitude - 0.86f) < 0.1f);

            /// <summary>What a police car sees, fading with the distance. The car is in the middle and looks up.</summary>
            public static (float, Color) Cone(Vector2 p)
            {
                bool inside = p.magnitude < 1f && Vector2.Angle(Vector2.up, p) < PoliceCar.SightHalf || p.magnitude < PoliceCar.SightNear / PoliceCar.SightLong;
                return (inside ? 1f - p.magnitude * 0.75f : 0f, Color.white);
            }

            /// <summary>Colour at the edges of the screen, nothing in the middle.</summary>
            public static (float, Color) Edges(Vector2 p) => (Mathf.Pow(Mathf.Clamp01(Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y)) * 1.6f - 0.6f), 2f), Color.white);

            /// <summary>A map pin: a round head with a hole and a point at the middle of the picture, so it stands on its spot.</summary>
            public static (float, Color) Pin(Vector2 p)
            {
                Vector2 head = p - new Vector2(0f, 0.5f);
                float d = head.magnitude;
                bool outer = d < 0.48f || p.y < 0.5f && p.y > -0.02f && Mathf.Abs(p.x) < (p.y + 0.02f) * 0.8f;
                bool inner = d < 0.38f || p.y < 0.5f && p.y > 0.13f && Mathf.Abs(p.x) < (p.y - 0.13f) * 0.85f;
                return !outer ? (0f, Color.white) : (1f, inner && d > 0.14f ? Color.white : Ink);
            }

            public static (float, Color) Bus(Vector2 p)
            {
                if (Box(p, Vector2.zero, Vector2.one * 0.97f, 0.34f) == 0f) return (0f, Color.white);
                if (Box(p, Vector2.zero, Vector2.one * 0.84f, 0.24f) == 0f) return (1f, Color.white);
                bool wheel = Box(p, new(-0.34f, -0.6f), new(0.11f, 0.14f), 0.05f) + Box(p, new(0.34f, -0.6f), new(0.11f, 0.14f), 0.05f) > 0f;
                bool body = Box(p, new(0f, 0.04f), new(0.54f, 0.6f), 0.16f) > 0f;
                bool glass = Box(p, new(0f, 0.16f), new(0.42f, 0.25f), 0.06f) > 0f;
                bool light = Box(p, new(-0.34f, -0.34f), Vector2.one * 0.09f, 0.09f) + Box(p, new(0.34f, -0.34f), Vector2.one * 0.09f, 0.09f) > 0f;
                return (1f, (body || wheel) && !glass && !light ? Color.white : Blue);
            }
        }
    }
}
