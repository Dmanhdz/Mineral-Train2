# TileWorld Prototype Sandbox

This is a strictly isolated prototype for evaluating `GiantGrey.TileWorldCreator` as Mineral Train's terrain renderer.

## Scope
- Uses a sandbox-only 13x21 coastal test matrix with one gameplay island.
- Uses `GrassToBeach.asset` to test a grass, beach, and water biome.
- Uses custom continuous border and surface meshes to form a Snacky-style rail path.
- Keeps rail cells connected so maze readability can be judged.
- Uses a 75-degree orthographic Art camera and a 90-degree Debug camera.
- Reserves a mobile gameplay viewport between a placeholder top HUD and bottom booster bar.
- Includes sandbox-only Boat, Dock, cargo, progress, settings, and booster placeholders.
- Generates separate Debug, Terrain, and Art screenshots.
- Does NOT modify any production assets or scripts.

## Execution
1. Run `Tools > Mineral Train > TileWorld Prototype > Create-Rebuild Advanced Sandbox`.
2. Run `Capture Debug Preview 9x16` to inspect grid alignment.
3. Run `Capture Terrain Preview 9x16` to inspect the coastline.
4. Run `Capture Art Preview 9x16` to inspect the terrain with rail placeholders.

The rail cubes are alignment placeholders, not final rail art. Nothing in this sandbox is integrated into `LevelGenerator` or `Gameplay.unity`.
