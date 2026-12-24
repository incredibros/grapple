# Change log (Claude)

Every change Claude makes, newest first. Each entry: what changed, why, and where.

## 2026-12-24: aim circle, aim assist, peg lock, longer trail when fast, round pegs, flat particles, black edge (owner's request)
- **Aim circle:** a small white ring with a dot shows where the grapple or pull would go (`LevelPalette.aimIndicator`, size `aimIndicatorSize`). It uses the same search as the grapple (`PlayerMovement.FindGrappleTarget`), so the grapple lands on the circle (measured within 0.01). Hidden when nothing is in range (a wall 14 away shows it, 16 away doesn't, range 15), while grappled, paused, dead, frozen, on cooldown or with no charge.
- **Aim assist:** if the exact aim misses, rays 2, 4 and 6 degrees to each side are tried, then a thick ray (`aimAssistRadius` 0.4). The hit closest to your aim wins, and the exact aim always wins when it hits. A block 8 away still caught when aiming 0.3 or 0.6 above its corner, not at 1.0. Values under Aim in `PlayerData`.
- **Peg lock:** pegs, pitons and flingers within `pegLockAngle` 10 degrees of your aim, in range and in plain sight, are picked before walls. Aiming 8 degrees past a peg puts the circle on its centre. Pegs grab within a 1.5 radius, so they also catch aim a bit further off.
- The old ray code is kept as `CastGrappleRay` (one straight ray, same rules: semi-solids only from above, non-grappleable blocks, start-inside ignored). Clamping to a peg's centre moved into `FindGrappleTarget`.
- **Dash trail:** copies come closer together the faster you go: `ghostDuplicateDelay` (0.06 s) at run speed, down to `ghostFastDelay` (0.02 s) at `maxCarrySpeed`, and the trail keeps going while you still carry the pull's extra speed. Capped at `ghostMaxCount` 30. Measured over 1 s at 50 frames per second: 18 copies after a pull from rest, 25 after a pull while moving 30 (higher frame rates give more).
- **Pegs are always round:** the shape came from the sprite's name, and the peg sprite is a tilesheet piece, so all 9 pegs were squares. Now a sprite with a Peg `Grappleable` on itself, a parent or a child is a circle, in the game and in the editor. All 9 checked round.
- **Particles:** `GunShotEffect` (gun shot and death) and `GroundCollisionEffect` (landing and death) now use `FlatParticle.mat`: solid squares, no texture. Gun shot is white to the player's cyan, landing dust is the ground edge color to white and fades out. Timing, size and shape unchanged. Made by `Tools > Dark Delvers > Restyle Particles`; run it again after changing the palette.
- **Black edge:** the player's edge turns black while you can't grapple or pull (no charge, cooldown or frozen) and fades back to cyan in `noGrappleFadeTime` 0.08 s (`LevelPalette.playerEdgeNoGrapple`). The dash trail keeps its own color.

## 2026-12-23: longer wait after a grapple that connects, pulls add less when you're fast, comment cleanup (owner's request)
- **Longer wait after a grapple that connects:** new `successCooldownTime` 15 fixed frames (0.3 s). It starts when a grapple that connected ends: when you let go, when a pull or reel finishes, or when a pull is cut short. A miss still waits `grappleCooldownTime` 6 (0.12 s). Measured: after a miss you can grapple again after 6 frames, after letting go or after a pull, 15.
- **Pull boost depends on your speed:** the pull's own speed is multiplied by the new curve `pullBoostBySpeed`, using how fast you already go in the pull's direction. It is 1 at 0 and eases down to 0.25 at 40. The rule that a pull aimed your way never slows you is kept, and so is the cap of 40. Speed when the pull ends, moving that fast the pull's way before it: 0 gives 14.0, 9 gives 18.6, 15 gives 22.4 (was 25.8), 25 gives 29.8, 35 gives 38.6.
- **Comments:** removed every mention of other games from code comments, headers and tooltips under `Assets/Scripts`, and rewrote them to say what the value does. The "Celeste Run" header is now "Run". Only text changed: no field was renamed, so the values in PlayerData stay the same.

## 2026-12-22: pulls and swings keep their momentum, W and Up jump (owner's request)
Values are in `PlayerData` under Momentum. Measured in Play mode with the freeze frames off.
- **Pulls add to your speed.** The speed you had in the pull's direction is added on top of the pull (`pullCarry` 1), and half of your speed across it is kept (`pullPerpKeep` 0.5). A pull aimed the way you are moving never makes you slower; aimed against your motion it starts from the pull's own speed. Capped at `maxCarrySpeed` 40. Example, pulling while already moving 15 the same way: 25.8 sideways after the pull, before it was 12.5 whatever you did.
- **Pulls fade out like a hyperdash.** The extra speed fades at `carryAirDecel` 12 per second in the air and `carryGroundDecel` 40 on the ground. With nothing held you slowly come to a stop (from rest: 12.5 to 0 in about 1 s); holding the way you are going it fades to run speed and stays there. Steering against it brakes as usual. This replaces `pullKeepTime`, which held you at 9 for a second.
- **Swing releases keep their speed (the bug).** After letting go, the normal run code took over at once. With nothing held it braked you to 0 at full run acceleration, and holding the swing direction cut you to 9 within 0.3 s. The release delay, the joint and the freeze frames were not the problem: you let go at the speed of the swing. Now a release uses the same slow fade as a pull. Fast swing let go at 19.4: 0.3 s later it was 0 with nothing held and 9.0 holding forward; now 15.5 for both, and you stop after about 1.6 s or settle at 9 after about 1 s. Holding the other way still brakes like before.
- **W and Up arrow jump** (added to the Jump action next to Space). They are still "up" in Move, which only steers pulls.
- **Diagonal input fix:** the move input is normalized, so holding W or S with left or right gave only 70% of the run speed. Running, swinging, wall grabs and jump pushes now use the direction as full -1, 0 or 1 (`InputX`).

## 2026-12-22: movement closer to the original, on the new system (owner's request)
- **No floaty jump:** `peakGravityMultiplier` 0.5 to 1 (off). A held jump is 2.32 high and lasts 0.58 s again, exactly like v0.1.87.
- **Quicker turning:** new `turnAccel` 150, used instead of `runAccel` when you reverse. Turning now stops your forward speed in 0.06 s on the ground and in the air, the same as v0.1.87 (it was 0.10 and 0.16 s), and you are back at full speed in 0.16 s (v0.1.87: 0.40 s). `airMult` 0.65 to 1, so the air feels like the ground. Starting from a stop is unchanged (0.10 s).
- **Faster falling:** `maxFallSpeed` 13 to 21.5 (v0.1.87 really fell at 21.6), `maxFastFallSpeed` 20 to 25 holding down (v0.1.87: 23.1).
- Kept from the new system: Celeste's run, pulls that keep their speed (7.3 units instead of 5.2), corner correction, 3-frame jump delay, the slow-start wall slide.
- The automatic player still finishes the same 9 stretches; all 14 springs and the grapple jump work. `Build/` was rebuilt.

## 2026-12-20: Celeste's jump and fall feel (owner's request)
All values are in `PlayerData` under Jump.
- **Top of a jump:** gravity is halved while you hold jump and move up or down slower than 4 (`peakGravityMultiplier`, `peakSpeed`). Not while grappled, sliding or holding down. A held jump goes 2.51 high instead of 2.32 and stays near the top for 0.30 s instead of 0.20. A tapped jump is unchanged.
- **Fall speed:** 13 normally, 20 while holding down (`maxFastFallSpeed`). The limit moves between them at 30 per second, so letting go of down slows you back to 13. After a pull that goes faster than the limit you brake to it instead of stopping at it at once.
- **Fast fall fix:** holding down together with left or right now counts. It needed exactly straight down before.
- **Jump again sooner:** `jumpDelayTime` 12 to 3 frames. A jump pressed 0.04 to 0.2 s after a ground jump beside a wall was ignored; now it gives a wall jump. Pressing jump as fast as possible gave no mid-air jumps.
- **Corner correction:** if your head would clip the edge of solid ground by up to 0.3, you are moved sideways around it (`cornerCorrection`, 0 = off). Uses `ceilingLayer`, so semi-solids and crumbling platforms are not affected.
- **Wall slide:** starts at 2.5 and rises to 13 over 1.2 s (`startWallSlideSpeed`, `maxWallSlideSpeed`, `wallSlideTime`). Grabbing a wall while falling brakes you to about 4 in 0.12 s; before it was 15. Holding down skips the slide.
- The automatic player still finishes the 9 stretches it could finish before. Springs (14) and crumbling platforms (9) work as before.
- `Build/` was rebuilt with this change.

## 2026-12-20: Celeste movement kept, switch removed, pull keeps its speed (owner's request)
- Removed the `celesteRun` switch and the old run code (`FindAcceleration`). `LateralMovement` now picks between `RunMovement` (Celeste) and `SwingMovement` (the original force, only for swinging). The original is still in git at v0.1.87.
- **Pull fix:** for 1 second after a pull (`pullKeepTime`) you keep its speed without holding a direction: it eases down to top speed and stays there. Steering against it brakes as usual, and on the ground you slide to a stop. Before, letting go of the keys killed the pull almost at once.
- In the `accels` list only Swing, and the Pull curve for the dash trail, are still used.
- **Measured:** a pull with nothing held travels 7.4 units in 0.76 s (2.0 before the fix, 5.2 in v0.1.87). Holding forward: 7.5. Running, jumping and holding forward during a pull are the same as before this change.
- `Build/` was rebuilt with this change.

## 2026-12-20: Celeste's lateral movement (owner's request)
- Running and air control now use the rule from Celeste's `NormalUpdate`: speed moves toward top speed by a fixed amount each step (`PlayerMovement.CelesteRun`). Going over top speed while holding that way slows you more gently.
- The numbers are Celeste's, scaled so its top speed of 90 is our `moveSpeed` 9: `runAccel` 100, `runReduce` 40, `airMult` 0.65, `jumpHBoost` 4, `wallJumpForceTime` 8 frames (0.16 s). They are in `PlayerData` under Celeste Run.
- Jumps add a small push in the held direction. Wall jumps leave at 13 instead of 9 and keep you moving away from the wall for 0.16 s if you hold a direction.
- Swinging keeps the original code, because Celeste has no swinging. Jump height, gravity, pull speed and everything else are unchanged.
- The original v0.1.87 code is still there: turn off `celesteRun` in `PlayerData` to use it. With it off, run, turn, stop, jump and an unsteered pull measured the same as v0.1.87.
- **Measured** (original, then Celeste): standstill to 8.5: 0.22 s, then 0.10 s. Full stop on the ground: about 0.22 s, then 0.10 s. Time to stop moving forward when turning around in the air: 0.06 s, then 0.16 s. Pull without holding a direction: 5.2 units of travel in 0.76 s, then 2.0. Pull while holding forward: 8.1, then 7.5.
- The automatic player still finishes the same 9 of 12 stretches between checkpoints; the other 3 were not run again. All 14 springs and 9 breakable platforms work.
- `Build/` was rebuilt with this change.

## 2026-12-20: Momentum code removed, movement matches v0.1.87 exactly (owner's request)
- `LateralMovement`, `FindAcceleration`, gravity and the ground and wall checks in `PlayerMovement.cs` are the same text as in v0.1.87 (`main`), and `PlayerData.asset` is the same file.
- **Removed:** the momentum modifiers (`MovementModifier.cs` and everything that used it), the swing push (`SwingPump`), the speed boost on letting go of a swing, and their `PlayerData` fields. The switches from the entry below are gone with them.
- **Kept:** grapple jump, steering during a pull, freeze frames, grapple cooldown, springs, bounce blocks and breakable walls.
- **Measured** in Play mode against the real v0.1.87 script, freeze frames off: run, turn, stop, jump, air control, wall jump, pull, swing and letting go all had zero speed difference.
- `Build/` was rebuilt with this change.

## 2026-12-20: Back to the original accelerations (owner's request)
- The acceleration numbers had never changed. Three extras from polish pass 1 changed the feel, and they are now off: momentum modifiers (speed from pulls, releases and grapple jumps faded more slowly), the 10% speed boost when letting go of a swing, and the extra push while swinging.
- No code was deleted. Turn them back on in `PlayerData`: `useMomentumModifiers`, `grappleReleaseBoost` (was 0.1), `swingPumpForce` (was 6). (`PlayerData.cs`, `PlayerData.asset`, `PlayerMovement.cs`)
- Kept: grapple jump, steering during a pull, freeze frames, the grapple cooldown.
- **Measured** in Play mode against the real v0.1.87 `PlayerMovement`, same spots and inputs, freeze frames off: running, stopping, pull, swing and letting go had no speed difference.
- Without momentum, a sideways spring or bounce block loses its speed faster. None are placed in the level yet.
- `Build/` was rebuilt with this change.

## 2026-12-20: New web build
- `Build/` and `index.html` in the repo root are replaced with a WebGL build of this version.
- Tested in a browser from a local server: the title screen, New Game, No, Yes and Esc in the question box, pausing, Continue after reloading the page, and that Yes erases the progress. Frame rate was not measured in the web build.

## 2026-12-20: Menu fixes found while testing the web build
- **Fixed:** going back to the title screen before the first checkpoint did not save, so Continue was missing. The pause menu now saves before it leaves. (`PauseMenu.cs`)
- **Fixed:** Esc in the "Erase your progress?" box also opened the options. (`MainMenu.CloseConfirm`, `SettingsMenu.OnMenuDown`)
- **Fixed:** the text glow was cut off in a square around each letter. The glow is now smaller. The question box is wider, so the question fits on one line. (`MainStyles.uss`)

## 2026-12-20: Play-through pass
- Tested in Play mode with a script that uses the game's own controls. All 13 checkpoints: safe landing, player in the middle of the screen. 14 of 14 springs launch and give the grapple back. 9 of 9 breakable platforms break and come back. 47 of 47 swings under filled ceilings attach, and the player never ends up inside a wall.
- An automatic player, retrying from where it got to, finished 9 of the 12 stretches between checkpoints. Not finished by it, so these need a person: (196.5, 14.5) to (226.5, 25.5), (320.5, 4.5) to (322.5, 28.5), and (412.5, 32.5) to (457.5, 22.5).
- **Fixed:** an error when the rope wrapped around a corner while stretched past its length, which could also interrupt letting go. (`Rope.FindValuesForWrapPoint`)
- **Fixed:** dying before the first checkpoint now puts you back where the level starts instead of at (0, 0). (`PlayerDeath`)

## 2026-12-20: New Game and Continue on the title screen
- With a save, the title screen shows Continue and New Game. Without one it shows only New Game.
- New Game asks "Erase your progress and start over?" first when there is a save (No is selected by default, Esc goes back). Yes clears the checkpoints, crystals, deaths and timer with `SaveSystem.ResetProgress`, keeps the settings, and starts at the beginning. (`MainMenu.cs`, `MainMenuVT.uxml`, `.dialog` in `MainStyles.uss`)
- The Continue button is still named `Play` in the UXML.

## 2026-12-20: Tile loader lag fixed
- **Cause:** at every chunk border `ChunkManager` cleared all tilemaps, put thousands of tiles back one at a time, and the colliders were rebuilt from scratch.
- **Fix, in place:** only chunks that enter or leave the range are changed, with one `SetTiles` call per tilemap per chunk from arrays made at the start (`ChunkSplitter.GetBatchesInChunk`). Chunks stay loaded until they are one chunk past the range (`unloadMargin`), so going back and forth over a border loads nothing.
- **Colliders are no longer streamed:** they keep the whole level's shape saved in the scene, so ground and grapple points never disappear and nothing is rebuilt.
- **Measured** in the editor, crossing the whole level (1837 frames, 44 borders): frames over 33 ms went from 44 to 3, and the slowest 1% from 50 ms to 4 ms. The 3 left move around between runs and also happen with streaming turned off, so they are not from the loader.

## 2026-12-20: The player starts on the flat part
- Moved the Player in the Game scene from (61.5, 3.5) to (-8.5, -0.5), on the long flat floor right of the first pillar.
- A save with a checkpoint still loads at that checkpoint. There is no New Game button yet (`SaveSystem.ResetProgress` exists but nothing calls it).
- Checked in Play mode with an empty test save: the player stands on the floor and does not die.

## 2026-12-20: The editor shows the same look as Play mode
- New `Editor/EditorFlatLook.cs` draws the edges, semi-solid strips, objects and player in the Scene view with the same code as Play mode, on hidden stand-ins that are never saved and are removed before Play. Painted tiles show at once, ground edges follow about 0.15 s later, and placed, moved or deleted objects update by themselves.
- The level's tilemaps use new materials in `Assets/Graphics/FlatLook`, and the camera background is saved as the dark game background.
- Menu `Tools > Dark Delvers > Flat Look`: Show in Editor (on/off), Refresh, and Set Up Tilemaps in This Scene (for new levels).
- Not covered: the glow (Play mode only), prefabs opened on their own, and icons in the Tile Palette and Project window.
- Checked: pictures of 4 spots match Play mode, opening the level does not mark it as changed, nothing generated is saved, and clicking and box select work on objects.

## 2026-12-20: Floor springs give the grapple back
- Springs made from the Spring prefab (all 14 in the level, all pointing up) now give the grapple back when they launch you, if it was used, like landing does. (`PlayerMovement.OnSpringActivated`)
- Springs with a `Spring` component are unchanged: they follow their own `refillGrapple` checkbox, on by default.
- Checked in Play mode: with no grapple left, touching the spring at (178.5, 12.5) gives it back in the air.

## 2026-12-20: Ceilings filled in (Game scene)
- At the owner's request, solid ground above the ceilings, up to 8 cells thick like the floors: 3043 cells. Every other tile is unchanged, and no filled cell is within 16 cells of an object (measured through open air).
- Left open on purpose: a tower on top of the floating rock near x 60..65, and two small niches next to a passage (x 362..365, y 33..35, and one cell at 365, 57).
- `FillLevelGaps` has a third pass for ceilings, and skips ground that is already thick enough, because running it twice used to add another 8 rows under every floor. It still suggests 69 cells under floors (near x 276 and x 519..528) that were not approved, so they were not applied.

## 2026-12-20: Solid-color look for level, objects and player
- The owner asked for solid colors like the level map picture instead of outlines only. Ground is slate gray with a light edge, spikes red, semi-solids orange, checkpoints green, crystals magenta, orbs blue, springs yellow, breakable platforms gray (red while crumbling), pegs, piton and flinger light gray.
- All colors are in the new `LevelPalette.cs`. Tiles are drawn by their own tilemaps with the new `DarkDelvers/FlatColor` shader (`Assets/Resources/DarkDelversFlatColor.shader`), so `ChunkManager` still streams them. Edge lines are drawn under the fills, which removes the lines inside the ground where full and half tiles meet. (`WireframeLevel.cs`)
- Objects are solid shapes with a lighter edge. The player is a near-white hooded figure with a cyan edge and dark eyes, the size of the hitbox. The dash trail is a fading cyan copy of that shape. (`WireframeObjects.cs`)
- Checked in Play mode: 60 objects filled (plus the aim line), no old sprites showing, breakable platform cycle, dash trail cleanup.

## 2026-12-20: Test pieces deleted, level filled in (Game scene)
- **Deleted two test pieces** at the owner's request: the small floating room near the start (x 71..80, y 39..55; 55 tiles, 1 checkpoint) and the whole separate area under the main level (x 140..452, y -138..-61; 1247 tiles and 22 objects: 8 springs, 5 checkpoints, 4 orbs, 4 pegs, 1 breakable platform).
- **Fill applied** after the owner approved the preview pictures: 4965 cells (183 in closed pockets, 4782 under floors). Every other tile is unchanged.
- `FillLevelGaps` now looks 13 cells below the lowest tile, so the lowest floor gets its full depth of ground.
- Checked in Play mode: the start and all 13 remaining checkpoints, no one stuck in ground and no deaths.

## 2026-12-20: Fill Level Gaps, under-floor pass rewritten (applied in the entry above)
- Fills straight down from the bottom of each floor, up to 8 cells, and leaves 4 cells of headroom above lower routes. Ceilings are told apart from floors by which side is closer to the route. Thin slits are closed, narrow teeth and floating pieces removed. (`FillLevelGaps.cs`)
- **Fixed in Apply**: the collider is now refreshed after the tiles are placed. Without that the saved scene kept the old outlines, so the level still looked hollow in Play mode.
- Tried on a temporary copy of the Game scene: 6980 cells (187 in closed pockets, 6793 under floors), none on spikes, semi-solids or ground, none floating, none within 16 cells of an object through air. The real level is unchanged until the owner has seen the pictures and agreed.

## 2026-12-20: Wireframe dash trail
- The dash trail is now a fading copy of the player's outline instead of the old character. (`Ghost.cs`, `WireframeObjects.OutlineGhost`)

## 2026-12-20: Wireframe player, aim line and objects (round 5)
- **Wireframe objects**: new `WireframeObjects.cs` draws the player (hood, cloak, eyes), the aim line (the old gun), checkpoints, springs, orbs, crystals, pegs, piton, flinger and breakable platforms as outlines, and hides their sprites in Play mode. Outlines follow each sprite's color and on/off state, so breakable platforms still turn red, vanish and come back.
- **Semi-solids** are all drawn as the same strip, 0.2 units high. (`WireframeLevel.cs`)
- **Two fixes to the first version of `WireframeObjects`**: it skipped everything under a Tilemap, which is every placed prefab (they are children of `Grid/ExtraTilemap`); and it sized the player from the sprite, which has empty space around it, so the body was about twice too big and sank into the floor. The body is now sized from the player's collider.
- **Fill Level Gaps tool** added (`Assets/Scripts/Editor/Tools/FillLevelGaps.cs`), but **the fill has NOT been applied**. The preview (3202 cells: 187 in closed pockets, 3015 under floors) leaves floating pieces and bare stretches of floor, and no setting of its constants fixes that. The level tiles are unchanged.
- Checked by playing the Game scene in Unity batch mode: 85 objects outlined with no old sprites showing, aim line follows the aim, breakable platform cycle, and visited checkpoints still listed after saving and reloading the scene. The dash trail still showed the old character art; fixed in the entry above.

## 2026-12-20: Checkpoints list and wireframe look
- **Pause > Checkpoints** lists every checkpoint reached this level, in order, and teleports you there without counting a death (new `OnTeleport` event, then `OnRespawn`). Visited checkpoints are saved in the save file. (`PauseMenu.cs`, `PauseVT.uxml`, `PlayerMovement.cs`, `PlayerInteractions.cs`, `SaveSystem.cs`)
- **Wireframe look**: `WireframeLevel.cs` draws every tilemap that has a `CompositeCollider2D` as glowing outlines (platforms white, semi-solids dim white, hazards red), hides the tile art and makes the camera background dark. `WireframeLevel.Enabled = false` turns it off.
- **Fix to the wireframe**: outlines are built inside `sceneLoaded`, before any `Start()`. The first version waited for a physics step, but by then `ChunkManager.Start()` has cleared every tile far from the player, so most of the level would have had no outlines.
- Checked by playing the Game scene in Unity batch mode: outlines at spawn and at the farthest checkpoint, checkpoint teleport (no death added), one-way breakable platforms, Options sliders inside the panel. Menus were measured, not seen.

## 2026-12-20: Owner feedback after play-test
- **Half-tile conversion and converter tool reverted** at the owner's request. Tile maps stay as before: the full `Grid` and the `HalfGrid` are both used.
- The `Grappleable` fix on the half tilemaps (`8a7f944`) was reverted with it, so `HalfPlatformTilemap` and `HalfSemiSolidTilemap` are again not grappleable, same as before.
- Removed the main menu subtitle. (`MainMenuVT.uxml`)
- Options panel fitted to the 1080p screen: smaller rows and margins, fixed label column, controls shrink to fit, overflow hidden. (`MainStyles.uss`)
- Breakable (crumbling) platforms are now one-way like the normal semi-solids: pass through from the sides and below, land on top. They were solid on every side. Added a `PlatformEffector2D` with the same settings as `SemiSolidTilemap`. (`CrumblingPlatform.prefab`)
- The half-size ground and semi-solid tiles already in the level are now grappleable, at the owner's request. Added `Grappleable` to `HalfPlatformTilemap` and `HalfSemiSolidTilemap` with the same settings as the full-size maps; no tiles changed. This replaces the fix that was reverted above. (`Game.unity`)

## 2026-12-19: Round 2 (branch `claude/polish-pass-1`, commit 3)
Type-checked against Unity 2021.3 assemblies; not play-tested yet.

### Rope
- **Let-go rope moved in slow motion** (owner report): loose ropes ran 3 sub steps but split velocity by 10, so they moved at ~30% speed. Velocity and gravity are now split by the sub steps that actually run. (`Rope.ChangeVelocities`)
- **Rope stuck inside walls** (owner report): when a point ended up fully inside a collider, the old fallback pushed it away from the collider's pivot (the tilemap origin), often deeper in. Now it backs out the way it came in, or probes 8 directions for the nearest surface (`TryFindExit`, `exitProbeDistance`). Fast points also sweep from their last position so they can't skip through thin walls. Loose ropes keep colliding for their whole life (`detachedCollisionTime` now 999).

### UI (one consistent style)
- `MainStyles.uss` rewritten as a small design system: one type scale (160/96/48/34/26), one spacing scale (8/16/24/48/96), one set of whites. Classes: `container`, `background(--dim)`, `menu`, `panel`, `button-row`, `header`, `subtitle`, `page-title`, `section-label`, `body-text`, `buttons(--small)`, `settings-row`, `counter`.
- All five UXML screens now use those classes instead of one-off inline styles and absolute pixel positions. Element names that scripts look up are unchanged.
- Settings grouped into Display / Audio / Gameplay. Fixed "Qaulity" typo. Pause title "Paused". Main menu subtitle "follow the tether".
- **Fix**: sliders had `picking-mode="Ignore"`, so the mouse could not drag them. Removed.
- Crystal counter (HUD and pause) now a glowing diamond icon + number, in the same style.

### Glow / Bloom
- HDR turned on in all six URP pipeline assets.
- `GlowSetup.cs` (new): after each scene loads, turns on post processing for the main camera and, if the scene has no Volume, adds a global Bloom volume (intensity 1.2, threshold 0.9, scatter 0.6). Add your own Volume to a scene to tune by hand; the script then leaves it alone.

### New mechanics
- **Directional springs**: optional `Spring` component (direction, force, keep perpendicular speed, refill grapple, cooldown). Springs without it behave as before. `OnSpringActivated` now passes the spring object.
- **Bounce blocks**: `BounceBlock` on a solid Platform-layer collider launches you away from the face you hit, keeps most of your speed along the face, refills the grapple, small freeze.
- **Breakable walls**: `BreakableWall` breaks when you hit it faster than `requiredSpeed` (12; run is 9, pull ~14); you keep 85% of your speed and go through. Comes back on respawn.
- Editor menu **GameObject > Dark Delvers >** Spring (Up), Spring (Right), Bounce Block, Breakable Wall: creates each one ready to use, snapped to the half grid.
- Fix: impact speed is now recorded even during a pull (FixedUpdate returned before recording it).
- `TileSnapper.cs`: `using UnityEditor` wrapped in `#if UNITY_EDITOR` so player builds don't fail on it.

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
- Half-tile grid (0.5 unit) conversion of tilemaps and player check sizes (plan proposed to owner, waiting on answer).
- Wireframe art pass (materials, tiles, player).
- New humanoid player sprite with outline.
- Play-test and tune every new value in `PlayerData`.
