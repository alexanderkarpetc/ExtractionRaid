# Art pipeline and AI-generated assets

Read this before generating, importing, or optimizing game art for ExtractionRaid.

## Main menu campsite

Use `E:\ExtractionRaid\ArtRepo\ArtSource\UI\MainMenu\Camp.png` as the master for every
campsite background edit. Take reference crops from this PNG, composite changes into
the master at 3870 × 2160, and check unchanged regions before exporting. Keep seasonal
overlays, UI and animated effects separate. Copy the approved PNG unchanged to
`Assets/Resources/UI/MainMenu/Camp.png` for Unity, preserving its existing `.meta`.
Keep a single texture at the `UI/MainMenu/Camp` Resources key.

## Art direction and reuse

- **Excluded source — `PolygonApocalypse`**. Everything in that folder is legacy third-party
  test content. Never use it, including as a placeholder, generation input, visual reference,
  copied mesh, material, texture, animation or nested prefab. Moving or renaming it does not
  make it eligible. Exclude it from searches and check the provenance of reused assets.
- In Unity, check recursive dependencies of changed scenes, prefabs and configs with
  `AssetDatabase.GetDependencies(path, true)`. Check runtime resource keys separately.
  Replace affected references with project-owned art. Report unrelated legacy dependencies
  separately and preserve the original test folder.
- Start with project-owned assets in `Assets/Resources/Environment`. When needed, prepare
  original reference art before Tripo or Meshy generation. Check the silhouette at gameplay
  distance, material separation, edge detail and wear against the approved bunker palette.

- Match the project's semi-stylized 1950s-60s retrofuturistic post-apocalyptic art direction. The maintainer's artbook and approved references are the style authority.
- Search existing assets, prefabs, materials and textures before generating anything new. Reuse suitable assets or variants.
- Prefer Nano Banana (Gemini) for concepts, UI art and textures. Use the maintainer's existing Gemini conversation and artbook context where practical. OpenRouter/fal API generation is separately billed and does not automatically carry over that context.
- For new prominent bunker props, use an image-first workflow. Start from an approved
  reference or draw a concept in Nano Banana using the artbook and a gameplay screenshot.
  Review the silhouette, palette and material separation at the top-down camera scale.
  For a set, establish the group composition first, then prepare an isolated three-quarter
  view of each new model on a plain background. Use those images for Tripo or Meshy
  image-to-3D. If Nano Banana is unavailable, agree on a substitute before generating
  new concepts. Avoid text-only 3D generation for these props.
- Keep reference art and working source files in ArtRepo as specified in [CLAUDE.md](CLAUDE.md). DevRepo holds game-ready assets.
- For material textures, request neutral lighting, no baked highlights or shadows where appropriate, and seamless tiling when required. Inspect before import.
- For architectural surface textures in Nano Banana, start with [SurfaceStyle/Style.txt](../../../ArtRepo/ArtSource/NanoBanana/SurfaceStyle/Style.txt) and the approved references alongside it (`WornMetal.png`, `T_Wall_01.png`, `T_Wall_Floor12.png`). Include the style text in the prompt for each generation.

### Inventory icons

