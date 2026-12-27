using System.Collections.Generic;
using Godot;

namespace BudgetDefense.UI;

public static class UiColors
{
    public static readonly Color BgDeep = new("#071713");
    public static readonly Color BgMid = new("#0C2921");
    public static readonly Color BgWarm = new("#12382D");
    public static readonly Color Surface = new("#103128");
    public static readonly Color SurfaceHi = new("#17443A");
    public static readonly Color SurfaceSoft = new("#1D5043");
    public static readonly Color Stroke = new("#2C6C5A");
    public static readonly Color StrokeSoft = new("#235448");
    public static readonly Color Text = new("#F5F2E6");
    public static readonly Color Muted = new("#A7C3B7");
    public static readonly Color Faint = new("#78978B");
    public static readonly Color Ink = new("#082117");
    public static readonly Color Accent = new("#93E56F");
    public static readonly Color AccentDark = new("#6BC653");
    public static readonly Color Mint = new("#61E3B6");
    public static readonly Color Gold = new("#FFC857");
    public static readonly Color GoldDeep = new("#E59A25");
    public static readonly Color Orange = new("#FF9B4A");
    public static readonly Color Danger = new("#FF6E6E");
    public static readonly Color DangerDeep = new("#D94B4B");
    public static readonly Color Blue = new("#67C8FF");
    public static readonly Color Purple = new("#C9ACFF");
    public static readonly Color Pink = new("#FF8FB3");
    public static readonly Color TileA = new("#2C6E57");
    public static readonly Color TileB = new("#28644F");
    public static readonly Color TileHover = new("#3A876B");
    public static readonly Color TileSelect = new("#4A9B78");
    public static readonly Color HomeZone = new("#0B241D");
    public static readonly Color Overlay = new(0.015f, 0.055f, 0.045f, 0.78f);

    public static Color A(Color c, float alpha) => new(c.R, c.G, c.B, alpha);
}

public enum UiButtonKind
{
    Primary,
    Secondary,
    Ghost,
    Gold,
    Danger,
    Subtle,
}

/// <summary>Centralised visual language: fonts, palette, reusable button/card factories.</summary>
public static class UiTheme
{
    public static Font FontRegular { get; private set; } = null!;
    public static Font FontMedium { get; private set; } = null!;
    public static Font FontSemiBold { get; private set; } = null!;
    public static Font FontBold { get; private set; } = null!;
    public static Font FontExtraBold { get; private set; } = null!;
    public static Theme Theme { get; private set; } = null!;

    private static bool _initialized;

    private static readonly Dictionary<UiButtonKind, (StyleBoxFlat Normal, StyleBoxFlat Hover, StyleBoxFlat Pressed, StyleBoxFlat Disabled)> ButtonStyles = new();
    private static readonly Dictionary<UiButtonKind, Color> ButtonTextColors = new();

    public static void Initialize()
    {
        if (_initialized) return;
        _initialized = true;

        FontRegular = GD.Load<Font>("res://Assets/Fonts/BeVietnamPro-Regular.ttf");
        FontMedium = GD.Load<Font>("res://Assets/Fonts/BeVietnamPro-Medium.ttf");
        FontSemiBold = GD.Load<Font>("res://Assets/Fonts/BeVietnamPro-SemiBold.ttf");
        FontBold = GD.Load<Font>("res://Assets/Fonts/BeVietnamPro-Bold.ttf");
        FontExtraBold = GD.Load<Font>("res://Assets/Fonts/BeVietnamPro-ExtraBold.ttf");

        BuildButtonStyles();
        BuildTheme();
    }

    private static StyleBoxFlat Flat(Color bg, int radius, Color? border = null, int borderWidth = 0, int padX = 0, int padY = 0)
    {
        var style = new StyleBoxFlat
        {
            BgColor = bg,
            CornerRadiusTopLeft = radius,
            CornerRadiusTopRight = radius,
            CornerRadiusBottomLeft = radius,
            CornerRadiusBottomRight = radius,
            BorderColor = border ?? Colors.Transparent,
            BorderWidthLeft = borderWidth,
            BorderWidthRight = borderWidth,
            BorderWidthTop = borderWidth,
            BorderWidthBottom = borderWidth,
            ContentMarginLeft = padX,
            ContentMarginRight = padX,
            ContentMarginTop = padY,
            ContentMarginBottom = padY,
            AntiAliasing = true,
        };
        return style;
    }

