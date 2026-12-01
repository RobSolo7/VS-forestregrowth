# Forest Regrowth config

The config file is `VintagestoryData/ModConfig/forestregrowth.json`. The game creates it the first time you start a world with the mod, already filled in with every setting and its default value. An example is in [example-config.json](example-config.json).

- **Editing:** open it in any text editor, change a number, save, then type `/forest reload` (or restart). `Performance.TickIntervalSeconds` needs a restart.
- **Resetting:** delete the whole file to go back to defaults. To reset one tree, delete just its entry under `Species`; it comes back with default values.
- **Mistakes:** if the file has a typo the game can't read, the mod logs an error, uses defaults for that session and leaves your file alone so you can fix it.
- **Updating from 1.x:** the old flat file is upgraded. Settings you changed carry over; ones left at their old defaults take the new defaults.
- **Mod updates:** new settings are added to your file automatically with their default values. Your changes are kept.

Values written as 0–1 are fractions: `0.25` means 25%. Times are in-game: a month is the world's *days per month* (9 by default), a year 12 months.

> The in-game handbook describes the default behaviour. If you change the numbers, it won't reflect them.

---

## Quick recipes

| I want… | Change |
| --- | --- |
| Faster forests | `Spread.SeedsPerTreePerMonth` to `0.7` |
| Slower, subtler spread | `Spread.SeedsPerTreePerMonth` to `0.15` |
| Forests that never spread into meadow and steppe | `Spread.OpenLandChance` to `0` |
| Forests that fill grassland too | `Spread.OpenLandChance` to `1` |
| New trees seed sooner (faster, more exponential spread) | `Spread.YearsUntilSeeding` to `1` |
| Only refill forest floor, like 1.x | `Spread.Enabled` to `false` |
| No trees in clearings without a parent nearby | `Clearings.Enabled` to `false` |
| Burns recover sooner | `Fire.RegrowAfterMonths` to `0.25` |
| No lightning damage to trees | `Lightning.Enabled` to `false` |
| A tree that never spreads (e.g. no kapok) | `Species.kapok.Enabled` to `false` |
| Birch seed blows twice as far | `Species.birch.SeedDistance` to `24` |
| Seedlings on sand too | add `"game:sand-*"` to `Ground.GroundBlocks` |
| Trees may grow inside land claims | `Ground.RespectLandClaims` to `false` |
| A busy server with many players | `Performance.SamplesPerPlayer` to `24` and `Performance.ScanRange` to `48` |
| See every planting in the log | `LogPlanting` to `true` (or `/forest log`) |

---

## Top level

| Setting | Default | What it does |
| --- | --- | --- |
| `Enabled` | `true` | Master switch. |
| `LogPlanting` | `false` | Write every planting (and lightning damage) to `server-main.log`. |
| `ConfigVersion` | `2` | Don't edit. |

## `Spread`: seed from trees

| Setting | Default | What it does |
| --- | --- | --- |
| `Enabled` | `true` | Trees throw seed around them. |
| `SeedsPerTreePerMonth` | `0.35` | Seeds each grown tree throws per in-game month that try to take root, times the species' `SeedRate`. Most fail. Per tree, so it doesn't change with the performance settings. |
| `YearsUntilSeeding` | `3` | In-game years before a tree the mod planted throws seed itself. Real trees take years to decades. Trees from worldgen and ones players plant seed straight away. |
| `SeedlingSurvival` | `0.6` | Chance a seed that lands on good, open ground takes root. Shade, climate and open land lower it further. |
| `DistanceMultiplier` | `1` | Multiplies every species' `SeedDistance`. |
| `LongDistanceShare` | `0.05` | Share of seed carried far by animals and gusts. |
| `LongDistanceFactor` | `4` | How many times further that seed goes on average. |
| `MaxDistance` | `48` | No seed lands further than this many blocks from its tree. |
| `OpenLandChance` | `0.25` | How well seedlings take root where the world's forest map is empty (meadow, steppe, tundra), from `0` (never) to `1` (as on forest land). Full chance from half forest density up. |

How a seed's chance is worked out, when it lands on soil or forest floor with nothing on it:

1. **Room**: never within 2 blocks of a trunk or sapling, and not where there are already 4 trunks and saplings within 4 blocks (a mature forest's density).
2. `SeedlingSurvival`
3. × the **climate** fit: 1 inside the tree's worldgen range, falling to 0 a little outside it (the game's own worldgen rule)
4. × the species' `ShadeTolerance` if there is canopy overhead; or, in open sun, × 0.5 for trees that aren't pioneers
5. × the **open land** factor from the world's forest map (see `OpenLandChance`)

