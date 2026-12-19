# Blender (via MCP) — character animation authoring

Gotchas for authoring game-ready content in Blender through the Blender MCP bridge. Source files go
to the art repo (see "Art source files" in [`CLAUDE.md`](./CLAUDE.md)); only exported assets land here.

## Bridge

- Blender 5.1+ with the Blender Lab "MCP" add-on; the add-on bridge listens on `localhost:9876`.
  It only starts with **Preferences → System → Network → Allow Online Access** enabled
  (status: Preferences → Add-ons → MCP).
- The client-side server (`blender` MCP) is configured per machine, not in this repo
  (setup: `projects.blender.org/lab/blender_mcp`, wiki "Setup"). If its tools are missing, the
  session was started before Blender/the server was up — start a new session.
- Work in a separate scene; don't touch whatever the user has open.

## Character rigs (Character01)

- Unity rig is **Generic**; each clip is its own FBX next to the mesh FBX, avatar copied from
  `Character01MeshSkinned`. Bindings are by transform path, so paths must match exactly
  (`Root/Hips/...`).
- Animations are **in place**: movement and timing are driven by code (e.g. roll duration from
  `DodgeConstants`), so match clip length to the gameplay constant.
- Imported into Blender the armature object gets rot X 90° / scale 0.01 (armature space is cm,
  Y up, Z forward, X lateral); the character faces −Y in world. Bone local axes are arbitrary —
  author rotations in armature space and convert with the bone's `matrix_local`.
- Blender 5 actions are slotted: f-curves live under `action.layers[].strips[].channelbags[]`,
  and an armature needs `animation_data.action_slot` set, not only `action`.
- Key from frame **0** (existing clips import into Blender as 1..N); starting at 1 adds a dead frame.

## Export gotcha: extra `Armature` node → T-pose

Blender's FBX exporter writes the armature object as an extra top-level node, so the clip binds
to `Armature/Root/Hips/...` and nothing animates (the character snaps to T-pose in that state).
Fix on the Unity side: copy the FBX clip's curves into a standalone `.anim` with the `Armature/`
prefix stripped (skip the `Armature`, static `Root` and mesh paths) via
`AnimationUtility.GetCurveBindings`/`SetEditorCurve`, and use that `.anim` in the controller.
Verify scale by comparing `Hips` local position at t=0 with an existing clip.
