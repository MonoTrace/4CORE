# PIXELFX sheets for 4CORE

Effects are made with [pixelfx](https://github.com/patch-gg/pixelfx) (MIT) and baked into sprite sheets in
`Assets/Externals/PixelFX/Resources/PixelFX/` (`<key>.png` + `<key>.json`). The C# side loads them by key
(`PixelFx.Keys`), so to recolor, swap or add an effect, edit the clip list in `bake.mjs` and rebake:

    node PixelFXTools/bake.mjs ../pixelfx Assets/Externals/PixelFX/Resources/PixelFX [preview-folder]

| key | pixelfx effect | used for |
|---|---|---|
| core-break | explosions/plasma-explosion (red) | a core cell is destroyed |
| core-recover | pickups/collect-burst (red) | a core cell comes back |
| core-link | arcane/arcane-beam (grey, cropped) | texture of the core-to-player links, tinted red to blue |
| shield-break | impacts/parry (blue) | an enemy breaks a shield |
| missile-reflect | impacts/shield-block (blue) | a shield reflects a missile |
| player-hit | lightning/zap-hit (blue) | the player loses energy |
| missile / missile-reflected | projectiles/plasma-shot (magenta / blue) | the missile in flight |
| enemy-defeat-&lt;type&gt; | spawn/poof (enemy color) | an enemy is defeated |
| score-&lt;base&gt;x&lt;cores&gt; | ui/damage-number (gold) | world score popup |
| score-gain | pickups/collect-burst (gold) | HUD score goes up |

Textures under `Assets/Externals/PixelFX` are imported point-filtered and uncompressed by `PixelFxImport`
(menu: 4CORE > PixelFX > Reimport Sheets).

## Gameplay art in the same style

The core, player, enemies, boss, shield, pickups, path cells and the board grid are simple dot art drawn to
match these sheets (12 px per board cell, hand-placed dot maps). `PixelArtSetup` (menu: 4CORE > Art > Build PIXELFX-Style Pixel Art)
draws them into `Assets/Externals/Textures/PixelArt/` and applies them to the gameplay prefabs; edit the
dot maps there and rerun it.

The textures store a palette index (R) and alpha (A), not colour. The `4CORE/Pixel Ramp` shader turns the
renderer's tint into an 8-step ramp the way the pixelfx palettes do (near-black, the tint at index 4, then up to
near-white), so runtime tints (broken core, augment shield colours, enemy traits, boss stage colour) still apply.
The board grid tile is loaded by `BoardView` from `Resources/PixelArt/GridTile`.

## Dot font and UI

All TextMeshPro text uses Press Start 2P (SIL Open Font License, `Assets/Externals/Fonts/PressStart2P/OFL.txt`),
which matches the blocky pixelfx damage numbers. `PixelUiSetup` (menu: 4CORE > Art > Apply Pixel Font and UI) makes
it the TMP default font, swaps it onto every text in the gameplay scene and prefabs, keeps the scene's UI text in
English, and gives the full-screen encounter progress backdrop the `4CORE/UI Dot Matrix` material.

## Shield glow and UI sounds

Placed shields are a clean energy tile (white rim, bright inner band, faint core) drawn additively (ShieldFill uses
SrcAlpha/One); there is no aura. `ShieldView` brightens the tile (`glowWhiten`, `glowPulse`) with a white flash
when one goes down. The shield item is yellow everywhere (`RunPresentation.ShieldItemColor`): pickup icon, the
`Resources/PixelArt/PersonalShield` bubble and its gold PIXELFX burst.
`4CORE/Pixel Ramp` also takes `_SrcBlend`/`_DstBlend` if an additive glow is ever needed.

`ChipSfx` synthesizes the chiptune UI sounds at runtime (augment screen open, card hover, card select); like the
rest of the game's audio there are no sound files to import.

## Bloom

`BloomSetup` (menu: 4CORE > Art > Set Up Bloom) adds a global URP Volume (`Post Process Volume`) using
`Assets/Externals/Datas/PostProcess/GameBloom.asset`: Bloom threshold 0.9, intensity 1.1, scatter 0.6. White-hot
pixels bloom softly; anything drawn with `_Glow` above 1 on `4CORE/Pixel Ramp` blooms strongly (the energy shield
uses `PixelArtSetup.ShieldGlow` = 2.4, the shield-item ring 1.6).
