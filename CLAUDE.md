# CLAUDE.md: working notes for Claude on this Unity project

**Keep this file current.** Whenever you learn something non-obvious about this project (a gotcha, a decision the owner made, how a system really works), add it here in the same session, and log every code change in `docs/CHANGELOG_CLAUDE.md`. Human-facing design lives in `docs/GAME_DESIGN.md`; read it for what the game should be.

## Project basics
- Unity **2021.3.45f2**, URP 12 (2D renderer), new **Input System**, **UI Toolkit** for menus (old uGUI menus in `Scripts/UI/UGUI/*Old.cs` are unused).
- Unity project root is `Grapple Game/` (note the space). Scenes in build: `MainMenu`, `Game`. `Scene1` and `Prologue` exist but are not in build settings.
- Fixed timestep **0.02** (50 Hz). Player Rigidbody2D uses interpolation + continuous collision.
- Packages of note: NaughtyAttributes (in Assets), Scene Fusion 2 Lite (collab editing), 2d-extras (git).
- Owner: Caedmon (GitHub `NinjaCad`). Repo `incredibros/grapple`. The repo is public, so keep private details out of it. The local clone is on the owner's Windows PC, reached with Remote Control; git there needs a safe.directory workaround (folder owned by Administrators).

## Owner's decisions
- Game title is **Dark Delvers** (productName changed Dec 2026). A missed grapple costs nothing.
- 2026-12: the owner chose Celeste's run model for good (`PlayerMovement.RunMovement`, values under Run in `PlayerData`). `SwingMovement` is the original force code, used only while swinging. `state.isPulling` now means "carrying extra speed" after a pull, a swing release or a flinger: it fades at `carryAirDecel`/`carryGroundDecel` (values under Momentum) until you steer against it or slow to run speed. Pulls add the speed you had before them (`PullCarry`), and the pull itself adds less the faster you already go its way (`pullBoostBySpeed`). A grapple that connected waits `successCooldownTime` before the next; a miss waits `grappleCooldownTime`. In the `accels` list only index 2 (Swing) and 4 (Pull, dash trail timing) are used; don't reorder it. The earlier momentum system was removed at the owner's request; don't add forces on top without asking.
- 2026-12: the owner also asked for Celeste's jump and fall, then (12-22) for it to feel more like the original: peak half gravity is off (`peakGravityMultiplier` 1), fall speed 21.5 (25 holding down), quicker turns (`turnAccel`, not in Celeste), `airMult` 1. Kept: 3-frame jump delay, corner correction, wall slide that starts slow. `LimitFallSpeed` caps falling by lowering `gravityScale`, so the real speed is exactly the limit.
- Rope: approved "tight mode" (no simulation while taut).
- Tile maps stay as they are (full Grid + HalfGrid). Half-tile conversion was tried and reverted (Dec 2026); don't convert.
- Owner wants changes applied to the local clone first, and pushed only when they say so. Work goes on `claude/polish-pass-1`, never straight to `main`.
- 2026-12-22: from now on push only to `claude/polish-pass-1`, unless the owner says main. The automatic level check and the web rebuild are only needed before a push to main.
- If git on the owner's PC says "unable to get local issuer certificate", use `git -c http.sslBackend=schannel` (Windows certificate store). Never turn certificate checks off.

## Owner's rules
- Keep existing code and formatting; fix in place. **Ask before major rewrites** and offer better alternatives as proposals.
- Movement should feel like Celeste: fast, fluid, forgiving.
- 2026-12-23: the owner doesn't want other games named in code comments, headers, tooltips or strings. Write them only about what the code does in this game. Inspirations stay in the docs only.

## Architecture
- `Player` (root) holds `PlayerData` (ScriptableObject tuning, `Scripts/ScriptableObjects/PlayerData.asset`), `PlayerTempData` (struct, runtime state) and `PlayerEvents` (struct of `Action`s).
- Every `PlayerSystem` subclass gets `player` from `transform.root`, subscribes to events in `OnEnable`, unsubscribes in `OnDisable`. Systems talk only through events.
  - `PlayerInput`: Input System callbacks -> events. Releases (`canceled`) are forwarded even while paused.
  - `PlayerMovement`: all physics. Run/jump/wall jump/gravity, grapple via `DistanceJoint2D`, pull/reel coroutine.
  - `PlayerRope` + `Objects/Rope.cs`: visual Verlet rope (LineRenderer). Rope wrap points call `OnChangeAnchorPoint`, which moves the joint anchor; that is how the player swings around corners.
  - `PlayerInteractions`: OverlapBox checks each frame for checkpoint, hazard, orb, spring, crystal layers.
  - `PlayerDeath`, `PlayerEffects`, `PlayerAnimation`: FX, respawn, visuals.
- Grapple aim: `PlayerMovement.FindGrappleTarget` (peg lock, then the exact ray, then assist rays and a thick ray) is used by both the grapple and the white aim circle. Change targeting only there so they stay the same. `CastGrappleRay` is one plain ray.
- The Peg prefab has its sprite on the root and its `Grappleable` (1.5 radius trigger, clamped to the centre) on the child `GrappleCollider`. Look both up and down when matching sprites to Grappleables.
- `Grappleable` component on grappleable colliders sets type (Platform, SemiSolid, CrumblingPlatform, Peg, Piton, Flinger, NonGrappleable) and pull type (Boost = hyperdash pull, Reel = zip to point, optional fling `boostDirection`).
- `MainMenu.GameIsPaused` is the global pause flag. Pause sets `Time.timeScale = 0`.
- `SaveSystem` lives on an object tagged `SaveManager` in **each** scene. `SaveSystem.Current` is the one in the loaded scene.

