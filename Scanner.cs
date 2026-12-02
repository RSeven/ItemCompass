using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Locations;
using StardewValley.Monsters;
using StardewValley.Objects;
using StardewValley.TerrainFeatures;

namespace ItemCompass;

public enum TargetKind
{
    Forage,
    ArtifactSpot,
    Crop,
    Machine,
    Monster,
    Ore,
    Gem,
    Ladder,
    LadderStone,
    /// <summary>Pedra que vira escada depois de quebrar N outras pedras.</summary>
    LadderSoon,
    /// <summary>Pedra comum que vai soltar algo útil (geodo, minério, carvão...).</summary>
    StoneDrop
}

/// <summary>Algo que vale a pena apontar no mapa: um item num tile fixo ou um monstro em movimento.</summary>
public sealed class Target
{
    private readonly Vector2 tile;

    public TargetKind Kind { get; }

    /// <summary>Chave do ícone: ID qualificado do item (ex.: "(O)16") ou "monster:&lt;nome&gt;".</summary>
    public string IconKey { get; }

    /// <summary>Monstro rastreado (posição atualizada a cada frame), ou null para itens fixos.</summary>
    public Monster? Monster { get; }

    public Target(TargetKind kind, Vector2 tile, string itemId)
    {
        this.Kind = kind;
        this.tile = tile;
        this.IconKey = itemId;
    }

    /// <summary>Texto extra no rótulo (ex.: "+7" pedras até a escada).</summary>
    public string? Note { get; init; }

    /// <summary>Sprite próprio do ícone (ex.: tile de escada), em vez do ícone de um item.</summary>
    public Texture2D? Texture { get; }
    public Rectangle SourceRect { get; }

    public Target(TargetKind kind, Vector2 tile, string iconKey, Texture2D texture, Rectangle sourceRect)
        : this(kind, tile, iconKey)
    {
        this.Texture = texture;
        this.SourceRect = sourceRect;
    }

    public Target(Monster monster)
    {
        this.Kind = TargetKind.Monster;
        this.Monster = monster;
        this.IconKey = "monster:" + monster.Name;
    }

    /// <summary>Centro do alvo em pixels do mundo.</summary>
    public Vector2 WorldCenter => this.Monster is { } m
        ? m.GetBoundingBox().Center.ToVector2()
        : this.tile * Game1.tileSize + new Vector2(Game1.tileSize / 2f);

    /// <summary>Falso quando o monstro morreu, sumiu do mapa ou ficou invisível desde a última varredura.</summary>
    public bool IsValid => this.Monster is not { } m
        || (m.Health > 0 && !m.IsInvisible && m.currentLocation == Game1.currentLocation);
}

/// <summary>Varre o mapa atual em busca de alvos.</summary>
public static class Scanner
{
    private const string ArtifactSpotId = "(O)590";
    private const string SeedSpotId = "(O)SeedSpot";

    /// <summary>Pedras de minério → item que elas dropam (de GameLocation.breakStone).</summary>
    private static readonly Dictionary<string, string> OreNodes = new()
    {
        ["(O)751"] = "(O)378", ["(O)849"] = "(O)378",                 // cobre
        ["(O)290"] = "(O)380", ["(O)850"] = "(O)380",                 // ferro
        ["(O)764"] = "(O)384", ["(O)VolcanoGoldNode"] = "(O)384",     // ouro
        ["(O)765"] = "(O)386",                                        // irídio
        ["(O)95"] = "(O)909",                                         // radioativo
        ["(O)843"] = "(O)848", ["(O)844"] = "(O)848",                 // fragmento de brasa
        ["(O)BasicCoalNode0"] = "(O)382", ["(O)BasicCoalNode1"] = "(O)382",
        ["(O)VolcanoCoalNode0"] = "(O)382", ["(O)VolcanoCoalNode1"] = "(O)382" // carvão
    };

    /// <summary>Pedras de gema e de geodo → item que elas dropam.</summary>
    private static readonly Dictionary<string, string> GemNodes = new()
    {
        ["(O)2"] = "(O)72",   // diamante
        ["(O)4"] = "(O)64",   // rubi
        ["(O)6"] = "(O)70",   // jade
        ["(O)8"] = "(O)66",   // ametista
        ["(O)10"] = "(O)68",  // topázio
        ["(O)12"] = "(O)60",  // esmeralda
        ["(O)14"] = "(O)62",  // água-marinha
        ["(O)44"] = "(O)44",  // pedra de gema (gema aleatória): mostra a própria pedra
        ["(O)46"] = "(O)46",  // pedra mística
        ["(O)75"] = "(O)535", // geodo
        ["(O)76"] = "(O)536", // geodo congelado
        ["(O)77"] = "(O)537", // geodo de magma
        ["(O)819"] = "(O)749" // geodo omni
    };

