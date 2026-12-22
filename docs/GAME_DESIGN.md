# Dark Delvers: Game Design Overview

A fast, fluid 2D precision platformer built around a magic tether that you grapple and pull with. Think **Celeste** movement, **Tethergeist** grappling, and **Hollow Knight** atmosphere.


---

## 1. Story in one minute

- **The Delvers** are weak, bug-like nomads who hid underground and eventually settled inside a volcano.
- They found **crystals** that make them stronger, but too many drive them mad or kill them.
- A **strange entity** (a black mist with white magical tethers, never fully seen) taught them to use crystals more safely. It created an elite, secretive order of **mages**.
- The mages create one **Dark Delver** at a time: a child from the community, transformed into a strong, long-lived leader with no memories. The mages guide this leader, who is powerful but not very smart.
- **Recently**, the current Dark Delver became addicted to crystal power, stopped listening to the mages, and began consuming people's souls to take their crystals.
- In secret, the mages created **you, the Light Delver**, to stop him. You barely escaped. Everyone else was consumed.
- **The game**: you wake up with no memories, learn to move, and feel drawn to the volcano. Along the way you learn the white tether (grapple and pull).
- **Endings**
  - **All crystals collected**: you consume the Dark Delver, turn evil like him, and survive the eruption.
  - **Not all crystals**: you consume him but are too weak. You both die in the eruption.

## 2. Player controls

| Action | Keyboard / Mouse | Notes |
|---|---|---|
| Move | A / D or Left / Right | Fast and fluid, Celeste-style |
| Jump | Space, W or Up | Variable height (release early to cut the jump) |
| Wall jump | Jump while touching a wall | |
| Fast fall | S or Down | Falls at up to 25 instead of 21.5 |
| Grapple | Left click (hold) | Shoot the tether at the mouse. Hold to hang and swing. Release to let go. A miss costs nothing |
| Pull | Right click | Celeste-hyperdash-like boost toward the grapple point |
| Grapple jump | Jump while swinging (or just after letting go) | Lets go with a small speed and height boost |
| Pause | Esc | |

Controllers are supported.

### Movement feel rules
- **Freeze frames** at the start of a grapple, the start of a pull, and the end of a grapple (a few frames, like Celeste's dash freeze).
- **Short cooldown** after grappling or pulling before you can do it again.
- **Celeste's run and air control**, scaled to our top speed. Over top speed, holding that way slows you gently; letting go stops you fast. Pulls add to the speed you already had, and after a pull or a swing the extra speed fades slowly, like a Celeste hyperdash. Swinging keeps its own original feel.
- **Jump and fall** feel like the original, with a small nudge around ceiling corners and wall slides that start slow and speed up. Turning around is quicker than starting from a stop.
- You can **steer slightly** during a pull or reel.
- The grapple and pull **recharge when you land**, or when you touch a grapple orb.

## 3. Environment mechanics (planned)

| Mechanic | What it does | Status |
|---|---|---|
| Pegs | Wall-like grapple point that gives a slight boost | Grapple type exists |
| Crumbling platforms | Disappear if you stand on (or grapple) them too long, then come back | Built |
| Grapple orbs | Give back your grapple / pull | Built |
| Springs | Height boost. Directional (sideways) springs too | Basic spring built |
| Bounce blocks | A big spring shaped like a block | Planned |
| Ferris wheel | Hold onto a part of the wheel and it spins you around | Planned |
| Zip lines | Hold a platform that carries you | Planned (Piton/reel exists) |
| Air currents | Constant push in one direction inside an area | Planned |
| Buttons | Hold down to open doors / move platforms | Planned |
| Levers | Press once to open, again to reset | Planned |
| Conveyor belts | Grapple onto them, move the mouse to drive the belt and move yourself | Planned |
| Token doors | Collect N tokens (by touching or grappling) to open a door or move a platform | Planned |
| Movable objects | Grapple and hold to drag, pull to yank toward you | Planned |
| Breakable walls | Need enough grapple or pull speed to smash through | Planned |
| Flingers | Grapple to get pulled in and flung the other way. Directional flingers aim the launch | Reel + boost direction exists |

## 4. Worlds

1. **Pebble Cave**: surface cave, cracks showing trees outside, bright god rays, dripping water, birds and bugs. Ends with a big drop.
2. **Luminous Caverns**: dark cave lit by glowing rocks and plants, glowing bugs and bats, ruins of civilization deep down. Ends with a boat ride.
3. **Volcano City**: ruins of the Delvers inside the volcano. You search for a gemstone. Ends with the cave collapsing and lava rising.

## 5. Art direction

- **Now (prototype)**: wireframe look like early Tethergeist. White glowing lines on dark backgrounds. UI is simple, white and glowing.
- **Later (final)**: soft, layered look similar to Monument Valley 3.
- **Characters**
  - Delvers: small, weak, bug-like (Hollow Knight style).
  - Dark Delver: bigger, dark grey cloak, head is black mist with only white eyes, white outline. When evil: red eyes and red glowing outline.
  - Light Delver (you): like a normal Dark Delver. With all crystals your eyes glow light blue-grey.
  - Player body: humanoid with Celeste / Hollow Knight proportions and an outline.
- **Tether**: a simple glowing white line.
- **Tiles**: the game should use half tiles (0.5 unit grid).
- **Levels**: lots of room to move, like Tethergeist speedrun spaces. Real level design comes later.

## 6. Save system

Saves to a JSON file in the game's persistent data folder. It stores: current level, last checkpoint, crystal count, which crystals were collected, total deaths, play time, and settings. You can quit and continue where you left off.

## 7. Development rules

- Keep the existing code and formatting. Fix what's there rather than rewrite.
- Ask before any major rewrite. Suggest better alternatives, but the owner decides.

## Inspiration
- Celeste (movement, freeze frames, forgiveness)
- Tethergeist (grapple, wireframe art)
- Hollow Knight (world, characters, tone)
- Monument Valley 3 (final art)
