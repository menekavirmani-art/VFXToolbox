# Explosion (URP)

The same four-layer explosion in four versions:

- **Particle System version:** budgeted for mobile and built entirely by a menu item. Runs on every phone.
- **Web version:** the Particle System version prepared for Unity's Web (WebGL) player, with shader warm-up and a pool.
- **VFX Graph version (PC and console):** a menu item sets it up, and you wire the graph by hand with the guide below, because VFX Graph has no public API for building graphs from code.
- **VFX Graph version (mobile):** the same graph cut down to the Particle System version's budget, for high-end phones that run VFX Graph.

Requires the Universal Render Pipeline (URP 12 or newer, set as the active pipeline). The VFX Graph versions also need the Visual Effect Graph package and a platform with compute shaders. On phones that means Metal on iOS and Vulkan on recent high-end Android devices only; WebGL is out. Built from the explosion recipe in the `scenario-unity-vfx` agent skill (scenario-labs/skills, MIT). Neither version has been compiled or previewed in Unity yet.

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

## VFX Graph version (mobile)

Use this only if your minimum devices run VFX Graph (see the requirements at the top). For every other phone, ship the Particle System version: it looks the same and has the same budget.

### 1. Set it up

Run **Tools > VFX Toolbox > Samples > Set Up VFX Graph Explosion (Mobile)**. It works like the PC menu item, with its own files, so both can live in one project:

- `VFX_Explosion_Mobile.vfx`, copied from the Simple Burst template (kept if it already exists)
- `FX_Explosion_VFXGraph_Mobile.prefab`, with the same `ExplosionVFX` glue

### 2. Wire it like the PC graph, with these changes

Follow the PC guide's step 2 and step 3 exactly, then apply this table. Everything it doesn't mention stays as in the PC tables.

| Layer | Setting or block | PC value | Mobile value |
| --- | --- | --- | --- |
| All | Initialize: Bounds Size | 6, 6, 6 | 4, 4, 4 (sparks fly less far, see below) |
| Fireball | Spawn: Burst count | 10 to 12 | 7 to 9 |
| Fireball | Capacity | 16 | 10 |
| Fireball | Color over Life: HDR intensity | about 2 | 1 (no HDR: don't count on Bloom) |
| Sparks | Spawn: Burst count | 40 to 60 | 12 to 18 |
| Sparks | Capacity | 64 | 20 |
| Sparks | Direction & Speed | 4 to 10 | 3 to 7 |
| Sparks | Color: HDR intensity | about 3 | 1 |
| Smoke | Spawn: Burst count | 7 to 9 | 3 |
| Smoke | Capacity | 16 | 4 |
| Smoke | Size | 0.9 to 1.3 | 0.8 to 1.1 |
| Flash | Color: HDR intensity | about 4 | 1, and set Alpha over Life to start at 0.9: the flash is the fake bloom |
| Additive outputs (Fireball, Sparks, Flash) | Output: Sort | Auto | Off (additive layers don't need sorting; each sort costs a GPU pass) |
| Fireball and Smoke | Output: **Camera Fade** block | none | Fade Mode Alpha, Faded Distance 0.5, Visible Distance 1.5 |

Why these:

- **Same particle counts as the Particle System version:** at most 9 + 18 + 3 + 1 = 31 particles per explosion (35 capacity slots) and 4 outputs.
- **No HDR:** low-end tiers often run without post-processing, so the glow comes from the additive layers, mostly the Flash, as in the Particle System version. If your mobile tier does run Bloom, raise the intensities a little and check on device.
- **Camera Fade instead of Max Particle Size:** VFX Graph has no Max Particle Size. Fading the two big layers near the camera keeps a close explosion from filling the screen, which costs more on phones than particle counts do.
- **Capacity near the alive count:** memory is capacity times stored attributes, so the spare slots are kept small.

The values are starting points derived from the Particle System version, not measured on a device.

### 3. Use it, with a fallback

```csharp
// VFX Graph needs compute; fall back to the Particle System prefab on phones without it
if (SystemInfo.supportsComputeShaders)
    ExplosionVFX.Spawn(explosionGraphMobilePrefab, hit.point, hit.normal, damageRadius);
else
    ExplosionFX.Spawn(explosionPrefab, hit.point, hit.normal, damageRadius);
```

`supportsComputeShaders` is the minimum check. Some Android devices report compute but run VFX Graph poorly, so test on your lowest target device. If it struggles, ship the Particle System version on that tier.

## Web version (Unity Web / WebGL)

The browser gets the Particle System version. Its budget (at most 47 particles, 4 draw calls, Max Particle Size 0.35) already suits WebGL, which runs on desktop and phone browsers alike. VFX Graph is out: it needs compute shaders, which WebGL doesn't have, and Unity's WebGPU backend is still experimental.

A browser adds two hitches the other platforms hide, and this version handles both:

- **Shaders compile on first use.** WebGL compiles a shader the first time something draws with it, so the first explosion freezes a frame. The pool warms up the explosion's shader variants at load.
- **One main thread.** Instantiate and Destroy run on the browser's main thread and feed its garbage collector. The pool creates all instances at load and replays them.

### 1. Set it up

Run **Tools > VFX Toolbox > Samples > Prepare Explosion for Web**. It:

- builds `FX_Explosion.prefab` (the same as **Build Explosion Prefab**)
- saves `SVC_Explosion_Web.shadervariants`, the shader variants of the explosion's four materials
- saves `FX_ExplosionPool_Web.prefab`, an `ExplosionWebPool` holding both

Switch the build target to Web in Build Settings if it isn't already.

### 2. Use it

Drop `FX_ExplosionPool_Web.prefab` into your first scene, at the origin with scale 1. Its size (8 by default) is how many explosions can play at once; when all are busy, the oldest restarts.

```csharp
ExplosionWebPool.Instance.Play(hit.point, hit.normal, damageRadius);
```

`Play` places and scales the explosion like `ExplosionFX.Spawn`, and each replay gets a new random seed. Pooled instances go back to the pool when they finish (their stop action is set to Disable) instead of being destroyed.

### 3. Build settings for the browser

These are project settings, so the menu item doesn't change them:

- **Texture compression:** Build Settings > Web > Texture Compression. DXT suits desktop browsers. Phone browsers don't support DXT and decompress it in memory; if phones matter, build a second time with ASTC (Unity 2021.2 or newer) and serve each build to its platform.
- **Bloom:** leave it off, at least for phone browsers. The Flash layer fakes the glow, as on mobile.
- **Canvas resolution:** on high-DPI screens the browser canvas can render at 2 to 3 times the CSS size, which multiplies the cost of every transparent pixel. If the explosion is expensive close up, cap the device pixel ratio (`config.devicePixelRatio` in the Web template's loader, or `matchWebGLToCanvasSize` in your template) rather than cutting particles.

### Limits of the warm-up

The shader variant collection is built from each material's keywords. It doesn't know the global keywords your scene turns on, such as fog, so a variant can still compile on first use. If you still see a hitch on the first explosion, record the real variants: in the Editor, clear the tracked list in Project Settings > Graphics > Shader Loading, play the explosion once, then click **Save to asset** and assign that file to the pool's Shader Variants field.

Like the rest of the sample, the warm-up and the pool haven't been tested in a browser yet.
