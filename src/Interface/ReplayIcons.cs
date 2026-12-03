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
            ReplaySymbol.Share => Packed + "statistics_screen/share_stats.png",
            ReplaySymbol.Inspect => Packed + "common_ui/cursor_inspect.png",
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
        if (!Cache.TryGetValue(path, out var texture) || (texture != null && !GodotObject.IsInstanceValid(texture)))
        {
            // The native pointer is imported as Image for the OS cursor.
            var resource = ResourceLoader.Exists(path) ? ResourceLoader.Load(path) : null;
            Cache[path] = texture = resource switch
            {
                Texture2D native => native,
                Image source when !source.IsEmpty() => ImageTexture.CreateFromImage(source),
                _ => null
            };
        }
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
        var glyph = button.GetNodeOrNull<Control>("ReplayGlyph");
        if (glyph == null)
        {
            glyph = new Control { Name = "ReplayGlyph", MouseFilter = Control.MouseFilterEnum.Ignore };
            button.AddChild(glyph);
            glyph.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            button.CustomMinimumSize = new Vector2(46, Math.Max(36, button.CustomMinimumSize.Y));
            glyph.Resized += () => Layout(glyph);
            button.Draw += () => glyph.Modulate = button.Disabled ? new Color(.62f, .65f, .66f) : Colors.White;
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
        if (glyph.GetMeta("replay_symbol", -1).AsInt32() != (int)symbol)
        {
            glyph.SetMeta("replay_symbol", (int)symbol);
            ReplayStyle.Clear(glyph);
            var texture = Texture(symbol);
            void Stamp() => glyph.AddChild(new TextureRect
            {
                Texture = texture, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = Control.MouseFilterEnum.Ignore
            });
            void Bar() => glyph.AddChild(new ColorRect { Color = ReplayStyle.Paper, MouseFilter = Control.MouseFilterEnum.Ignore });
            if (symbol is ReplaySymbol.Close or ReplaySymbol.Pause) { Bar(); Bar(); }
            else
            {
                Stamp();
                if (symbol is ReplaySymbol.PrevTurn or ReplaySymbol.NextTurn) Stamp();
                if (symbol == ReplaySymbol.Step) Bar();
            }
            Layout(glyph);
        }
        bool available = symbol is ReplaySymbol.Pause or ReplaySymbol.Close || Texture(symbol) != null;
        button.Text = available ? "" : label;
        glyph.Visible = available;
        return button;
    }

    private static void Layout(Control glyph)
    {
        float h = Math.Clamp(glyph.Size.Y * .62f, 18, 32);
        var center = glyph.Size / 2;
        var symbol = (ReplaySymbol)glyph.GetMeta("replay_symbol", -1).AsInt32();
        for (int i = 0; i < glyph.GetChildCount(); i++)
        {
            var piece = glyph.GetChild<Control>(i);
            var size = Vector2.One * h;
            float offset = 0, rotation = 0;
            switch (symbol)
            {
                case ReplaySymbol.Close:
                    size = new Vector2(3, h * .84f); rotation = i == 0 ? Mathf.Pi / 4 : -Mathf.Pi / 4; break;
                case ReplaySymbol.Pause:
                    size = new Vector2(h * .20f, h * .82f); offset = (i == 0 ? -.20f : .20f) * h; break;
                case ReplaySymbol.PrevTurn:
                case ReplaySymbol.NextTurn:
                    offset = (i == 0 ? -.22f : .22f) * h; break;
                case ReplaySymbol.Step:
                    offset = (i == 0 ? -.12f : .38f) * h;
                    if (i == 1) size = new Vector2(Math.Max(2, h * .12f), h * .78f);
                    break;
                case ReplaySymbol.Expand: rotation = Mathf.Pi / 2; break;
                case ReplaySymbol.Collapse: rotation = -Mathf.Pi / 2; break;
            }
            piece.Size = size;
            piece.PivotOffset = size / 2;
            piece.Position = center - size / 2 + new Vector2(offset, 0);
            piece.Rotation = rotation;
        }
    }
}
