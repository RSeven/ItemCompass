using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.ItemTypeDefinitions;
using StardewValley.Menus;
using StardewValley.Monsters;

namespace ItemCompass;

/// <summary>Desenha as setas na borda da tela e os marcadores sobre itens visíveis.</summary>
public sealed class OverlayRenderer
{
    private const int ArrowTexSize = 24;
    private const float ArrowScale = 1.5f;
    private const int EdgeMargin = 12;
    private const int HudGap = 6;
    private const int IconSize = 32;
    private const int MaxIconsPerMarker = 3;
    private const float TextScale = 0.75f;

    private readonly Texture2D arrow;

    public OverlayRenderer(GraphicsDevice device)
    {
        this.arrow = BuildArrowTexture(device);
    }

    /// <summary>Um grupo de alvos que compartilham a mesma seta.</summary>
    private sealed class EdgeMarker
    {
        public Vector2 EdgePoint;
        public Vector2 Direction;
        public float NearestTiles;
        public TargetKind Kind;
        public readonly List<Target> Icons = new(); // um alvo por ícone distinto
        public int Count;
        public string? Note;
    }

    private static bool IsLadderKind(TargetKind kind)
        => kind is TargetKind.Ladder or TargetKind.LadderStone or TargetKind.LadderSoon;

    public void Draw(SpriteBatch b, IReadOnlyList<Target> targets, ModConfig config)
    {
        if (targets.Count == 0)
            return;

        var screen = new Rectangle(0, 0, Game1.uiViewport.Width, Game1.uiViewport.Height);
        List<Rectangle> obstacles = config.AvoidHud ? GetHudObstacles() : new List<Rectangle>();
        Vector2 playerWorld = Game1.player.getStandingPosition();
        Vector2 origin = WorldToUi(playerWorld);
        Vector2 playerTile = playerWorld / Game1.tileSize;

        var markers = new List<EdgeMarker>();

        // mais perto primeiro: o alvo mais próximo define a direção/distância do grupo
        foreach (var (target, distance) in targets
                     .Where(t => t.IsValid)
                     .Select(t => (t, Vector2.Distance(playerTile, t.WorldCenter / Game1.tileSize)))
                     .OrderBy(p => p.Item2))
        {
            if (config.MaxDistanceTiles > 0 && distance > config.MaxDistanceTiles)
                continue;

            Vector2 pos = WorldToUi(target.WorldCenter);

            // visível de verdade = dentro da tela e não escondido atrás da HUD
            if (IsOnScreen(pos, screen) && !obstacles.Any(r => r.Contains(pos)))
            {
                // só o que não dá para reconhecer olhando: forrageáveis escondidos e pedras com previsão
                if (config.ShowOnScreenMarkers && target.Kind is TargetKind.Forage or TargetKind.ArtifactSpot
                        or TargetKind.LadderStone or TargetKind.LadderSoon or TargetKind.StoneDrop)
                    this.DrawOnScreenMarker(b, target);
                continue;
            }

            Vector2 dir = pos - origin;
            if (dir.LengthSquared() < 1f)
                continue;
            dir.Normalize();

            Vector2 edge = ClipToEdge(origin, dir, screen, obstacles);

            // escadas nunca se misturam com outros tipos, para não ficarem escondidas num grupo
            bool isLadder = IsLadderKind(target.Kind);
            EdgeMarker? marker = markers.FirstOrDefault(m =>
                Vector2.Distance(m.EdgePoint, edge) < config.MergeRadiusPixels
                && (isLadder ? m.Kind == target.Kind : !IsLadderKind(m.Kind)));
            if (marker is null)
            {
                marker = new EdgeMarker { EdgePoint = edge, Direction = dir, NearestTiles = distance, Kind = target.Kind, Note = target.Note };
                markers.Add(marker);
            }

            marker.Count++;
            if (!marker.Icons.Any(t => t.IconKey == target.IconKey))
                marker.Icons.Add(target);
        }

        foreach (EdgeMarker marker in markers)
            this.DrawEdgeMarker(b, marker, screen, obstacles);
    }

