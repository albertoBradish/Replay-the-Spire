using Godot;

namespace SpireReplay.Interface;

internal enum ReplaySymbol
{
    Play, Pause, Step, PrevTurn, NextTurn, Back, Expand, Collapse, Close,
    Stats, History, Inspect, Share, Draw, Played, Auto, Damage, Block, Absorbed,
    Choice, Map, Shop, Camp, Treasure, Reward, Event, Turn
}

internal static class ReplayIcons
{
    private const string Atlas = "res://images/atlases/ui_atlas.sprites/";
    private const string Packed = "res://images/packed/";
    private static readonly Dictionary<string, Texture2D?> Cache = new();

    internal static Texture2D? Texture(ReplaySymbol symbol)
    {
        string path = symbol switch
        {
            ReplaySymbol.Back or ReplaySymbol.PrevTurn => Atlas + "settings_tiny_left_arrow.tres",
            ReplaySymbol.Play or ReplaySymbol.Step or ReplaySymbol.NextTurn or ReplaySymbol.Collapse or ReplaySymbol.Expand => Atlas + "settings_tiny_right_arrow.tres",
            ReplaySymbol.Stats => Packed + "main_menu/submenu_stats_icon.png",
            ReplaySymbol.History => Packed + "main_menu/submenu_history_icon.png",
            ReplaySymbol.Share => Packed + "statistics_screen/share_button.png",
            ReplaySymbol.Inspect => Atlas + "peek_button.tres",
            ReplaySymbol.Draw => Packed + "combat_ui/draw_pile.png",
            ReplaySymbol.Played => "res://images/ui/reward_screen/reward_icon_card.png",
            ReplaySymbol.Auto => "res://images/ui/reward_screen/reward_icon_special_card.png",
            ReplaySymbol.Damage => Packed + "intents/attack/intent_attack_1.png",
            ReplaySymbol.Block => "res://images/ui/combat/block.png",
            ReplaySymbol.Absorbed => Packed + "intents/defend/intent_defend_00.png",
            ReplaySymbol.Choice => Packed + "common_ui/cursor_default.png",
            ReplaySymbol.Map => Atlas + "top_bar/top_bar_map.tres",
            ReplaySymbol.Shop => "res://images/ui/run_history/shop.png",
            ReplaySymbol.Camp => "res://images/ui/run_history/rest_site.png",
            ReplaySymbol.Treasure => "res://images/ui/run_history/treasure.png",
            ReplaySymbol.Reward => "res://images/ui/reward_screen/reward_icon_money.png",
            ReplaySymbol.Event => "res://images/ui/run_history/event.png",
            ReplaySymbol.Turn => Atlas + "top_bar/timer_icon.tres",
            _ => ""
        };
        if (path == "") return null;
        if (!Cache.TryGetValue(path, out var texture))
            Cache[path] = texture = ResourceLoader.Exists(path) ? GD.Load<Texture2D>(path) : null;
        return texture;
    }

    internal static ReplaySymbol? EventSymbol(string kind) => kind switch
    {
        "draw" => ReplaySymbol.Draw, "play" => ReplaySymbol.Played, "auto" => ReplaySymbol.Auto,
        "damage" => ReplaySymbol.Damage, "blocked" => ReplaySymbol.Absorbed, "block" => ReplaySymbol.Block,
        "choice" => ReplaySymbol.Choice, "turn" => ReplaySymbol.Turn, "map" => ReplaySymbol.Map,
        "shop" => ReplaySymbol.Shop, "camp" => ReplaySymbol.Camp, "reward" => ReplaySymbol.Reward,
        "event" => ReplaySymbol.Event, "treasure" => ReplaySymbol.Treasure, _ => null
    };

