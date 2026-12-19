# Change log (Claude)

Every change Claude makes, newest first. Each entry: what changed, why, and where.

## 2026-12-19: Owner answers applied
- Owner confirmed: a missed grapple costs nothing (`keepGrappleOnMiss` stays on).
- **Renamed the game to Dark Delvers**: main menu title, README heading, and `productName` in Project Settings. Note: `productName` is part of `Application.persistentDataPath`, so the save file location changes and any old save/settings from "Grapple Game" won't be found.
- **Rope tight mode** (owner approved): while attached and tight (`tightThreshold`, 0.98 on the adjustment curve), the rope skips the Verlet solver and is placed as straight lines through the wrap points, with point velocities kept so it moves naturally when it goes slack or is let go. Also skips locked points and guards a divide-by-zero when two wrap points overlap. (`Rope.FixedUpdate`, `Rope.AdjustRope`)

## 2026-12-19: Polish pass 1 (branch `claude/polish-pass-1`)

Code was type-checked against Unity 2021.3 assemblies (compiles). **Not yet play-tested in the Editor**; all tuning values below are first guesses meant to be adjusted in `PlayerData`.

### Grapple
- **Aim fix**: the aim direction was only updated when the mouse moved, so after the player moved the grapple went the wrong way. Pointer position is now stored and the direction recalculated at the moment of the click. Camera is cached instead of `Camera.main` every move. (`PlayerMovement.UpdateAimDirection`)
- **Hit detection fixes** (`OnGrappleButtonDown`):
  - Colliders on grapple layers without a `Grappleable` caused a NullReferenceException. Now skipped (also checks parent).
  - When every hit was a skipped semi-solid, the old code still grappled to point (0,0). Fixed.
  - `NonGrappleable` surfaces now block the grapple instead of being hooked.
  - Hits that start inside a collider (distance 0) are ignored.
  - `clampGrapple` used `min.y` for both Y limits. Now uses `min.y` and `max.y`.
  - A miss no longer uses up your grapple (`keepGrappleOnMiss`, default on). Owner confirmed this.
- **"Goes crazy when letting go at max length"**: releasing during the release delay detached the rope but left the physics joint on, so the player stayed tethered to an invisible rope. Release is now buffered and applied when the delay ends, and the rope/animation listen to a new `OnGrappleRelease` event fired only when the grapple is truly released. (`PlayerEvents`, `PlayerMovement.ReleaseGrapple`, `PlayerRope`, `PlayerAnimation`)
- **Crumbling platforms** fired `ReleaseGrapplePoint` but nothing listened, so you stayed hooked to a platform that vanished. Now passes the platform and movement lets go if it's the one you're on. (`CrumblingPlatform`, `PlayerMovement.OnReleaseGrapplePoint`)
- **Grapple cooldown** `grappleCooldownTime` (fixed frames) after grapple, miss, release and pull.
- **Rope wrapping**: unwrap now requires the rope to have swung back past the corner (bend side flipped) as well as clear line of sight. Stops the rope unwrapping early and cutting through corners. (`Rope.CheckForWrapping`, `WrapPoint.side`)
- **Rope performance**:
  - Removed `Physics2D.SyncTransforms()` from the innermost collision loop (it ran per point, per collider, per iteration).
  - Removed per-step `List` allocation in wrap checks.
  - `Debug.Log` calls in physics steps replaced by `RopeLog`, compiled out unless `ROPE_DEBUG` is defined.
  - Let-go ropes simulate with fewer sub steps (`detachedSubSteps`, 3) and stop colliding after `detachedCollisionTime` (1.5 s).
- **Glowing white tether**: `Rope` sets the line color to HDR white (`tetherColor`, toggle `useTetherColor`). Glow needs Bloom in the scene's Volume (Editor step).

### Movement feel
- **Freeze frames** (`HitStop.cs`, new): grapple start 0.033 s, pull start 0.05 s, end of a swing 0.017 s. Real-time, never unpauses.
- **Momentum modifiers** (`MovementModifier.cs`, new): stackable, exponentially fading speed carry. Pull: 2 s, decay 2.5. Swing release: +10% speed, 0.6 s. Grapple jump: 2 s. Cancelled by head-on hits, not by landing while moving sideways.
- **Grapple jump**: press jump while swinging (or within 6 frames after letting go) for +20% speed and +4 upward velocity.
- **Fluid swing**: holding the swing direction pumps the swing, strongest at low speed (`swingPumpForce`, `swingPumpBySpeed`).
- **Steer during pull/reel**: input perpendicular to the pull nudges you (`pullSteerSpeed`).
- Pull/reel coroutine now steps with `WaitForFixedUpdate` + `fixedDeltaTime` (was per render frame, so pull distance depended on frame rate).
- **Reel fixes**: grapple charge was refunded twice after a reel. Reel now times out (`maxReelTime`) instead of getting stuck on walls, and only snaps to the point if it actually reached it.
- Releasing pull restores gravity scale.

### Save system
- `GameData` now stores level, checkpoint, crystals, collected crystal IDs, deaths and play time (plus existing settings).
- `SaveSystem` restores progress in the Game scene (position at checkpoint, crystals, deaths, timer), autosaves on new checkpoint, banked crystal, scene unload and quit. Writes to a temp file then swaps it in (no corrupt saves). XOR encoding uses a StringBuilder (was O(n^2)).
- Collected crystals stay collected after reloading. Crystals only count once you land with them.
- Main menu Play continues the saved level.
- Added `ResetProgress()` for a future New Game button.

### Other fixes for smooth play
- Hazards fired death every frame of overlap (deaths counted ~25 times per death). Guarded.
- Interactions ignored while dead or paused.
- Input releases go through while paused, so buttons can't get stuck held after unpausing.
- Overlay crystal text only rebuilds when the number changes.
- `CameraMovement`: removed unused VisualScripting import, no crash if there is no Player.

### UI
- `MainStyles.uss`: white glowing text (text shadow), outlined buttons with brighter glow on hover/focus, white sliders/toggles/dropdowns.
- Main menu, settings and credits backgrounds changed from red gradient / grey to near-black. Pause overlay unchanged.

### New files
- `Assets/Scripts/HitStop.cs`, `Assets/Scripts/Player/MovementModifier.cs` (Unity creates their .meta files on import).
- `CLAUDE.md`, `docs/GAME_DESIGN.md`, `docs/CHANGELOG_CLAUDE.md`.

## Next steps (not done, need the Unity Editor)
- Half-tile grid (0.5 unit) conversion of tilemaps and player check sizes.
- Wireframe art pass (materials, tiles, player).
- New humanoid player sprite with outline.
- Bloom Volume for the glow.
- Play-test and tune every new value in `PlayerData`.
