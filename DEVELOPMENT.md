# Developing Forest Regrowth

For building the mod from source, testing it and finding your way around the code. Players don't need any of this: see the [README](README.md).

## Building

Requires the .NET 10 SDK and a Vintage Story 1.22 install.

```
cd src
dotnet build -c Release
```

The game DLLs are referenced from `%APPDATA%\Vintagestory` by default. If your game is elsewhere, set the `VINTAGE_STORY` environment variable or pass `-p:VintageStoryPath=...`.

The packaged mod is written to `bin/forestregrowth_<version>.zip`. Copy it into `VintagestoryData/Mods`.

### Offline checks

```
cd tests
dotnet run -c Release
```

Needs no game install. Compiles the mod's game-independent code (`src/Core`, `src/Data`) and checks the data files, the climate rule against the game's worldgen rule, seed dispersal, config upgrades from 1.x, burn scar saving, and the regrowth rules on a simulated world: the seed rate per tree, forest edges creeping (and not exploding), land claims, paths and water staying clear, shade, and burn recovery.

The in-game checklist is [docs/TESTING.md](docs/TESTING.md).

### Simulation pictures

```
python tools/make_mod_images.py <folder with Cardo-Regular.ttf, Cardo-Bold.ttf, Cardo-Italic.ttf>
```

Runs the checks project in `simulate` mode (the mod's own rules on a grid world: a forest edge over five years, a burn over three) and draws the mod page images in `docs/moddb/`. Needs Python with Pillow. Cardo is on Google Fonts.

## Project layout

| Path | What it is |
| --- | --- |
| `src/ForestRegrowthModSystem.cs` | Startup: config, species, the update timer, saving, `/forest` commands |
| `src/Core/Regrowth.cs` | All regrowth rules: sampling, seed throwing, seedling checks, clearings, burn recovery |
| `src/Core/Dispersal.cs` | Where seed lands |
| `src/Core/ClimateFit.cs` | The game's worldgen climate rule |
| `src/Core/ScarMap.cs`, `YoungTrees.cs` | What is remembered and saved with the world: burns, and the trees the mod planted |
| `src/Core/Species.cs`, `SpeciesCatalog.cs` | Species traits and climate, choosing a species for a spot |
| `src/Data/` | The config file: sections, defaults, upgrading 1.x files |
| `src/World/GameForest.cs` | The game world as the rules see it: reading columns, crowding, climate, planting |
| `src/World/TreeBlocks.cs` | Finds logs, leaves, saplings and ground blocks, and reads the worldgen climate table |
| `src/World/Disturbances.cs` | Fire and lightning |
| `src/Patches/FirePatch.cs` | Harmony patch: what burned, just before the game deletes it |
| `resources/assets/forestregrowth/config/species.json` | Default traits per tree |
| `resources/assets/forestregrowth/config/handbook/`, `lang/en.json` | Handbook pages |
| `tests/` | Offline checks and the grid world (`SimForest.cs`) |
| `tools/make_mod_images.py` | Mod page images |
| `docs/` | Config guide, species, design notes, testing checklist, mod page |

## How it works in the engine

- **Server only.** The mod system loads on the server. The zip is marked `requiredOnClient: false`, so players can join without it; those who install it get the handbook pages, which are plain assets.
- **Sampling.** Every `TickIntervalSeconds`, each player gets `SamplesPerPlayer` random columns within `ScanRange`. A column is read top-down from the rain height map (which, unlike the worldgen height map, follows digging and building) through leaves, trunks and plants to the ground. Rates are scaled by the area each sample stands for and the in-game days passed, so they are per tree per in-game month.
- **Planting.** `SetBlock(sapling, pos, treeseed stack)`: the vanilla sapling block entity sees a tree seed and starts in the seed (dirt mound) stage, then grows on its own timer and temperature rule.
- **Fire.** `BEBehaviorBurning.KillFire(consumeFuel: true)` deletes the burning block. A Harmony prefix reads the block first; grown logs and leaves are recorded as scars, and a log on soil as a root spot.
- **Lightning.** `WeatherSystemServer.OnLightningImpactEnd`; skipped if a lightning rod handled the strike. The impact point is one block above the top block.
- **Saving.** Scars and young trees are saved in the savegame (`forestregrowth-scars`, `forestregrowth-youngtrees`), not in chunks, so removing the mod leaves nothing behind.

---

*Forest Regrowth 2.0 is made with AI. See [Made with AI](README.md#made-with-ai).*
