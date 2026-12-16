# Explosion (URP)

The same four-layer explosion in two versions:

- **Particle System version:** budgeted for mobile and built entirely by a menu item.
- **VFX Graph version:** budgeted for PC and consoles. A menu item sets it up, and you wire the graph by hand with the guide below, because VFX Graph has no public API for building graphs from code.

Requires the Universal Render Pipeline (URP 12 or newer, set as the active pipeline). The VFX Graph version also needs the Visual Effect Graph package and a platform with compute shaders, which rules out most phones and WebGL. Built from the explosion recipe in the `scenario-unity-vfx` agent skill (scenario-labs/skills, MIT). Neither version has been compiled or previewed in Unity yet.

Both versions share the same design. Four layers each have one job:

| Layer | Blend | Job |
| --- | --- | --- |
| Flash | Additive | a big soft glow that reads as the moment of impact |
| Fireball billow | Additive, 4x4 flipbook | the fireball: grows, then erodes on a decelerating flipbook |
| Sparks | Additive, stretched | fast debris that shrinks while the fire grows |
| Smoke | Alpha, 2x2 variants | a dark body drawn behind the fire that rises and fades |

Both are authored at a 1 m radius, so scaling the root makes the fireball's edge match the damage radius. Neither uses a linear curve: sizes ease out and the flipbook decelerates.

Import the sample first: Package Manager > VFX Toolbox > Samples > Explosion (URP) > Import. Everything the menu items generate goes into a `Generated` folder next to this README.

## Particle System version (mobile)

Run **Tools > VFX Toolbox > Samples > Build Explosion Prefab**. It creates `FX_Explosion.prefab` with its textures and materials. Run it again to rebuild; it overwrites the same assets.

| Layer | Particles | Life |
| --- | --- | --- |
| Flash | 1 | 0.12 s |
| Fireball_Billow | 7 to 9 | 0.35 to 0.55 s |
| Sparks | 12 to 18 | 0.25 to 0.7 s |
| Smoke | 3 | 0.7 to 1.1 s |

Budget: at most 47 live particles and 4 draw calls per explosion. Each renderer's Max Particle Size is 0.35, so a close explosion can't fill the screen. On mobile the Flash layer also fakes bloom, since low-end devices run without post-processing. The whole effect is gone after 1.4 s, then the root destroys itself.

```csharp
ExplosionFX.Spawn(explosionPrefab, hit.point, hit.normal, damageRadius);
```

`Spawn` lifts the explosion a quarter of its radius along the surface normal, so the billows aren't cut by the ground. Every layer uses an automatic random seed, so consecutive explosions differ. For frequent explosions, pool instances and replay them with `Clear()` and `Play()` instead of spawning new ones.

For PC, the skill's kit uses a Max Particle Size of 0.5 on each renderer, bigger bursts (billow 10 to 12, smoke 7 to 9) and larger smoke (0.9 to 1.3).

## VFX Graph version (PC and console)

### 1. Set it up

Run **Tools > VFX Toolbox > Samples > Set Up VFX Graph Explosion**. It:

- generates the four textures (the same ones as the Particle System version)
- copies Unity's stock **Simple Burst** graph template to `VFX_Explosion.vfx`. If that file already exists, it is kept, so your wiring is never overwritten.
- saves `FX_Explosion_VFXGraph.prefab` (a Visual Effect plus `ExplosionVFX`), then opens the graph

Turn on Bloom in your scene's Volume. This version relies on HDR colors and bloom for its glow.

### 2. Build one system, then duplicate it

The template holds one system: Spawn > Initialize > Update > Output. For each layer:

- **Spawn:** keep only a **Single Burst** block.
- **Initialize:** set **Capacity**, **Bounds Setting Mode** = Manual (Center 0,0,0, Size 6,6,6) and **Space** = Local (the label at the top right of the context).
- **Blocks:** add them with right-click > Create Block, then type the search word in bold below.
- **Over-life blocks:** set **Composition** = Multiply in the Inspector, or they overwrite the starting value.
- **Output:** rename it to the layer's name (right-click > Rename), so Output Render Order is readable.

Build the Fireball system first. Then select its four contexts, press Ctrl/Cmd+D to duplicate them, and edit the copy for the next layer. In the tables, "random" means the block's Random mode (Uniform) with the given min and max.

**Fireball** (Output: Additive, texture `T_Explosion_Billow_4x4`)