    private void DrawEdgeMarker(SpriteBatch b, EdgeMarker m, Rectangle screen, List<Rectangle> obstacles)
    {
        Color color = KindColor(m.Kind);
        float rotation = MathF.Atan2(m.Direction.Y, m.Direction.X);

        // a ponta da seta encosta no ponto da borda
        float tipOffset = (ArrowTexSize / 2f - 2) * ArrowScale;
        Vector2 arrowCenter = m.EdgePoint - m.Direction * tipOffset;
        b.Draw(this.arrow, arrowCenter, null, color, rotation, new Vector2(ArrowTexSize / 2f), ArrowScale, SpriteEffects.None, 1f);

        // painel com ícones + distância, do lado de dentro da seta
        int icons = Math.Min(m.Icons.Count, MaxIconsPerMarker);
        string label = $"{MathF.Round(m.NearestTiles)}t";
        if (m.Count > 1)
            label += $" x{m.Count}";
        if (m.Note is not null)
            label += $" {m.Note}";
        Vector2 textSize = Game1.smallFont.MeasureString(label) * TextScale;

        int iconsWidth = icons * IconSize + (icons - 1) * 4;
        int width = (int)Math.Max(iconsWidth, textSize.X) + 12;
        int height = IconSize + (int)textSize.Y + 10;

        float support = Math.Abs(m.Direction.X) * width / 2f + Math.Abs(m.Direction.Y) * height / 2f;
        Vector2 center = arrowCenter - m.Direction * (ArrowTexSize / 2f * ArrowScale + support + 2);

        var panel = new Rectangle((int)(center.X - width / 2f), (int)(center.Y - height / 2f), width, height);
        panel = KeepInside(panel, screen);

        // se ainda encostar na HUD, empurra o painel para fora dela (para cima ou para baixo)
        foreach (Rectangle hud in obstacles)
        {
            if (!panel.Intersects(hud))
                continue;
            panel.Y = hud.Center.Y > screen.Height / 2
                ? hud.Top - height - HudGap
                : hud.Bottom + HudGap;
            panel = KeepInside(panel, screen);
        }

        DrawPanel(b, panel, color);

        int x = panel.X + (width - iconsWidth) / 2;
        for (int i = 0; i < icons; i++)
        {
            DrawIcon(b, m.Icons[i], new Rectangle(x, panel.Y + 4, IconSize, IconSize), 1f);
            x += IconSize + 4;
        }

        Vector2 textPos = new(panel.X + (width - textSize.X) / 2f, panel.Y + 4 + IconSize + 1);
        b.DrawString(Game1.smallFont, label, textPos + new Vector2(1, 1), Color.Black * 0.8f, 0f, Vector2.Zero, TextScale, SpriteEffects.None, 1f);
        b.DrawString(Game1.smallFont, label, textPos, Color.White, 0f, Vector2.Zero, TextScale, SpriteEffects.None, 1f);
    }

    private void DrawOnScreenMarker(SpriteBatch b, Target target)
    {
        float bob = MathF.Sin((float)Game1.currentGameTime.TotalGameTime.TotalMilliseconds / 250f) * 4f;
        Vector2 top = WorldToUi(target.WorldCenter - new Vector2(0, Game1.tileSize / 2f));

        Vector2 arrowPos = top + new Vector2(0, -10 + bob);
        b.Draw(this.arrow, arrowPos, null, KindColor(target.Kind), MathHelper.PiOver2, new Vector2(ArrowTexSize / 2f), 0.9f, SpriteEffects.None, 1f);

        var iconRect = new Rectangle((int)(top.X - IconSize / 2f), (int)(arrowPos.Y - 12 - IconSize), IconSize, IconSize);
        DrawIcon(b, target, iconRect, target.Kind == TargetKind.LadderSoon ? 0.6f : 0.9f);

        if (target.Note is { } note)
        {
            Vector2 size = Game1.smallFont.MeasureString(note) * TextScale;
            Vector2 pos = new(iconRect.Right + 2, iconRect.Center.Y - size.Y / 2f);
            b.DrawString(Game1.smallFont, note, pos + new Vector2(1, 1), Color.Black * 0.8f, 0f, Vector2.Zero, TextScale, SpriteEffects.None, 1f);
            b.DrawString(Game1.smallFont, note, pos, KindColor(target.Kind), 0f, Vector2.Zero, TextScale, SpriteEffects.None, 1f);
        }
    }

