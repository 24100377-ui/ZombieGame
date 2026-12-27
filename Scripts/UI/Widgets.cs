using System;
using System.Collections.Generic;
using BudgetDefense.Core.Models;
using Godot;

namespace BudgetDefense.UI;

/// <summary>Draws one piece of procedural art (plant, zombie or icon) inside a normal Control.</summary>
public partial class ArtBadge : Control
{
    public PlantKind? PlantKind { get; set; }
    public ZombieKind? ZombieKind { get; set; }
    public ArtIcon? Icon { get; set; }
    public Color? Tint { get; set; }
    public float TimeOffset { get; set; }
    public float ArtSizeFactor { get; set; } = 1f;

    public ArtBadge()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        CustomMinimumSize = new Vector2(40, 40);
    }

    public override void _Ready()
    {
        Resized += QueueRedraw;
    }

    public void SetPlant(PlantKind kind)
    {
        PlantKind = kind;
        ZombieKind = null;
        Icon = null;
        QueueRedraw();
    }

    public void SetZombie(ZombieKind kind)
    {
        ZombieKind = kind;
        PlantKind = null;
        Icon = null;
        QueueRedraw();
    }

    public void SetIcon(ArtIcon icon, Color? tint = null)
    {
        Icon = icon;
        Tint = tint;
        PlantKind = null;
        ZombieKind = null;
        QueueRedraw();
    }

    public override void _Draw()
    {
        var center = Size * 0.5f;
        float size = Mathf.Min(Size.X, Size.Y) * ArtSizeFactor;
        if (PlantKind is { } plant)
        {
            Art.DrawPlantIcon(this, plant, center, size, TimeOffset);
        }
        else if (ZombieKind is { } zombie)
        {
            Art.DrawZombieIcon(this, zombie, center, size, TimeOffset);
        }
        else if (Icon is { } icon)
        {
            Art.DrawIcon(this, icon, center, size, Tint);
        }
    }
}

/// <summary>Large decorative illustration used on the main menu.</summary>
public partial class HeroArtView : Control
{
    private float _time;

    public HeroArtView()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        CustomMinimumSize = new Vector2(480, 460);
    }

    public override void _Process(double delta)
    {
        _time += (float)delta;
        QueueRedraw();
    }

    public override void _Draw()
    {
        // Card background (rounded, with border + shadow from the shared panel style).
        var style = UiTheme.PanelStyle(UiColors.Surface, 30, UiColors.Stroke, 1, 0, true);
        DrawStyleBox(style, new Rect2(Vector2.Zero, Size));

        // The diorama lays itself out inside the full card rect and keeps clear of the rounded
        // border, so no extra edge bars or clipping are needed.
        Art.DrawHeroScene(this, Vector2.Zero, Size, _time);
    }
}

public static class UiKit
{
    public static readonly Color PositiveBg = new(0.58f, 0.90f, 0.44f, 0.14f);
    public static readonly Color GoldBg = new(1.0f, 0.78f, 0.34f, 0.14f);
    public static readonly Color DangerBg = new(1.0f, 0.43f, 0.43f, 0.14f);
    public static readonly Color InfoBg = new(0.38f, 0.78f, 1.0f, 0.13f);
    public static readonly Color PurpleBg = new(0.79f, 0.67f, 1.0f, 0.14f);
    public static readonly Color MintBg = new(0.38f, 0.89f, 0.71f, 0.13f);
    public static readonly Color NeutralBg = new(1, 1, 1, 0.07f);

    public static PanelContainer Pill(string text, Color fg, Color? bg = null, int fontSize = 13, int padX = 12, int padY = 5, int weight = 600)
    {
        var label = UiTheme.Label(text, fontSize, fg, weight);
        var panel = new PanelContainer();
        panel.AddThemeStyleboxOverride("panel", PillStyle(bg ?? NeutralBg));
        panel.AddChild(label);
        panel.MouseFilter = Control.MouseFilterEnum.Ignore;
        panel.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        return panel;
    }

    public static StyleBoxFlat PillStyle(Color bg)
    {
        return new StyleBoxFlat
        {
            BgColor = bg,
            CornerRadiusTopLeft = 40,
            CornerRadiusTopRight = 40,
            CornerRadiusBottomLeft = 40,
            CornerRadiusBottomRight = 40,
            ContentMarginLeft = 13,
            ContentMarginRight = 13,
            ContentMarginTop = 5,
            ContentMarginBottom = 5,
            AntiAliasing = true,
        };
    }

    public static void RetintPill(PanelContainer pill, Color fg, Color bg)
    {
        var style = PillStyle(bg);
        pill.AddThemeStyleboxOverride("panel", style);
        foreach (var child in pill.GetChildren())
        {
            if (child is Label label)
            {
                label.AddThemeColorOverride("font_color", fg);
            }
        }
    }

