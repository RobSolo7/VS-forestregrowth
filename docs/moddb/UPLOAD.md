# Mod database listing

The mod page is at **https://mods.vintagestory.at/show/mod/45557**. This is how to set it up for 2.0, in the same layout as Blight & Blossom's page: banner, short pitch, features, pictures, install, config, commands, compatibility, known issues, how to report bugs, links. Each release's changelog goes on the Files tab.

## The mod page (Edit)

| Field | Value |
| --- | --- |
| Status | Published |
| Category | Game Mod |
| Tags | Survival, Realism, Worldgen (the site has no AI tag; the description's *Made with AI* section covers it) |
| Name | `Forest Regrowth` |
| URL alias | `forestregrowth` (the GitHub issue page and README can then link `https://mods.vintagestory.at/forestregrowth`) |
| Summary (100 characters at most) | `Trees seed new trees: forest edges creep, clearings refill, burns and lightning gaps recover.` |
| Text | Open [`description.html`](description.html) in a browser, Ctrl+A, Ctrl+C, paste into the editor. Its images must be the page's own uploaded screenshots on `moddbcdn.vintagestory.at` (Simple VS Manager blocks images from anywhere else): upload the screenshots first, then replace each `REPLACE-...` image address in the file with the uploaded copy's address. It sits in an 800px column; if the paste drops that, wrap it in `<div style="max-width: 800px;">` with the editor's Source code button |
| Screenshots (slideshow order) | [`banner-1280x400.png`](banner-1280x400.png), [`spread-1280.png`](spread-1280.png), [`burn-1280.png`](burn-1280.png), plus [`logo-480.png`](logo-480.png) for the logo. In-game shots of a forest edge and a regrowing burn would be good additions once tested |
| Source code | `https://github.com/RobSolo7/VS-forestregrowth` |
| Issue tracker | `https://github.com/RobSolo7/VS-forestregrowth/issues` |
| Side | Server side mod (optional on clients: handbook only) |
| ModDB logo and External logo | `logo-480.png` |

Screenshot rules on the site: at most **1920x1080** and **2 MB**; uploads apply straight away, order and logo choice need **Save**; the logo must be 480x480 or 480x320 and is chosen from the uploaded screenshots.

## A new release (Files tab, Add release)

1. Bump the version in `resources/modinfo.json` and `src/ForestRegrowth.csproj`, add it to `CHANGELOG.md` (the offline checks fail if these disagree).
2. Build: `cd src; dotnet build -c Release`, then run the offline checks: `cd tests; dotnet run -c Release`.
3. Go through [TESTING.md](../TESTING.md) in game.
4. On the mod page, **Add release** and upload `bin/forestregrowth_<version>.zip`.
5. Tick every game version it works on.
6. Paste a short changelog (below), then **Save**.
7. Make a matching GitHub release with the same zip.

The 2.0.0 changelog for the Files tab:

```
Rewrite: forests now behave like forests.

New
- Trees seed new trees around them: forest edges creep outwards, with scattered pioneers ahead
- Seedlings need room and the right light: shade trees under canopy, pioneers in the open
- Climate from the game's own tree worldgen rule; grassland stays mostly grassland
- Young trees wait 3 in-game years before seeding, so spread stays gradual
- Burned forest recovers: resprouting oaks and birches, fire-opened pine cones, pioneers
- Lightning can blast leaves off trees, opening gaps that refill
- New trees start as planted seeds and grow on the game's own timer
- Land claims are never planted
- Forests handbook category (install on clients too to see it)
- /forest here, species, stats, scars, grow, strike, log, reload

Your 1.x config is upgraded automatically.
Full changelog: https://github.com/RobSolo7/VS-forestregrowth/blob/main/CHANGELOG.md
```