    private static void DrawIcon(SpriteBatch b, Target target, Rectangle dest, float alpha)
    {
        Texture2D? texture;
        Rectangle src;
        Color tint = Color.White;

        if (target.Monster is { } monster)
        {
            texture = monster.Sprite?.Texture;
            if (texture is null)
                return;
            src = monster.Sprite!.SourceRect;
            if (monster is GreenSlime slime)
                tint = slime.color.Value;
        }
        else if (target.Texture is not null)
        {
            texture = target.Texture;
            src = target.SourceRect;
        }
        else
        {
            ParsedItemData data = ItemRegistry.GetDataOrErrorItem(target.IconKey);
            texture = data.GetTexture();
            src = data.GetSourceRect();
        }

        // mantém a proporção (ex.: big craftables são 16x32)
        float scale = Math.Min(dest.Width / (float)src.Width, dest.Height / (float)src.Height);
        int w = (int)(src.Width * scale), h = (int)(src.Height * scale);
        var fitted = new Rectangle(dest.X + (dest.Width - w) / 2, dest.Y + (dest.Height - h) / 2, w, h);

        b.Draw(texture, fitted, src, tint * alpha);
    }

    private static void DrawPanel(SpriteBatch b, Rectangle r, Color border)
    {
        Texture2D px = Game1.staminaRect;
        b.Draw(px, r, Color.Black * 0.6f);
        b.Draw(px, new Rectangle(r.X, r.Y, r.Width, 2), border);
        b.Draw(px, new Rectangle(r.X, r.Bottom - 2, r.Width, 2), border);
        b.Draw(px, new Rectangle(r.X, r.Y, 2, r.Height), border);
        b.Draw(px, new Rectangle(r.Right - 2, r.Y, 2, r.Height), border);
    }

    private static Color KindColor(TargetKind kind) => kind switch
    {
        TargetKind.Forage => new Color(120, 220, 80),
        TargetKind.ArtifactSpot => new Color(230, 140, 60),
        TargetKind.Crop => new Color(250, 210, 60),
        TargetKind.Machine => new Color(90, 180, 255),
        TargetKind.Monster => new Color(235, 60, 60),
        TargetKind.Ore => new Color(200, 200, 215),
        TargetKind.Gem => new Color(220, 110, 255),
        TargetKind.Ladder => Color.White,
        TargetKind.LadderStone => new Color(60, 230, 230),
        TargetKind.LadderSoon => new Color(120, 170, 175),
        TargetKind.StoneDrop => new Color(255, 150, 200),
        _ => Color.White
    };

    /// <summary>Áreas da HUD (em coordenadas da UI) que o overlay não deve cobrir: barra de itens e relógio.</summary>
    private static List<Rectangle> GetHudObstacles()
    {
        var list = new List<Rectangle>();
        foreach (IClickableMenu menu in Game1.onScreenMenus)
        {
            switch (menu)
            {
                // mesma geometria que Toolbar.draw usa para a caixa da barra
                case Toolbar toolbar:
                    list.Add(new Rectangle(Game1.uiViewport.Width / 2 - 400, toolbar.yPositionOnScreen - 104, 800, 96));
                    break;

                case DayTimeMoneyBox clock:
                    list.Add(new Rectangle(clock.xPositionOnScreen, clock.yPositionOnScreen, DayTimeMoneyBox.width, DayTimeMoneyBox.height));
                    break;
            }
        }
        return list;
    }

    /// <summary>Converte pixels do mundo para coordenadas da UI (considera zoom e escala da interface).</summary>
    private static Vector2 WorldToUi(Vector2 world)
    {
        Vector2 local = Game1.GlobalToLocal(Game1.viewport, world);
        return Utility.ModifyCoordinatesForUIScale(local);
    }

    private static bool IsOnScreen(Vector2 p, Rectangle screen)
        => p.X >= 0 && p.Y >= 0 && p.X <= screen.Width && p.Y <= screen.Height;