    public static ColorRect Divider(float top = 0, float bottom = 0, float alpha = 0.55f)
    {
        var rect = new ColorRect
        {
            Color = UiColors.A(UiColors.Stroke, alpha),
            CustomMinimumSize = new Vector2(0, 1),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        return rect;
    }

    public static Control VGap(float height) => new() { CustomMinimumSize = new Vector2(0, height), MouseFilter = Control.MouseFilterEnum.Ignore };

    public static Control HGap(float width) => new() { CustomMinimumSize = new Vector2(width, 0), MouseFilter = Control.MouseFilterEnum.Ignore };

    public static VBoxContainer VBox(int separation = 8)
    {
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", separation);
        return box;
    }

    public static HBoxContainer HBox(int separation = 8)
    {
        var box = new HBoxContainer();
        box.AddThemeConstantOverride("separation", separation);
        return box;
    }

    public static Label SectionLabel(string text, Color? color = null)
    {
        return UiTheme.Label(text.ToUpperInvariant(), 12, color ?? UiColors.Faint, 700);
    }

    public static ProgressBar Bar(Color fill, float height = 10, float initial = 0f)
    {
        var bar = new ProgressBar
        {
            MinValue = 0,
            MaxValue = 100,
            Value = initial,
            ShowPercentage = false,
            CustomMinimumSize = new Vector2(0, height),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        var bg = new StyleBoxFlat { BgColor = UiColors.A(UiColors.BgDeep, 0.65f), CornerRadiusTopLeft = 8, CornerRadiusTopRight = 8, CornerRadiusBottomLeft = 8, CornerRadiusBottomRight = 8 };
        var fg = new StyleBoxFlat { BgColor = fill, CornerRadiusTopLeft = 8, CornerRadiusTopRight = 8, CornerRadiusBottomLeft = 8, CornerRadiusBottomRight = 8 };
        bar.AddThemeStyleboxOverride("background", bg);
        bar.AddThemeStyleboxOverride("fill", fg);
        return bar;
    }

    public static Label StatValue(string text, int size = 24, Color? color = null)
    {
        return UiTheme.Label(text, size, color ?? UiColors.Text, 700);
    }

    public static PanelContainer Card(Control child, Color? bg = null, int padding = 18, int radius = 18, bool shadow = false, Color? border = null)
    {
        return UiTheme.Panel(child, bg ?? UiColors.A(UiColors.SurfaceHi, 0.72f), radius, padding, shadow, border, border is null ? 0 : 1);
    }

    public static string FormationSummary(IEnumerable<FormationEntry> formation, BudgetDefense.Core.Data.GameDatabase db)
    {
        var counts = new Dictionary<PlantKind, int>();
        int total = 0;
        foreach (var entry in formation)
        {
            total++;
            counts[entry.Kind] = counts.GetValueOrDefault(entry.Kind) + 1;
        }

        if (total == 0) return "Chưa có cây nào";
        var parts = new List<string>();
        foreach (PlantKind kind in Enum.GetValues<PlantKind>())
        {
            if (counts.TryGetValue(kind, out int count) && count > 0)
            {
                parts.Add(count == 1 ? db.GetPlant(kind).Name : $"{db.GetPlant(kind).Name} ×{count}");
            }
        }

        return string.Join(" • ", parts);
    }

    public static string OutcomeLabel(AttemptOutcome outcome) => outcome switch
    {
        AttemptOutcome.Victory => "Chiến thắng hợp lệ",
        AttemptOutcome.OverBudget => "Thắng nhưng vượt ngân sách",
        _ => "Thất bại",
    };

    public static Color OutcomeColor(AttemptOutcome outcome) => outcome switch
    {
        AttemptOutcome.Victory => UiColors.Accent,
        AttemptOutcome.OverBudget => UiColors.Gold,
        _ => UiColors.Danger,
    };

    public static Color OutcomeBg(AttemptOutcome outcome) => outcome switch
    {
        AttemptOutcome.Victory => PositiveBg,
        AttemptOutcome.OverBudget => GoldBg,
        _ => DangerBg,
    };

    public static string FormatTime(double seconds)
    {
        if (seconds < 0) seconds = 0;
        int whole = (int)Math.Floor(seconds);
        int minutes = whole / 60;
        double secs = seconds - minutes * 60;
        return $"{minutes:00}:{secs:00.0}";
    }

    public static string FormatDate(string? isoUtc)
    {
        if (string.IsNullOrWhiteSpace(isoUtc)) return "";
        if (!DateTime.TryParse(isoUtc, null, System.Globalization.DateTimeStyles.RoundtripKind, out var local)) return "";
        var localTime = local.ToLocalTime();
        return localTime.ToString("dd/MM HH:mm");
    }

    /// <summary>Standard top-left back button and title used across screens.</summary>
    public static HBoxContainer ScreenHeader(string backText, Action onBack, string title, string subtitle, out Label titleLabel, out Label subtitleLabel)
    {
        var row = HBox(16);
        var back = UiTheme.Button(backText, UiButtonKind.Ghost, 15, 44);
        back.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        back.Pressed += onBack;
        row.AddChild(back);

        var titles = VBox(1);
        titles.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        titleLabel = UiTheme.Heading(title, 28, UiColors.Text, 800);
        subtitleLabel = UiTheme.Label(subtitle, 14, UiColors.Muted, 400);
        subtitleLabel.AutowrapMode = TextServer.AutowrapMode.Off;
        titles.AddChild(titleLabel);
        titles.AddChild(subtitleLabel);
        row.AddChild(titles);
        return row;
    }
}