    public static List<Target> Scan(GameLocation location, ModConfig config)
    {
        var found = new List<Target>();

        MineShaft? mine = location as MineShaft;
        var predictions = mine is not null && (config.PredictLadderStones || config.PredictStoneDrops)
            ? PredictStones(mine)
            : new Dictionary<Vector2, StonePrediction>();

        // objetos colocados no mapa: pedras, forrageáveis, pontos de artefato, máquinas, vasos
        foreach (var (tile, obj) in location.objects.Pairs)
        {
            string id = obj.QualifiedItemId;
            string? predicted = config.PredictStoneDrops ? BestDrop(predictions.GetValueOrDefault(tile)) : null;

            if (OreNodes.TryGetValue(id, out string? ore))
            {
                if (config.ShowOres)
                    found.Add(new Target(TargetKind.Ore, tile, predicted ?? ore));
                continue;
            }

            if (GemNodes.TryGetValue(id, out string? gem))
            {
                // na pedra de gema (44) a previsão revela qual gema vai sair
                if (config.ShowGems)
                    found.Add(new Target(TargetKind.Gem, tile, predicted ?? gem));
                continue;
            }

            if (id is ArtifactSpotId or SeedSpotId)
            {
                if (config.ShowArtifactSpots)
                    found.Add(new Target(TargetKind.ArtifactSpot, tile, id));
                continue;
            }

            if (obj.IsBreakableStone())
            {
                // pedra comum: só aparece se a previsão disser que solta algo útil
                if (predicted is not null)
                    found.Add(new Target(TargetKind.StoneDrop, tile, predicted));
                continue;
            }

            if (obj.IsSpawnedObject && !obj.bigCraftable.Value && obj.Type != "Litter")
            {
                if (config.ShowForage)
                    found.Add(new Target(TargetKind.Forage, tile, id));
                continue;
            }

            if (obj is IndoorPot pot)
            {
                if (config.ShowReadyCrops && TryGetReadyCrop(pot.hoeDirt.Value, out string cropId))
                    found.Add(new Target(TargetKind.Crop, tile, cropId));
                continue;
            }

            if (config.ShowReadyMachines && obj.bigCraftable.Value && obj.readyForHarvest.Value && obj.heldObject.Value is { } held)
                found.Add(new Target(TargetKind.Machine, tile, held.QualifiedItemId));
        }

        if (config.ShowReadyCrops)
        {
            foreach (var (tile, feature) in location.terrainFeatures.Pairs)
            {
                switch (feature)
                {
                    case HoeDirt dirt when TryGetReadyCrop(dirt, out string cropId):
                        found.Add(new Target(TargetKind.Crop, tile, cropId));
                        break;

                    case FruitTree tree when tree.fruit.Count > 0:
                        found.Add(new Target(TargetKind.Crop, tile, tree.fruit[0].QualifiedItemId));
                        break;
                }
            }
        }

        if (config.ShowMonsters)
        {
            foreach (NPC npc in location.characters)
            {
                if (npc is Monster monster && monster.Health > 0 && !monster.IsInvisible)
                    found.Add(new Target(monster));
            }
        }

        if (mine is not null)
            ScanMine(mine, config, found, predictions);

        return found;
    }

    private const int LadderTile = 173;
    private const int ShaftTile = 174;

    /// <summary>Escadas/buracos já abertos e pedras que vão soltar escada se quebradas agora.</summary>
    private static void ScanMine(MineShaft mine, ModConfig config, List<Target> found, Dictionary<Vector2, StonePrediction> predictions)
    {
        if (config.ShowLadders && mine.map.GetLayer("Buildings") is { } buildings)
        {
            for (int x = 0; x < buildings.LayerWidth; x++)
            for (int y = 0; y < buildings.LayerHeight; y++)
            {
                int index = buildings.Tiles[x, y]?.TileIndex ?? -1;
                if (index is LadderTile or ShaftTile)
                    found.Add(MineTileTarget(mine, TargetKind.Ladder, new Vector2(x, y), index));
            }
        }

        if (config.PredictLadderStones && CanStoneSpawnLadder(mine))
        {
            bool any = false;
            foreach (var (tile, prediction) in predictions)
            {
                if (prediction.Ladder)
                {
                    found.Add(MineTileTarget(mine, TargetKind.LadderStone, tile, LadderTile));
                    any = true;
                }
            }

            // nenhuma pedra dá escada agora: mostra a que vai virar escada primeiro
            if (!any && FindNextLadderStone(mine, predictions) is var (nextTile, stonesToBreak))
                found.Add(MineTileTarget(mine, TargetKind.LadderSoon, nextTile, LadderTile, $"+{stonesToBreak}"));
        }
    }

    /// <summary>Mesmas condições de MineShaft.checkStoneForItems para haver sorteio de escada.</summary>
    private static bool CanStoneSpawnLadder(MineShaft mine)
        => !mine.ladderHasSpawned && !mine.mustKillAllMonstersToAdvance() && mine.shouldCreateLadderOnThisLevel();

