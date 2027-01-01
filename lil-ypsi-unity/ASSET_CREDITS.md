# Free assets used in Lil Ypsi

Two kinds of outside assets are allowed: **CC0 or public domain**, and **Adobe Mixamo** (royalty-free, see below).

## CC0 and public domain

All of these are free to use, change and sell, with no credit needed. We list them anyway.

| What | Where in the project | Source |
|---|---|---|
| Starter car (1980s Sedan) | `Assets/Models/Vehicles/1980s-sedan.fbx` | Grab3D, CC0, https://grab3d.com/models/vehicles/1980s-sedan/ |
| YPD cruiser (1990s Police Car) | `Assets/Models/Vehicles/1990s-police-car.fbx` | Grab3D, CC0, https://grab3d.com/models/vehicles/1990s-police-car/ |
| Asphalt010, 011, 012, Concrete042A, Bricks059, Bricks074 | `Assets/Textures/Real/` | ambientCG, CC0, https://ambientcg.com |
| Police siren, wail and yelp | `Assets/Audio/Real/SirenWail.wav`, `SirenYelp.wav` | "Whelen.ogg" by Heggyhomolit, Wikimedia Commons, CC0 |
| Engine idle | `EngineIdle.wav` | "R16-59-Steady Idling Motor", Internet Archive, item `Red_Library_Cars_3`, CC0 |
| Engine rev | `EngineRev.wav` | "R20-37-Constant Fast Car Engine", Internet Archive, item `Red_Library_Cars_3`, CC0 |
| Road noise | `RoadNoise.wav` | "VEHInt_Steady car driving", Internet Archive, item `SSE_Library_VEHICLES`, CC0 |
| Tyre screech | `TyreScreech.wav` | "VEHSkid_Car skids in underground parking garage", Internet Archive, item `SSE_Library_VEHICLES`, CC0 |
| Crashes | `CrashHeavy.wav`, `CrashGlass.wav` | "VEHCar-CRASH_Heavy short car crash" (`SSE_Library_VEHICLES`) and "DESTRCrsh_Big auto car crash with glass" (`SSE_Library_DESTRUCTION`), Internet Archive, CC0 |
| House alarm | `HouseAlarm.wav` | "G20-24-Fire Alarm", Internet Archive, item `GOLD_TAPE_19_20_Bells_Buzzers`, CC0 |

What we changed: the cars are repainted, fitted to our wheels and carry our own YPD lettering. The recordings are cut into loops, evened out and made mono. The two sirens also got less rumble, more bite and a short echo (`Tools/siren-punch.js`). The photos are toned down and mixed into our own pictures.

## Adobe Mixamo

Characters and animations from **Adobe Mixamo**, https://www.mixamo.com. Royalty-free for personal and commercial projects, including games. No credit is required, we give it anyway. Mixamo is a service of Adobe; Lil Ypsi is not made or endorsed by Adobe.

**The files themselves may not be passed on**, only as part of the game. This repository is public, so they are not in it: the folders at the end of `.gitignore` exist only on the owner's computer.

| What | Mixamo files |
|---|---|
| Civilians, male | Ch01, Ch06, Ch08, Ch12, Ch16, Ch23, Ch31, Ch42, Remy |
| Civilians, female | Ch02, Ch22 |
| YPD officers on foot | Ch15, Ch18, Swat |
| Moving around | Idle, Walking, Running, Jumping, turns, strafes, taunts, Driving, and the male and female locomotion packs |
| For Milestone 2 | punches, hooks, elbows, uppercut, slide, dying, and the pistol pack (the officers already use its "pistol idle") |

What we changed: pictures made smaller (1024 dots at most) and matte, unused parts taken out of the files, and our own colourways on the cloth.

**To put them back in a fresh copy of the project:** download the characters from Mixamo with your own Adobe account (FBX, T-pose), slim each one with `node Tools/fbx-slim.js in.fbx out.fbx [picture folder]`, and put them in `Assets/Models/Characters/Male`, `Female` and `Police`, the pictures in `Assets/Materials/Characters/<name>`, and the clips in `Assets/Models/Characters/Animations` under `Shared`, `Male`, `Female`, `Combat` and `Pistol`. Then run **Lil Ypsi > Characters > Everything In One Go**.

## Our own

Everything else is made by our own scripts, also the fitted caps with the Y, skullies, shades, chains and bags (`GearMaker`, `FitMaker`). Map data has its own credits, see `docs/CREDITS.md` and the loading screen.
