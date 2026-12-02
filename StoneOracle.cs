using StardewValley;
using StardewValley.Constants;
using StardewValley.Extensions;
using StardewValley.Locations;

namespace ItemCompass;

/// <summary>O que uma pedra das minas vai dar se for quebrada agora.</summary>
public sealed class StonePrediction
{
    /// <summary>Se a pedra cria a escada (ou buraco, na Caverna da Caveira).</summary>
    public bool Ladder;

    /// <summary>Valor sorteado para a escada (null quando não há sorteio neste estado).</summary>
    public double? LadderRoll;

    /// <summary>Itens que caem (ID qualificado → quantidade).</summary>
    public readonly Dictionary<string, int> Drops = new();

    /// <summary>Uma nota secreta vai cair (qual nota não é previsível).</summary>
    public bool SecretNote;

    public void Add(string id, int count = 1)
    {
        if (count > 0)
            this.Drops[id] = this.Drops.GetValueOrDefault(id) + count;
    }
}

/// <summary>
/// Reproduz, sorteio a sorteio, MineShaft.checkStoneForItems + GameLocation.breakStone (Stardew 1.6.15).
/// Todos usam um Random semeado por (x*1000, y, andar, dia, save), então o resultado é fixo para cada pedra.
/// Cada chamada ao Random tem de bater em ordem e em quantidade com o código do jogo.
/// </summary>
public static class StoneOracle
{
    public static StonePrediction Predict(MineShaft mine, int x, int y, string stoneId, Farmer who)
    {
        var p = new StonePrediction();

        double num4 = who.DailyLuck / 2.0 + who.MiningLevel * 0.005 + who.LuckLevel * 0.001;
        Random random = Utility.CreateDaySaveRandom(x * 1000, y, mine.mineLevel);
        random.NextDouble();
        double num5 = stoneId is "40" or "42" ? 1.2 : 0.8;

        // escada (o jogo decrementa stonesLeftOnThisLevel antes de calcular)
        int stonesLeft = mine.stonesLeftOnThisLevel - 1;
        if (!mine.ladderHasSpawned && !mine.mustKillAllMonstersToAdvance())
        {
            bool hit;
            if (stonesLeft == 0)
                hit = true; // sem sorteio: a última pedra sempre dá escada
            else
            {
                double roll = random.NextDouble();
                p.LadderRoll = roll;
                hit = roll < LadderChance(mine, who, stonesLeft);
            }
            p.Ladder = hit && mine.shouldCreateLadderOnThisLevel();
        }

        if (BreakStone(mine, stoneId, who, random, p))
            return p;

        // pedra comum: geodos, geodo omni, minério e carvão
        int num8 = who.professions.Contains(Farmer.excavator) ? 2 : 1;
        double num9 = who.hasBuff("dwarfStatue_4") ? 1.25 : 1.0;
        bool geologist = who.professions.Contains(Farmer.geologist);

        if (random.NextDouble() < 0.022 * (1.0 + num4) * num8 * num9)
        {
            int area = mine.getMineArea();
            string id = "(O)" + (535 + (area == 40 ? 1 : area == 80 ? 2 : 0));
            if (area == 121)
                id = "(O)749";
            p.Add(id, geologist && random.NextBool() ? 2 : 1);
        }

        if (mine.mineLevel > 20 && random.NextDouble() < 0.005 * (1.0 + num4) * num8 * num9)
            p.Add("(O)749", geologist && random.NextBool() ? 2 : 1);

        if (random.NextDouble() < 0.05 * (1.0 + num4) * num5)
        {
            int num10 = who.professions.Contains(Farmer.burrower) ? 2 : 1; // Prospector (21)
            double num11 = who.hasBuff("dwarfStatue_2") ? 0.1 : 0.0;
            if (random.NextDouble() < 0.25 * num10 + num11)
                p.Add("(O)382");
            p.Add(mine.getOreIdForLevel(mine.mineLevel, random));
        }
        // (o "else random.NextBool()" final só decide se cai pedra; não afeta nada depois)

        return p;
    }

    /// <summary>Chance de escada ao quebrar uma pedra quando restarem <paramref name="stonesLeft"/> pedras.</summary>
    public static double LadderChance(MineShaft mine, Farmer who, int stonesLeft)
    {
        double chance = 0.02 + 1.0 / Math.Max(1, stonesLeft) + who.LuckLevel / 100.0 + Game1.player.DailyLuck / 5.0;
        if (mine.EnemyCount == 0)
            chance += 0.04;
        if (who.hasBuff("dwarfStatue_1"))
            chance *= 1.25;
        return chance;
    }