    /// <summary>Previsão de todas as pedras quebráveis do andar, para o jogador local.</summary>
    public static Dictionary<Vector2, StonePrediction> PredictStones(MineShaft mine)
    {
        var result = new Dictionary<Vector2, StonePrediction>();
        foreach (var (tile, obj) in mine.objects.Pairs)
        {
            if (obj.IsBreakableStone())
                result[tile] = StoneOracle.Predict(mine, (int)tile.X, (int)tile.Y, obj.ItemId, Game1.player);
        }
        return result;
    }

    /// <summary>
    /// Pedra que vira escada primeiro e quantas outras pedras é preciso quebrar antes.
    /// O valor sorteado de cada pedra é fixo e a chance só aumenta conforme as pedras acabam,
    /// então a pedra com o menor sorteio é sempre a primeira a virar escada.
    /// </summary>
    public static (Vector2 Tile, int StonesToBreak)? FindNextLadderStone(MineShaft mine, Dictionary<Vector2, StonePrediction> predictions)
    {
        var best = predictions
            .Where(p => p.Value.LadderRoll.HasValue)
            .OrderBy(p => p.Value.LadderRoll!.Value)
            .Select(p => (KeyValuePair<Vector2, StonePrediction>?)p)
            .FirstOrDefault();
        if (best is not { } entry)
            return null;

        double roll = entry.Value.LadderRoll!.Value;
        for (int k = 0; k < mine.stonesLeftOnThisLevel; k++)
        {
            int stonesLeftAtBreak = mine.stonesLeftOnThisLevel - 1 - k;
            if (stonesLeftAtBreak <= 0 || roll < StoneOracle.LadderChance(mine, Game1.player, stonesLeftAtBreak))
                return (entry.Key, k);
        }
        return (entry.Key, mine.stonesLeftOnThisLevel);
    }

    /// <summary>Drop mais interessante de uma pedra, ou null se só dá pedra comum.</summary>
    private static string? BestDrop(StonePrediction? prediction)
    {
        if (prediction is null || prediction.Drops.Count == 0)
            return null;

        foreach (string id in DropPriority)
        {
            if (prediction.Drops.ContainsKey(id))
                return id;
        }
        return prediction.Drops.Keys.FirstOrDefault(id => id != "(O)390");
    }

    /// <summary>Ordem de importância dos drops (o primeiro encontrado vira o ícone).</summary>
    private static readonly string[] DropPriority =
    {
        "(O)74",                                                   // fragmento prismático
        "(O)72", "(O)64", "(O)60", "(O)62", "(O)70", "(O)68", "(O)66", // gemas
        "(O)749", "(O)537", "(O)536", "(O)535",                    // geodos
        "(O)386", "(O)909", "(O)384", "(O)848", "(O)380", "(O)378", // minérios
        "(O)382", "CalicoEgg", "(O)881", "(O)330"                  // carvão, ovo, osso, argila
    };

    private static Target MineTileTarget(MineShaft mine, TargetKind kind, Vector2 tile, int tileIndex, string? note = null)
    {
        string key = $"tile:{tileIndex}";
        if (TryGetMineTileSprite(mine, tileIndex, out Texture2D? texture, out Rectangle src))
            return new Target(kind, tile, key, texture, src) { Note = note };

        return new Target(kind, tile, "(O)71") { Note = note }; // reserva: ícone da Escadaria
    }

    /// <summary>Recorta o sprite de um tile da tilesheet "mine" do andar atual.</summary>
    private static bool TryGetMineTileSprite(MineShaft mine, int index, out Texture2D texture, out Rectangle src)
    {
        texture = null!;
        src = Rectangle.Empty;

        var sheet = mine.map.TileSheets.FirstOrDefault(s => s.Id == "mine") ?? mine.map.TileSheets.FirstOrDefault();
        if (sheet is null)
            return false;

        string source = sheet.ImageSource.Replace('\\', '/');
        if (!TileSheetCache.TryGetValue(source, out Texture2D? cached))
        {
            foreach (string asset in new[] { source, "Maps/" + source })
            {
                try
                {
                    cached = Game1.content.Load<Texture2D>(asset);
                    break;
                }
                catch
                {
                    // tenta o próximo caminho
                }
            }
            TileSheetCache[source] = cached; // guarda também a falha, para não tentar de novo
        }

        if (cached is null)
            return false;

        texture = cached;
        int columns = texture.Width / 16;
        src = new Rectangle(index % columns * 16, index / columns * 16, 16, 16);
        return true;
    }

    private static readonly Dictionary<string, Texture2D?> TileSheetCache = new();

    private static bool TryGetReadyCrop(HoeDirt? dirt, out string itemId)
    {
        itemId = "";
        if (dirt?.crop is not { } crop || !dirt.readyForHarvest())
            return false;

        string? harvest = crop.indexOfHarvest.Value;
        if (string.IsNullOrEmpty(harvest))
            return false;

        itemId = ItemRegistry.QualifyItemId(harvest) ?? harvest;
        return true;
    }
}
