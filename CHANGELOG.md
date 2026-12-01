# Changelog

## 2.0.0 - rewrite

Forests now behave like forests: trees seed the land around them, edges creep, and burns recover.

**New**
- Seed spread: every grown tree throws seed (rate per tree per in-game month, so it doesn't depend on performance settings). Distance follows each species: wind-blown birch and kapok travel far, acorns and walnuts drop close, and 5% of all seed is carried much further by animals and gusts. Forest edges creep outwards, with scattered pioneers ahead of them.
- Seedling rules: a seed only takes root on soil or forest floor with room around it (2 blocks from any tree, and no more than a mature forest's density). Under a canopy, only shade-tolerant trees do well; in open sun, pioneers do better.
- Climate from the game: whether a tree suits a spot uses the game's own tree worldgen table and rule, replacing 1.x's hand-written temperature bands. Trees regrow where the world would have grown them.
- Open land: land the world generated without trees (meadow, steppe, tundra) takes seedlings at a quarter of the rate (`Spread.OpenLandChance`), so forests don't swallow grassland.
- Young trees: trees the mod planted don't seed for 3 in-game years, so spread stays gradual.
- Fire recovery: when fire burns a tree, the patch is remembered with what grew there. After a month it regrows faster than normal for three years: resprouting trees (oak, birch, maple, redwood...) sprout from their roots on the same spot, serotinous pines reseed their own burns, pioneers blow in.
- Lightning: a strike on a tree can blast off the leaves around where it hit, opening a canopy gap that regrows.
- New trees start as a planted tree seed in a dirt mound and grow on the game's own sapling timer.
- Land claims are never planted.
- Handbook: a *Forests* category with three pages (for players who install the mod; it still runs server-side only).
- Commands: `/forest here`, `/forest species`, `/forest stats`, `/forest scars`, `/forest grow`, `/forest strike`, `/forest log`, `/forest reload`.
- Config split into sections, with a `Species` section listing every tree found (modded ones too). See docs/CONFIG.md.
- Offline checks and a simulation of the rules (no game needed), used for the mod page pictures.

**Changed**
- Clearings: forest floor far from any tree still refills, as in 1.x, but now from a rate per block per month, picking pioneers more often. The default clear radius is 6 blocks (was 15), since trees nearby now seed the gap themselves.
- Updates run every 5 seconds over 64 blocks around each player (was 10 seconds and 80 blocks); rates are per in-game time, so this only changes smoothness.
- Your 1.x config is upgraded automatically: changed settings carry over, settings at their old defaults take the new ones. `Verbose` is now `LogPlanting`, and `/forest debug` is now `/forest log`.

**Fixes**
- 1.x found the ground with the world-generation height map, which never updates: after digging or building, it looked at the wrong height. Now it uses the live map.
- `/forest config` no longer exists (it changed settings without checking them); edit the file and use `/forest reload`.

## 1.2.0

- Updated to Vintage Story 1.22.7.

## 1.x

- Forest floor with no tree or sapling within 15 blocks had a chance to grow a sapling, chosen from the local temperature and rainfall.
