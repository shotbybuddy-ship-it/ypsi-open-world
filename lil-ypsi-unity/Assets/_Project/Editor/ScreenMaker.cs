using System;
using System.IO;
using System.Linq;
using LilYpsi.Core;
using LilYpsi.Jobs;
using LilYpsi.MapData;
using LilYpsi.People;
using LilYpsi.Player;
using LilYpsi.Streaming;
using LilYpsi.Travel;
using LilYpsi.UI;
using LilYpsi.Vehicles;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem.OnScreen;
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
        static readonly string[] Mine = { "Game", "Yber", "HUD", "Bus menu", "Settings menu", "Touch controls", "Spawn picker", "YpsiBusStops" };

        static readonly Color Dark = new(0.045f, 0.065f, 0.095f, 0.94f), Card = new(0.125f, 0.19f, 0.275f), Soft = new(0.68f, 0.76f, 0.84f), Gold = new(0.98f, 0.79f, 0.25f), Cash = new(0.56f, 0.93f, 0.58f);
        static Font font;
        static Sprite round;

        [MenuItem("Lil Ypsi/Build The Menus And Minimap")]
        public static void Build()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            round = Icon("Round", 32, 10f, p => (Shapes.Box(p, Vector2.zero, Vector2.one * 0.98f, 0.6f), Color.white));
            Sprite arrow = Icon("Arrow", 64, 0f, Shapes.Arrow), busIcon = Icon("BusStop", 64, 0f, Shapes.Bus), pin = Icon("Pin", 64, 0f, Shapes.Pin), gearIcon = Icon("Gear", 64, 0f, Shapes.Gear), circle = Icon("Circle", 128, 0f, Shapes.Circle);

            EditorSceneManager.OpenScene(ScenePath);
            foreach (GameObject old in EditorSceneManager.GetActiveScene().GetRootGameObjects().Where(o => Mine.Contains(o.name))) Object.DestroyImmediate(old);
            var streamer = Object.FindAnyObjectByType<ChunkStreamer>();
            var player = Object.FindAnyObjectByType<GetInAndOut>();
            var city = AssetDatabase.LoadAssetAtPath<CityHubs>(BusStopMaker.HubsPath);
            PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(BusStopMaker.PrefabPath));

            var game = new GameObject("Game");
            var wallet = game.AddComponent<Wallet>();
            var bus = game.AddComponent<BusStops>();
            BusMenu menu = MakeBusMenu(city.hubs.Length, busIcon);
            Set(bus, ("city", city), ("streamer", streamer), ("player", player), ("wallet", wallet), ("menu", menu));

            YberJobs yber = YberMaker.AddToScene();
            Set(yber, ("streamer", streamer), ("player", player), ("car", Object.FindAnyObjectByType<CarController>()), ("wallet", wallet));

            CanvasGroup hud = MakeHud(streamer, player, bus, yber, wallet, city.hubs.Length, arrow, busIcon, pin);
            MakePicker(streamer, bus, wallet, hud, city.hubs.Length);
            MakeTouch(streamer, player, yber, circle);
            MakeSettings(hud.transform, player, gearIcon);
            var preset = game.AddComponent<GraphicsPreset>();
            Set(preset, ("streamer", streamer), ("scenery", Object.FindAnyObjectByType<SceneryDrawer>()));
            foreach (CanvasScaler scaler in Object.FindObjectsByType<CanvasScaler>())
                if (scaler.name != "Spawn picker") FitNarrow(scaler);
            foreach (string bigger in new[] { "HUD", "Screen", "Place names", "Bus menu", "Settings menu", "Touch controls" }) ForFingers(GameObject.Find(bigger));

            var jump = Object.FindAnyObjectByType<JumpMenu>();
            GameObject hint = jump.transform.Find("Jump hint").gameObject;
            hint.GetComponent<Text>().text = "T  Jump around the map (Admin)";
            EditorUtility.SetDirty(hint.GetComponent<Text>());
            Set(jump, ("hint", hint));
            GameObject useHint = GameObject.Find("Hint");
            if (useHint.GetComponent<RaiseWhenNarrow>() == null) useHint.AddComponent<RaiseWhenNarrow>();
            // Below the Yber button, which reaches the middle in a narrow window.
            var mouseHint = GameObject.Find("Mouse hint").GetComponent<RectTransform>();
            mouseHint.anchoredPosition = new Vector2(0f, -72f);
            EditorUtility.SetDirty(mouseHint);

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
            Debug.Log($"[Screens] Menus and minimap built, {city.hubs.Length} neighborhoods");
        }

        // ---- The three screens ----

        static CanvasGroup MakeHud(ChunkStreamer streamer, GetInAndOut player, BusStops bus, YberJobs yber, Wallet wallet, int hubs, Sprite arrow, Sprite busIcon, Sprite pinIcon)
        {
            Transform screen = Screen("HUD", 4, true);
            var group = screen.gameObject.AddComponent<CanvasGroup>();
            group.interactable = group.blocksRaycasts = false;

            RectTransform purse = Box(screen, "Cash", new(1f, 1f), new(-22f, -18f), new(132f, 46f), new Color(Dark.r, Dark.g, Dark.b, 0.78f));
            Text cash = Words(purse, "Amount", "$100", 28, Cash, TextAnchor.MiddleCenter, FontStyle.Bold);
            Fill(cash.rectTransform, 0f);
            Text change = Words(purse, "Change", "", 22, Color.white, TextAnchor.MiddleRight, FontStyle.Bold);
            Put(change.rectTransform, new(1f, 0f), new(1f, 1f), new(-8f, -4f), new(132f, 30f));
            Shade(change);
            Set(purse.gameObject.AddComponent<CashHud>(), ("wallet", wallet), ("cash", cash), ("change", change));

            MakeYber(screen, yber);

            RectTransform frame = Box(screen, "Minimap", Vector2.zero, new(22f, 22f), new(268f, 188f), new Color(0.02f, 0.03f, 0.045f, 0.92f));
            // A canvas of its own: when the map turns, only the map is worked out again and not every text.
            var window = new GameObject("Window", typeof(RectTransform), typeof(Canvas), typeof(RectMask2D)).GetComponent<RectTransform>();
            window.SetParent(frame, false);
            Fill(window, 5f);
            Image ground = Picture(window, "Ground", null, new Color(0.115f, 0.15f, 0.14f));
            Fill(ground.rectTransform, 0f);
            var map = new GameObject("Roads", typeof(RectTransform), typeof(CanvasRenderer), typeof(MapDrawing)).GetComponent<MapDrawing>();
            map.transform.SetParent(window, false);
            map.raycastTarget = false;
            RectTransform[] stops = Enumerable.Range(1, hubs).Select(i =>
            {
                Image icon = Picture(window, "Stop " + i, busIcon, Color.white);
                icon.rectTransform.sizeDelta = Vector2.one * 23f;
                return icon.rectTransform;
            }).ToArray();
            Image pin = Picture(window, "Yber pin", pinIcon, Color.white);
            pin.rectTransform.sizeDelta = Vector2.one * 30f;
            pin.gameObject.SetActive(false);
            Image me = Picture(window, "Arrow", arrow, Color.white);
            me.rectTransform.sizeDelta = Vector2.one * 25f;
            Image north = Picture(window, "North", round, new Color(0.02f, 0.03f, 0.045f, 0.9f));
            north.type = Image.Type.Sliced;
            north.rectTransform.sizeDelta = Vector2.one * 20f;
            Fill(Words(north.transform, "N", "N", 14, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold).rectTransform, 0f);

            var minimap = frame.gameObject.AddComponent<Minimap>();
            Set(minimap, ("streamer", streamer), ("player", player), ("bus", bus), ("yber", yber), ("pin", pin), ("eye", Camera.main.transform), ("window", window), ("arrow", me.rectTransform), ("north", north.rectTransform), ("map", map));
            SetList(minimap, "stops", stops);
            return group;
        }

        // The duty button beside the cash, and the card under them.
        static void MakeYber(Transform screen, YberJobs jobs)
        {
            Button duty = MakeButton(screen, "Yber duty", Vector2.one, new(-164f, -18f), new(192f, 46f));
            Text dutyWords = Words(duty.transform, "Words", "Y  Yber: Off Duty", 19, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            Fill(dutyWords.rectTransform, 0f);

            const float wide = 336f;
            RectTransform card = Box(screen, "Yber card", Vector2.one, new(-22f, -104f), new(wide, 184f), new Color(Dark.r, Dark.g, Dark.b, 0.86f));
            Text title = Line("Title", -12f, 21, Gold, FontStyle.Bold), first = Line("First", -44f, 19, Color.white, FontStyle.Normal), second = Line("Second", -70f, 19, Color.white, FontStyle.Normal), third = Line("Third", -98f, 18, Cash, FontStyle.Normal);
            Button accept = MakeButton(card, "Accept", Vector2.zero, new(16f, 14f), new(146f, 38f)), refuse = MakeButton(card, "Refuse", new(1f, 0f), new(-16f, 14f), new(146f, 38f));
            accept.image.color = new Color(0.1f, 0.45f, 0.27f);
            Fill(Words(accept.transform, "Words", "F  Accept", 18, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold).rectTransform, 0f);
            Text refuseWords = Words(refuse.transform, "Words", "N  Decline", 18, Color.white, TextAnchor.MiddleCenter, FontStyle.Normal);
            Fill(refuseWords.rectTransform, 0f);

            var hud = duty.gameObject.AddComponent<YberHud>();
            Set(hud, ("jobs", jobs), ("duty", duty), ("accept", accept), ("refuse", refuse), ("dutyWords", dutyWords), ("refuseWords", refuseWords), ("title", title), ("first", first), ("second", second), ("third", third), ("card", card.gameObject));
            card.gameObject.SetActive(false);

            Text Line(string name, float top, int size, Color colour, FontStyle style)
            {
                Text t = Words(card, name, "", size, colour, TextAnchor.MiddleLeft, style);
                Put(t.rectTransform, new(0f, 1f), new(0f, 1f), new(16f, top), new(wide - 32f, 26f));
                t.horizontalOverflow = HorizontalWrapMode.Wrap;
                t.resizeTextForBestFit = true; // a long neighborhood name gets a little smaller
                (t.resizeTextMinSize, t.resizeTextMaxSize) = (12, size);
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

        static void MakePicker(ChunkStreamer streamer, BusStops bus, Wallet wallet, CanvasGroup hud, int hubs)
        {
            Transform screen = Screen("Spawn picker", 15, true);
            Image back = Picture(screen, "Panel", null, new Color(Dark.r, Dark.g, Dark.b, 0.84f));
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
                Text name = Words(card.transform, "Name", "", 24, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
                Put(name.rectTransform, new(0f, 1f), new(0f, 1f), new(20f, -20f), new(wide - 36f, 34f));
                Text about = Words(card.transform, "About", "", 17, Soft, TextAnchor.MiddleLeft, FontStyle.Normal);
                Put(about.rectTransform, new(0f, 1f), new(0f, 1f), new(20f, -58f), new(wide - 36f, 28f));
                Text key = Words(card.transform, "Key", "", 15, new Color(1f, 1f, 1f, 0.45f), TextAnchor.UpperRight, FontStyle.Normal);
                Put(key.rectTransform, new(1f, 1f), new(1f, 1f), new(-12f, -8f), new(30f, 22f));
                return card;
            }).ToArray();

            Text start = Bottom(Words(panel, "Start", "You start with $100 and your old beater car. Drive for Yber (Y) to earn more, or take the Ypsi Bus for $5.", 18, Soft, TextAnchor.MiddleCenter, FontStyle.Normal));
            Text credits = Bottom( Words(panel, "Credits", "Map data: SEMCOG, \u00A9 OpenStreetMap contributors (ODbL), U.S. Geological Survey", 14, new Color(1f, 1f, 1f, 0.6f), TextAnchor.MiddleCenter, FontStyle.Normal));
            var layout = back.gameObject.AddComponent<PickerLayout>();
            Set(layout, ("content", panel), ("start", start.rectTransform), ("credits", credits.rectTransform));
            SetList(layout, "cards", cards.Select(c => (Object)c.GetComponent<RectTransform>()).ToArray());

            var picker = screen.gameObject.AddComponent<SpawnPicker>();
            Set(picker, ("streamer", streamer), ("bus", bus), ("wallet", wallet), ("start", start), ("hud", hud), ("panel", back.gameObject));
            SetList(picker, "buttons", cards);
            back.gameObject.SetActive(false);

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
            Text name = Words(panel, "Name", "Ypsi Bus Routes", 28, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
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
        static void MakeSettings(Transform hud, GetInAndOut player, Sprite gearIcon)
        {
            Button gear = MakeButton(hud, "Gear", Vector2.one, new(-366f, -18f), new(46f, 46f));
            Image picture = Picture(gear.transform, "Icon", gearIcon, Color.white);
            Fill(picture.rectTransform, 9f);

            Transform screen = Screen("Settings menu", 14, true);
            Image shade = Picture(screen, "Panel", null, new Color(0f, 0f, 0f, 0.45f));
            shade.raycastTarget = true;
            Fill(shade.rectTransform, 0f);
            const float wide = 560f, high = 392f, side = 24f, inside = wide - 2f * side;
            RectTransform box = Box(shade.transform, "Box", new(0.5f, 0.5f), Vector2.zero, new(wide, high), Dark);
            Row(box, "Title", "Settings", 30, Color.white, -16f, 40f, FontStyle.Bold);
            Heading("Graphics", -64f);

            const float gap = 10f, card = (inside - 2f * gap) / 3f;
            Button[] buttons = new[] { ("Performance", "Fastest, for phones"), ("Balanced", "Good looks and speed"), ("High", "Best, for strong computers") }.Select((p, i) =>
            {
                Button b = MakeButton(box, p.Item1, new(0f, 1f), new(side + i * (card + gap), -92f), new(card, 84f));
                Row(b.transform, "Name", p.Item1, 20, Color.white, -14f, 28f, FontStyle.Bold);
                Text about = Words(b.transform, "About", p.Item2, 13, Soft, TextAnchor.MiddleCenter, FontStyle.Normal);
                Put(about.rectTransform, new(0.5f, 0f), new(0.5f, 0f), new(0f, 8f), new(card - 12f, 34f));
                about.horizontalOverflow = HorizontalWrapMode.Wrap;
                return b;
            }).ToArray();

            Heading("Controls", -192f);
            Button touch = MakeButton(box, "Show touch controls", new(0f, 1f), new(side, -220f), new(inside, 50f));
            Text name = Words(touch.transform, "Name", "Show Touch Controls", 19, Color.white, TextAnchor.MiddleLeft, FontStyle.Normal);
            Put(name.rectTransform, new(0f, 0.5f), new(0f, 0.5f), new(18f, 0f), new(300f, 40f));
            Text state = Words(touch.transform, "State", "Off", 19, Color.white, TextAnchor.MiddleRight, FontStyle.Bold);
            Put(state.rectTransform, new(1f, 0.5f), new(1f, 0.5f), new(-18f, 0f), new(100f, 40f));

            const float half = (inside - gap) / 2f;
            Button startOver = MakeButton(box, "Start over", Vector2.zero, new(side, 24f), new(half, 50f));
            Fill(Words(startOver.transform, "Words", "Put my car back", 19, Color.white, TextAnchor.MiddleCenter, FontStyle.Normal).rectTransform, 0f);
            Button close = MakeButton(box, "Close", new(1f, 0f), new(-side, 24f), new(half, 50f));
            Fill(Words(close.transform, "Words", "Back to the game", 19, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold).rectTransform, 0f);

            var menu = screen.gameObject.AddComponent<SettingsMenu>();
            Set(menu, ("panel", shade.gameObject), ("gear", gear), ("close", close), ("startOver", startOver), ("touchWords", state), ("mouseLook", Object.FindAnyObjectByType<MouseLook>()), ("player", player));
            SetList(menu, "buttons", buttons.Append(touch).ToArray());
            shade.gameObject.SetActive(false);

            void Heading(string words, float top) =>
                Put(Words(box, words, words, 17, Gold, TextAnchor.MiddleLeft, FontStyle.Normal).rectTransform, new(0f, 1f), new(0f, 1f), new(side, top), new(inside, 24f));
        }

        // Under the other screens, so their buttons go first.
        static void MakeTouch(ChunkStreamer streamer, GetInAndOut player, YberJobs yber, Sprite circle)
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
            const float ring = 128f, knob = 58f;
            Image back = Picture(all, "Stick", circle, new Color(Dark.r, Dark.g, Dark.b, 0.42f));
            Put(back.rectTransform, Vector2.zero, Vector2.zero, new(22f, 144f), Vector2.one * ring);
            Image handle = Picture(back.transform, "Handle", null, Color.clear);
            handle.raycastTarget = true;
            handle.rectTransform.sizeDelta = Vector2.one * ring;
            Picture(handle.transform, "Knob", circle, new Color(1f, 1f, 1f, 0.55f)).rectTransform.sizeDelta = Vector2.one * knob;
            var stick = handle.gameObject.AddComponent<OnScreenStick>();
            stick.controlPath = Controls.TouchStick;
            stick.behaviour = OnScreenStick.Behaviour.ExactPositionWithStaticOrigin;
            stick.movementRange = (ring - knob) / 2f + 10f;

            OnScreenButton gas = Press(pedals, "Gas", round, new(-24f, 78f), new(100f, 128f), Controls.TouchGas, new Color(0.1f, 0.45f, 0.27f, 0.55f), out _);
            OnScreenButton brake = Press(pedals, "Brake", round, new(-134f, 78f), new(100f, 100f), Controls.TouchBrake, new Color(0.55f, 0.15f, 0.13f, 0.55f), out Text brakeWord);
            brakeWord.text = "Brake\nReverse";
            Color dark = new(Dark.r, Dark.g, Dark.b, 0.55f);
            OnScreenButton use = Press(all, "E", circle, new(-28f, 220f), Vector2.one * 84f, Controls.TouchUse, dark, out Text useWord);
            OnScreenButton duty = Press(all, "Y", circle, new(-126f, 220f), Vector2.one * 84f, Controls.TouchYber, dark, out Text dutyWord);
            WithLetter(useWord, "E");
            WithLetter(dutyWord, "Y");
            dutyWord.text = "Yber";

            var touch = screen.gameObject.AddComponent<TouchControls>();
            Set(touch, ("streamer", streamer), ("player", player), ("yber", yber), ("all", all.gameObject), ("pedals", pedals.gameObject), ("stick", stick), ("gas", gas), ("brake", brake), ("use", use), ("duty", duty), ("look", look), ("useWord", useWord));
            all.gameObject.SetActive(false);

            static RectTransform Group(Transform parent, string name)
            {
                var group = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
                group.SetParent(parent, false);
                Fill(group, 0f);
                return group;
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

            static void WithLetter(Text word, string letter)
            {
                word.fontSize = 15;
                word.rectTransform.offsetMax = new Vector2(0f, -36f);
                Text big = Words(word.transform.parent, "Letter", letter, 28, new Color(1f, 1f, 1f, 0.95f), TextAnchor.MiddleCenter, FontStyle.Bold);
                Fill(big.rectTransform, 0f);
                big.rectTransform.offsetMin = new Vector2(0f, 22f);
            }
        }

        // Bigger with touch controls. The Yber card and the minimap make room for the thumbs.
        static void ForFingers(GameObject screen)
        {
            if (!screen.TryGetComponent(out TouchLayout layout)) layout = screen.AddComponent<TouchLayout>();
            if (screen.name != "HUD") return;
            var spots = new (string what, Vector2 corner, Vector2 at, Vector2 size, float scale)[]
            {
                ("Minimap", Vector2.zero, new(14f, 14f), new(268f, 188f), 0.63f),
                ("Yber card", Vector2.up, new(14f, -10f), new(336f, 182f), 1f),
                ("Yber card/Accept", Vector2.zero, new(12f, 8f), new(152f, 46f), 1f),
                ("Yber card/Refuse", Vector2.right, new(-12f, 8f), new(152f, 46f), 1f),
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