## Timers
- Most timers in `PlayerMovement.Timers` are **ints counted in FixedUpdate frames** (coyote, buffers, delays, cooldown). `accelTime` is in seconds.
- `PlayerInput` normalizes the move input: a keyboard diagonal is 0.7, 0.7, so never compare an axis with exactly 1 or -1. Use `PlayerMovement.InputX` for left/right.

## Event gotchas
- `OnGrappleButtonUp` = button lifted. `OnGrappleRelease` = grapple actually let go (after the release delay). Rope and animation listen to `OnGrappleRelease`. Do not detach visuals on button up.
- `ReleaseGrapplePoint(GameObject)` is fired by objects that vanish (crumbling platforms); movement only lets go if it is the object currently grappled.
- Hazards fire `OnDeath` every frame of overlap; `PlayerMovement.OnDeath` and `PlayerInteractions` guard against repeats.

## Feel systems (added Dec 2026)
- `HitStop.Freeze(seconds)`: freeze frames via timeScale, real-time. Never unpauses the game.
- All new tuning values are in `PlayerData` under Freeze Frames, Grapple Jump, Steering During Pull/Reel. New fields use C# initializers so the existing asset picks up defaults.

## Layers and mechanics
- Player (6) collides with Platform (7) but NOT with Bouncer (18) or most other layers, so solid mechanics (BounceBlock, BreakableWall) go on Platform. Springs use the Spring layer (17), detected by overlap in PlayerInteractions.
- Ground = Platform, SemiSolid, Crumbling. Walls = Platform. Grapple layers = Platform, NonGrapple Collider, SemiSolid, Crumbling.
- Contact normals in the player's OnCollisionEnter2D point from the other collider toward the player.

## UI
- One stylesheet, `Assets/UI/MainStyles.uss`, with the design tokens in its header comment. Use its classes; avoid inline styles in UXML. Scripts find elements by `name`, so keep names when restyling.
- The flat solid-color look is drawn by `WireframeLevel.cs` and `WireframeObjects.cs` (named after the earlier outline look). Change colors only in `LevelPalette.cs`.
- Outside Play mode `Editor/EditorFlatLook.cs` draws the same thing with the same methods, on stand-ins under one HideAndDontSave holder. Keep new visuals in those shared methods so editor and game stay the same.
- In the editor, hide old sprites with a clear `_Color` property block, not `forceRenderingOff`: that also makes them impossible to click in the Scene view.
- The owner's editor has some layers locked (Layers menu), including the player sprite's, so the player can only be selected in the Hierarchy.
- Draw order: ground edges -2, rope -1, tiles 0, object fills and edges 1 and 2, player 2 to 4. Ground edges must stay below the fills, or lines show inside the ground.
- `WireframeObjects.cs` draws the player, aim line and prefabs as solid shapes, and hides their sprites. Placed prefabs are children of `Grid/ExtraTilemap`: never skip objects just because a parent is a Tilemap or Grid.
- The player sprite has empty space around it; use the collider for the player's real size.
- `Tools > Dark Delvers > Fill Level Gaps` (Preview / Apply) fills hollow ground in `PlatformTilemap`. The tuning constants are at the top of the under-floor section. Floors and ceilings were applied to the Game scene on 2026-12-20 with the owner's yes; a new run still suggests 69 unapproved floor cells. Preview and ask again before any new Apply.
- After changing tiles from an editor script, call `TilemapCollider2D.ProcessTilemapChanges()` and then `CompositeCollider2D.GenerateGeometry()` before saving: the wireframe draws the collider paths stored in the scene.
- `ChunkManager` streams only the drawn tiles. The composite colliders stay whole (generation set to Manual, TilemapCollider2D off), so a tile changed during play does not change its collider.
- `ChunkManager.Start()` clears the tilemaps and then only keeps tiles near the player. Anything that needs the whole level must read the tilemaps before `Start()` (for example in `sceneLoaded`).

## Save file
- JSON at `Application.persistentDataPath/savefile.json`, XOR "encrypted" by default (`useEncryption` on the SaveSystem component; turn it off to read the file while developing).
- Autosaves on new checkpoint, crystal banked (landing with it), scene unload, app quit/pause. Crystals are identified by `scene:x,y` of their start position (x10 rounded), so moving a crystal in the editor makes it "new" for old saves.

## Verifying code without the Editor
- In a Linux container you can type-check scripts with the .NET SDK against the `UnityEngine.Modules` 2021.3.33 NuGet package plus small stubs for Input System, Unity.Mathematics and NaughtyAttributes (exclude `Editor/`, `UI/UGUI/`, `Tiles/TileSnapper.cs`). This catches compile errors only; feel and scene wiring still need Play Mode on the owner's PC.

## Web build
- The web build lives in the repo root: `Build/Grapple-Collab.*` and `index.html`. The file names come from the output folder's name, so build to a folder called `Grapple-Collab` outside the repo, then copy `Build/` and `index.html` over. Scenes: MainMenu and Game.
- To test it, use a local server that speaks HTTP/1.1. Python's plain `http.server` sometimes cut the big files short, and the game then hangs on the loading bar.
- A build can mark `ProjectSettings.asset` as changed with no real difference. Leave that out of commits.

## Open questions / not done yet
- See "Next steps" in `docs/CHANGELOG_CLAUDE.md`.
