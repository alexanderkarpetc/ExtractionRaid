# Art pipeline and AI-generated assets

Read this before generating, importing, or optimizing game art for ExtractionRaid.

## Art direction and reuse

- Match the project's semi-stylized 1950s-60s retrofuturistic post-apocalyptic art direction. The maintainer's artbook and approved references are the style authority.
- Search existing assets, prefabs, materials and textures before generating anything new. Reuse suitable assets or variants.
- Prefer Nano Banana (Gemini) for concepts, UI art and textures. Use the maintainer's existing Gemini conversation and artbook context where practical. OpenRouter/fal API generation is separately billed and does not automatically carry over that context.
- Keep reference art and working source files in ArtRepo as specified in [CLAUDE.md](CLAUDE.md). DevRepo holds game-ready assets.
- For material textures, request neutral lighting, no baked highlights or shadows where appropriate, and seamless tiling when required. Inspect before import.

## 3D generation

- Use Tripo or Meshy with approved concepts or suitable reference images.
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

## Unity import and review

- Inspect silhouette, topology, triangle count, UVs, normals, pivot, dimensions and textures. Simplify redundant geometry and bake fine detail to texture maps when suitable.
- Match existing URP shaders and material conventions. Prefer shared materials, minimize slots and use instancing when compatible.
- Start with 512-1024 px textures for small props and 2048 px for larger or close-up assets; adjust based on coverage and texel density. Set appropriate color space, compression, mipmaps and normal map import settings.
- Use simple colliders and LODs where beneficial. Verify scale, appearance and performance from the gameplay camera, including repeated assets.
- Build reusable prefabs through Unity Editor/MCP. Follow project naming and folder conventions. Keep generated art separate until approved and do not overwrite existing art without authorization.
- When delivering generated assets, report provider/model, requested polygon count, measured triangles, texture resolution/material count, and remaining quality or performance issues.
