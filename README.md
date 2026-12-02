# Item Compass

A [SMAPI](https://smapi.io/) mod for Stardew Valley 1.6 that draws arrows at the edge of the screen pointing to useful things on the current map, and predicts what each rock in the mines will drop.

*[Português abaixo](#português)*

## Features

- Arrows to forage items, artifact spots, ready crops and machines, monsters, ores, gem rocks, and open ladders/shafts.
- **Ladder prediction:** marks the rock that will spawn the ladder if broken now, and a `+N` marker for "this one, after you break N more".
- **Drop prediction:** shows which rocks hold geodes, which gem a gem rock will give, and other drops.
- Avoids the toolbar and clock. Arrows that point to the same spot are merged.
- `F7` toggles the overlay.

## How the prediction works

Stardew's mine rolls use a `Random` with a fixed seed built from the rock's position, the floor, the day and the save. `StoneOracle.cs` replays those rolls in the same order as the game (`MineShaft.checkStoneForItems`, `GameLocation.breakStone`), taking into account daily luck, mining level, professions and buffs. Nothing in the game is changed: the mod only reads and predicts.

If a game update changes those functions, predictions can go wrong until the mod is updated.

## Install

1. Install [SMAPI](https://smapi.io/) 4.x.
2. Copy the `ItemCompass` folder (with `ItemCompass.dll` and `manifest.json`) into `Stardew Valley/Mods`.
3. Start the game through SMAPI. A `config.json` is created on the first run.

## Build

Requires the .NET 6 SDK and the game installed.

```
dotnet build -c Release
```

[ModBuildConfig](https://www.nuget.org/packages/Pathoschild.Stardew.ModBuildConfig) finds the game and copies the mod to its `Mods` folder. If it can't find the game, set `GamePath` in `ItemCompass.csproj`.

## Configuration

All options are in `config.json` (see `ModConfig.cs`): toggle key, which categories to show, ladder/drop prediction, HUD avoidance, maximum distance, merge radius and scan interval.

---

## Português

Mod de [SMAPI](https://smapi.io/) para Stardew Valley 1.6. Ele mostra setas na borda da tela apontando para forrageáveis, pontos de artefato, colheitas e máquinas prontas, monstros, minérios, gemas e escadas. Ele também prevê o que cada pedra das minas vai soltar e qual pedra vai abrir a escada, porque o jogo sorteia com uma semente fixa (posição, andar, dia e save).

**Instalação:** instale o SMAPI 4.x e copie a pasta do mod para `Stardew Valley/Mods`. A tecla `F7` liga e desliga o overlay. As opções ficam em `config.json`.
