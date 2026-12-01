# In-game test checklist

The offline checks (`cd tests; dotnet run -c Release`) cover the rules. This list covers what only the real game can show. Use a creative test world with the mod installed, and `/forest log` on so every planting shows in `server-main.log`.

## Startup
- [ ] The server log shows `N tree species (...)` listing the vanilla woods, with no warnings about the worldgen table.
- [ ] `ModConfig/forestregrowth.json` is created with every section and a `Species` entry per tree.
- [ ] With a 1.x `forestregrowth.json` in place (e.g. `"SamplesPerTick": 100`), it is upgraded: `Performance.SamplesPerPlayer` is 100, `ConfigVersion` is 2.
- [ ] `/forest species` lists every tree with a climate range (none say "anywhere").

## Spread
- [ ] Stand at a forest edge next to meadow. `/forest grow 6`: new tree seeds (dirt mounds) appear, mostly within a few blocks of the edge, a few further out. `/forest stats` shows `Spread` plantings and failure reasons.
- [ ] The seeds sprout into saplings and grow into trees of the same species as the trees nearby.
- [ ] `/forest here` on open meadow shows the climate, the forest map and the trees that suit it; under a canopy it says "shaded".
- [ ] No seed appears on paths, farmland, gravel, sand, in water or in a land claim.
- [ ] Nothing appears within 2 blocks of a trunk.
- [ ] With players far apart, both areas regrow; standing together doesn't double it (compare `/forest stats` over the same time).

## Clearings
- [ ] Clear-cut a patch of forest bigger than 12x12 and stand in it. `/forest grow 12`: seedlings appear on the forest floor in the middle, mostly birch or pine in temperate climates.

## Fire
- [ ] Set fire to a patch of forest and let it burn out. `/forest scars` lists it with the woods that burned and root spots.
- [ ] `/forest here` on the burn shows the scar.
- [ ] Nothing regrows on it for a month (`/forest grow 0.5`), then it regrows (`/forest grow 6`): oaks and birches on their old trunk spots, pines from seed.
- [ ] A burned wooden house is not recorded (placed logs aren't trees).
- [ ] Save, quit and reload: `/forest scars` still lists the burn.

## Lightning
- [ ] Look at a treetop, `/forest strike` a few times: sometimes leaves around the hit vanish, and `/forest scars` shows a Lightning scar.
- [ ] A tree with a lightning rod nearby is never damaged.
- [ ] With the world's *Lightning fires* on, a strike that starts a fire records a Fire scar when it burns out.

## Performance
- [ ] With 4+ players spread out, the server's tick time doesn't change noticeably (`/debug` or a profiler).
- [ ] After sleeping through a night, regrowth catches up by at most `MaxCatchUpDays`.