    private static void BuildButtonStyles()
    {
        void Add(UiButtonKind kind, Color normal, Color hover, Color pressed, Color disabled, Color text, Color? border = null, int borderWidth = 0)
        {
            ButtonStyles[kind] = (
                Flat(normal, 14, border, borderWidth, 22, 12),
                Flat(hover, 14, border, borderWidth, 22, 12),
                Flat(pressed, 14, border, borderWidth, 22, 12),
                Flat(disabled, 14, border, borderWidth, 22, 12));
            ButtonTextColors[kind] = text;
        }

        Add(UiButtonKind.Primary, UiColors.Accent, new Color("#A8F086"), new Color("#76CC57"), new Color("#254437"), UiColors.Ink);
        Add(UiButtonKind.Secondary, UiColors.SurfaceHi, new Color("#205548"), new Color("#123A31"), new Color("#17342C"), UiColors.Text, UiColors.Stroke, 1);
        Add(UiButtonKind.Ghost, new Color(0, 0, 0, 0), UiColors.A(UiColors.Text, 0.08f), UiColors.A(UiColors.Text, 0.14f), new Color(0, 0, 0, 0), UiColors.Text);
        Add(UiButtonKind.Gold, UiColors.Gold, new Color("#FFD77B"), new Color("#E9AA34"), new Color("#4A3B1F"), UiColors.Ink);
        Add(UiButtonKind.Danger, UiColors.Danger, new Color("#FF8585"), UiColors.DangerDeep, new Color("#4B2828"), UiColors.Ink);
        Add(UiButtonKind.Subtle, UiColors.SurfaceSoft, new Color("#266555"), new Color("#154338"), new Color("#1A342E"), UiColors.Text, UiColors.A(UiColors.Text, 0.08f), 1);
    }

    private static void BuildTheme()
    {
        Theme = new Theme
        {
            DefaultFont = FontRegular,
            DefaultFontSize = 16,
        };

        Theme.SetColor("font_color", "Label", UiColors.Text);
        Theme.SetFont("font", "Label", FontRegular);

        Theme.SetColor("font_color", "Button", UiColors.Text);
        Theme.SetFont("font", "Button", FontSemiBold);
        Theme.SetFontSize("font_size", "Button", 16);

        Theme.SetColor("font_color", "CheckBox", UiColors.Muted);
        Theme.SetColor("font_hover_color", "CheckBox", UiColors.Text);
        Theme.SetColor("font_pressed_color", "CheckBox", UiColors.Text);
        Theme.SetColor("font_focus_color", "CheckBox", UiColors.Text);
        Theme.SetFont("font", "CheckBox", FontMedium);
        Theme.SetFontSize("font_size", "CheckBox", 14);

        Theme.SetColor("default_color", "RichTextLabel", UiColors.Text);
        Theme.SetFont("normal_font", "RichTextLabel", FontRegular);
        Theme.SetFont("bold_font", "RichTextLabel", FontBold);
        Theme.SetFontSize("normal_font_size", "RichTextLabel", 15);
        Theme.SetFontSize("bold_font_size", "RichTextLabel", 15);
    }

    public static void ApplyButton(Button button, UiButtonKind kind, int fontSize = 16, int minHeight = 48)
    {
        var styles = ButtonStyles[kind];
        button.AddThemeStyleboxOverride("normal", styles.Normal);
        button.AddThemeStyleboxOverride("hover", styles.Hover);
        button.AddThemeStyleboxOverride("pressed", styles.Pressed);
        button.AddThemeStyleboxOverride("disabled", styles.Disabled);
        button.AddThemeStyleboxOverride("focus", Flat(new Color(0, 0, 0, 0), 14, UiColors.A(UiColors.Accent, 0.9f), 2, 22, 12));

        var textColor = ButtonTextColors[kind];
        button.AddThemeColorOverride("font_color", textColor);
        button.AddThemeColorOverride("font_hover_color", textColor);
        button.AddThemeColorOverride("font_pressed_color", textColor);
        button.AddThemeColorOverride("font_focus_color", textColor);
        button.AddThemeColorOverride("font_disabled_color", UiColors.Faint);
        button.AddThemeFontOverride("font", FontSemiBold);
        button.AddThemeFontSizeOverride("font_size", fontSize);
        button.CustomMinimumSize = new Vector2(0, minHeight);
        button.FocusMode = Control.FocusModeEnum.None;
        button.MouseDefaultCursorShape = Control.CursorShape.PointingHand;
    }

