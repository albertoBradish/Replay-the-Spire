using Godot;
using MegaCrit.Sts2.Core.Localization.Fonts;
using MegaCrit.Sts2.Core.Localization;

namespace SpireReplay.Interface;

internal static class ReplayStyle
{
    internal static readonly Color Ink = new("151c23");
    internal static readonly Color Slate = new("26333e");
    internal static readonly Color Line = new("465664");
    internal static readonly Color Paper = new("f1eadc");
    internal static readonly Color Muted = new("bdc6ca");
    internal static readonly Color Gold = new("eac17b");
    internal static string T(string zh, string en) => ReplayText.Translate(zh, en);
    internal static string F(string zh, string en, params object[] values) =>
        string.Format(ReplayText.Culture, T(zh, en), values);

    // Both supported builds ship these textures at the same paths. Godot reuses the
    // game's resource cache; no scene is instantiated and no textures are copied.
    private static readonly Lazy<Texture2D> Primary = new(() => GD.Load<Texture2D>("res://images/packed/combat_ui/end_turn_button.png"));
    private static readonly Lazy<Texture2D> Secondary = new(() => GD.Load<Texture2D>("res://images/ui/reward_screen/reward_skip_button.png"));
    private static readonly Lazy<Texture2D> Tip = new(() => GD.Load<Texture2D>("res://images/ui/hover_tip.png"));
    private static readonly Lazy<Font> LatinBody = new(() => GD.Load<Font>("res://themes/kreon_regular_glyph_space_one.tres"));
    private static readonly Lazy<Font> LatinHeading = new(() => GD.Load<Font>("res://themes/kreon_bold_glyph_space_two.tres"));
    private static Font GameFont(bool bold) => FontManager.GetSubstituteFont(LocManager.Instance.Language, bold ? FontType.Bold : FontType.Regular)
        ?? (bold ? LatinHeading.Value : LatinBody.Value);

    private static Theme? windowTheme;
    private static string? themeLanguage;

    internal static Theme WindowTheme()
    {
        var language = LocManager.Instance.Language;
        if (windowTheme != null && themeLanguage == language) return windowTheme;
        var font = GameFont(false);
        var theme = new Theme { DefaultFont = font, DefaultFontSize = 16 };
        // Dropdowns are separate Godot windows, including those opened from the in-game HUD.
        theme.SetFont("font", "PopupMenu", font);
        theme.SetFontSize("font_size", "PopupMenu", 16);
        theme.SetStylebox("panel", "PopupMenu", PanelSkin(Ink, 8));
        theme.SetStylebox("hover", "PopupMenu", Box(new Color("3d545b"), Line, 6, 2));
        theme.SetColor("font_color", "PopupMenu", Paper);
        theme.SetColor("font_hover_color", "PopupMenu", Gold);
        theme.SetConstant("v_separation", "PopupMenu", 8);
        themeLanguage = language;
        return windowTheme = theme;
    }

    private static StyleBoxTexture Plate(Texture2D image, Color tint, int insetX, int insetY, bool panel = false, bool trim = false)
    {
        var bounds = new Rect2(Vector2.Zero, image.GetSize());
        if (trim)
            bounds = new Rect2(bounds.Size * new Vector2(.08f, .15f), bounds.Size * new Vector2(.84f, .70f));
        var box = new StyleBoxTexture
        {
            Texture = image, RegionRect = bounds, ModulateColor = tint,
            TextureMarginLeft = panel ? 14 : 0, TextureMarginRight = panel ? 14 : 0,
            TextureMarginTop = panel ? 10 : 0, TextureMarginBottom = panel ? 10 : 0,
            ContentMarginLeft = insetX, ContentMarginRight = insetX,
            ContentMarginTop = insetY, ContentMarginBottom = insetY
        };
        return box;
    }

    // Game controls are laid out in a 1920-wide canvas. Preserve text and target
    // sizes when it is displayed in a smaller window.
    internal static float ReadabilityScale(Window root)
    {
        var canvas = root.GetVisibleRect().Size;
        var display = root.Size;
        if (display.X <= 0 || display.Y <= 0) return 1;
        return Mathf.Clamp(Mathf.Min(canvas.X / display.X, canvas.Y / display.Y), 1, 3);
    }

    internal static StyleBoxFlat Box(Color fill, Color edge, int insetX = 12, int insetY = 6)
    {
        var box = new StyleBoxFlat { BgColor = fill, BorderColor = edge };
        box.SetCornerRadiusAll(6);
        box.SetBorderWidthAll(1);
        box.ContentMarginLeft = box.ContentMarginRight = insetX;
        box.ContentMarginTop = box.ContentMarginBottom = insetY;
        return box;
    }