Use the approved [inventory style sheet](../../../ArtRepo/ArtSource/NanoBanana/InventoryV1/00-Style.jpg)
and [generation guide](../../../ArtRepo/ArtSource/NanoBanana/InventoryV1/Style.md) for Nano Banana.
Keep wear localized and silhouettes readable at 80 and 112 px on the Atomic slot.
Use the source manifest for cell IDs. Review chroma-key edges and transparent materials before import.
See [UI styling](ui-styling.md#atomic-inventory) for registry precedence and shadow baking.

## 3D generation

- For new visible models, use Tripo or Meshy through MCP. Do not build props or characters
  from Unity primitives, including combined primitive meshes. Keep simple collision geometry
  invisible. Preserve existing approved project art where suitable.

- Use Tripo or Meshy with approved concepts or suitable reference images.
- Before each 3D generation, including retries, propose a target triangle count per
  model and ask the maintainer to confirm it. For batches, list each target and the
  total. Wait for approval before submitting. If the provider cannot set the target,
  explain the limitation and agree on the optimization plan first.
- **Tripo P1** is preferred for simple props, furniture, crates and decorative objects.
- **Tripo P2.0** is preferred for complex geometry: elaborate equipment, robots, intricate props and weapons.
- Select the game-ready/low-poly workflow where available. Explicitly set the target polygon count and topology in both Tripo and Meshy; do not accept a high-poly default automatically.
- Prefer triangles for static game-ready meshes and quads for assets requiring modeling edits, retopology or deformation. A provider's polygon count may count faces rather than triangles; measure actual triangle count in Unity.
- Generate textures only when needed. Reuse project materials or generate texture maps separately for geometry-only work.
- Prefer a single generation unless alternatives are needed. Confirm paid generation/API credit consumption with the maintainer before submission.

The installed Unity MCP adapters were checked on 2026-12-17: they support model selection and texture options, but do not expose target polygon count or topology. Do not assume browser UI settings carry over to MCP. When unavailable, use the provider UI with the requested settings or optimize/retopologize before import. Verify exact API model identifiers and supported parameters before use.

## Geometry budgets

Initial guidelines in **rendered triangles per asset**, not hard limits. Choose the minimum that preserves silhouette and visible detail at the actual gameplay camera distance. Hero assets, animations and close-up inspection may justify more; repeated or distant props generally need less.

| Asset | Typical target triangles |
|---|---:|
| Small debris / decoration | 100-500 |
| Bottles / cans / small loot | 200-800 |
| Boxes / containers | 300-1,500 |
| Furniture | 500-3,000 |
| Complex equipment | 1,500-6,000 |
| Weapons | 2,000-8,000 |
| Vehicles | 5,000-15,000 |
| Characters / robots | 8,000-20,000 |

## Meshy import workflow

When the maintainer says “Закинул новые модели в Incoming, обработай их”, use
`E:\ExtractionRaid\ArtRepo\ArtSource\Meshy\Incoming`. The maintainer can drop
downloads there under their original names. The agent handles identification,
cleanup, naming, conversion, prefab creation and visual review.

1. **Collect the sources.** For static environment props prefer GLB with an embedded
   2K base color texture, triangles and no animations. Meshy ZIP exports containing an
   FBX and separate PNG maps are also supported. Extract working copies in ArtRepo.
   If given a Meshy link, use an
   accessible download. If the link only opens a private preview, ask for the GLB
   in Incoming. Importing an existing model requires no new generation or paid API call.
2. **Identify each asset.** Preview the actual geometry in Blender. Match it against
   existing project assets and previous imports to avoid duplicates. Keep original
   downloads intact and work on copies under `ArtSource\Meshy` outside Incoming.
   Keep the original filename associated with the chosen Unity name.
3. **Inspect and repair.** Check all sides for holes, overlapping faces, inverted
   normals, UV seams and missing maps. Measure triangles before editing. Before
   reducing geometry or retopologizing, agree on the target per model and batch
   total with the maintainer. Use the budgets above as guidance. Preserve detail
   at gameplay distance and report any triangle changes from local repairs.
4. **Prepare the Unity files.** Match the scale and facing of comparable props
   in metres, apply transforms and set the pivot at the intended contact point.
   For static props follow the maintainer's Maya workflow after sizing. Freeze
   scale to (1, 1, 1) without changing dimensions, then use Mesh Display → Soften Edge.
   In Blender apply Scale and use Shade Smooth. Check sharp edge flags and custom
   split normals that may preserve unwanted faceting. Inspect broad flat panels
   for shading artifacts and keep intentional hard edges where needed.
   Export the static mesh as FBX with vertex normals for smooth shading and no
   embedded textures. Verify unit scale and Normals = Import
   after the Unity preset runs. Keep originals and working files in ArtRepo.
   For environment props use the project's **Environment → Prefab Builder** in
   Environment mode. See [EnvironmentPrefabBuilderWindow.cs](../../Assets/Scripts/Editor/EnvironmentPrefabBuilderWindow.cs).
   It applies `Assets/Resources/FBXImporter.preset` preserving scale and sets up
   `ExtractShaders/EnvironmentPropDither` with the sRGB base color in `_Texture`.
   Follow its material defaults and compare nearby props. Do not default to URP/Lit.
   **Import only Base Color for environment props.** Keep all other texture maps
   (normal, metallic, roughness, smoothness, AO, emission and packed maps) in
   ArtRepo, outside Unity's `Assets` folder, even if supplied by Meshy.
   This texture rule does not affect the mesh normals used by Soften Edge.
5. **Name and place the asset.** Under `Assets/Resources/Environment`, match the
   nearest category and use a descriptive PascalCase stem with a free variant
   suffix, e.g. `ToolCabinet_B`. For furniture use `3D/Props/Furniture/<Stem>/`
   for `SM_<Stem>.fbx`, `M_<Stem>.mat` and `T_<Stem>_BaseColor.png` (or original JPG).
   Put the prefab at `Prefabs/Props/Furniture/ER_<Stem>.prefab`. Adapt both paths
   to the category. The builder skips existing prefabs. On authorized replacements
   reuse its preset and material setup in the Editor, preserve names, GUIDs, custom
   components and scene overrides, and verify the actual shader on each renderer.
6. **Build and verify.** Follow [Unity Editor access](CLAUDE.md#unity-editor-access)
   and the review checklist below. Create materials and prefabs in the Editor,
   check colliders and recursive dependencies, inspect the result close up and
   from the gameplay camera. Only place or replace objects in a scene when requested.
   Report source filename → prefab path, before/after triangles, textures, material
   count, repairs, validation performed and outstanding issues. Include a preview
   when available. If the model version or original target is unknown, say so.

## Import history

For every completed art prefab batch, including replacements and non-Meshy sources,
publish a dated snapshot in [the offline history](../../AssetCatalog/imports/index.html).
Use the actual project-local import date, not the download date or source filename.
Do not infer historical dates from file timestamps.

1. Create a new folder under `AssetCatalog/imports/YYYY-MM-DD-short-slug/`. Use a distinct
   lowercase slug for each batch, including same-day imports. Never overwrite old batches.
2. Follow the [example manifest](../../AssetCatalog/imports/2026-12-20-range-sawmill/batch.json).
   Record only successful imports. Include source basename, prefab path, action
   (Додано or Оновлено), dimensions, triangles before/after, materials, texture, colliders,
   checks, repairs and limitations. Mark unknown values explicitly. Keep private paths out.
3. Save two Unity preview PNGs per prefab in that folder, named after the prefab stem
   with `-angled.png` (close) and `-top.png` (gameplay angle). Keep previews outside Assets.
4. From the repo root run `python AssetCatalog/imports/build.py` (Python 3.9+). Verify the
   new entry, both previews and paths offline. Include the batch folder and regenerated
   history index alongside the asset changes. Link the history in the handoff. Do not
   commit or push without the maintainer's request. The general Asset Catalog exporter
   refreshes the current inventory independently of these historical snapshots.

## Unity import and review

- Inspect silhouette, topology, triangle count, UVs, normals, pivot, dimensions and textures. Simplify redundant geometry and bake fine detail to texture maps when suitable.
- Match existing URP shaders and material conventions. Prefer shared materials, minimize slots and use instancing when compatible.
- Start with 512-1024 px textures for small props and 2048 px for larger or close-up assets; adjust based on coverage and texel density. Check color space, compression and mipmaps. For environment props verify that Base Color is the only imported texture.
- Use simple colliders and LODs where beneficial. Verify scale, appearance and performance from the gameplay camera, including repeated assets.
- Build reusable prefabs through Unity Editor/MCP. Follow project naming and folder conventions. Keep generated art separate until approved and do not overwrite existing art without authorization.
- When delivering generated assets, report provider/model, requested polygon count, measured triangles, texture resolution/material count, and remaining quality or performance issues.
