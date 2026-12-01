# Design

Why Forest Regrowth 2.0 works the way it does, and how it compares with other mods that regrow trees.

## Other mods

Looked at in December 2026, from each mod's listing (not tested side by side). Vintage Story mods first, then Minecraft mods with ideas worth borrowing.

| Mod | Game | How trees come back | Fire and lightning |
| --- | --- | --- | --- |
| Forest Regrowth 1.x (this mod) | VS | Forest floor with no tree within 15 blocks grows a sapling picked from hand-written temperature and rain bands | None |
| [Forest Regeneration](https://mods.vintagestory.at/forestregeneration) | VS | Replants where forest was cut, aiming for the density in the world's forest map | None |
| [Ecosystem - Flora](https://mods.vintagestory.at/ecosystemflora) | VS | Natural spread of plants and saplings, with settings for sapling spread | None |
| [Wild Farming - Revival](https://mods.vintagestory.at/wildfarmingrevival) | VS | Healthy grown trees plant saplings nearby, with a chance and range | None |
| [Eco Machina](https://mods.vintagestory.at/ecomachina) | VS | Long-term overhaul: reproduction by seed and sapling, competition for light and space, ageing and death (roadmap) | None |
| More Saplings!, Whole Lotta Tree Seeds, Gimme One Seed Plz | VS | Felled trees drop more saplings or seeds, for players to replant | None |
| [Natural Regrowth](https://modrinth.com/mod/natural-regrowth-for-protomanlys-weather) | Minecraft | Charred trees left by wildfires collapse so the forest can regrow; storm damage too | Yes: the only one built around recovery |
| Natural Propagation, Alive | Minecraft | Leaves occasionally plant saplings of the same tree nearby; forests slowly densify | None |

What no Vintage Story mod did:

- **Recovery from fire and lightning.** Vanilla fire deletes the blocks it burns and leaves nothing behind, so a burned wood is simply gone.
- **Spread that respects ecology.** Spread mods use a flat chance and range: shade, crowding, the difference between pioneers and shade trees, and whether the land grows forest at all are ignored. Left running, they either do little or fill everything.
- **A rate per tree.** Most sample around players, so their speed changes with their own performance settings and with how many players stand together.

## Design choices

**Seed shadow, not a radius.** Seed distance follows a fat-tailed kernel: most seed within a few tree heights, about 5% carried several times further by birds, squirrels and gusts. Those few far seeds are what let real forests jump gaps and advance as a ragged front with outliers, which is what the edge pictures show.

**The parent's species.** A seed is the species of the tree that threw it, as in reality, so forests creep outwards as themselves. Only clearings and burns, with no parent to copy, pick a species from the climate.

**The game's own climate rule.** 1.x guessed temperature bands per tree. 2.0 reads `worldgen/treengenproperties.json` and uses the same rule `TreeSupplier` uses to place trees at world generation. A tree regrows where the world would have put it, worldgen changes by other mods are respected, and nothing has to be kept in step by hand. The offline checks compare the two on 2000 random climates.

**The forest map as carrying capacity.** The world's forest map decides where worldgen put forest. Using it to scale how readily seedlings take root means a forest edge next to a meadow creeps, but a steppe doesn't become a forest. Real grassland is held open by drought, fire and grazing; this stands in for all three.

**Light.** Shade-tolerant trees (maple, ebony, redwood) survive under a canopy; pioneers (birch, larch, pine) don't, but win in open sun. The result is real succession: pioneers colonise open ground and burns, and shade-tolerant trees fill in beneath established forest.

**Young trees.** Real trees bear seed after years to decades; a Vintage Story sapling is a full-size tree in about ten days. Without a delay, every new tree seeds at once and forests spread exponentially (the first version of the simulation did exactly that: 540 trees past the edge in three years). The mod remembers where it planted and waits 3 in-game years.

**Fire ecology.** Species respond to fire in three real ways, set per tree: resprouters come back from their roots on the same spot; serotinous pines release seed onto their own burn; others seed in from the unburned edge. The fire hook records burned logs and leaves (and where trunks stood) just before the game deletes them, in 8x8 patches, saved with the world.

**Lightning.** In a default world lightning starts no fires (*Lightning fires* is off), so it does nothing to forests. A strike on a tree can now blast the leaves around where it hit: a small canopy gap, the commonest real lightning damage, which the shade rules then refill.

**Grows like a sown seed.** New trees are placed as a planted tree seed (the dirt mound stage), so they sprout and grow on the game's own sapling timer, respect its temperature rule, and look like something players already know.

**Rate per tree per month.** Columns are sampled at random around players, and every rate is scaled by the area each sample stands for and the in-game time passed. So the rate is per tree, per in-game month, whatever the sampling settings, tick length or game speed; overlapping players don't double it.

**Testable without the game.** The rules live in `src/Core` and talk to the world through a small interface (`IForestWorld`). The game implements it in `src/World`; the offline checks and the simulation pictures run the same code on a grid world.

## Not done (yet)

- Trees dying of age, disease or crowding.
- Trees dropping their own seed items for animals and players to find.
- Charred standing trunks after fire (vanilla has no burned log block).
- Water dispersal along rivers for bald cypress.