    internal static void Typeface(Control control, int size = 16)
    {
        control.AddThemeFontOverride("font", GameFont(control is BaseButton || size >= 18));
        control.AddThemeFontSizeOverride("font_size", size);
        control.AddThemeColorOverride("font_color", Paper);
    }

    internal static void StyleButton(Button button, bool accent = false)
    {
        Typeface(button);
        button.MouseDefaultCursorShape = Control.CursorShape.PointingHand;
        var field = button is OptionButton;
        var texture = field ? Tip.Value : accent ? Primary.Value : Secondary.Value;
        button.Flat = false;
        var popup = button switch { OptionButton options => options.GetPopup(), MenuButton menu => menu.GetPopup(), _ => null };
        if (popup != null) popup.Theme = WindowTheme();
        button.AddThemeStyleboxOverride("normal", Plate(texture, Colors.White, 17, 5, panel: field, trim: accent));
        button.AddThemeStyleboxOverride("hover", Plate(texture, new Color(1.24f, 1.20f, 1.10f), 17, 5, panel: field, trim: accent));
        button.AddThemeStyleboxOverride("pressed", Plate(texture, new Color(.73f, .79f, .79f), 17, 5, panel: field, trim: accent));
        button.AddThemeStyleboxOverride("disabled", Plate(texture, new Color(.55f, .59f, .61f), 17, 5, panel: field, trim: accent));
        button.AddThemeConstantOverride("outline_size", 3);
        button.AddThemeColorOverride("font_outline_color", new Color("19292d"));
        if (button is OptionButton picker) picker.Alignment = HorizontalAlignment.Left;
        var focus = Box(Colors.Transparent, Gold);
        focus.SetBorderWidthAll(2);
        button.AddThemeStyleboxOverride("focus", focus);
        button.AddThemeColorOverride("font_disabled_color", new Color("909ba1"));
        button.AddThemeColorOverride("font_hover_color", Paper);
        button.CustomMinimumSize = new Vector2(0, 34);
    }

    internal static Button Action(string text, Action action, bool accent = false)
    {
        var button = new Button { Text = text };
        StyleButton(button, accent);
        button.Pressed += action;
        return button;
    }

    internal static Label Text(string text, int size = 16, bool muted = false)
    {
        var label = new Label
        {
            Text = text,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            VerticalAlignment = VerticalAlignment.Center,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
        };
        Typeface(label, size);
        label.AddThemeColorOverride("font_color", muted ? Muted : Paper);
        return label;
    }

    internal static VBoxContainer Column(int gap = 8)
    {
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", gap);
        return box;
    }

    internal static HBoxContainer Row(int gap = 8)
    {
        var box = new HBoxContainer();
        box.AddThemeConstantOverride("separation", gap);
        return box;
    }

    internal static StyleBox PanelSkin(Color tint, int inset) =>
        Plate(Tip.Value, tint == Ink ? new Color(.84f, .88f, .9f) : Colors.White, inset, inset, panel: true);

    internal static PanelContainer Panel(Color fill, int inset = 12)
    {
        var panel = new PanelContainer();
        panel.AddThemeStyleboxOverride("panel", PanelSkin(fill, inset));
        return panel;
    }

    internal static void StyleToggle(Button control)
    {
        control.ToggleMode = true;
        control.Flat = true;
        control.AddThemeConstantOverride("icon_max_width", 20);
        Typeface(control, 14);
        var off = GD.Load<Texture2D>("res://images/atlases/ui_atlas.sprites/checkbox_unticked.tres");
        var on = GD.Load<Texture2D>("res://images/atlases/ui_atlas.sprites/checkbox_ticked.tres");
        control.Icon = control.ButtonPressed ? on : off;
        control.Toggled += pressed => control.Icon = pressed ? on : off;
    }

    private static StyleBoxTexture Gauge(bool filled)
    {
        var texture = GD.Load<Texture2D>(filled ? "res://images/ui/combat/health_bar.png" : "res://images/ui/combat/health_bar_bg.png");
        return Plate(texture, filled ? Gold : Colors.White, 2, 3);
    }

    internal static void StyleProgress(ProgressBar bar)
    {
        bar.AddThemeStyleboxOverride("background", Gauge(false));
        bar.AddThemeStyleboxOverride("fill", Gauge(true));
    }

    internal static void StyleTimeline(HSlider slider)
    {
        slider.AddThemeStyleboxOverride("slider", Gauge(false));
        var fill = Gauge(true);
        slider.AddThemeStyleboxOverride("grabber_area", fill);
        slider.AddThemeStyleboxOverride("grabber_area_highlight", fill);
    }

    internal static void Expand(Control control)
    {
        control.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        control.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
    }

    internal static void Clear(Node node)
    {
        foreach (Node child in node.GetChildren())
        {
            node.RemoveChild(child);
            child.QueueFree();
        }
    }
}
