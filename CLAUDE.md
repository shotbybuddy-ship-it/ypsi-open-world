# Lil Ypsi: project cheat sheet

This repo holds **two games**. Know which one you are working on.

| | Where | Status |
|---|---|---|
| **Ypsi Open World** (three.js web game) | `index.html`, `src/`, `data/`, `assets/` at the repo root | **LIVE** on GitHub Pages, from the `main` branch. Do not change it. |
| **Lil Ypsi** (Unity WebGL game) | `lil-ypsi-unity/` | New. All new work goes here. |

## The plan
Lil Ypsi is a browser-based, FiveM-style open world of Ypsilanti, Michigan, built in Unity WebGL. Later it grows into separate city servers (Lil Detroit, Lil Lansing), so keep city data apart from game code.

- [x] **Step 1:** Unity project, folders, and a drivable test scene
- [x] **Step 2:** real Ypsilanti roads (flat) and a tested browser build
- [x] **Step 3:** all 1,556 real buildings
- [x] **Step 4:** Water Tower and Signal Tower, hills, the Huron River, road bridges, and walking
- [x] **Step 5:** mouse look, real sidewalks and crosswalks, and made-up building fronts and roofs
- [x] **Step 6:** new look (muted fronts, turf and asphalt, sedan with brake lights, trees, streetlights, softer daylight) and the first two diners
- [x] **Step 7:** the whole City of Ypsilanti and Ypsilanti Charter Township (plus the MacArthur Blvd corner of Superior Township), loaded in small chunks, and the T jump menu
- [x] **Step 8:** final map pass (Willow Run Airport, Carpenter & Washtenaw, smooth ramps, Roy's at its real address, street and area names on screen). **The map is now FROZEN**, see below
- [x] **Phase 2, part 1 (December 31, 2026):** neighborhood picker, corner minimap, cash, Ypsi Bus, and the T menu for admins only
- [x] **Phase 2B (December 31, 2026):** Yber rides with AI passengers, cash saved between visits, and a picker and web page that fit any window
- [x] **Phase 2C (December 31, 2026):** Settings menu with graphics presets, touch controls for phones, and menus that fit a phone on its side
- [x] **Phase 2D (December 31, 2026):** full city map, GPS on real roads with turn hints, Yber ride loop made strict, touch driving rebuilt, Jump button
- [x] **Crime and police (December 31, 2026; the owner also calls this one "Phase 2C"):** house robberies, hot goods and fences, wanted stars, computer-driven YPD cars, the YPD yard on S Huron St, bail, breakout and the ankle monitor
- [x] **Visual Glow-Up Pass 1 (December 31, 2026):** 24-hour day and night, gritty materials, new cars and trees, film colours per preset, and sound with its own settings
- [x] **Real Asset Upgrade and YPD fix (December 31, 2026):** free (CC0) car models, photo textures and recorded sounds, cruisers that stay on the road, and chases that get harder per star
- [x] **Driving overhaul and breakout balance (December 31, 2026):** quick launch, tight steering, strong brakes, instant reverse, a real handbrake slide, and a head start for a jailbreak
- [x] **Ypsi World & Economy Pass (December 31, 2026):** the "Lil-" names, the Lil-YATA Transit Center, five Lil-Fill gas stations with fuel, gas cans and roadside help, and three diners with energy and sprint boosts
- [x] **Milestone 1, Phase 3A (December 31, 2026):** rigged male and female characters with a Character Creator, multiplayer over WebSockets with chat, and the Admin menu behind a PIN
- [x] **Milestone 1, character update (January 1, 2027):** Mixamo people instead of bodies sculpted in code, a wardrobe with fitted caps, skullies, shades, chains and bags, a driver who really sits in the car, and a phone chat button that covers nothing
- [x] **Milestone 2, part 1 (January 1, 2027):** every house robbery is reported, cruisers that free themselves, and Mixamo officers who step out, run after the player and make the arrest
- [x] **Milestone 2, part 2 (January 1, 2027):** street combat: HP and knock-outs, a three-punch combo, a pistol, officers and SWAT who shoot back, all of it shared over multiplayer
- [x] **Milestone 2, Pass 2 (January 1, 2027):** two clothing shops with an owned wardrobe, and diners where food gives HP back on a bench
- [x] **Milestone 2, robbery interiors (January 1, 2027):** three made-up houses to walk through, loot to grab, an alarm that sends the YPD to the porch, all of it shared over multiplayer, faster cruisers and a punchier siren
- [x] **Milestone 2, Hood Red Zones (January 1, 2027):** three zones with signs, a crew that watches a stash, money that only counts once you are out, all of it shared over multiplayer. **Milestone 2 is done**
- [x] **Creator & Visual Glow-Up Pass (January 1, 2027):** Drone Cam, Clean Feed and film light for recording, a camera with weight, and a better finish for every preset. See "Filming" and "Finish of each preset"
- [ ] **Next: Milestone 3A (Civ Jobs)**, see the locked milestones right below

## MILESTONES: LOCKED (from the owner, December 31, 2026)
Three big passes, in this order. They win over the order of the older roadmap further down.
1. **Milestone 1: Characters + Multiplayer + Admin Menu.** Done.
2. **Milestone 2** (done): **On-Foot YPD + Walkable Robbery Interiors + Melee/Guns + Hood Red Zones.**
3. **Milestone 3: Map v2 Hills & Civ Jobs.**

## Build & Quota Discipline (permanent, from the owner, December 31, 2026)
Follow this strictly on every pass. It wins over any older advice in this file about testing or building.
1. **Compile WebGL only ONCE, at the very end,** after the code is done and the tests pass. Never in the middle of a task.
2. **Never run old-code against new-code benchmark loops, or rounds of bot tuning.** Run targeted tests for the new code, fix real bugs, then run the full test suite ONCE.
3. **Shipping a clean, working build a human can play comes first.** Do not chase old test flakes that have nothing to do with the task: name them in the report and move on.

## MAP BOUNDARIES: FROZEN (December 31, 2026)
The owner locked the map's edges after Step 8. **Do not extend, shrink or move them, and do not download a new area,** unless the owner asks for it in so many words.
- It covers all of the City of Ypsilanti and Ypsilanti Charter Township, plus three boxes in `ChunkSlicer`: `MacArthur` (Superior Township corner), `Carpenter` (Washtenaw Ave to Carpenter Rd and US-23, in Pittsfield Township) and `Airfield.Area` (Willow Run Airport, in Van Buren Township; Belleville is left out on purpose). Around all of it lies one ring of extra chunks.
- That is **1,437 chunks**: x -22 to 29, y -28 to 11, 300 m each.
- Still fine: fixing mistakes inside the edges, and landmarks inside the edges. Slice again only for those.

## ART DIRECTION: LOCKED (December 31, 2026)
**"San Andreas Urban Grit x GTA 6 Lighting":** the raw street grit of GTA San Andreas with the modern light and materials of GTA 6. A real, worn Midwest city. **Not** bright, tropical or pastel, and never the plain toy-block look.
- Every visit starts at **4:30 PM, late afternoon, overcast**.
- New things use the shader `LilYpsi/City`, with worn pictures and relief. No flat bright colours.
- No real car make, badge or logo. The two cars are generic CC0 models with our own paint and YPD lettering.
- Outside assets must be CC0 or public domain, **or Adobe Mixamo** (royalty-free characters and animations, allowed by the owner for personal and commercial game builds). All go in `lil-ypsi-unity/ASSET_CREDITS.md`. Do not turn Mixamo files down, and do not go back to Quaternius or to people sculpted in code.
- Mixamo is **not** CC0: the characters may be used inside the game, but the files must not be passed on by themselves (such as in a public download).

## Roadmap (locked in by the owner)
The numbers are the owner's phases. "Phase 2" means item 2.

**1. Starter spawn.** Done: the player picks one of nine neighborhoods. See "Neighborhoods, bus and cash" below.

**2. Core controls and quality**
- Unity New Input System for all of it: keyboard and mouse, USB and Bluetooth controllers, and touch on phones. *Keyboard, mouse and touch are done. The owner plays it on a real phone too. Controller buttons are connected but not tried with a real controller yet.*
- Graphics Quality Presets: Performance, Balanced, High. *Done, see "Settings, graphics and touch" below.*
- **Locked design rules for Phase 2 (December 31, 2026), all four built. Keep them this way:**
  - **Corner GPS minimap** on screen while playing. A tap on it, or M, opens the full map.
  - **Starter Neighborhood Picker on load:** the first thing a player sees once the map has loaded.
  - **The quick-jump menu (F8, it was T) is for Admin/Dev mode only.** Normal players must not be able to open it.
  - **Lil-YATA Bus Stops:** paid fast travel between neighborhoods, alongside Lil-Yber (Phase 3). This is how normal players get around quickly. $5 a ride, $100 starting cash.

**3. Solo-first RP loop.** Everything works alone first, then with real players.
- "Lil-Yber" rideshare/taxi job: AI passengers when solo, real players later. *The solo part is done, see "Yber" below. Real players plug in through `IRideSource`.*
- House robberies with dynamic AI police. When human cops clock in, real player cops take over from the AI. *The solo part is done, see "Crime and police" below. Real officers plug in through `IPoliceUnit`.*
- Jail system: holding cell, countdown timer, bail. *Done, with a breakout and an ankle monitor.*

**4. Multiplayer.** *The core is done with our own WebSocket relay, not Photon, see "Multiplayer" below.*
- FiveM-style admin system with tiers: Owner, Admin, Mod, Helper. *Done: one staff PIN, teleport, goto, bring, kick, announcements, clock, cash, stars, jail.* Still open: noclip, spectate, ban, admin-jail, tiers.
- WebRTC proximity voice, later.

**5. Street life and night**
- **Locked design rules for Phase 5 (December 31, 2026):**
  - Street signs, stop signs and traffic lights.
  - Working streetlights, together with day/night and car headlights.
  - **GTA-style breakaway physics on poles and signs:** a hit at speed knocks them down.
  - Poles and signs stay **static until they are hit at speed**, to keep WebGL frame rates high. No moving parts or rigid bodies before that.
  - **Large trees stay solid.** They never break or fall.

**Still open, when the owner asks:** the remaining landmarks in `lil-ypsi-unity/LANDMARKS.md`, one at a time. **Not planned yet:** the railroad, more cities (Lil Detroit, Lil Lansing).

*Our own note, from rule 6: jobs and robberies never name a real address, resident or business. House insides and owners are made up.*

## Master Roadmap & FiveM RP Design Notes (from the owner, December 31, 2026)
Ideas for later. **Built so far: the names, gas, and food at the three diners (see "Gas, food and the Lil- names").** The rest one at a time, when the owner asks. The frozen map stays frozen.

### Names: the "Lil-" brand
Parody names, so nothing carries a real company's name or logo. Own lettering, own colours, never a copied logo.

| In the game | For |
|---|---|
| **Lil-Yber** | the rideshare job |
| **Lil-YATA** | the city bus, and the Lil-YATA Transit Center |
| **Lil-Bomber** | the breakfast place |
| **Lil-Squeeze** | the squeeze-in burger place (it was Roy's Squeeze Inn) |
| **Lil-Bill's** | the drive-in, "cash only" |
| **Lil-Fill** | the gas stations |
| **Lil-Drip**, **Lil-Threads** | the clothing shops, made-up names |

- **On screen, on signs, on the map and in messages: always the Lil- name.** `YpsiBrandTests` looks through every text for an old one.
- **In the code and in saved data the old names stay** (`YberJobs`, `BusStops`, "Yber pin", "Roys Squeeze Inn", "Place The Yber Stops", the keys of saved cash and settings). Renaming a saved key would take away what players have.

### Gas: five Lil-Fill stations
- Done: one in every corner of town and one in the middle. See "Gas, food and the Lil- names".

### Real places and honest work
- **220 Pearl St Transit Center:** the bus driver job starts here. *The place is built, the job is not.*
- **Lil-Bill's, Lil-Squeeze, Lil-Bomber:** food jobs and deliveries. *You can eat there now, the jobs are not built.*
- **Depot Town and the Auto Heritage Museum:** the car dealership.
- **Ypsi Food Co-op**, **Frog Island and Riverside Park** (events, meeting up), **Willow Run Airport** (cargo work).
- Rule 6 still holds: landmarks may be named because the owner asked, but never show a real person, and never let a crime happen at a named real business.

### Later FiveM phases
1. **Character creator:** male and female, with faces, hair and clothes. *Done in Milestone 1: whole characters to choose from, with colourways and accessories.*
2. **House robberies you walk through:** *Done. The owner wants players in the same house to see each other, so a house is the same room for everybody in it.*
3. **Fighting:** fists and melee first, firearms after that. *Done: fists and a pistol, see "Combat".*
4. **On-Foot YPD Arrests:** uniformed officers leave the cruiser, chase on foot and make the arrest. *Done. Putting on the cuffs has no animation of its own yet.*
5. **Hood Red Zones:** Sycamore Meadows, parts of the South Side, parts of West Willow. Higher risk, higher pay. These are real neighborhoods with real people: the danger is made up for the game, the edges are ours, and screens never claim anything about the real place. Done, see "Hood Red Zones" under the Unity project.

## Strict rules
1. **Build one system at a time.** Finish it and test it before starting the next.
2. **Never break working features.** Test the way "Build & Quota Discipline" says: targeted tests for new code, then the full suite once.
3. **Never edit or delete the live web game** (`index.html`, `src/`, `data/`, `assets/`). Unity may read or copy `data/`, never write to it.
4. **Explain in simple terms.** The owner is not a coder: plain English, exact things to click, and do the work for them where possible.
5. Do not push to or merge into `main` without asking. That is what publishes the live site.
6. Streets, building outlines, the river and the railroad are real. Shop names, building fronts, people and traffic are made up. Never imply anything about a real address. **Exception:** landmarks the owner asked for by name (see `LANDMARKS.md`) may show their real name, in our own plain lettering and never a copied logo. Businesses get a Lil- name, see above.

## Unity project (`lil-ypsi-unity/`)
- **Unity 6.7 LTS, version 6000.7.1f1**, Universal 3D (URP 17.7), new Input System only. Open it with this exact version.
- Editor: `C:\Program Files\Unity\Hub\Editor\6000.7.1f1\Editor\Unity.exe`

```
lil-ypsi-unity/Assets/
  Settings/              URP quality settings, one file per graphics preset (Balanced is "Mobile_RPAsset")
  Audio/Real/            recorded sounds (CC0), see ASSET_CREDITS.md
  Models/Vehicles/       the two car models (CC0)
  Models/Characters/, Materials/Characters/   Mixamo people, animations and pictures. NOT in Git, only on the owner's computer
  Textures/Real/         photos of asphalt, concrete and brick (CC0). Only the painting scripts read them, they are not in the game itself
  _Project/              everything we make
    Scripts/Core/        Controls (every button), Permissions (who is an admin), Wallet (cash) and WalletStore (where it is saved), GameSettings (preset, touch on/off, steering style and sensitivity) and SettingsStore, TouchDevice (is this a phone?)
    Scripts/MapData/     CityRoads, CityBuildings and CityWalks (one city's data), mesh builders (PavementMeshBuilder is for airport concrete), RoofPlan, FrontTiles, SceneryDrawer, AdaptiveGrid (ground), CityMap (the whole city as one small flat map)
    Scripts/Wayfinding/  RoadGraph (finds the way, A*), Route (the line and its turns), Gps (where to go now, new route after a wrong turn)
    Scripts/People/      WalkingPerson (walk, run, jump), CharacterProfile and MyCharacter (who somebody is, and saving it), Wardrobe (everything to wear, and Closet: what somebody owns), FitRig (one character with its hat, chain and bag), GearSet (the accessories), PersonBody (animation and sitting), Studio (films it for the creator)
    Scripts/Net/         PlayerState and Messages (what is sent), PlayerTrack (smooth motion), RemotePolice (the cruisers and officers after another player), RelayClient (the session, no 3D), Lines (the connection), Multiplayer (brings it into the game), RemotePlayer, RemoteCar
    Scripts/Admin/       AdminAccess (the PIN), AdminActions (everything the staff menu does)
    Scripts/Creator/     DroneCam and CleanFeed: for filming, staff only
    Scripts/Vehicles/    CarController: springs, engine, brakes, grip, handbrake slide. CarLights: brake lights. TouchSteering: gentle steering for thumbs
    Scripts/Player/      PlayerCarInput, PlayerWalkInput, GetInAndOut (E key and hint, and what else E can do nearby), FollowCamera (stays out of walls, has some weight), MouseLook
    Scripts/Streaming/   MapChunk (one map square and its file format), MapManifest, ChunkBuilder (makes one square), ChunkStreamer (loads and unloads), GraphicsPreset (uses the chosen preset)
    Scripts/Jobs/        Lil-Yber: YberShift (the rules), IRideSource and AiRides (who wants a ride), RideRates (pay), YberJobs (keys, beacon, wallet), Passenger
    Scripts/Crime/       Burglaries, WantedLevel, JailSentence (the rules, no 3D), CrimeManager, HouseVisits (in and out of a house) and HouseInside (one set of rooms), WantedManager, JailManager, PoliceDispatch (the radio), PoliceCar and PoliceDriver, PoliceOfficer (on foot), PoliceLights (light bar and siren), CopState and RemoteCruiser (the police of other players), LawInterfaces (for multiplayer), CrimeStore (saving), CrimeSpots
    Scripts/Combat/      Health, MeleeCombo, Pistol, Hits and Targets (the rules, no 3D), PlayerHealth, PlayerCombat, CombatEffects (flashes, tracers, sounds)
    Scripts/Zones/       ZoneRules and RedZones (the rules and the edges, no 3D), RedZoneManager (money, crate, who moves the crew), Rival (one of a crew), CrewState (the short text about them)
    Scripts/Town/        FuelTank, PumpMeter, Energy and Dish (the rules, no 3D), Supplies (gas, cans and energy, and saving them), FuelManager, DinerManager, ClothingShops
    Scripts/World/       DayNight (sky, sun, moon), CityLight, NightLamp and NightLights (lamps, headlights, police lights), LookOfPreset (the finish of each preset)
    Scripts/Sound/       SoundBank (all sounds), RealSounds (the list of recordings), GameSounds, CarSounds, Loudness (follows the sliders), WebSound (wakes the browser's sound)
    Scripts/Travel/      BusStops: Lil-YATA and moving the player between neighborhoods
    Scripts/UI/          CharacterCreator, AdminMenu, ChatBox, TypeField (a line to type in), SpawnPicker, BusMenu, SettingsMenu (all are a MenuPanel), PickerLayout, BusLayout, TouchControls, TouchLayout, SteerPads, LookPad, CashHud, YberHud, Minimap and MapDrawing, FullMap with CityDrawing and MapTouch, RouteLine, TurnBanner, GaugeHud (gas and energy), DinerMenu, PlaceMarks (gas and food on the minimap), ZoneHud and ZoneShape (red zones), JumpMenu (T key, admins), PlaceNames (street and area name, bottom right, on an upright phone under the clock), ToastPlace (short messages on a phone)
    Plugins/WebGL/       Filming: keeps the browser's own Ctrl keys quiet while the drone flies. MouseCatch: asks the browser whether the game has the mouse, and hides Unity's popup when it says no. GameMemory: how much memory the browser gave us. TouchDevice: is it mainly used with a finger. Relay: the browser's WebSocket. TypeBox: a text field of the page, so phones show their keyboard
    Prefabs/             TestCar, RemoteCar (its looks only), Person, and YpsiLandmarks, YpsiDiners, YpsiBusStops, YpsiTown (made by the importers)
    Data/Ypsi/           the middle of the map as plain data (the tests compare the game with it), landmark meshes. One folder per city.
    Materials/           pictures painted by scripts (fronts, grass, asphalt, landmark surfaces), sky, plain colours
    Scenes/              YpsiStreets (real roads, opens first), TestDrive (practice)
    Editor/              the "Lil Ypsi" menu: map importers, web build
    Tests/PlayMode/      automatic drive tests
  WebGLTemplates/LilYpsi/ the web page around the game. The game fills the window
  StreamingAssets/Chunks/ the sliced map: 1,437 small files and manifest.json, made by the slicer
lil-ypsi-unity/MapDownloads/  raw map downloads, about 300 MB, not saved in Git
```

- `CarController` never reads the keyboard. Anything can drive it through `SetInput(throttle, steer, brake)`, so AI and network players can use it later. `brake` is the handbrake; gas against the way the car rolls is the foot brake. `WalkingPerson` works the same way.
- Game code is in the `LilYpsi` assembly. Add new package references to `Scripts/LilYpsi.asmdef`.

### The big map
- Two menu items, in this order: **Lil Ypsi > Big Map > 1 Download The Map** (1 to 2 minutes, needs internet; the ground-height server sometimes fails, then run it again) and **2 Slice The Map Into Chunks** (about 2 minutes; a minute longer the first time). Then run **Import Ypsi Landmarks** and **Build The Diners** if the ground changed.
- Never edit `StreamingAssets/Chunks/` or `Data/Ypsi/` by hand. Change the code and slice again.
- **Sources:** the web game's own map in the middle, unchanged (read, never written). Around it: SEMCOG roads, sidewalks, buildings and parks; OpenStreetMap water, bridges and woods (ODbL, must be credited); U.S. Geological Survey ground heights. The credit line is on the loading screen, the neighborhood picker and in the T menu. Keep it there.
- `BigMap` puts it all together, `ChunkSlicer` cuts it up. The edges are frozen, see the top of this file.
- Coordinates are as before: metres, x east, z north, 0,0 at 29 E Cross St.
- Road widths outside the middle use the same rule as `tools/prep_map.py`. Building fronts, roofs, trees and lines are made up there too.

### Chunk streaming
- A chunk is 300 x 300 m. The game loads every chunk within 750 m of the player (about 30) and throws it away past 930 m. Numbers are on the `Map` object in the scene (`ChunkStreamer`).
- Files come through `UnityWebRequest`, so it needs a web server or GitHub Pages. The version in `manifest.json` stops browsers from mixing old and new files.
- Building is cut into small steps, about 4 ms per frame. The car and person are held still until there is ground under them. Behind the loading screen it works faster.
- A test counts meshes after jumping around, to prove memory does not grow. Anything a chunk makes must be destroyed in `ChunkBuilder.Destroy`.
- `FallLimit` (car) and `WaterHeight` (person) follow the water nearby, because Ford Lake and the river are at different heights.
- Everything in a chunk is on layer 8, which the camera stops drawing where the haze is solid. Haze runs from 150 to 560 m. These are the numbers of the Balanced preset; the other two have their own.

### Ground, water and bridges
- `GroundHeights` answers "how high is it here?". The middle is `data/height.png` (hills there are **estimates**). Everywhere else heights are real, bent a little to meet the middle.
- The answer is kept in `MapDownloads/ground.saved` and worked out again when the code or the downloads change.
- The grass dips 0.1 m under roads so it never shows through. Tests check roads for grass, gaps and steps, around every jump spot too.
- Bridges in the middle come from the web game. Others are found where a road follows a real bridge or crosses water. A road that ends on the deck of another one gets its own short deck (`JoinDecks`), and humps under bridges are dug away (`RoomUnderBridges`). The slicer lists leftovers as `[Slice] check:` lines. None are left.
- `Airfield` makes the airport: runways, taxiways and aprons are where OpenStreetMap has them. Taxiway widths and painted lines are made up.
- **Water never lies on a road.** `BigMap.KeepDry` lifts the ground under a road or sidewalk that runs close to water, and a pond beside the old map cannot spread into it (`GroundHeights.UnderWater`). `YpsiClearRoadsTests` checks all asphalt on the whole map.
- The railroad is **not in yet**. Road bridges over it are.

### Roads, sidewalks and buildings
- Road names and positions are real. Widths are estimates, painted lines are made up. Start point: E Cross St in Depot Town, facing east.
- The map draws some sidewalks partly on a road, because widths are estimates. `WalkImporter` moves those aside or leaves them out. A test allows 3 spots of grass poking through on steep riverbanks.
- Building outlines and heights are real; a missing height is estimated from the floors. **Colours, windows, doors, shop fronts and roof shapes are made up**, with no shop names.
- `BuildingMeshBuilder` splits each wall into panels about 3 m wide and one floor high. Each shows one piece of `Materials/BuildingFronts.png` (`FrontTiles` says where). To change the look, edit `Editor/FrontPainter.cs` and run **Paint Building Fronts**.
- `RoofPlan` gives roughly rectangular homes a pitched roof, unless it would hang over a road. `FrontFinder` picks the wall for the front door.
- **Known map problem:** parts of Babbitt St, Driscoll Ct, Ferrier St, Maple St, Ninde St and Prospect Ct run under a building in the public data. A few buildings elsewhere touch the edge of a road.

### Street and area names
- Each road strip in a chunk has a street number and each 50 m square an area number; the names are in `manifest.json`. `ChunkStreamer.NamesAt(spot)` answers for any spot, so jobs and police calls can use it too.
- `AreaNames` (Editor) holds the list. Neighborhood names are real, but **where one ends and the next begins is our guess**: a middle point and a size. Elsewhere it shows the city or township. Change the list, then slice again.

### Neighborhoods, bus and cash
- **Lil Ypsi > Place The Bus Stops** (`BusStopMaker`) finds a clear spot beside a real street in nine neighborhoods. It saves `Data/Ypsi/YpsiHubs.asset` (where the car starts, the stop, the pull-up bay) and builds the `YpsiBusStops` prefab. It **only reads** the map chunks, so the frozen map does not change. Run it again after slicing. The stops and their exact spots are made up, not real transit stops.
- **Lil Ypsi > Build The Menus And Minimap** (`ScreenMaker`) draws the icons and puts the picker, bus menu, settings, touch controls, cash and minimap in the scene. Change the script and run it; do not move those things by hand, they are replaced.
- The picker, the bus and the order in both menus use the same list (`BusStopMaker.Places`).
- `BusStops.Go(hub, onFoot)` moves the player for free, `Ride` takes the fare first. In the car, the car comes along. On foot you get off at the stop and the car waits 26 m down the street.
- `Wallet` is the only thing that changes cash. A first visit starts with $100. Every change is saved at once through `Wallet.Store` (`IWalletStore`). Now that is `LocalWalletStore`: PlayerPrefs, which in a browser is that browser's storage for that address. For multiplayer, write a store that asks the server and set `Wallet.Store` before the scene opens. Saved cash in a browser can be changed by its user, so the server must keep the real number. Tests use `MemoryWalletStore` and never touch real savings.
- To let E do something at a new place, set `GetInAndOut.Nearby`, as `BusStops` does.
- The bus sign poles are not solid, like the streetlights, until breakaway poles in Phase 5. The shelters are.
- The minimap draws the roads and water of the chunks in memory as one flat shape, and again only every 90 m. It has no second camera. Keep it that way. It turns with the camera, zooms out a little at speed, and N shows where north is.

- `PickerLayout` puts the nine cards in 3, 2 or 1 columns, whichever shows them biggest. The other screens get smaller when the window is smaller than about 700 x 720 (836 x 470 with touch controls, see `TouchLayout`). `YpsiPickerSizeTests` checks 11 window sizes. `RaiseWhenNarrow` lifts the E hint over the minimap.

### Map and GPS
- **Lil Ypsi > Make The City Map** (`CityMapMaker`) reads the finished chunks, never changes them, and writes `Data/Ypsi/YpsiCityMap.bytes` (under 200 KB): roads joined at their junctions, water, land and names. **After slicing, run in this order:** Place The Bus Stops, Place The Crime Spots, Place The Gas And Diners, Make The City Map, Place The Yber Stops, Build The Menus And Minimap.
- **`FullMap`** (M, or a tap on the minimap) pauses like Settings: the car is held and goes on with the same speed. Drag, wheel, pinch or the + and - buttons. A tap puts the purple waypoint there, a tap on the pin takes it away. It only draws what can be seen, and draws again only when an edge would show.
- **`Gps`** knows two goals: the one of a job (`SetJob`, `ClearJob`) and the waypoint. The newest gets the route. New jobs, police or missions later: call `SetJob` with a colour, and the route, both maps and the turn banner follow.
- **`RoadGraph`** knows nothing about the scene (use it for police or traffic too). Costs are in metres: wide roads are cheaper, lots dearer, each turn costs a bit, turning around a lot. Highways and ramps are one way, in the direction the data is drawn. Overpasses do not join the freeway below them. A search takes about 2 ms.
- Landmark names on the map are in `CityMapMaker.Landmarks`. Only add places the owner named. The police shield is our own drawing, not a real badge. Gas, diners and the transit center come from `YpsiPlaces.asset`; a tap near one of them snaps to it.
- Tests: `NavigationTests` (a made-up town, no game needed) and `YpsiMapTests`.

### Yber (on screen: Lil-Yber)
- **Steps** (`YberStage`): OffDuty, Searching, OfferPending, EnRouteToPickup, PassengerOnBoard, Completed, and back to Searching. `YberShift.Allowed` lists every step that exists; anything else is an error. **Riders are only looked for while Searching, so there is never a second offer during a ride. Keep it that way**; `YberRulesTests` checks it.
- **How it goes:** Y on duty, a request after a few seconds (20 s to answer, F yes, N no), stop inside the yellow light, the passenger walks over and gets in, everything turns green, stop inside the green light, get paid, 5 s rest, then it searches again. N also cancels a ride. Cancelling pays nothing and costs nothing. Y waits until the ride is over.
- Out of the car during a ride, the ride waits and the card says to get back in.
- **Pay** (`RideRates`): $22 plus $7 per km of road. Tip: up to 10% for a quick ride and 20% for a smooth one. A crash costs a bit of the smooth part, the harder the more, and the passenger says something.
- **Who asks** (`AiRides`): most riders are within half a mile, the first three rides of a shift lean shorter, a long haul is rare.
- `YberShift` holds all the rules and knows nothing about 3D, keys or screens. Change rules there and test them in `YberRulesTests`, which takes no time.
- **Real riders later:** make a class that follows `IRideSource` (Find, Claim, Ended, GaveUp) and set `YberJobs.Shift.Source`. Card, beacon, minimap pin and pay stay the same. Set `drawPassenger` to false, because a real player has a body. The server must work out the pay itself.
- A passenger does not come along on the bus, an admin jump or R (start over): that ends the ride without pay, or the $5 bus would be a shortcut to every fare.
- **Lil Ypsi > Place The Yber Stops** (`YberMaker`) finds five clear curbs per neighborhood and saves `Data/Ypsi/YpsiRideSpots.asset`. It only reads the map. Run it again after slicing, then **Build The Menus And Minimap**. Riders' names and the spots are made up; the card names the neighborhood and the street, never a house number.
- The AI passenger is only a picture that walks: no physics, nothing to hit.

### Gas, food and the Lil- names
- **Lil Ypsi > Place The Gas And Diners** (`TownMaker`) finds free lots beside real streets, builds the `YpsiTown` prefab and saves `Data/Ypsi/YpsiPlaces.asset`. It **only reads** the map chunks. Nothing it builds stands on a road, a tree, a building or another system's spot. **Rebuild Gas, Diners And Screens** runs it together with the map and the menus.
- The wishes were real addresses, the lots are the closest free ground. Middle of each (x east, z north, metres):

| Place | Near | x, z | Full tank |
|---|---|---|---|
| **Lil-Fill** Washtenaw Corridor (northwest) | 2169 Washtenaw Rd | -3135, 277 | $32 |
| **Lil-Fill** Clark Rd (northeast) | 528 E Clark Rd | 606, 1642 | $24 |
| **Lil-Fill** Ecorse & E Michigan (east, southeast) | 1396 Ecorse Rd | 2274, -1258 | $20 |
| **Lil-Fill** S Grove Rd (south) | 2375 S Grove Rd | 3862, -3440 | $28 |
| **Lil-Fill** Downtown (the middle), Pearl St near Huron St | S Huron St & E Michigan Ave | -325, -410 | $36 |
| **Lil-Bill's** | 1292 E Michigan Ave | 1992, -148 | |
| **Lil-Squeeze** | 1315 E Michigan Ave | 2034, -85 | |
| **Lil-Bomber** | 306 E Michigan Ave | 438, -565 | |
| **Lil-YATA Transit Center** | 220 Pearl St | -522, -418 | |

- **Fuel** (`FuelTank`, in percent): rolling along costs 0.02 a second, the gas pedal up to 0.05 more, and up to 0.15 on top of that at top speed. Parked, on foot, in a menu: nothing. So about 15 to 40 minutes of normal driving, or 7 to 8 minutes flat out. Messages at 20% and 10%. At 0% the engine coughs for two seconds, then the car rolls out; brakes and steering keep working. `CarController.EnginePower` does that. Only the player's car needs gas, cruisers do not.
- **Pumps:** stop in a yellow box and hold E. About seven seconds for a whole tank, one dollar at a time, $20 to $36 for a full one. What was paid but not pumped counts the next time (`PumpMeter`).
- **Gas can:** $25 at any Lil-Fill (G, or E at the kiosk on foot), three fit in the trunk, each one is 30%. G pours one in when the tank is at 70% or less.
- **Nobody is ever stranded. Keep it that way:** at 0% without a can, E calls Roadside Fuel: $30 for 40%, or 15% for free without the cash, as often as needed. `YpsiStrandedTests` checks it.
- **Food** (`Dish`): every diner sells the same four sizes under names of its own: $5 for 15 HP, $10 for 30, $18 for 55, $28 for 100. It also gives energy and a faster sprint; the biggest plate lasts longest (4 minutes, +25%). Eating twice keeps the best of both sprints, it does not add up. Order on foot at the window, or from the car in front.
- **Eating** (`DinerManager`): on foot the player sits on the closest free bench seat (`CityPlaces.Diner.seats`, within 7 m) for 4.5 s and the HP comes back in bites; without a free seat they eat standing. In the car, or with stars, it is food to go and works at once. A hit ends the meal, and the rest of the HP still comes. There is **no Mixamo sitting clip**: `PersonBody.Sitting` and `Eating` bend the bones of the Driving clip. Benches are `PersonBody.BenchHigh` high.
- **Clothing shops** (`ClothingShops`, `ClothingShopMenu`): Lil-Drip near Michigan Ave, Downtown (-327, -574) and Lil-Threads near Cross St, Depot Town (81, -24). `TownMaker.BuildShop` hangs a front and signs on an ordinary building; the map is not changed. Only on foot. A tap tries something on, the big button buys it and it is worn at once. Prices are in `Wardrobe`.
- **`SheetLayout`** fits a menu to the window: on an upright phone the sheet gets as wide as the screen and the character moves above it. The creator, the clothing shop and the diner menu use it.
- **Energy** (`Energy`): a minute of sprinting empties it, and then the player only jogs until 20% is back. It never hurts anybody. It is only used on foot.
- **Saved** together by `Supplies` under `LilYpsi.Supplies`, through `Supplies.Store` (`ISuppliesStore`), just like cash. A player from before there was gas starts with a full tank. Tests use `MemorySuppliesStore`.
- `NightLamp` is a lamp that hangs somewhere for good. It counts as a streetlight, so headlights and police lights still go first.
- **The transit center** is a bus stop where you can go anywhere for the same $5, but it is not a place to ride to. Its route board shows the local route numbers (4, 42, 43, 44, 45, 47); they are signs, not bus lines in the game.
- Tests: `TownRulesTests` (no game needed), `YpsiGasTests`, `YpsiStrandedTests`, `YpsiFoodTests`, `YpsiBrandTests`, `YpsiShopTests.cs` (clothes, HP from food, both online and on phones), and `YpsiTouchTests` for phones.

### Crime and police
- **Rob a house:** 36 houses in 12 neighborhoods, amber icons on the full map and an amber light at the door. E goes in, E at a thing grabs it, E at the front door goes out to the same porch. Easy, Medium and Tough houses hold $25-36, $34-48, $46-60 in cash, $120-180, $180-260, $260-350 in hot goods (jewelry and electronics), and a safe with $40-60, $60-90, $90-130. **The alarm** goes off after 50, 40 or 30 s inside, and always when the safe is opened. Taking anything or an alarm shuts that door for 8 minutes; just looking does not. All numbers are in `Burglaries`.
- **The rooms** (`InteriorMaker`, **Lil Ypsi > Build The House Interiors**): three made-up houses with 4 or 5 things each, used in turn. Nothing of the frozen map is touched: a room is made 80 m below its own porch when somebody goes in (`HouseVisits.Depth`), and taken away afterwards. So the streets around stay loaded and two players in one house are in the same place. Lighting switches with `DayNight.Indoors`, only on that player's screen.
- **For the city, somebody inside is at the porch** (`GetInAndOut.Porch` and `Outside`). Police, map names, jail and hits all use that. **Never give the police the real position of somebody in a house**, or they go for a spot below the ground. Anything new that asks where the player is should use `Outside`.
- **Waiting outside** (`PoliceDispatch.StakeOut`): with the alarm on, cruisers come to the house and officers stand 7 m from the door, looking at it. Nothing cools down and nobody is arrested until the player comes out.
- **Never save or show a real address, name or house number for a robbery.** `CrimeSpots` holds only a neighborhood, a difficulty and a place. How hard a neighborhood is was made up for the game; on screen say only Easy, Medium and Tough.
- **Hot goods** are worth nothing until sold at one of two Shady Fences, not while the police are watching. Busted first, and they are gone.
- **Every finished robbery is reported. Keep it that way.** With no alarm a neighbor calls it in: 1 star, and the call names the exact door (`PoliceDispatch.Scene`, for 75 s), so cruisers go to the house and not to where the player ran.
- **Stars** (`WantedLevel`): 1 for an alarm or a quiet robbery, 2 for finishing with the alarm on, ramming a cruiser, evading or a breakout, 3 for more trouble after a breakout or a long chase with three offences. While a cruiser sees the player the stars flash and nothing cools down. Out of sight: 14 s for each star. Seen again: it starts over.
- **Trouble means:** off duty from Lil-Yber, no Lil-Yber, no bus. R in the car only puts it back where it was a moment ago, or R would be the way out of every chase.
- **Cruisers** (`PoliceDispatch`, `PoliceCar`): three cars in all, two patrol around the player, one comes per star. They drive on `RoadGraph` with the ordinary `CarController`. A cruiser sees 95 m ahead in a cone and 20 m all around, never through walls. Cars that are far away or stuck are put on another road, only where the player is not looking. So is one whose way to a call is long: a single star cools off after 28 s, so the police must be there sooner (they need 5 to 20 s). The dispatch remembers the last 6 places where a cruiser got stuck, and sends the next one another way.
- **Harder per star** (`PoliceCar`): on patrol a cruiser drives like the starter car's big brother. At 1, 2 and 3 stars top speed goes 37.5, 41.5, 45.5 m/s, pull 11, 12.5, 14, grip 1.73, 1.77, 1.81, and it brakes later for bends (`PoliceDriver.Nerve`). The player's car has 30, 9 and 1.65, so nobody gets away on a straight road: turn, and get out of sight. A test checks that every star is harder, and another that a scripted driver can shake them off at 1, 2 and 3 stars (about one try in five at 3 stars, hard on purpose).
- **Never stuck:** a cruiser that should be driving and gets less than 2.5 m further in 2.5 s backs out to the freer side and asks for another way (`PoliceCar.Progress`, `PoliceDriver.BackOut`). It also goes around a car that stands in its way (`Pass`). A cruiser that is stuck or whose officer is out never counts as the one sent to a new call; if all are busy, the worst one is replaced.
- **Officers on foot** (`PoliceOfficer`): when the player is on foot within 22 m, or the cruiser is at the house or blocked within 45 m, the officer steps out on the driver's side. Ch15 and Ch18 are patrol, Swat comes at 3 stars. They run a bit slower than a sprinting player (5.7 to 6.3 m/s), follow the way the player ran, and draw the pistol up close. They shoot only at somebody with a pistol, see "Combat". The siren stops and the lights stay on. If the player drives off or gets away, they walk back and the cruiser goes on.
- **On foot only an officer can arrest**, from 2.4 m; a cruiser parked nearby cannot.
- **Out of sight** the police only know the last place (`PoliceDispatch.LastKnown`). A sighting, call or ping moves it; it never follows the player by itself, and in the hunt for a monitor new cruisers come from around that place.
- **Staying on the road:** the old drifting came from new routes that began in the opposite direction: one wide U-turn over the lawns. Now `PoliceDriver.TurnAround` does a turn in several moves between the curbs, and a patrol picks places that lie ahead (`Wander`). A cruiser on a call is only swapped as "late" when it has stopped getting closer.
- Cruisers stop once they have a car that stands still. If they kept pushing, they would shove it free again.
- **Busted:** 3 s nearly still in the car next to a cruiser, or 1.6 s on foot with an officer within reach. Hot goods gone, $25 for towing if there is that much, then the YPD yard: 60, 90 or 120 s, or bail for $75, $125 or $175.
- **The yard** stands on an empty lot beside S Huron St, where the owner wants it, facing the street, with room at the curb. It is **our own made-up building**. The real police station is somewhere else (W Michigan Ave); do not mark it as well. Its size is in `JailManager`, and `CrimeMaker` builds to it.
- **Breakout:** up the crates and over the low part of the back fence. Then the **ankle monitor**. First an **18 s head start** (`JailSentence.HeadStart`): no stars, no call. Then the first ping: at least 2 stars, and again every **22 s** (`PingEvery`) it tells the police where the player is at that moment. In between they search that area. Reloading keeps the head start as it was. Cut it off for $200 at a Back-Alley Cut-Off (one last 15 s call goes out), or last 5 minutes until the battery is empty. Caught with it on: double time and double bail, at most 10 minutes and $700.
- **Standoff:** while the player is in the yard or has the head start, no patrol comes within 90 m of the way out (`JailManager.Standoff`). They are not put there, do not drive through, and one that is there is taken away when nobody looks. It ends with the first ping.
- **Saving:** stars, hot goods, jail, monitor and shut doors go through `ICrimeStore` into PlayerPrefs, next to the cash. Reloading the page does not get anybody out of jail. The clocks wait while the game is paused.
- **Real officers later:** make a class that follows `IPoliceUnit` and call `PoliceDispatch.Join`. It hears every `DispatchCall` (alarms, pings), what it sees counts, it can arrest, and one computer cruiser less is sent for each. `ICrime`, `IWanted`, `IDispatch` and `IJail` are what other systems should use. The server must work out loot, stars, arrests and bail itself.
- **Lil Ypsi > Place The Crime Spots** (`CrimeMaker`) only reads the map. It picks the places and builds the yard and the police car. **Rebuild All Of Crime** does that, then the city map and the menus.
- The siren is a real American one: the slow wail on the way, the quick yelp when a cruiser is within 70 m and sees the player. It is heard from 340 m and grows slowly, then fast, like a real one (`CrimeMaker.SirenFade`). The recordings were made punchier with `Tools/siren-punch.js`.
- **Rebuild The YPD Yard**, **Rebuild The Police Car** and **Rebuild Houses, Sirens And Menus** change only the looks. Use those, because **Place The Crime Spots** picks all places again.
- Tests: `CrimeRulesTests` (no game needed), `YpsiCrimeTests`, `YpsiCrimeReloadTests`, `YpsiPoliceTests`, `YpsiFootPoliceTests`. Other tests run without police (`PoliceDispatch.Quiet`).

### Combat
- **HP** (`PlayerHealth`, on the "Combat" object): 100, shown top left. **Food and first aid: call `PlayerHealth.Heal(amount)`; anything that hurts: `Damage(amount)`.** Both return what they really did. Only somebody on foot can be hurt. HP does not come back by itself and is not saved.
- **Knocked out at 0:** the Dying clip, "KNOCKED OUT" ("BUSTED" when the police did it), 3.8 s on the ground, then awake at the closest Lil-YATA stop with full HP, no stars, a full magazine and $40 less (or whatever there is, never below 0). In jail it is the yard. An ankle monitor stays on. 3 s of safety after that. It is timed in `Update`, not in a coroutine, so nobody can get stuck on the ground.
- **Fists** (`MeleeCombo`): jab, hook, elbow: 10, 15, 24 damage, reach 1.9 m. Each one costs energy; out of breath they are slower and weaker. The player turns to somebody close and steps in.
- **Pistol** (`Pistol`): 25 damage, 12 rounds, 48 spare at the start, 96 at most. +12 for an officer who goes down, and the car refills it when there are no stars. Everybody has one for now, there is no gun shop yet. Not in jail. With the pistol out the camera moves over the shoulder, and a touch screen helps a little with the aim.
- **Who can be hit** follows `ITarget` and is in `Targets`: officers and other players, found by place and height, not by colliders.
- **Stars** (red zones have their own, see below): hitting another player 1, a shot or hitting an officer 2, an officer down 3, and a shootout that goes on 3.
- **Officers shoot back** only while `PoliceDispatch.Danger`: the pistol is out, or a shot fell less than 8 s ago. They stand still and take aim for 0.95 s (SWAT 0.7 s) with a thin red line, and the last 0.16 s does not follow any more, so moving sideways helps. Patrol 60 HP, SWAT 150 HP, bursts of three and coming in from the side. Without a pistol they still make an arrest. A downed officer is back in the cruiser after 7 s.
- **There is no Mixamo "Reaction" clip in the project.** Flinching is a bend of the spine in `PersonBody.Flinch`.
- **Animations:** `MoveMaker` puts Aim, Fight, Punch 0 to 2 and Down in all three controllers. `OfficerMaker.Arm` puts the pistol in everybody's right hand. After changing either run **3 Make The Fits**.
- **Not in yet:** hurting people in cars, pedestrians, hitting the officers after another player.
- Tests: `CombatRulesTests` (no game needed), `YpsiCombatTests`, `YpsiShootoutTests`, `YpsiFightOnlineTests`, `YpsiTouchTests.FightsWithThumbs`.

### Hood Red Zones
- **Three zones, in `YpsiRedZones.asset`:** Sycamore Meadows, one part of the South Side, one part of West Willow. `RedZoneMaker` (menu **Lil Ypsi > Place The Red Zones**, then **Build The Menus And Minimap**) has the edges, finds open ground for each crate, and builds the signs and the red and white lines where roads cross the edge. It only reads the map. The zones themselves are only ever called "RED ZONE" on signs and screens.
- **The numbers (chosen while building, easy to change):** crew of 4 (two pistols, $650 stash) in Sycamore Meadows, 3 (one pistol, $450) in the other two. HP 60, with a pistol 75. A punch of theirs takes 9 HP, a shot 12. $60 for each one who goes down, and +12 rounds for one with a pistol. A house robbed in a zone pays 50% on top. The crew is back with a full crate 5 minutes after the last thing that happened.
- **Higher risk:** all of that money is carried (`RiskMoney`) and only goes to the wallet outside the zone. Knocked out or busted first, and it is gone; a player who did the knocking out gets it.
- **Going in counts at the line, going out 8 m past it** (`ZoneWatch`). In a house the porch counts.
- **The crew** (`Rival`) leaves cars and houses alone, sees somebody on foot within 24 m, and follows no farther than 48 m from its place. They take aim for 1.05 s with the same red line as officers. They are wardrobe characters made from a number, the same in every game.
- **Police:** a fist fight in a zone brings no star, a shot 1 instead of 2, taking the stash 2. Officers work there as anywhere else.
- **On the screen** (`ZoneHud`): inside a zone the minimap has a red frame and a strip *in* it (crew left, money carried), so it can never cover anything. The banner for in and out has the place of the crime banner, which goes first. Both maps show the zones and crates.
- **Shared:** `zone` messages and `z|...` (`CrewState`). **One game moves the crew for everybody close:** the relay picks the first one there, and somebody else when that one leaves or is silent for 6 s. The relay keeps who is down, who was first at the crate and when the crew is back. `CREWS` in `world.js` must match the crews in the asset. A relay from before this update does not know the zones, and then every game plays them alone.
- Tests: `ZoneRulesTests` (no game needed), `YpsiZoneTests`, `YpsiZonePhoneTests`, `YpsiZoneOnlineTests`, and the relay's own tests.

### Settings, graphics and touch
- The **gear** beside the Yber button, or **Esc**, opens `SettingsMenu`: three presets, Day Speed, Audio (see "Sound"), Show Touch Controls, the steering style (Buttons or Thumbstick) and Steering Sensitivity (50 to 150%), and "Put my car back" (the same as R, which a phone does not have). It is also the pause menu: the car is held and the Yber clock waits (`Controls.Paused`). Time itself does not stop, because it cannot in multiplayer.
- `GameSettings` keeps the choices and saves them at once through `ISettingsStore`, in PlayerPrefs next to the cash. **First visit:** a phone or tablet gets Performance and touch controls, a computer gets Balanced without them. `TouchDevice.Here` decides; a laptop with a touch screen counts as a computer. Tests use `MemorySettingsStore`.

| Preset | Sharpness | Edges (MSAA) | Shadows | Map loaded | Haze ends |
|---|---|---|---|---|---|
| Performance | 0.75 | off | 40 m, hard | 500 m | 380 m |
| Balanced | 1 | 2x | 75 m, soft | 750 m | 560 m |
| High | 1.2 | 4x | 120 m, soft and finer | 950 m | 750 m |

- The left half is in Unity quality levels with the same names, made by **Lil Ypsi > Set Up The Graphics Presets** (`QualityMaker`). Run it after **Set Daylight**, because the other two are copies of Balanced. The right half is in `GraphicsPreset.Reaches`. The map must reach at least 100 m past the haze; a test checks it. Looking further waits until the map out there is loaded.
- **Finish of each preset** (`LookOfPreset`, and `Settings/Performance_Look`, `Balanced_Look`, `High_Look` and `Studio_Look`, all made by `QualityMaker`):
  - **All:** film colours (ACES), a glow around lights, leaves that sway in the wind with their shadows, and paint, glass and water that mirror the sky in the colours of the hour. Performance has the glow at a quarter of the size, no bumps, and half as sharp relief pictures, for phones.
  - **Balanced and High:** also bumps, a fine grain close by, moving waves on water (only in the light: the surface stays flat, so it never rises onto a road), and warm light around the edges of skin and leaves, never on cloth.
  - **High on a computer** (`LookOfPreset.Everything`): also dark corners (ambient occlusion), a vignette, damp patches on the streets (`_CityWet`, and `_Wets` per material) and a lens with a soft background in the Character Creator, in the clothing shops and behind what the Drone Cam follows. While playing everything is sharp. A phone set to High does without these.
  - **Trap:** since Unity 6000.7 ambient occlusion listens only to `High_Look`, not to the renderer, and its quality must be Custom with the source Depth. Otherwise it asks for normals that our shaders do not draw: no dark corners, and the soft lens blurs everything. That was so until this pass.
  - Only things brighter than 1 glow: lamps, brake lights, police lights.
- **Touch buttons** are Unity's `OnScreenStick` and `OnScreenButton`. They pretend to be a controller, so they press the same actions in `Controls`; the names are there (`TouchStick`, `TouchGas` and so on). `TouchControls` shows them. Driving: Left and Right pads or the stick (whatever Settings says), Gas, Brake/Reverse, Handbrake. On foot: stick and Jump. E and Y always, and a gas can button when it is of use. Nothing in menus or while loading.
- **`SteerPads`** is one area, so a thumb can slide from Left to Right. **`TouchSteering`** makes it gentle: it turns further the longer it is held (0.32 s to full), springs back in 0.14 s, and at speed never turns more than the tyres can hold, so the car does not spin. While the handbrake is held it gives all the steering, for a slide. Keyboard and controller steering do not go through it.
- The ring of an `OnScreenStick` must have its pivot in the middle. It measures from there; with the pivot in a corner the stick always pulled up and right.
- Pushing the stick all the way runs. Dragging a finger on the right side looks around (`LookPad`).
- With touch controls on, the mouse is never caught, so they can be tested on a computer: Settings > Show Touch Controls.
- `TouchLayout` makes the screens bigger for fingers, and moves the minimap, the turn banner, the gauge and the Yber card to the top left, away from the thumbs. `BusLayout` uses two columns on a low screen. `YpsiTouchTests` checks on eight screen sizes that nothing is cut off or covers anything else. **Run it after moving anything on the screen.**
- Unity's own phone keyboard is switched off (`TouchDevice.AllowKeyboard`). For typing use `TypeField`, never an `InputField`: it puts a real text field of the page over the spot, and no other key does anything while typing (`Controls.SetTyping`).

### Buttons and admin mode
- `Controls` (Scripts/Core) holds every button, for keyboard and controller. Never read a key anywhere else; add touch buttons there too. The mouse has its own rules in `MouseLook`.
- While a `MenuPanel` is open, driving and walking are off and the mouse is free.
- `Permissions` knows the player's role: Player, Helper, Mod, Admin or Owner. Everybody starts as Player. F8 needs Admin. The PIN of the Admin menu makes somebody an Admin.
- **Turn admin on for testing:** in Unity tick **Lil Ypsi > Admin Mode In The Editor**. In the web version add `?admin` to the address, such as `http://localhost:8124/?admin`. That only works on this computer, never on a real website.
- The relay checks every command that touches other players by itself, because anything in a browser can be changed by its user. What somebody does to their own cash or car is not checked yet: that needs the server to keep them.

### Characters, wardrobe and the Character Creator
- **The people are Adobe Mixamo characters** (11 civilians, 3 officers). The owner approved their look on January 1, 2027: do not redo or swap them without being asked.
- **Their files are NOT in Git**, because Mixamo does not allow them as a download and this repository is public. They are only on the owner's computer, in the folders listed at the end of `lil-ypsi-unity/.gitignore`. Never commit those folders, a file made from them, or `Builds/`. A fresh copy of the repository opens, but its people are invisible until the files are put back. How to do that is in `ASSET_CREDITS.md`.
- **Keep a backup of `MixamoOriginals/`, `Assets/Models/Characters/` and `Assets/Materials/Characters/`**, Git does not have one.
- **Lil Ypsi > Characters > Everything In One Go** runs the four steps: 1 Import The Mixamo Files (`MixamoImport`, humanoid bones, clips that stay on the spot), 2 Make The Accessories (`GearMaker`), 3 Make The Fits (`FitMaker`, and `MoveMaker` for the animation controllers), 4 Put Them In The Game (`CharacterMaker`). After that **Build The Menus And Minimap**.
- **A new character:** slim the download first with `node Tools/fbx-slim.js in.fbx out.fbx [picture folder]` (raw ones are 43 to 115 MB, none in the project may be over 50 MB), then add it to `Wardrobe.Fits`.

**What is saved and sent** is a `CharacterProfile`, `version` 2, as JSON under `LilYpsi.Character`, through `IProfileStore`. The same JSON goes to the other players. A save of version 1 keeps its name and picks a new look once.

| Field | Choices | What |
|---|---|---|
| `name` | 2 to 16 letters, digits, spaces, `_-.'` | over the head |
| `frame` | 2 | 0 male, 1 female. Decides which fits there are |
| `fit` | 11 | 0 to 8 male, 9 and 10 female. One whole Mixamo character each |
| `colourway` | 7 | 0 is the original. Dyes only cloth, never skin, hair or shoes |
| `hat`, `hatColour` | 3, 10 | none, Fitted Cap with our Y, Skully |
| `shades` | 3 | none, Dark, Rimless Tinted |
| `chain` | 3 | none, Gold Cuban, Silver Cuban |
| `bag` | 3 | none, Street Backpack, Duffel Bag |

- **`Wardrobe` lists everything there is to wear**, each with an `Id` (such as `hat.fitted`), a price in game dollars and `Free`. Colourways and cap colours have ids too (`Dyes`, `HatDyes`); one that is bought goes with every fit or hat. A new thing goes at the END of its list, and its count goes up in `LOOKS` in `Server/world.js`. Never change the order or an id: both are saved.
- **Starter set (free):** Graphic Tee, White Polo and V-Neck & Cargos; Cat Crewneck and White Tee & Denim; the original colourway; the black Fitted Cap. Everything else is sold in the clothing shops ($15 to $900). `MyCharacter.Closet.TryBuy(item, wallet)` pays and unlocks. What is owned is kept by id under `LilYpsi.Closet` (`IClosetStore`). `Closet.Allow` takes off whatever is not owned, also from an older save. The creator shows locked things with their price and points to the shops. The relay does not check who owns what yet.
- **Where things hang** (`FitRig` on each prefab in `Resources/Fits`): hat and shades on the head bone, bags on the chest bone, each fitted per character by `FitMaker`. Chains and straps are skinned to the same bones as the clothes and bend with them. The bag is hidden while sitting in a car.
- **Hoods (Ch06, Ch08):** the chain ends under the edge of the hood, and the backpack straps run beside it. Over the folds both would crumple.
- **The Y on a cap** is white, and dark charcoal on a cap lighter than `FitRig.LightCap`.
- **Shader `LilYpsi/Fit`** is URP Lit's own light plus the city's street lamps, matte. Colours of the mesh say what is cloth and what hides under a hat. In gear, a point with uv.x above 1.5 keeps its own colour.
- **`PersonBody`** plays the animations, and puts somebody in a seat: 0.89 of their size only while seated, leaning back 10 degrees, hands on the wheel and feet on the floor. A test checks that every cap stays under the roof.
- **`CabinMaker`** opens the floor of the starter car for legs and lowers its front seats and steering wheel; the floor of the model is as high as the windows. Only the car people are seen in gets this. **Rebuild The Sedan** runs it. Then run **Build The Menus And Minimap**, the car of other players is a copy.
- **The three officers** are in `Resources/Officers` (not in Git), with their own animation controller and a plain pistol of our own. **Lil Ypsi > Characters > Make The Officers Ready** (`OfficerMaker`) makes them again. Never run `MoveMaker` by itself for the civilians: a new controller file means every fit must be made again.
- **Combat and pistol clips** are in `Assets/Models/Characters/Animations/Combat` and `/Pistol`. What is used is listed in `MoveMaker`.
- `CharacterCreator` opens before the neighborhood picker on a first visit, and from **Settings > Customize Character**. Done saves, Esc changes nothing (the first time there is no Esc).
- Tests: `CharacterAndNetRulesTests`, `YpsiOnlineTests`, `SedanTests`.

### Multiplayer
- **The relay** is `lil-ypsi-unity/Server/relay.js`, plain Node.js with nothing to install, on **port 8126**. `world.js` holds the rules (who is here, chat, clock, staff), `config.json` the port, PIN and clock. At most 32 players.
- **Start both servers:** `node lil-ypsi-unity/Server/start-lan.js` shows `Builds/Web` on port 8125 and runs the relay on 8126. This computer has no Node of its own, use the one inside Unity: `C:\Program Files\Unity\Hub\Editor\6000.7.1f1\Editor\Data\PlaybackEngines\WebGLSupport\BuildTools\Emscripten\node\node.exe`. Opening `http://<computer>:8126` in a browser says how many players are online.
- **The game finds the relay by itself:** `ws://` + the host of the page + `:8126`. No relay there means playing solo, and it looks again now and then. For a real website (https) the page must say where it is: `window.LILYPSI_RELAY = "wss://..."` in `index.html`.
- **Only WebSockets**, never raw UDP or TCP: a browser cannot do those. `ILine` is the connection: `WebLine` in the browser, `SocketLine` in the editor (set the environment variable `LILYPSI_RELAY` before starting Unity).
- **What is sent:** small JSON messages (`t` says which: hello, look, chat, login, admin; back come welcome, join, left, look, staff, chat, say, clock, login, admin, announce, bring, kicked). Positions are a short text 12 times a second, 2 to 3 times when standing still: `s|milliseconds|driving|x|y|z|yaw|pitch|roll|vx|vy|vz|flags|steer`, and on foot `|x|y|z|yaw` of the parked car.
- Others are shown 0.17 s in the past, between two known positions (`PlayerTrack`). **They cannot be bumped into yet**: remote cars have no physics, so a bad connection never throws our car around.
- **Police:** while cruisers are after a player, that player's game sends them 8 times a second (`c|milliseconds|`, then 18 fields per cruiser, see `CopState`), and everybody else sees the cruisers, lights, siren and officers. They are pictures only: everybody is chased by their own police. A relay started before January 1, 2027 drops these messages, so start it again after an update.
- **Fights:** short messages `f|...` (`FightNews`): punch, shot, an officer's shot, reload, "I was hit", and a hit on somebody. Pistol out, fists up, knocked out, sitting and eating are flags of the position message. The relay checks every hit (distance, on foot, pistol out, a shot just before, not too fast) and tells only the one who was hit; that player's own game takes off the HP. A relay from before this update drops them, so start it again.
- **Houses:** `house` messages (in, grab, alarm, out). The relay keeps what was taken in each house, so two players never get the same thing, and a robbed house is shut for everybody for 8 minutes. Without an answer within a second the game decides by itself. Somebody inside has the `Inside` flag and is seen only by players in the same house. A relay from before this update does not know these messages, so start it again.
- Shared: characters, cars, names, clock, chat, fights, robbed houses, red zones, and how the police look. **Not shared yet:** passengers and cash. Everybody has their own.
- Chat and names are cleaned twice, by the game and by the relay: no `<` or `>`, no control signs, 160 letters at most, 5 lines in 6 seconds.

### Admin menu
- **F9, or Settings > Admin. The default PIN is 1823.** Change it before strangers can play. In a session the relay checks it: put `{ "adminPin": "your number" }` (4 to 8 digits) in `Server/config.local.json`, which Git ignores, or set `LILYPSI_ADMIN_PIN`, and start the relay again. Playing alone the PIN is `AdminAccess.SoloPin`. Five wrong tries lock it for a minute.
- **Player:** +$1,000, refill gas, infinite gas, refill stamina, repair/unflip, clear jail and monitor, 0 to 3 stars, teleport to a neighborhood, a landmark or your GPS pin.
- **World:** Dawn, Afternoon, Dusk, Night. In a session for everybody. Below it everything for filming, which only changes your own screen.
- **Players:** Goto, Bring, Kick (press twice) and an announcement. Staff cannot be kicked. A kicked player comes back by loading the page again; there is no ban yet.
- A new command: a method in `AdminActions` that starts with `if (!May) return false;`, and for other players also a case in `World.admin` in `Server/world.js`.

### Filming (staff only)
- **Drone Cam** (`DroneCam`, F9 > World): only the camera of this screen flies. The player stays where they are, cannot be hurt or arrested meanwhile, and other players notice nothing. It needs a keyboard and a mouse. An arrest or a teleport lands it, and so does losing the staff rights.
- **Following:** T takes a chase first (who runs and the closest cruiser), then whoever is closest, then the next one, and after the last one it flies free. The mouse goes around the target, the wheel zooms, and any flying key lets go.
- **Clean Feed** (`CleanFeed`, H or F9 > World) hides every screen, the names over players and the light beacons. A menu that opens always shows. A new screen is hidden by itself; only "Loading screen" and "House fade" stay.
- **Film light:** the slider and Freeze Time give this screen its own hour (`CityClock.Film`). `CityClock.Hour` is what we see, `CityHour` is what everybody has. Use `CityHour` for anything that is sent to others.
- `ChunkStreamer.Eye` loads the map around the drone and keeps the nine chunks around the player.
- A menu that only stops the controls and covers nothing is a `Controls.IHandsOff`.
- Tests: `YpsiFilmingTests`, `YpsiFilmingOnlineTests` and `YpsiCameraTests`.

### Landmarks
- **Lil Ypsi > Import Ypsi Landmarks** brings in the Water Tower and Signal Tower from `assets/landmarks.glb` (they are not in the building data). The Water Tower stands on its real island between W Cross St, Washtenaw Ave and N Summit St; the web game has it 12 m too far east, partly on N Summit St. Shapes come from the web game; colours are plain materials in `Materials/Landmarks/`. They are in the scene all the time, not in chunks. From far away they switch to `Far Landmark` materials, which show faintly through the haze.
- Other landmarks (Depot, Freighthouse, Thompson Block and so on) look like ordinary buildings, not like the real ones.

### Day and night
- `CityClock` is the only clock: 0 to 24 hours, starts at 16.5, stands still in the picker and while the game is paused. The time is under the Yber button.
- **Day Speed** in Settings: **GTA 6** (a day takes 2 h 24 min, 6 real seconds per minute; the standard), **GTA 5** (48 min) and **Fast** (12 min).
- `DayNight` holds the colours of eleven hours and blends between them. Change them there. It never changes how far the haze reaches, that belongs to `ChunkStreamer`.
- At night `_CityNight` goes to 1: windows light up, lamps glow, cars switch on their lights. `NightLights` gives the shader the closest 8, 16 or 24 lights (Performance, Balanced, High). Do not add Unity lights: they cost too much in a browser. Put a `CityLight` on it instead.
- In a session the relay owns the clock (`CityClock.Share`): it runs at the relay's speed, and Day Speed, menus and pausing do not touch it. Alone again, our own clock goes on from there.
- Tests: `CityClockTests` (no scene needed) and `YpsiLookTests`. With `LILYPSI_PHOTO_DIR` set, the last one takes pictures at eight hours.

### Sound
- **Why it was silent before:** the only sounds were the siren and the house alarm, so a normal drive had none. Phones also need a kind of press Unity does not listen for.
- **Recorded:** engine idle and rev, road noise, tyre screech, two crashes, siren (wail and yelp) and house alarm, in `Assets/Audio/Real/`. **Lil Ypsi > Set Up The Recorded Sounds** (`SoundSetup`) gives them the right settings (whole in memory, Decompress On Load) and fills `Resources/RealSounds.asset`. Run it after changing a file.
- **Still made with sums:** the menu click, the Test Sound chime, the Yber chimes and everything of a fight (`SoundBank`), with `AudioClip.Create(..., stream: false)` and one full `SetData` at 0.
- `CarSounds` blends idle into rev and changes the pitch with speed and gear; the screech fades in with sliding and the handbrake.
- **Never use `OnAudioFilterRead`, streamed clips or audio mixer effects: they do not work in WebGL.**
- `Plugins/WebGL/SoundUnlock.jslib` wakes the browser's sound on pointerup, touchend, mousedown, click and keydown, and pauses it in a hidden tab. In the browser console, `lilYpsiSound.state()` must say `running` after the first press.
- Sliders: Master 80, SFX & Driving 80, Sirens & Alarms 70, plus Mute All and Test Sound. A new sound must go through `Loudness` (`Follow` for one that keeps playing, `Of` for a single one), or the sliders do not reach it.
- Exactly one `AudioListener` must be on. `GameSounds` checks this at the start.

### The look
- **Lil Ypsi > Rebuild The Whole Look** runs every step below in the right order. It takes a minute or two and never touches the map.
- **`LilYpsi/City`** (`Materials/City.shader`) is the one shader for everything solid. Each painted picture has a `...Relief.png` beside it: bumps, shine, and where there is glass. **Dress The Materials** (`CityLook`) connects them; run it after painting or adding a material.
- **All pictures are painted by scripts** in `Editor/`. Change the script and run its menu item; do not paint the PNG by hand: **Paint Building Fronts**, **Paint Grass And Asphalt**, **Paint Landmark Surfaces**. Asphalt, sidewalk, brick and concrete start from the photos in `Textures/Real` (`Photo` reads them and takes out light and dark blotches, so the repeat does not show).
- **Lil Ypsi > Set Daylight In This Scene** (`Daylight.cs`) sets the sun, sky, fog and shadows, and the web quality file `Settings/Mobile_RPAsset`.
- **Lil Ypsi > Rebuild The Sedan** (`SedanMaker`) dresses the car. `CarModel` fits a model to our wheels and splits it into paint, glass, lamps, tyres and so on; `CarPainter` paints it: the faded dark red beater with a grey door and rust, and the black and white YPD cruiser. It only changes looks. The wheel positions, springs, weight and collision box are checked by `SedanTests`.
- Trees and streetlights are planted by the slicer (`SceneryImporter`): about 180,000 trees and 11,500 lights in all. Woods and parks are real places; where each tree stands is made up. `SceneryDrawer` draws them in batches; do not turn them into separate objects. `TreeTrunks` gives every **tree** an invisible solid trunk, so cars and people stop at it. **Streetlights are not solid yet**, that comes with the breakaway poles in Phase 5. Trunks are on layer 9, which the camera ignores.
- Trunks stand at least 1.8 m from the edge of the asphalt and poles 0.9 m (`SceneryImporter`). `YpsiClearRoadsTests` checks every one on the whole map.
- **Lil Ypsi > Dress The Practice Scene** gives the TestDrive blocks fronts, curbs and trees. The original cubes are still there, invisible, as the collision boxes.

### Diners
- **Lil Ypsi > Build The Diners** (`DinerMaker`) makes Lil-Squeeze (it was Roy's Squeeze Inn) and the Chick-Inn with their lots. `SignLetters` is our own lettering.
- **Repaint The Diner Signs** changes only the lettering of Lil-Squeeze.
- Both are at their real spots: Lil-Squeeze at 1315 E Michigan Ave (2.4 m further from the street than the public map says, because street widths are estimates), the Chick-Inn at Holmes Rd and Prospect St.

### Controls
- **Driving:** W/S go and reverse, A/D steer, S brakes and goes straight into reverse, Space handbrake (with steering the tail slides around, see "How the car drives"), R start over, E get out (when nearly stopped) or take the bus (in a yellow bay), hold E to pump gas, E for the menu at a diner, G gas can.
- **Map:** M opens and closes it (D-pad down on a controller), Esc closes. Click to set or clear the waypoint.
- **Lil-Yber:** Y on and off duty (in the car), F accept, N decline or cancel. The buttons on the screen do the same.
- **Crime:** E at an amber door goes in, E grabs what is in reach, E at the front door goes out. E also sells at a fence, pays bail and cuts off the monitor. On a phone it is the round E button.
- **Walking:** W/S walk, A/D turn, Shift run, Space jump, E get in (next to the car) or take the bus (at a stop), R start over in the car. E also opens a clothing shop or a diner menu.
- **Fighting (on foot):** click punches, or fires with the pistol out. 2 pistol, 1 fists, or the wheel. R reloads (only with the pistol out). Controller: right trigger, left shoulder swaps, right stick press reloads. On a phone: Hit/Fire, Pistol/Fists and Reload, which shows the rounds.
- **Menus:** click, or press the number, or use the arrows and Enter. E or Esc closes the bus menu and a diner's menu.
- **Controller:** right and left trigger go and reverse, left stick steer and walk, right stick look, A brake or jump, right shoulder run, Y get in, get out or take the bus, B close a menu, Select start over, D-pad up Yber on/off, right accept, left decline, X gas can.
- **F8 (admins only):** jump menu, for testing. Click a place or press its key, 1 to 9, then 0 and minus: Water Tower, Depot Town, Washtenaw Ave, Ecorse Rd, Ford Lake, South Huron St, South Side, West Willow, Sycamore Meadows, Willow Run Airport, Carpenter & Washtenaw. It also shows chunks loaded, memory and frame rate. R then starts over at that place. The list is in `ChunkSlicer.WriteManifest`.
- **Chat:** T or Enter opens it, Enter sends, Esc closes. On a phone the Chat button between the steering pads and the handbrake.
- **Admin menu:** F9, or the small Admin button in Settings. It asks for the PIN.
- **Drone Cam:** WASD fly, Q and E down and up, mouse looks (click first), wheel zooms, Shift fast, Ctrl or C slow, - and = the usual speed, T follow, H hide everything. Esc lets the mouse go, Esc again or Exit Drone goes back to the player. **Use C rather than Ctrl in a browser:** Ctrl + W closes the tab, and a page can only make the browser ask first.
- **Settings and pause:** Esc or the gear, Start on a controller. 1, 2, 3 choose a preset, 4 touch controls, 5 and 6 the steering style, Esc closes.
- **Touch:** Left and Right pads (or the stick) to steer, Gas, Brake/Reverse, Handbrake; on foot the stick (all the way to run) and Jump. Drag on the right to look, tap the minimap for the map, E and Y buttons.
- **Mouse look:** click the game to turn the camera with the mouse, Esc to let the mouse go (that also opens Settings). While driving, the camera swings back behind the car by itself. It does not work inside the Claude app's browser pane, which never hands over the mouse. Test it in Edge or Chrome.
- Arrow keys work too.

### How the car drives
- All in `CarController`, the numbers are on the `TestCar` prefab. The same code drives the cruisers, but `PoliceCar.prefab` keeps its own numbers, because `PoliceDriver` is tuned to them (`CrimeMaker.MakeCar` sets them).
- **Engine:** strongest off the line, fading away near top speed (67 mph). 0 to 40 mph takes about 2.2 s.
- **Steering:** 40 degrees at low speed. Faster, exactly as sharp as the tyres can hold, and a bit gentler near top speed. So full steering never spins the car.
- **Brakes:** S while rolling forward brakes hard; under 2 mph reverse takes over at once. The same the other way around. Never add a pause there.
- **Handbrake:** straight on it just stops the car. With steering the rear tyres let go and the steering decides how fast the car turns: a corner, or hold it for a half turn (also from reverse). Letting go gives all grip back at once.
- `CarHandlingTests` measures all of it with real key presses. Change a number, then run it, and `YpsiPoliceTests` too.

### Web build
- Unity menu **Lil Ypsi > Build Web Version** makes `lil-ypsi-unity/Builds/Web` (not saved in Git). The first build takes about 7 minutes, later ones about 4.
- The page is our own: `Assets/WebGLTemplates/LilYpsi/index.html`. It fills the window and draws at most about 1920 dots across, to stay fast.
- It needs a web server to run; double-clicking `index.html` will not work. It is **not published anywhere yet**.
- Brotli compression with the **decompression fallback on**, because GitHub Pages cannot send the header Brotli needs.
- Engine code stripping on, managed stripping Medium. If something works in the editor but not in the browser, suspect stripping first.
- Memory starts at 128 MB and grows up to 2048 MB. Exceptions: explicitly thrown only.

### Run the tests (close the Unity editor first, or run them on a copy of the project)
```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.7.1f1\Editor\Unity.exe" -batchmode -projectPath lil-ypsi-unity -buildTarget WebGL -runTests -testPlatform PlayMode -testResults "$env:TEMP\ypsi-tests.xml" -logFile "$env:TEMP\ypsi-tests.log" | Out-Null
```
The relay has its own quick tests: `node lil-ypsi-unity/Server/test.js`. With a relay running, `LILYPSI_TEST_RELAY` set to its address also lets two pretend players meet on it.
Or in Unity: **Window > General > Test Runner > PlayMode > Run All**. Set `LILYPSI_PHOTO_DIR` to a folder to also save a picture of the car driving.

## Ypsilanti map data we can reuse
From SEMCOG open data. Metres, x = east, y = up, **z = south**, origin 29 E Cross St (42.24607, -83.60992). **Unity's z points north, so Unity position = (x, y, -z).** Map bounds x -1380..580, z -640..820; roads run past the edges.

`data/world.json`:

| Key | Count | What it holds |
|---|---|---|
| `buildings` | 1556 | `p` outline, `h` height, `st` storeys, `yr` year built (1479 have one), `t` use code, `a` address, `nr` non-residential amount, `c` centre |
| `roads` | 329 (94 names) | `n` name, `p` centre line, `w` width (estimated), `lanes`, `nfc` road class, `paser` pavement condition, `town` |
| `walks` | 2324 | `p` line, `t` type (such as sidewalk), `w` width |
| `rail` | 13 | track lines |
| `west`, `east` | 84 points each | Huron River banks |
| `bridges` | 4 | `k` kind, ends `a` and `b`, width `w`, deck heights `ya` and `yb` |
| `parks`, `canopy` | 9, 149 | outlines (`canopy` `c` = tree cover) |
| `signals`, `nodes` | 26, 185 | traffic signals, intersections |

- `height.png`: ground height on a 2 m grid, (red x 256 + green) / 65535 x 48 - 12.
- `ground.png`: ground type per metre (codes `C` in `src/world.js`). `surface.png` is the same at half a metre, plus curb lift.
- `ground.json`: parking stalls, driveways, doors, bus and signal stops, ramps, footpaths. `ground.bin`: ready-made ground meshes (gzip).
- Landmarks are in code, in `src/world.js`: `PLACES` (9 areas), `STORIES` (12 landmark write-ups), `LANTERNS` (12 hidden spots).
- Sources and licences: `docs/CREDITS.md`.

---

# Reference: the live web game (read only)
Plain ES modules and three.js r180 in `vendor/`, no build step. Run it with any static web server in the repo root, such as `python3 -m http.server`. `tools/play_test.py` (Playwright, Linux only) plays it without drawing, through `window.__ypsi`.

### Controls
WASD/arrows move, mouse look (pointer lock), Shift run, Space jump, **E** ride/drive/read, **V** switch view (1st/3rd), **M** map, **O** settings, **C** drone camera (fly: Space/E up, Q down), **H** hide text. Settings: time of day, season, weather, quality, north-up, real/live weather (NWS), sound.

### Architecture (`src/`)
Coordinates: x=east, y=up, z=south, metres; origin 29 E Cross St. Bounds in `data/world.json` (`[-1380,-640,580,820]`).

- `main.js` — boot, game loop, player. Exports `pl` (player state: x,y,z,yaw,pitch,speed,view,drone,vehicle — "all a server would need for multiplayer"), `ctx` (shared object passed to every module: THREE, W, M, U, pl, store, mods, keys, scene, cam, renderer, snd, atmo, me), `store` (localStorage, prefix `ypsi2.`), `frame`, `draw`, `go`, `chase` (wall-aware 3rd-person cam). Boot order: world data+textures+kit → atmosphere → modules in `ORDER = ground, buildings, trees, clutter, people, vehicles` (each `export async build(ctx)` returns an api with optional `update(dt,now,focus)`, `setQuality(q)`) → avatar → post → UI. A module that throws is logged and skipped. Auto quality drops level (0–2) if avg frame >26 ms.
- `world.js` — the map: `D` (parsed world.json: roads, buildings, walks, rail, bridges, parks, west/east river banks, signals…), height/ground grids, `floorAt`, `height`, `ground` (class codes `C`: YARD, ROAD, WALK, BUILDING, LOT, PARK, WATER, BALLAST, PATH, BANK, CROSSWALK), `LIFT` (curb/sidewalk offsets), bridge `DECKS`, `openSpot`, `whereAmI`, `nearestRoad`, `rng/hash`. Also hardcoded content: `PLACES`, `STORIES` (12 landmark blurbs), `LANTERNS` (12 collectibles). `WATER_Y=-6`.
- `collide.js` — circle/polygon colliders (`addCircle`, `addPoly`, `solve`, `near`, `blocked`). Player walking uses `solve`; falling in water respawns at last safe spot.
- `ground.js` — roads, curbs, sidewalks, rails, bridges, grass shaders; reads `data/ground.bin`; exposes stalls/drives/stops/doors/railTop. `water.js` — Huron River mesh + height texture.
- `buildings.js` + `facades.js` — every real footprint extruded; cheap far version at load, detailed per-96 m cell built incrementally near the player and discarded behind. Shops/names are invented. `facades.js` = windows, doors, cornices, awnings, roofs, etc.
- `trees.js` (procedural trees, near/mid/baked-billboard LODs, `Inst` instancing helper), `clutter.js` (poles, wires, signals, lamps, bus stops, benches, traffic-light state `signalState(i)`).
- `people.js` + `avatar.js` — pool of 34 NPCs walking sidewalk graph, waiting at crosswalks/bus stops, sitting; skinned MakeHuman-based avatar with procedural gait/IK poses (walk, ride_bike, scooter, sit, drive, paddle…). Player avatar is the same class.
- `traffic.js` (pure logic: lane network, signals, stop signs, rail crossings, car/bus AI; vehicle `SPEC` table) + `vehicles.js` (draws/drives cars, parked cars, city buses, bikes, scooters, kayaks, trains; `control()` when player rides) + `train.js` (passenger train stopping at Depot, freights, crossing gates) + `vehicles-sound.js`.
- `sky.js` — scattering-based sky, sun/moon, `SEASONS` (summer/fall/winter/spring), weather (`clear/partly/cloudy/rain/snow/fog` in `UI.WX`), `liveWeather()` via NWS. `materials.js` — texture loading, shared uniforms `U` (snow, wet, night, wind, leaf…), shader ageing. `post.js` — AO from depth, bloom, AgX tone map, grade/vignette/grain. `audio.js` — all sound synthesized with WebAudio.
- `ui.js` + `map.js` + `index.html` — title/loading, HUD (place, street, clock, speed, minimap), big map with jump-to markers, settings, story panels at landmarks, lantern collecting (`found` saved in store), keyboard/mouse. `kit.js` — GLB loader/placer (`kit`, `group`, `place`, `cull`); mesh names `name|material`.

### Data & assets
- `data/`: `world.json` (SEMCOG-derived map), `ground.png/bin/json`, `height.png` (16-bit packed, −12..36 m, 2 m grid), `surface.png`, `ginfo.png`.
- `assets/`: `kit.glb`, `clutter.glb`, `landmarks.glb`, `people.glb` (+ `people/*.webp`), `tex/*.webp` (CC0 ambientCG + generated), `street/signs.*`, `trees/cards.webp`, fonts.
- `tools/` (Python/Blender/node, offline): `prep_map.py`/`fetch_map.py`/`ground_bake.py` (map data), `vehicles.py`/`kit.py`/`clutter.py`/`people.py`/`landmarks.py`/`arch.py` (models), `textures.py`, `street_*.py`, `pack.mjs` (glb pack, uv/64), `shot.py`/`check.py`/`play_test.py`/`test_vehicles.py` (QA). Gitignored: `node_modules/ raw/ shots/ __pycache__/`.
- Credits and licences: `docs/CREDITS.md`. `src/main.js` mentions `docs/CONTRACT.md`, which is not in the repo.

### Gotchas
- Real vs invented: streets, building outlines, river, rail are real; storefront names, facades, people, traffic are made up (keep it that way; don't imply anything about real addresses).
- Per-frame hot path: `main.js frame()` calls each module's `update` inside try/catch (disables erroring module's logging after first).
- Persistence keys (`ypsi2.*`): view, hour, season, wx, q, pos, yaw, found.
- Test build: "expect rough spots"; desktop keyboard+mouse only.

---

# Future Visual Polish Wishlist (WebGL-Safe)
For **Lil Ypsi** (Unity), not the web game above. Planned by the owner on January 1, 2027. **Most of it was built on January 1, 2027** in the Creator & Visual Glow-Up Pass. What is left is not approved yet: wait for the owner's go-ahead, then do one item at a time. It does not change the order of the locked milestones.

**Rules for every item**
- **The frozen map chunks stay untouched:** no new slice, no edits in `StreamingAssets/Chunks/`. Do it in shaders, materials, settings or separate objects.
- **Keep our own shaders.** `LilYpsi/City` and `LilYpsi/Fit` carry the street lamps, and `Fit` also the clothing recolour. Add to them; never swap them for URP Lit or a store shader.
- **No compute shaders and no VFX Graph:** they do not work in our WebGL build. No extra Unity lights either, use `CityLight`.
- Art direction stays as locked: worn and overcast, never glossy or tropical.
- The owner's "Medium" is our **Balanced** preset.
- "Now" below is what is in the code after that pass. Build on it, do not start over.

## All presets (Performance, Balanced, High)
Performance is for phones: use the cheapest version there, and look at the frame rate on a phone.

| Wish | Now |
|---|---|
| Camera damping, smooth follow | Done: `FollowCamera` falls back, swings out and leans in a little, and sees wider at speed |
| ACES tone mapping, colour grading, bloom only on things that give light | Done for all three (`QualityMaker.MakeLook`), lightest on Performance. Its speed on a real phone is not measured yet |
| PBR roughness and metallic, normal maps, procedural noise grime | Mostly there: `City` has smoothness, metallic, relief pictures and noise dirt (`_Patchy`), `Fit` has normal maps, and Balanced and High have a fine grain close by. Left: finer tuning per material. Performance leaves the bumps of `City` out on purpose |
| Lightweight HDRI sky, reflection probe lighting | Done without extra files: the mirrored sky picture takes the colours of the hour, and the sun on the street lights things from below. Nothing renders all the time |
| GPU instancing for repeated props and trees | Done for trees and streetlights (`SceneryDrawer`). Left: other repeated props |
| Wind in the vertex shader, trees and leaves sway | Done (`CityWind` in `City.hlsl`), shadows too. The solid trunks stay still |
| Smoke with an instanced `ParticleSystem`: smoking, exhaust, gunsmoke | Not built. Few particles, a fixed limit per preset, reused instead of made new |

## Balanced and High
| Wish | Now |
|---|---|
| Gerstner waves on water | Done in the light only (`CityWaves`): the water mesh of the frozen chunks has a point every 8 m, too few for real waves. Water must never rise onto a road |
| Lightweight fake subsurface scattering (wrapped diffuse, rim glow) for skin and leaves | Done for both, kept off cloth |

## Desktop High only
A phone can also choose High, so these need a check with `TouchDevice` as well as the preset.

| Wish | Now |
|---|---|
| SSAO (ambient occlusion) | Done, at half size. Before this pass it was switched on but showed nothing |
| Depth of Field, mostly in the Character Creator and the shops | Done there, and behind what the Drone Cam follows |
| Wet roads and water that reflect, with reflection probes and Fresnel | Done: damp patches that mirror the sky and the lamps. **No planar reflections:** they draw the scene twice, too heavy for WebGL |
