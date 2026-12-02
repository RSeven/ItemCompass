using StardewModdingAPI.Utilities;

namespace ItemCompass;

/// <summary>Configuração do mod (gerada em config.json na primeira execução).</summary>
public sealed class ModConfig
{
    /// <summary>Tecla para ligar/desligar o overlay.</summary>
    public KeybindList ToggleKey { get; set; } = KeybindList.Parse("F7");

    /// <summary>Overlay ligado ao iniciar o jogo.</summary>
    public bool EnabledByDefault { get; set; } = true;

    public bool ShowForage { get; set; } = true;
    public bool ShowArtifactSpots { get; set; } = true;
    public bool ShowReadyCrops { get; set; } = true;
    public bool ShowReadyMachines { get; set; } = true;
    public bool ShowMonsters { get; set; } = true;
    public bool ShowOres { get; set; } = true;

    /// <summary>Pedras de gema, pedra mística e pedras de geodo.</summary>
    public bool ShowGems { get; set; } = true;

    /// <summary>Escadas e buracos já abertos nas minas.</summary>
    public bool ShowLadders { get; set; } = true;

    /// <summary>Pedras que vão soltar uma escada se forem quebradas agora (previsão exata do sorteio do jogo).</summary>
    public bool PredictLadderStones { get; set; } = true;

    /// <summary>Prevê o que cada pedra das minas vai soltar (geodos, minério, carvão, gema da pedra de gema, prismático).</summary>
    public bool PredictStoneDrops { get; set; } = true;

    /// <summary>Evita desenhar sobre a barra de itens e o relógio.</summary>
    public bool AvoidHud { get; set; } = true;

    /// <summary>Marca também os forrageáveis/pontos de artefato que já estão na tela (ícone flutuando acima).</summary>
    public bool ShowOnScreenMarkers { get; set; } = true;

    /// <summary>Distância máxima em tiles para mostrar uma seta (0 = sem limite).</summary>
    public int MaxDistanceTiles { get; set; } = 0;

    /// <summary>Setas cuja posição na borda fica a menos de tantos pixels são agrupadas.</summary>
    public int MergeRadiusPixels { get; set; } = 64;

    /// <summary>Intervalo de varredura do mapa, em ticks (60 = 1 segundo).</summary>
    public int ScanIntervalTicks { get; set; } = 30;
}
