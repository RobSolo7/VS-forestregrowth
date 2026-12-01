# Tree species

Default settings for each vanilla tree, from `resources/assets/forestregrowth/config/species.json`, and the real tree behind each. Change any of them under `Species` in the config ([CONFIG.md](CONFIG.md#species)).

Climate ranges aren't here: each tree's comes from the game's own tree worldgen table at startup. `/forest species` lists what was found in your world, and `/forest here` shows which trees suit the spot you're looking at.

| Tree | Seed distance | Seed amount | Shade tolerance | Pioneer | After fire | Why |
| --- | --- | --- | --- | --- | --- | --- |
| Birch | 12 | 1.4 | 15% | yes | Resprout | Tiny wind-blown seed in huge numbers; the classic first tree on burns and clearings; sprouts from stumps |
| Pine | 10 | 1.0 | 25% | yes | Serotinous | Winged seed; many pines keep cones sealed until fire opens them, reseeding their own burns |
| Larch | 10 | 1.0 | 10% | yes | Seed | The most light-hungry conifer; thick bark survives ground fires and it colonises burns from the edge |
| Oak | 5 | 0.8 | 45% | no | Resprout | Heavy acorns fall close, but jays bury them far away; vigorous root sprouter |
| Walnut | 4 | 0.6 | 30% | no | Resprout | Big nuts spread by squirrels; needs light; sprouts from the stump |
| Maple | 8 | 1.2 | 90% | no | Resprout | Helicopter seeds; seedlings wait for years in deep shade for a gap |
| Crimson king maple | 8 | 1.2 | 90% | no | Resprout | As maple |
| Acacia | 6 | 0.8 | 15% | yes | Resprout | Pods spread by grazers; heat breaks seed dormancy; resprouts after savanna fires |
| Kapok | 16 | 0.8 | 20% | yes | Seed | Seed floats far on silky fibre; a fast colonist of gaps |
| Bald cypress | 4 | 0.6 | 30% | no | Resprout | Cones drift on water; spreads slowly on land; sprouts from stumps |
| Redwood | 6 | 0.5 | 75% | no | Resprout | Famous for surviving fire and sprouting rings of new trunks from burned roots |
| Ebony | 5 | 0.4 | 85% | no | Seed | Fruit spread by animals; slow, shade-loving rainforest tree |
| Purpleheart | 8 | 0.5 | 60% | no | Seed | Winged seed; rainforest canopy tree |
| *default* | 6 | 1.0 | 50% | no | Seed | Any tree without its own entry, including most modded trees |

- **Seed distance** is the average in blocks; 5% of seed goes about four times further (`Spread.LongDistanceShare`, `LongDistanceFactor`).
- **Seed amount** multiplies `Spread.SeedsPerTreePerMonth`.
- **Shade tolerance** is the chance a seedling survives under a canopy compared with open ground. In open sun, trees that aren't pioneers take root half as often.
- Entries for trees that aren't in a world are simply unused.
