# Forest Regrowth

![Forest Regrowth](docs/moddb/banner-1280x400.png)

Forests that live, for **Vintage Story 1.22**.

Vanilla forests never come back on their own: cut a wood down and it stays cut. With Forest Regrowth, trees seed new trees around them. Forest edges creep out into the land around them, clearings fill back in, and woods that burn or are struck by lightning recover over the next few years, the way real forests do. All of it follows the climate, so each place regrows the trees the world would have grown there.

- **Forest edges creep**: every tree throws seed. Most lands within a few blocks; a little is carried far by wind and animals (birch and kapok far, acorns and walnuts close). The edge of a wood moves out into the meadow over the years, with a few scattered pioneers ahead of it.
- **Real seedling rules**: a seed only takes root on soil or forest floor with room around it. Under a canopy only shade-tolerant trees (maple, ebony, redwood) do well; in open sun, light-loving pioneers (birch, pine, larch) win.
- **Grassland stays grassland**: land the world made without trees (meadow, steppe, tundra) takes seedlings far less readily, so forests creep into it at their edges without swallowing it.
- **Climate-aware**: whether a tree can grow somewhere is decided by the game's own tree worldgen table and rule, so regrowth puts back what worldgen would have put there, including trees from other mods that add themselves to that table.
- **Young trees grow up first**: a tree the mod planted doesn't throw seed for 3 in-game years, so spread stays gradual instead of exploding.
- **Clearings fill in**: forest floor far from any tree slowly gets seedlings from seed in the soil, pioneers first. Big clear-cuts come back even with no trees left nearby.
- **Fire recovery**: burned forest is remembered. About a month later it starts to regrow, faster than normal for three years. Oaks, birches, redwoods and other resprouters sprout again from their roots on the spot; fire opens pine cones, so burned pine woods reseed thickly with pine; pioneers blow in.
- **Lightning**: a strike on a tree can blast the leaves off around where it hit, opening a gap in the canopy that fills in again. (Lightning only starts fires if the world's *Lightning fires* setting is on.)
- **Natural growth**: new trees start as a planted seed in a dirt mound, sprout into a sapling and grow into a tree on the game's own timer, as if a player had sown them.
- **Leaves your land alone**: never plants inside land claims, and only in soil and forest floor, so farmland, paths, floors and gravel stay clear.
- **Handbook**: a *Forests* category explaining how forests regrow, after fire and lightning, and every tree species (for players who install the mod).
- **Server-side**: players don't need it. Installing it on clients too adds the handbook pages.
- **Fully configurable**: every rate, every tree. See [docs/CONFIG.md](docs/CONFIG.md).

![A forest edge creeping into meadow over five years](docs/moddb/spread-1280.png)

![A burned pine and oak wood recovering over three years](docs/moddb/burn-1280.png)

*Both pictures are simulated with the mod's own rules ([how](DEVELOPMENT.md#simulation-pictures)).*

## Made with AI

Forest Regrowth 2.0 was built with AI. The code, game data, handbook, documentation and images were written by Claude (Anthropic's AI model), with the ideas, design decisions and review from RobSolo7.

## Installing

Download the zip from the [Vintage Story mod database](https://mods.vintagestory.at/show/mod/45557) or the [GitHub releases](https://github.com/RobSolo7/VS-forestregrowth/releases) and drop it, unzipped, into your `VintagestoryData/Mods` folder. Needed on the server (or in singleplayer). Players on a server can install it too for the handbook pages. Requires Vintage Story 1.22.

**Updating from 1.x?** Your old `forestregrowth.json` is upgraded automatically. Any setting you changed is carried over; settings left at their old defaults take the new ones.

**Adding it to an existing world?** Nothing changes at once. Regrowth happens around players, so the woods you spend time near will slowly start to spread and refill.

## Compatibility

- **Modded trees** are picked up automatically when they follow the vanilla block names (`log-grown-{wood}`, `leaves-grown-{wood}`, `sapling-{wood}-free`). They use the `default` settings unless given their own entry under `Species` in the config. If a tree mod adds its trees to the game's worldgen table, they also regrow in clearings and burns; otherwise they spread only from their own trees.
- **Other tree-spreading mods** (for example ones that make trees drop or plant saplings) will add to this one. Lower `Spread.SeedsPerTreePerMonth` if forests grow too fast.
- Adds no new blocks or items, so it can be removed from a world at any time.

## Known issues

- Regrowth only happens near players, like vanilla crops in unloaded chunks: an area nobody visits doesn't change.
- Saplings planted by players count as trees straight away (only the mod's own plantings wait 3 years before seeding).
- Lightning doesn't start fires in a default world. Turn on the world's *Lightning fires* setting for that (World settings, Survival challenges).

## Reporting bugs

Open an issue on [GitHub](https://github.com/RobSolo7/VS-forestregrowth/issues) with:

1. What happened, and what you expected.
2. Steps to make it happen again, if you can.
3. Your game version and mod version, and whether it's singleplayer or a server.
4. Your log: `VintagestoryData/Logs/server-main.log` (search it for `forestregrowth`).
5. Your other mods (a screenshot of the mod manager is fine).

## Config

`VintagestoryData/ModConfig/forestregrowth.json` is created on first run with every setting filled in. It's split into sections:

| Section | Covers |
| --- | --- |
| `Spread` | How much seed trees throw, how far, how readily it takes root, how long young trees wait, how far into open land |
| `Clearings` | Seedlings on forest floor far from any tree |
| `Fire` | Burn recovery: delay, how long, how fast, resprouting, fire-adapted pines |
| `Lightning` | Leaves blasted off struck trees |
| `Ground` | Which blocks seedlings grow in, which plants they push aside, land claims |
| `Performance` | How often it runs, how far around players, how much per update |
| `Species` | Every tree: seed distance and amount, shade tolerance, pioneer, what it does after fire |

**[docs/CONFIG.md](docs/CONFIG.md)** explains every setting, with quick recipes ("faster forests", "no lightning damage", "only refill forest floor like 1.x"). Use `/forest reload` after editing, or restart.

## Admin commands

Requires `controlserver`.

| Command | Does |
| --- | --- |
| `/forest` | Status: what's on, species found, scars remembered, saplings planted |
| `/forest here` | What regrowth sees at the block you look at: ground, shade, crowding, climate, which trees suit it, any burn scar |
| `/forest species` | Every tree species and its settings |
| `/forest stats [reset]` | Saplings planted by cause, and why seeds failed |
| `/forest scars` | Burns and lightning gaps remembered near you |
| `/forest grow [months]` | Run regrowth around you as if that many in-game months passed (for testing) |
| `/forest strike` | Call lightning down on the block you look at (for testing) |
| `/forest log` | Toggle writing every planting to the server log |
| `/forest reload` | Re-read the config file |

## Learn more

- In game: the *Forests* handbook category
- [Tree species and why they behave as they do](docs/SPECIES.md)
- [How it compares to other regrowth mods, and the design](docs/DESIGN.md)
- [Every config setting](docs/CONFIG.md)
- [Changelog](CHANGELOG.md)
- Building from source or contributing: [DEVELOPMENT.md](DEVELOPMENT.md)

## License

[GNU General Public License v3.0](LICENSE)