    /// <summary>Espelho de GameLocation.breakStone. Retorna true se a pedra é especial (o jogo para aqui).</summary>
    private static bool BreakStone(MineShaft mine, string stoneId, Farmer who, Random r, StonePrediction p)
    {
        int num = 0;
        int num2 = (who.professions.Contains(Farmer.miner) ? 1 : 0) + (who.hasBuff("dwarfStatue_0") ? 1 : 0);
        if (stoneId == "44")
            stoneId = (r.Next(1, 8) * 2).ToString();

        int luck = who.LuckLevel;
        int mining = who.MiningLevel;
        int gemCount = who.stats.Get(StatKeys.Mastery(3)) == 0 ? 1 : 2;

        // quantidade padrão de minério: num2 + r.Next(a, b) + bônus de sorte + bônus de mineração (nesta ordem)
        int Amount(int min, int maxExclusive, float miningDivisor)
        {
            int n = num2 + r.Next(min, maxExclusive);
            n += r.NextDouble() < (double)(luck / 100f) ? 1 : 0;
            n += r.NextDouble() < (double)(mining / miningDivisor) ? 1 : 0;
            return n;
        }

        switch (stoneId)
        {
            case "95": p.Add("(O)909", Amount(1, 3, 200f)); num = 18; break;
            case "843":
            case "844": p.Add("(O)848", Amount(1, 3, 200f)); num = 12; break;
            case "25": p.Add("(O)719", r.Next(2, 5)); num = 5; break; // mexilhão (não aparece nas minas)
            case "75": p.Add("(O)535"); num = 8; break;
            case "76": p.Add("(O)536"); num = 16; break;
            case "77": p.Add("(O)537"); num = 32; break;
            case "816":
            case "817":
                if (r.NextDouble() < 0.1)
                    p.Add("(O)823");
                else if (r.NextDouble() < 0.015)
                    p.Add("(O)824");
                else if (r.NextDouble() < 0.1)
                    p.Add("(O)" + (579 + r.Next(11)));
                p.Add("(O)881", Amount(1, 3, 100f));
                num = 6;
                break;
            case "818": p.Add("(O)330", Amount(1, 3, 100f)); num = 6; break;
            case "819": p.Add("(O)749"); num = 64; break;
            case "8": p.Add("(O)66", gemCount); num = 16; break;
            case "10": p.Add("(O)68", gemCount); num = 16; break;
            case "12": p.Add("(O)60", gemCount); num = 80; break;
            case "14": p.Add("(O)62", gemCount); num = 40; break;
            case "6": p.Add("(O)70", gemCount); num = 40; break;
            case "4": p.Add("(O)64", gemCount); num = 80; break;
            case "2": p.Add("(O)72", gemCount); num = 150; break;
            case "846":
            case "847":
            case "668":
            case "845":
            case "670":
                p.Add("(O)390", Amount(1, 3, 100f));
                num = 3;
                if (r.NextDouble() < 0.08)
                {
                    p.Add("(O)382", 1 + num2);
                    num = 4;
                }
                break;
            case "849":
            case "751": p.Add("(O)378", Amount(1, 4, 100f)); num = 5; break;
            case "850":
            case "290": p.Add("(O)380", Amount(1, 4, 100f)); num = 12; break;
            case "BasicCoalNode0":
            case "BasicCoalNode1":
            case "VolcanoCoalNode0":
            case "VolcanoCoalNode1": p.Add("(O)382", Amount(1, 4, 100f)); num = 10; break;
            case "764":
            case "VolcanoGoldNode": p.Add("(O)384", Amount(1, 4, 100f)); num = 18; break;
            case "765":
                p.Add("(O)386", Amount(1, 4, 100f));
                if (r.NextDouble() < 0.035)
                    p.Add("(O)74"); // fragmento prismático
                num = 50;
                break;
            case "CalicoEggStone_0":
            case "CalicoEggStone_1":
            case "CalicoEggStone_2":
                p.Add("CalicoEgg", r.Next(1, 4) + (r.NextBool(luck / 100f) ? 1 : 0) + (r.NextBool(mining / 100f) ? 1 : 0));
                num = 50;
                break;
        }

        // Geólogo: 50% de gema extra (o sorteio acontece para qualquer pedra)
        if (who.professions.Contains(Farmer.geologist) && r.NextBool())
        {
            string? gem = stoneId switch
            {
                "8" => "(O)66", "10" => "(O)68", "12" => "(O)60", "14" => "(O)62",
                "6" => "(O)70", "4" => "(O)64", "2" => "(O)72", _ => null
            };
            if (gem is not null)
            {
                p.Add(gem, gemCount);
                num = Math.Max(num, 1);
            }
        }

        if (stoneId == "46")
        {
            r.Next(1, 4); // debris de pedra
            r.Next(1, 5); // debris de minério
            if (r.NextDouble() < 0.25)
                p.Add("(O)74");
            num = 150;
        }

        // (o bloco "ao ar livre" usa outro Random; as minas não são ao ar livre)

        if (mine.HasUnlockedAreaSecretNotes(who) && r.NextDouble() < 0.0075)
            p.SecretNote = true;

        return num > 0;
    }
}
