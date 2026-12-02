using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewModdingAPI.Utilities;
using StardewValley;

namespace ItemCompass;

public sealed class ModEntry : Mod
{
    private ModConfig config = new();
    private OverlayRenderer? renderer;
    private bool enabled;

    /// <summary>Alvos do mapa atual, por tela (suporta tela dividida).</summary>
    private readonly PerScreen<List<Target>> targets = new(() => new List<Target>());

    public override void Entry(IModHelper helper)
    {
        this.config = helper.ReadConfig<ModConfig>();
        this.enabled = this.config.EnabledByDefault;

        helper.Events.GameLoop.GameLaunched += (_, _) => this.renderer = new OverlayRenderer(Game1.graphics.GraphicsDevice);
        helper.Events.GameLoop.UpdateTicked += this.OnUpdateTicked;
        helper.Events.Player.Warped += (_, e) => { if (e.IsLocalPlayer) this.Rescan(); };
        helper.Events.GameLoop.SaveLoaded += (_, _) => this.Rescan();
        helper.Events.Input.ButtonsChanged += this.OnButtonsChanged;
        helper.Events.Display.RenderedHud += this.OnRenderedHud;

        helper.ConsoleCommands.Add(
            "ic_mine",
            "Mostra o estado da escada e as previsões das pedras no andar atual da mina.\n\nUso: ic_mine [all]\n- all: lista a previsão de todas as pedras.",
            (_, args) => this.DumpMine(args.Contains("all")));
    }

    /// <summary>Despeja no console (e no log do SMAPI) tudo o que influencia a escada no andar atual.</summary>
    private void DumpMine(bool listAll)
    {
        if (!Context.IsWorldReady || Game1.currentLocation is not StardewValley.Locations.MineShaft mine)
        {
            this.Monitor.Log("Você não está num andar da mina.", LogLevel.Warn);
            return;
        }

        Farmer who = Game1.player;
        var predictions = Scanner.PredictStones(mine);
        int stonesLeft = mine.stonesLeftOnThisLevel;

        var lines = new List<string>
        {
            $"=== Item Compass: {mine.Name} | andar {mine.mineLevel} | área {mine.getMineArea()} | dia {Game1.stats.DaysPlayed} ===",
            $"pedras restantes (contador do jogo): {stonesLeft} | pedras quebráveis no mapa: {predictions.Count}",
            $"ladderHasSpawned: {mine.ladderHasSpawned} | mustKillAllMonsters: {mine.mustKillAllMonstersToAdvance()} " +
                $"(slime {mine.isSlimeArea}, monstros {mine.isMonsterArea}, dino {mine.isDinoArea}) | shouldCreateLadder: {mine.shouldCreateLadderOnThisLevel()}",
            $"monstros: {mine.EnemyCount} | nível de sorte: {who.LuckLevel} | sorte do dia: {who.DailyLuck:0.000} | mineração: {who.MiningLevel} | " +
                $"estátua do anão (escada): {who.hasBuff("dwarfStatue_1")} | profissões: [{string.Join(",", who.professions)}]",
            $"chance de escada na próxima pedra: {StoneOracle.LadderChance(mine, who, stonesLeft - 1):P2}",
            $"pedras que dão escada agora: {predictions.Count(p => p.Value.Ladder)}"
        };

        if (Scanner.FindNextLadderStone(mine, predictions) is var (tile, k))
            lines.Add($"próxima escada: pedra em ({tile.X}, {tile.Y}) depois de quebrar {k} outra(s) pedra(s)");

        lines.Add("menores sorteios de escada (tile → sorteio):");
        foreach (var (t, p) in predictions.Where(p => p.Value.LadderRoll.HasValue).OrderBy(p => p.Value.LadderRoll).Take(5))
            lines.Add($"  ({t.X}, {t.Y}) → {p.LadderRoll:0.0000}{(p.Ladder ? "  [ESCADA]" : "")}");

        int withDrops = predictions.Count(p => p.Value.Drops.Keys.Any(id => id != "(O)390"));
        lines.Add($"pedras com drop útil previsto: {withDrops}");

        if (listAll)
        {
            foreach (var (t, p) in predictions.OrderBy(p => p.Key.Y).ThenBy(p => p.Key.X))
            {
                string id = mine.objects.TryGetValue(t, out var obj) ? obj.ItemId : "?";
                string drops = string.Join(", ", p.Drops.Select(d => $"{ItemRegistry.GetDataOrErrorItem(d.Key).DisplayName} x{d.Value}"));
                lines.Add($"  ({t.X}, {t.Y}) pedra {id}: {(p.Ladder ? "ESCADA; " : "")}{(drops.Length > 0 ? drops : "nada")}{(p.SecretNote ? "; nota secreta" : "")}");
            }
        }

        this.Monitor.Log(string.Join("\n", lines), LogLevel.Info);
    }

    private void OnButtonsChanged(object? sender, ButtonsChangedEventArgs e)
    {
        if (!Context.IsWorldReady || !this.config.ToggleKey.JustPressed())
            return;

        this.enabled = !this.enabled;
        Game1.addHUDMessage(new HUDMessage($"Item Compass {(this.enabled ? "ligado" : "desligado")}", HUDMessage.newQuest_type) { noIcon = true });
        if (this.enabled)
            this.Rescan();
    }

    private void OnUpdateTicked(object? sender, UpdateTickedEventArgs e)
    {
        if (this.enabled && Context.IsWorldReady && e.IsMultipleOf((uint)Math.Max(1, this.config.ScanIntervalTicks)))
            this.Rescan();
    }

    private void Rescan()
    {
        this.targets.Value = Game1.currentLocation is { } location
            ? Scanner.Scan(location, this.config)
            : new List<Target>();
    }

    private void OnRenderedHud(object? sender, RenderedHudEventArgs e)
    {
        if (!this.enabled || this.renderer is null || !Context.IsWorldReady)
            return;
        if (Game1.activeClickableMenu is not null || Game1.eventUp || !Game1.displayHUD || Game1.game1.takingMapScreenshot)
            return;

        this.renderer.Draw(e.SpriteBatch, this.targets.Value, this.config);
    }
}
