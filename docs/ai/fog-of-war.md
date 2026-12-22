# Fog of War

## Pipeline

```text
player origin + aim/config
    → FOV ray sweep
    → visibility mesh
    → visibility texture (one mesh draw with the main camera matrices)
    → temporal memory + blur
    → fullscreen composite
```

The simulation owns player vision parameters; the view builds/renderers the visibility mask. Fog is
disabled in the hideout.

The Night Shift hideout uses its own camera overlay, `BunkerSightView`. It draws only on the
attached game camera and uses scene depth and the player's XZ position to hide the exterior
and dim rooms behind partitions. The Sight material's Interior Shade controls only the
interior shadow opacity. The unmasked Scene view remains available for editing.
Assign the fixed, axis-aligned wall colliders to the camera component, leaving doorway gaps.
Bounds are cached on enable. This overlay does not affect interaction or simulation.

## Visibility

`FOVRaySweep` samples the configured arc and raycasts against the occluder mask. A second pass around
hit-angle discontinuities resolves obstacle corners. `FOVMeshBuilder` triangulates the ordered sample
points in local XZ space. Avoid per-frame allocations: buffers and mesh data are reused.

Visibility is visual, not an AI oracle. Bot perception performs its own physics/FOV checks.

## Rendering

`FogOfWarController` owns the render textures and draws the mask through a command buffer; do not
add a camera for it, since each URP camera costs a full pipeline pass. `FogOfWarFeature` imports those textures into
URP RenderGraph, applies blur/temporal memory and composites fog over the camera color. The view owns
all Unity resources and releases/recreates them on resolution or lifecycle changes.

### RenderGraph invariant

External `Texture`/`RenderTexture` values must be wrapped in `RTHandle` and imported as
`TextureHandle` before a RenderGraph blit. Raw `cmd.Blit(Texture, TextureHandle)` paths may appear to
work on one backend but fail on DX12. Keep blur/composite resources linear; unintended sRGB fallback
can make the fog disappear or invert.

## Permanent map fog zones

Create one **GameObject → Level Design → Map Fog Zone** per closed area. Place its transform at
terrain height. In top Scene view, select the zone and Shift-click its perimeter in order.
Ctrl/Cmd-Shift-click a highlighted edge to insert a vertex between its endpoints.
Drag vertices to move them or Ctrl/Cmd-click to remove them. Use a simple contour with
3–128 vertices. **Edge Softness** is the inward fade distance in world metres (zero for a
hard edge). Narrow strips need a smaller fade to reach full opacity.

The renderer intersects each camera ray with the horizontal plane at the zone's transform Y.
Scene geometry does not affect the contour. The pass follows visibility and scope composition and also
previews in Scene view. Each camera skips zones whose world-space bounding boxes lie outside
its frustum. If none remain after layer and frustum checks, no map fog pass is recorded.
The component is visual only.

## Sniper scope

ADS scope reveal is a second screen-space SDF circle centered on `AimVisualPoint`. Gameplay computes
the reveal strength from ADS blend and aim distance; the composite shader renders that resolved
value. Scope visuals must follow the same smoothed/recoiling weapon aim as the crosshair.

## Debugging

- No mask: inspect the `FogOfWar Visibility Mask` draw and imported texture handles.
- Mask works but composite does not: inspect renderer-feature ordering and camera color handles.
- Flicker/ghosting: verify temporal buffers reset on scene/resolution change.
- Scope offset: compare screen projection of `AimVisualPoint` with cursor/camera coordinates.