## `Clearings`: forest floor with no trees near

| Setting | Default | What it does |
| --- | --- | --- |
| `Enabled` | `true` | Forest floor far from any tree slowly gets seedlings, with no parent tree needed (seed in the soil and from birds). |
| `SeedsPerBlockPerMonth` | `0.004` | Seedlings per forest floor block per in-game month that try to take root. A 10x10 clearing gets about one try every 2.5 months. |
| `FreeRadius` | `6` | It only counts as a clearing with no tree or sapling within this many blocks; nearer trees seed it themselves. |
| `PioneerBoost` | `3` | How much more often pioneers are picked for clearings and burns. |

The species is picked as worldgen would pick a tree for that spot's climate, with pioneers boosted. Trees the worldgen table doesn't list are never picked here; they still spread from their own trees.

## `Fire`: recovery after burning

The game deletes a log or leaf block when fire finishes burning it. The mod remembers what burned, in 8x8 patches, until the patch has recovered.

| Setting | Default | What it does |
| --- | --- | --- |
| `Enabled` | `true` | Remember burns and regrow them. |
| `RegrowAfterMonths` | `1` | In-game months after the fire before anything grows. |
| `RecoveryYears` | `3` | In-game years a burn gets its own extra regrowth before it is forgotten (normal spread carries on after). |
| `SeedsPerPatchPerMonth` | `6` | Tries per 8x8 burned patch per in-game month. |
| `ResproutChance` | `0.7` | Chance a burned tree of a resprouting species sprouts again from its roots, on the spot it stood. |
| `SerotinousBoost` | `4` | How strongly serotinous (fire-opened) pine cones dominate the seed on their own burn. |

Half of the tries are a burned tree's roots (while any are left); the rest are seedlings, half from the trees that burned there and half chosen for the climate with pioneers boosted.

## `Lightning`

| Setting | Default | What it does |
| --- | --- | --- |
| `Enabled` | `true` | Lightning can damage trees. |
| `CrownDamageChance` | `0.35` | Chance a strike on a tree blasts off the leaves around where it hit. |
| `CrownDamageRadius` | `2.5` | Radius in blocks of the leaves blasted off (most 5). |

A strike caught by a lightning rod does nothing. Lightning only starts fires if the world's *Lightning fires* setting is on; such fires are then remembered like any other.

## `Ground`

| Setting | Default | What it does |
| --- | --- | --- |
| `GroundBlocks` | `game:soil-*`, `game:forestfloor-*` | Blocks seedlings take root in. Wildcards allowed. |
| `ReplaceablePlants` | `game:tallgrass-*`, `game:flower-*` | Plants a seedling may push aside. Any plant with a Replaceable value of 5000 or more (and no block entity) counts too. |
| `RespectLandClaims` | `true` | Never plant, or blast leaves, inside land claims. |

## `Performance`

| Setting | Default | What it does |
| --- | --- | --- |
| `TickIntervalSeconds` | `5` | Real seconds between updates. Restart to apply. |
| `ScanRange` | `64` | Blocks around each player that regrow. |
| `SamplesPerPlayer` | `48` | Random ground columns checked around each player per update. |
| `MaxCatchUpDays` | `2` | Most in-game days one update makes up for (after sleeping or a time skip). |
| `MaxPlantingsPerTick` | `8` | Most saplings planted in one update. |

The rates don't depend on these: checking fewer columns just makes each one count for more. Fewer samples make regrowth lumpier, not slower.

## `Species`

One entry per tree, keyed by wood code, filled in at startup with every tree found, modded ones included. `default` is used for trees without their own entry. See [SPECIES.md](SPECIES.md) for the reasons behind the defaults.

| Setting | What it does |
| --- | --- |
| `Enabled` | `false` stops this tree spreading or regrowing. |
| `SeedDistance` | Average blocks a seed travels from its tree. |
| `SeedRate` | Multiplies how much seed this tree throws. |
| `ShadeTolerance` | 0–1: how well its seedlings survive under a canopy. |
| `Pioneer` | First to colonise open ground, clearings and burns. |
| `AfterFire` | `Seed` (comes back only from seed), `Resprout` (sprouts from its roots) or `Serotinous` (fire opens its cones: reseeds its own burn). |
| `Note` | About the real tree. Not used by the rules. |

Climate ranges aren't in the config: they are read from the game's `worldgen/treengenproperties.json`, so they match the world.