    public static Button Button(string text, UiButtonKind kind = UiButtonKind.Secondary, int fontSize = 16, int minHeight = 48)
    {
        var button = new Button { Text = text };
        ApplyButton(button, kind, fontSize, minHeight);
        return button;
    }

    public static Button PrimaryButton(string text, int fontSize = 17, int minHeight = 54) => Button(text, UiButtonKind.Primary, fontSize, minHeight);
    public static Button SecondaryButton(string text, int fontSize = 15, int minHeight = 46) => Button(text, UiButtonKind.Secondary, fontSize, minHeight);
    public static Button GhostButton(string text, int fontSize = 15, int minHeight = 42) => Button(text, UiButtonKind.Ghost, fontSize, minHeight);
    public static Button GoldButton(string text, int fontSize = 17, int minHeight = 54) => Button(text, UiButtonKind.Gold, fontSize, minHeight);
    public static Button DangerButton(string text, int fontSize = 15, int minHeight = 46) => Button(text, UiButtonKind.Danger, fontSize, minHeight);
    public static Button SubtleButton(string text, int fontSize = 14, int minHeight = 38) => Button(text, UiButtonKind.Subtle, fontSize, minHeight);

    public static Label Label(string text, int size = 16, Color? color = null, int weight = 400, bool wrap = false)
    {
        var label = new Label
        {
            Text = text,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        label.AddThemeFontOverride("font", weight >= 800 ? FontExtraBold : weight >= 700 ? FontBold : weight >= 600 ? FontSemiBold : weight >= 500 ? FontMedium : FontRegular);
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color ?? UiColors.Text);
        if (wrap)
        {
            label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        }

        return label;
    }

    public static Label Heading(string text, int size = 30, Color? color = null, int weight = 800)
    {
        return Label(text, size, color, weight);
    }

    public static Label MutedLabel(string text, int size = 14, bool wrap = true)
    {
        return Label(text, size, UiColors.Muted, 400, wrap);
    }

    public static StyleBoxFlat PanelStyle(Color bg, int radius = 24, Color? border = null, int borderWidth = 0, int padding = 0, bool shadow = false)
    {
        var style = Flat(bg, radius, border, borderWidth, padding, padding);
        if (shadow)
        {
            style.ShadowColor = new Color(0, 0, 0, 0.28f);
            style.ShadowSize = 18;
            style.ShadowOffset = new Vector2(0, 8);
        }

        return style;
    }

    public static PanelContainer Panel(Control? child = null, Color? bg = null, int radius = 24, int padding = 22, bool shadow = true, Color? border = null, int borderWidth = 0)
    {
        var panel = new PanelContainer();
        var style = PanelStyle(bg ?? UiColors.Surface, radius, border, borderWidth, padding, shadow);
        panel.AddThemeStyleboxOverride("panel", style);
        if (child is not null)
        {
            panel.AddChild(child);
        }

        return panel;
    }

    /// <summary>Removes and queues every child of a container free (Godot 4 has no FreeChildren helper).</summary>
    public static void ClearChildren(Node parent)
    {
        foreach (var child in parent.GetChildren())
        {
            parent.RemoveChild(child);
            child.QueueFree();
        }
    }

    public static MarginContainer Margin(Control? child, int left, int top, int right, int bottom)
    {
        var margin = new MarginContainer();
        margin.AddThemeConstantOverride("margin_left", left);
        margin.AddThemeConstantOverride("margin_top", top);
        margin.AddThemeConstantOverride("margin_right", right);
        margin.AddThemeConstantOverride("margin_bottom", bottom);
        if (child is not null)
        {
            margin.AddChild(child);
        }

        return margin;
    }

    public static MarginContainer Margin(int all, Control child) => Margin(child, all, all, all, all);

    /// <summary>Creates an empty margin container whose child is added later with AddChild.</summary>
    public static MarginContainer Margin(int left, int top, int right, int bottom) => Margin(null, left, top, right, bottom);

    public static Control Spacer(float width = 0, float height = 0, bool expandH = false, bool expandV = false)
    {
        var spacer = new Control
        {
            CustomMinimumSize = new Vector2(width, height),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        if (expandH) spacer.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        if (expandV) spacer.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        return spacer;
    }

    public static Color ColorForBudget(int cost, int budget)
    {
        if (cost > budget) return UiColors.Danger;
        if (cost == budget) return UiColors.Gold;
        return UiColors.Accent;
    }

    public static string Money(int value) => value.ToString("N0", System.Globalization.CultureInfo.InvariantCulture).Replace(',', '.');
}