    private static Rectangle KeepInside(Rectangle r, Rectangle screen)
    {
        r.X = Math.Clamp(r.X, 2, Math.Max(2, screen.Width - r.Width - 2));
        r.Y = Math.Clamp(r.Y, 2, Math.Max(2, screen.Height - r.Height - 2));
        return r;
    }

    /// <summary>
    /// Ponto onde o raio (origem, direção) cruza a borda da tela recuada pela margem,
    /// parando antes se bater numa área da HUD.
    /// </summary>
    private static Vector2 ClipToEdge(Vector2 origin, Vector2 dir, Rectangle screen, List<Rectangle> obstacles)
    {
        float minX = EdgeMargin, maxX = screen.Width - EdgeMargin, minY = EdgeMargin, maxY = screen.Height - EdgeMargin;
        origin.X = Math.Clamp(origin.X, minX, maxX);
        origin.Y = Math.Clamp(origin.Y, minY, maxY);

        float t = float.MaxValue;
        if (dir.X > 0) t = Math.Min(t, (maxX - origin.X) / dir.X);
        if (dir.X < 0) t = Math.Min(t, (minX - origin.X) / dir.X);
        if (dir.Y > 0) t = Math.Min(t, (maxY - origin.Y) / dir.Y);
        if (dir.Y < 0) t = Math.Min(t, (minY - origin.Y) / dir.Y);

        foreach (Rectangle hud in obstacles)
        {
            var area = hud;
            area.Inflate(HudGap, HudGap);
            if (area.Contains(origin))
                continue; // jogador "atrás" da HUD: não dá para desviar
            if (RayEntry(origin, dir, area) is float hit && hit < t)
                t = hit;
        }

        return origin + dir * t;
    }

    /// <summary>Distância ao longo do raio até entrar no retângulo, ou null se não cruzar (método das slabs).</summary>
    private static float? RayEntry(Vector2 o, Vector2 d, Rectangle r)
    {
        float tMin = 0f, tMax = float.MaxValue;

        if (!Slab(o.X, d.X, r.Left, r.Right, ref tMin, ref tMax) || !Slab(o.Y, d.Y, r.Top, r.Bottom, ref tMin, ref tMax))
            return null;
        return tMin;

        static bool Slab(float o, float d, float min, float max, ref float tMin, ref float tMax)
        {
            if (MathF.Abs(d) < 1e-6f)
                return o >= min && o <= max;
            float t1 = (min - o) / d, t2 = (max - o) / d;
            if (t1 > t2) (t1, t2) = (t2, t1);
            tMin = Math.Max(tMin, t1);
            tMax = Math.Min(tMax, t2);
            return tMin <= tMax;
        }
    }

    /// <summary>Gera um triângulo apontando para a direita: miolo branco (tingível) e contorno preto.</summary>
    private static Texture2D BuildArrowTexture(GraphicsDevice device)
    {
        const int s = ArrowTexSize;
        var data = new Color[s * s];

        Vector2 a = new(2, 2), c = new(s - 2, s / 2f), d = new(2, s - 2);
        Vector2 ia = new(5, 6.5f), ic = new(s - 6.5f, s / 2f), id = new(5, s - 6.5f);

        for (int y = 0; y < s; y++)
        for (int x = 0; x < s; x++)
        {
            var p = new Vector2(x + 0.5f, y + 0.5f);
            if (InTriangle(p, ia, ic, id))
                data[y * s + x] = Color.White;
            else if (InTriangle(p, a, c, d))
                data[y * s + x] = Color.Black;
            else
                data[y * s + x] = Color.Transparent;
        }

        var tex = new Texture2D(device, s, s);
        tex.SetData(data);
        return tex;
    }

    private static bool InTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
    {
        static float Sign(Vector2 p1, Vector2 p2, Vector2 p3)
            => (p1.X - p3.X) * (p2.Y - p3.Y) - (p2.X - p3.X) * (p1.Y - p3.Y);

        float d1 = Sign(p, a, b), d2 = Sign(p, b, c), d3 = Sign(p, c, a);
        bool hasNeg = d1 < 0 || d2 < 0 || d3 < 0;
        bool hasPos = d1 > 0 || d2 > 0 || d3 > 0;
        return !(hasNeg && hasPos);
    }
}
