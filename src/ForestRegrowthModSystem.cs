using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using ForestRegrowth.Core;
using ForestRegrowth.Data;
using ForestRegrowth.World;
using HarmonyLib;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace ForestRegrowth
{
    /// <summary>
    /// Server-side only. Players don't need the mod; if they have it, they also get its handbook
    /// pages (the assets load on their side automatically).
    /// </summary>
    public class ForestRegrowthModSystem : ModSystem
    {
        public const string ModId = "forestregrowth";
        const string ConfigFile = "forestregrowth.json";
        const string ScarsKey = "forestregrowth-scars";
        const string YoungKey = "forestregrowth-youngtrees";

        public static ForestRegrowthModSystem Instance { get; private set; }

        public RegrowthConfig Config { get; private set; } = new RegrowthConfig();
        public Disturbances Disturbances { get; private set; }

        ICoreServerAPI sapi;
        Harmony harmony;
        TreeBlocks blocks;
        Regrowth regrowth;
        readonly ScarMap scars = new ScarMap();
        readonly YoungTrees young = new YoungTrees();
        List<SpeciesTraits> speciesDefaults;
        long tickListener;
        double lastDays = -1;
        bool configReadOk;

        public override bool ShouldLoad(EnumAppSide forSide) => forSide == EnumAppSide.Server;

        public override void StartServerSide(ICoreServerAPI api)
        {
            sapi = api;
            Instance = this;
            Config = LoadConfig();

            harmony = new Harmony(ModId);
            harmony.PatchAll(typeof(ForestRegrowthModSystem).Assembly);

            api.Event.SaveGameLoaded += OnSaveGameLoaded;
            api.Event.GameWorldSave += () =>
            {
                sapi.WorldManager.SaveGame.StoreData(ScarsKey, scars.Serialize());
                sapi.WorldManager.SaveGame.StoreData(YoungKey, young.Serialize());
            };
            RegisterCommands();
        }

        RegrowthConfig LoadConfig()
        {
            string path = Path.Combine(GamePaths.ModConfig, ConfigFile);
            try
            {
                configReadOk = true;
                return File.Exists(path) ? ConfigLoader.Parse(File.ReadAllText(path)) : new RegrowthConfig();
            }
            catch (Exception e)
            {
                // Don't overwrite a file the player is halfway through editing.
                Mod.Logger.Error("Could not read {0} ({1}). Using defaults for this session; fix or delete the file.", ConfigFile, e.Message);
                configReadOk = false;
                return new RegrowthConfig();
            }
        }

        /// <summary>Writes the config back with every current setting listed (new ones included).</summary>
        void SaveConfig()
        {
            if (!configReadOk) return;
            try { sapi.StoreModConfig(Config, ConfigFile); }
            catch (Exception e) { Mod.Logger.Warning("Could not save {0}: {1}", ConfigFile, e.Message); }
        }

        void OnSaveGameLoaded()
        {
            speciesDefaults = sapi.Assets.Get(new AssetLocation(ModId, "config/species.json")).ToObject<SpeciesFile>().Species;
            BuildWorld();

            if (!scars.Load(sapi.WorldManager.SaveGame.GetData(ScarsKey)))
                Mod.Logger.Warning("Could not read the saved burn scars; starting with none.");
            if (!young.Load(sapi.WorldManager.SaveGame.GetData(YoungKey)))
                Mod.Logger.Warning("Could not read the saved list of young trees; they will seed straight away.");

            tickListener = sapi.Event.RegisterGameTickListener(OnTick, (int)(Math.Max(1, Config.Performance.TickIntervalSeconds) * 1000));
        }

        /// <summary>(Re)builds everything that depends on the config: block lists, species, the rules.</summary>
        void BuildWorld()
        {
            blocks = TreeBlocks.Build(sapi, Config);
            var catalog = blocks.BuildCatalog(sapi, Config, CloneDefaults(), Mod.Logger);
            SaveConfig();

            Disturbances?.Stop();
            Disturbances = new Disturbances(sapi, blocks, scars, () => Config);
            Disturbances.Start();

            regrowth = new Regrowth(Config, catalog, scars, new GameForest(sapi, blocks, () => Config), new Random(sapi.World.Rand.Next()), young);

            int noClimate = catalog.All.Count(s => s.Climate == null);
            Mod.Logger.Notification("{0} tree species ({1}){2}; {3} ground blocks. Type /forest for status.",
                catalog.Count, string.Join(", ", catalog.All.Select(s => s.Wood)),
                noClimate > 0 ? $", {noClimate} without a worldgen climate (they only spread from their own trees)" : "",
                blocks.Ground.Count);
        }

        /// <summary>A fresh copy of species.json (the merge writes the player's overrides into it).</summary>
        List<SpeciesTraits> CloneDefaults() =>
            Newtonsoft.Json.JsonConvert.DeserializeObject<List<SpeciesTraits>>(Newtonsoft.Json.JsonConvert.SerializeObject(speciesDefaults));

        void OnTick(float dt)
        {
            if (regrowth == null) return;
            double now = sapi.World.Calendar.TotalDays;
            if (lastDays < 0 || now < lastDays) { lastDays = now; return; }
            double elapsed = now - lastDays;
            lastDays = now;
            if (!Config.Enabled) return;

            var centres = PlayerCentres();
            if (centres.Count == 0) return;
            regrowth.Tick(centres, now, elapsed, sapi.World.Calendar.DaysPerMonth);
        }

        List<(int x, int z)> PlayerCentres()
        {
            var list = new List<(int, int)>();
            foreach (var p in sapi.World.AllOnlinePlayers)
            {
                if (!(p is IServerPlayer sp) || sp.ConnectionState != EnumClientState.Playing || sp.Entity == null) continue;
                var pos = sp.Entity.Pos;
                if (pos.Dimension != 0) continue;
                list.Add(((int)pos.X, (int)pos.Z));
            }
            return list;
        }

        // ------------------------------------------------------------------ commands

        void RegisterCommands()
        {
            var parsers = sapi.ChatCommands.Parsers;
            sapi.ChatCommands.Create("forest")
                .WithDescription("Forest Regrowth status and test tools")
                .RequiresPrivilege(Privilege.controlserver)
                .HandleWith(args => TextCommandResult.Success(Status()))
                .BeginSubCommand("here")
                    .WithDescription("What regrowth sees at the block you are looking at (or standing on)")
                    .RequiresPlayer()
                    .HandleWith(Here)
                .EndSubCommand()
                .BeginSubCommand("species")
                    .WithDescription("List every tree species: traits and climate source")
                    .HandleWith(args => TextCommandResult.Success(SpeciesList()))
                .EndSubCommand()
                .BeginSubCommand("stats")
                    .WithDescription("Saplings planted and why seeds failed since the server started. 'reset' to zero them")
                    .WithArgs(parsers.OptionalWord("reset"))
                    .HandleWith(args =>
                    {
                        if (regrowth == null) return TextCommandResult.Error("Not loaded yet");
                        if ((string)args[0] == "reset") { regrowth.Stats.Reset(); return TextCommandResult.Success("Stats reset"); }
                        return TextCommandResult.Success(Stats());
                    })
                .EndSubCommand()
                .BeginSubCommand("scars")
                    .WithDescription("List remembered burns and lightning gaps near you")
                    .RequiresPlayer()
                    .HandleWith(Scars)
                .EndSubCommand()
                .BeginSubCommand("grow")
                    .WithDescription("Run regrowth around you as if this many in-game months passed (testing)")
                    .RequiresPlayer()
                    .WithArgs(parsers.OptionalFloat("months", 1))
                    .HandleWith(Grow)
                .EndSubCommand()
                .BeginSubCommand("strike")
                    .WithDescription("Call lightning down on the block you are looking at (testing)")
                    .RequiresPlayer()
                    .HandleWith(Strike)
                .EndSubCommand()
                .BeginSubCommand("log")
                    .WithDescription("Toggle writing every planting to the server log")
                    .HandleWith(args =>
                    {
                        Config.LogPlanting = !Config.LogPlanting;
                        SaveConfig();
                        return TextCommandResult.Success("Planting log " + (Config.LogPlanting ? "on" : "off"));
                    })
                .EndSubCommand()
                .BeginSubCommand("reload")
                    .WithDescription("Re-read the config file")
                    .HandleWith(args =>
                    {
                        Config = LoadConfig();
                        if (speciesDefaults != null) BuildWorld();
                        return TextCommandResult.Success(configReadOk ? "Config reloaded. " + Status() : "Config has an error (see server log); using defaults");
                    })
                .EndSubCommand();
        }

        string Status()
        {
            if (regrowth == null) return "Forest Regrowth is still loading.";
            var sb = new StringBuilder();
            sb.Append("Forest Regrowth ").Append(Mod.Info.Version).Append(": ").Append(Config.Enabled ? "on" : "OFF");
            sb.Append(" | spread ").Append(Config.Spread.Enabled ? "on" : "off");
            sb.Append(", clearings ").Append(Config.Clearings.Enabled ? "on" : "off");
            sb.Append(", fire recovery ").Append(Config.Fire.Enabled ? "on" : "off");
            sb.Append(", lightning ").Append(Config.Lightning.Enabled ? "on" : "off");
            sb.Append(" | ").Append(regrowth.Catalog.Count).Append(" species, ").Append(scars.Count).Append(" scars remembered, ").Append(young.Count).Append(" young trees not seeding yet");
            sb.Append(" | planted since start: ").Append(regrowth.Stats.TotalPlanted);
            if (!sapi.World.Config.GetBool("lightningFires", false)) sb.Append(" | Note: the world's 'Lightning fires' setting is off, so lightning never starts fires (it can still blast leaves).");
            sb.Append("\nSubcommands: here, species, stats, scars, grow, strike, log, reload");
            return sb.ToString();
        }

        TextCommandResult Here(TextCommandCallingArgs args)
        {
            if (regrowth == null) return TextCommandResult.Error("Not loaded yet");
            var player = args.Caller.Player;
            var at = player.CurrentBlockSelection?.Position ?? player.Entity.Pos.AsBlockPos;
            var world = new GameForest(sapi, blocks, () => Config);
            var col = world.Probe(at.X, at.Z);
            if (!col.Loaded) return TextCommandResult.Error("That column isn't loaded");

            var sb = new StringBuilder();
            var ground = sapi.World.BlockAccessor.GetBlock(new BlockPos(at.X, col.GroundY, at.Z, 0));
            sb.Append("Ground ").Append(ground.Code).Append(" at y=").Append(col.GroundY);
            sb.Append(col.GroundOk ? " (a seedling can grow here)" : " (no seedling can grow here)");
            if (col.ForestFloor) sb.Append(", forest floor");
            if (col.Canopy) sb.Append(", shaded");
            if (col.Trunk != null) sb.Append(", trunk of ").Append(col.Trunk);
            if (col.Sapling) sb.Append(", sapling");
            if (col.Claimed) sb.Append(", land claim (protected)");
            int crowd = world.CountWoody(at.X, col.GroundY, at.Z, Regrowth.CrowdingRadius, Regrowth.MinSpacing, out bool tooClose);
            sb.Append("\nTrees and saplings within ").Append(Regrowth.CrowdingRadius).Append(": ").Append(crowd)
              .Append(crowd >= Regrowth.MaxCrowding ? " (too crowded)" : "").Append(tooClose ? " (one is too close)" : "");
            var c = world.ClimateAt(at.X, col.GroundY, at.Z);
            sb.Append("\nClimate: ").Append(c.Temp.ToString("0")).Append("°C, rain ").Append((c.Rain / 2.55f).ToString("0"))
              .Append("%, fertility ").Append((c.Fert / 2.55f).ToString("0")).Append("%, forest map ").Append((c.Forest / 2.55f).ToString("0")).Append('%');
            var fits = regrowth.Catalog.All
                .Select(s => (s, w: ClimateFit.PickWeight(s.Climate, c), surv: ClimateFit.Survival(s.Climate, c)))
                .Where(f => f.surv > 0).OrderByDescending(f => f.w).ToList();
            sb.Append("\nTrees that suit this climate: ").Append(fits.Count == 0 ? "none" : string.Join(", ", fits.Select(f => f.s.Wood + (f.s.Climate == null ? " (any)" : " " + (f.surv * 100).ToString("0") + "%"))));
            var scar = scars.At(at.X, at.Z);
            if (scar != null)
            {
                double age = sapi.World.Calendar.TotalDays - scar.StartDays;
                sb.Append("\nScar (").Append(scar.Cause).Append(") ").Append(age.ToString("0.#")).Append(" days ago: burned ")
                  .Append(string.Join(", ", scar.Burned.Select(kv => kv.Key))).Append(", ").Append(scar.Roots.Count).Append(" root spots, ").Append(scar.Planted).Append(" regrown");
            }
            return TextCommandResult.Success(sb.ToString());
        }

        string SpeciesList()
        {
            if (regrowth == null) return "Not loaded yet";
            var sb = new StringBuilder();
            foreach (var s in regrowth.Catalog.All)
            {
                var t = s.Traits;
                sb.Append(s.Wood).Append(": seed ").Append(t.SeedDistance.ToString("0.#")).Append(" blocks x").Append(t.SeedRate.ToString("0.##"))
                  .Append(", shade ").Append((t.ShadeTolerance * 100).ToString("0")).Append('%')
                  .Append(t.Pioneer ? ", pioneer" : "").Append(", after fire: ").Append(t.AfterFire)
                  .Append(s.Climate == null ? ", climate: anywhere its parents grow" : $", climate {s.Climate.MinTemp}..{s.Climate.MaxTemp}°C")
                  .Append(t.Enabled ? "" : " (OFF)").AppendLine();
            }
            return sb.ToString();
        }

        string Stats()
        {
            var st = regrowth.Stats;
            var sb = new StringBuilder();
            sb.Append("Planted: ").Append(st.TotalPlanted == 0 ? "none yet" : string.Join(", ", st.Planted.Select(kv => kv.Key + " " + kv.Value)));
            sb.Append(" | columns checked ").Append(st.ColumnsChecked).Append(", seeds thrown ").Append(st.SeedsThrown);
            if (Disturbances != null) sb.Append(" | burned blocks ").Append(Disturbances.BurnedBlocks).Append(", lightning strikes ").Append(Disturbances.Strikes).Append(" (").Append(Disturbances.CrownsDamaged).Append(" crowns blasted)");
            if (st.Failed.Count > 0) sb.Append("\nWhy seeds failed: ").Append(string.Join(", ", st.Failed.OrderByDescending(kv => kv.Value).Select(kv => kv.Key + " " + kv.Value)));
            return sb.ToString();
        }

        TextCommandResult Scars(TextCommandCallingArgs args)
        {
            var p = args.Caller.Player.Entity.Pos;
            double now = sapi.World.Calendar.TotalDays;
            var near = scars.All.Where(s => Math.Abs(s.CentreX - p.X) < 256 && Math.Abs(s.CentreZ - p.Z) < 256)
                .OrderBy(s => (s.CentreX - p.X) * (s.CentreX - p.X) + (s.CentreZ - p.Z) * (s.CentreZ - p.Z)).Take(15).ToList();
            if (near.Count == 0) return TextCommandResult.Success($"No scars within 256 blocks ({scars.Count} in the world)");
            var sb = new StringBuilder();
            foreach (var s in near)
                sb.Append(s.Cause).Append(" at ").Append(s.CentreX).Append(", ").Append(s.CentreZ).Append(": ").Append((now - s.StartDays).ToString("0.#"))
                  .Append(" days ago, burned ").Append(string.Join("/", s.Burned.Keys)).Append(", ").Append(s.Planted).Append(" regrown, ").Append(s.Roots.Count).Append(" roots waiting").AppendLine();
            return TextCommandResult.Success(sb.ToString());
        }

        TextCommandResult Grow(TextCommandCallingArgs args)
        {
            if (regrowth == null) return TextCommandResult.Error("Not loaded yet");
            float months = Math.Clamp((float)args[0], 0.1f, 24f);
            var p = args.Caller.Player.Entity.Pos;
            var centres = new List<(int, int)> { ((int)p.X, (int)p.Z) };
            int before = regrowth.Stats.TotalPlanted;
            double dpm = sapi.World.Calendar.DaysPerMonth;
            double step = Math.Max(0.01, Config.Performance.MaxCatchUpDays);
            double total = months * dpm, now = sapi.World.Calendar.TotalDays;
            // Scars age along with the simulated time (and a burn regrows sooner afterwards in real time too).
            for (double done = 0; done < total; done += step)
            {
                double dt = Math.Min(step, total - done);
                foreach (var s in scars.All) s.StartDays -= dt;
                regrowth.Tick(centres, now, dt, dpm);
            }
            return TextCommandResult.Success($"Simulated {months:0.#} months around you: {regrowth.Stats.TotalPlanted - before} saplings planted. /forest stats for details.");
        }

        TextCommandResult Strike(TextCommandCallingArgs args)
        {
            var sel = args.Caller.Player.CurrentBlockSelection;
            if (sel == null) return TextCommandResult.Error("Look at a tree");
            var weather = sapi.ModLoader.GetModSystem<WeatherSystemServer>();
            if (weather == null) return TextCommandResult.Error("No weather system");
            weather.SpawnLightningFlash(new Vec3d(sel.Position.X + 0.5, sel.Position.Y + 1, sel.Position.Z + 0.5));
            return TextCommandResult.Success("Lightning called. /forest scars to see what it did.");
        }

        public override void Dispose()
        {
            if (tickListener != 0) sapi?.Event.UnregisterGameTickListener(tickListener);
            Disturbances?.Stop();
            harmony?.UnpatchAll(ModId);
            if (Instance == this) Instance = null;
        }
    }
}