    internal static Button Set(Button button, ReplaySymbol symbol, string? label = null, string? help = null)
    {
        label ??= button.Text;
        var glyph = button.GetNodeOrNull<ReplayButtonGlyph>("ReplayGlyph");
        if (glyph == null)
        {
            glyph = new ReplayButtonGlyph { Name = "ReplayGlyph", MouseFilter = Control.MouseFilterEnum.Ignore };
            button.AddChild(glyph);
            glyph.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            button.CustomMinimumSize = new Vector2(46, Math.Max(36, button.CustomMinimumSize.Y));
            PanelContainer? hint = null;
            void HideHint()
            {
                if (GodotObject.IsInstanceValid(hint)) { hint!.Hide(); hint.QueueFree(); }
                hint = null;
            }
            void ShowHint()
            {
                if (!button.HasFocus() || button.IsHovered() || !button.IsVisibleInTree() || hint != null) return;
                hint = ReplayStyle.Panel(ReplayStyle.Ink, 5);
                hint.MouseFilter = Control.MouseFilterEnum.Ignore;
                hint.ZIndex = 20;
                hint.AddChild(ReplayStyle.Text(button.AccessibilityName, 16));
                button.AddChild(hint);
                hint.ResetSize();
                var bounds = button.GetGlobalTransformWithCanvas().AffineInverse() * button.GetViewportRect();
                hint.Position = new Vector2(Math.Clamp((button.Size.X - hint.Size.X) / 2, bounds.Position.X,
                    Math.Max(bounds.Position.X, bounds.End.X - hint.Size.X)), button.Size.Y + hint.Size.Y < bounds.End.Y ? button.Size.Y : -hint.Size.Y);
            }
            button.FocusEntered += ShowHint;
            button.FocusExited += HideHint;
            button.MouseEntered += HideHint;
            button.MouseExited += ShowHint;
            button.VisibilityChanged += HideHint;
        }
        string tip = string.IsNullOrEmpty(help) || label == help ? label : label + "\n" + help;
        if (button.TooltipText != tip) button.TooltipText = tip;
        if (button.AccessibilityName != label) button.AccessibilityName = label;
        if (glyph.Symbol != symbol) { glyph.Symbol = symbol; glyph.QueueRedraw(); }
        bool available = symbol is ReplaySymbol.Pause or ReplaySymbol.Close || Texture(symbol) != null;
        button.Text = available ? "" : label;
        glyph.Visible = available;
        return button;
    }
}

// Compound transport signs use the game's arrow and the same ink as its etched buttons.
internal partial class ReplayButtonGlyph : Control
{
    internal ReplaySymbol? Symbol { get; set; }

    public override void _Draw()
    {
        if (Symbol is not { } symbol) return;
        var center = Size / 2;
        float h = Math.Clamp(Size.Y * .59f, 17, 30);
        var ink = GetParent<Button>().Disabled ? ReplayStyle.Muted : ReplayStyle.Paper;
        if (symbol == ReplaySymbol.Pause)
        {
            foreach (float x in new[] { -.32f, .10f }) DrawRect(new Rect2(center + new Vector2(x * h, -h * .40f), new Vector2(h * .19f, h * .8f)), ink);
            return;
        }
        if (symbol == ReplaySymbol.Close)
        {
            var a = new Vector2(h, h) * .29f;
            var b = new Vector2(a.X, -a.Y);
            DrawLine(center-a, center+a, ink, 2.5f, true);
            DrawLine(center-b, center+b, ink, 2.5f, true);
            return;
        }
        if (ReplayIcons.Texture(symbol) is not { } tex) return;
        if (symbol is ReplaySymbol.Expand or ReplaySymbol.Collapse)
            DrawSetTransform(center, symbol == ReplaySymbol.Expand ? Mathf.Pi / 2 : -Mathf.Pi / 2);
        else DrawSetTransform(center);
        var size = tex.GetSize() * (h / Math.Max(tex.GetWidth(), tex.GetHeight()));
        var tint = GetParent<Button>().Disabled ? new Color(.62f,.65f,.66f) : Colors.White;
        void Stamp(float offset) => DrawTextureRect(tex, new Rect2(new Vector2(offset, 0) - size / 2, size), false, tint);
        if (symbol is ReplaySymbol.PrevTurn or ReplaySymbol.NextTurn) { Stamp(-h * .21f); Stamp(h * .21f); }
        else if (symbol == ReplaySymbol.Step)
        {
            Stamp(-h * .12f);
            DrawRect(new Rect2(h * .34f, -h * .37f, Math.Max(2, h * .12f), h * .74f), ink);
        }
        else Stamp(0);
    }
}
