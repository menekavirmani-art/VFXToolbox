# Explosion (URP, Particle System)

A mobile-budgeted explosion built with the Particle System. A menu item generates its textures, materials and prefab in your project.

Requires the Universal Render Pipeline (URP 12 or newer, set as the active pipeline). Built from the explosion recipe in the `scenario-unity-vfx` agent skill (scenario-labs/skills, MIT); it has not yet been compiled or previewed in Unity.

## Build it

1. Import this sample from the Package Manager (VFX Toolbox > Samples > Explosion (URP) > Import).
2. Run **Tools > VFX Toolbox > Samples > Build Explosion Prefab**.
3. The prefab `FX_Explosion.prefab` and its textures and materials appear in a `Generated` folder next to this README.

Run the menu item again to rebuild. It overwrites the same assets.

## What it is

Four layers, each with one job:

| Layer | Blend | Particles | Life | Job |
| --- | --- | --- | --- | --- |
| Flash | Additive | 1 | 0.12 s | big soft glow that fakes bloom on devices without post-processing |
| Fireball_Billow | Additive, 4x4 flipbook | 7 to 9 | 0.35 to 0.55 s | the fireball: grows, then erodes on a decelerating flipbook |
| Sparks | Additive, stretched | 12 to 18 | 0.25 to 0.7 s | fast debris that shrinks while the fire grows |
| Smoke | Alpha, 2x2 variants | 3 | 0.7 to 1.1 s | dark body drawn behind the fire, rises and fades |

Budget: at most 47 live particles and 4 draw calls per explosion. The renderer's Max Particle Size is 0.35, so a close explosion can't fill the screen. The whole effect is gone after 1.4 s, then the root destroys itself.

## Use it in gameplay

The effect is authored at a 1 m radius. `ExplosionFX` scales it so the fireball's edge matches the damage radius:

```csharp
ExplosionFX.Spawn(explosionPrefab, hit.point, hit.normal, damageRadius);
```

`Spawn` lifts the explosion a quarter of its radius along the surface normal, so the billows aren't cut by the ground. Every layer uses an automatic random seed, so consecutive explosions differ. For frequent explosions, pool instances and replay them with `Clear()` and `Play()` instead of spawning new ones.

## Tuning for PC

For PC, the skill's kit uses a Max Particle Size of 0.5 on each renderer, bigger bursts (billow 10 to 12, smoke 7 to 9) and larger smoke (0.9 to 1.3).