| Context | Setting or block | Value |
| --- | --- | --- |
| Spawn | **Burst** (Single Burst) | count 10 to 12, delay 0 |
| Initialize | Capacity | 16 |
| Initialize | **Lifetime** (Set Lifetime, random) | 0.35 to 0.55 |
| Initialize | **Sphere** (Set Position, Shape: Sphere) | radius 0.3, volume |
| Initialize | **Direction & Speed** (Velocity from Direction & Speed, Random Direction) | speed random 0.6 to 1.6 |
| Initialize | **Size** (Set Size, random) | 0.7 to 1.0 |
| Initialize | **Angle** (Set Angle.Z, random) | 0 to 360 |
| Update | **Linear Drag** | 4 (a starting value: VFX Graph's drag differs from the Particle System's) |
| Output | UV Mode | Flipbook Blend, Flip Book Size 4 x 4 |
| Output | **Tex Index over Life** | curve from 0 to 15, steep at the start and flat at the end |
| Output | **Size over Life** (Multiply) | curve from 0.7 to 1.1, easing out |
| Output | **Color over Life** (Multiply) | pale yellow, alpha 0 at 0% > yellow, alpha 1 at 8% > orange, alpha 0.9 at 45% > deep red, alpha 0 at 100%; HDR intensity about 2 |

**Sparks** (Output: Additive, texture `T_Explosion_Spark`)

| Context | Setting or block | Value |
| --- | --- | --- |
| Spawn | **Burst** | count 40 to 60 |
| Initialize | Capacity | 64 |
| Initialize | **Lifetime** | random 0.25 to 0.7 |
| Initialize | **Sphere** | radius 0.2 |
| Initialize | **Direction & Speed** | speed random 4 to 10 |
| Initialize | **Size** | random 0.06 to 0.12 |
| Initialize | **Color** (Set Color, random) | yellow (1, 0.85, 0.45) to orange (1, 0.45, 0.08), HDR intensity about 3 |
| Update | **Gravity** | (0, -7.8, 0) |
| Update | **Linear Drag** | 2 |
| Output | Orient | Along Velocity |
| Output | **Scale.Y** (Set Scale.Y) | 1 + 0.6 x speed (operators: Get Attribute velocity > Length > Multiply 0.6 > Add 1); stretches fast sparks |
| Output | **Size over Life** (Multiply) | curve from 1 to 0.3, easing in |
| Output | **Alpha over Life** (Multiply) | 0 > 1 at 2% > 0 |

**Smoke** (Output: Alpha, texture `T_Explosion_Smoke_2x2`)

| Context | Setting or block | Value |
| --- | --- | --- |
| Spawn | **Burst** | count 7 to 9, delay 0.05 |
| Initialize | Capacity | 16 |
| Initialize | **Lifetime** | random 0.7 to 1.1 |
| Initialize | **Sphere** | radius 0.35 |
| Initialize | **Direction & Speed** | speed random 0.4 to 1.2 |
| Initialize | **Size** | random 0.9 to 1.3 |
| Initialize | **Angle** | random 0 to 360 |
| Initialize | **Color** | random dark brown (0.1, 0.08, 0.07) to (0.18, 0.15, 0.13), not HDR |
| Initialize | **Tex Index** (Set Tex Index, random) | 0 to 3.99, one fixed variant per particle |
| Update | **Gravity** | (0, 0.6, 0), a slow rise |
| Update | **Linear Drag** | 1.5 |
| Output | UV Mode | Flipbook, Flip Book Size 2 x 2 (no blending: the cells are variants, not frames) |
| Output | **Size over Life** (Multiply) | curve from 0.6 to 1.3, easing out |
| Output | **Alpha over Life** (Multiply) | 0 > 0.6 at 12% > 0 |

**Flash** (Output: Additive, texture `T_Explosion_Glow`)

| Context | Setting or block | Value |
| --- | --- | --- |
| Spawn | **Burst** | count 1 |
| Initialize | Capacity | 1 |
| Initialize | **Lifetime** | 0.12 |
| Initialize | **Size** | 2.4 |
| Initialize | **Color** | (1, 0.75, 0.4), HDR intensity about 4 |
| Initialize | remove the position and velocity blocks | the flash stays at the center |
| Output | **Size over Life** (Multiply) | curve from 0.55 to 1, easing out |
| Output | **Alpha over Life** (Multiply) | 1 > 0 |

The HDR intensities, the 40 to 60 sparks and the bounds size are starting values for PC, not measured. Tune them against your Bloom settings.

### 3. Draw order, compile, test

1. Select `VFX_Explosion.vfx` in the Project window. In the Inspector's **Output Render Order**, order the outputs so Smoke draws first (behind), then Fireball, then Sparks, then Flash (on top). If they look reversed in the Scene view, reverse the list.
2. Click **Compile** in the graph toolbar, then save with Ctrl/Cmd+S.
3. Drag `FX_Explosion_VFXGraph.prefab` into a scene and enter Play mode. To replay while editing, attach the graph to the scene object (graph toolbar) and use the VFX Control panel.
4. Check the bounds: with the camera close, turn away and back. The explosion shouldn't pop. The 6 m manual bounds cover sparks thrown about 2 to 3 m at radius 1.

### Use it in gameplay

```csharp
ExplosionVFX.Spawn(explosionGraphPrefab, hit.point, hit.normal, damageRadius);
```

It works like the Particle System version. The instance plays from the Visual Effect's initial event (OnPlay) and is destroyed after 1.6 s. For pooled instances, call `Replay()`, which reinitializes the effect and plays it again.
