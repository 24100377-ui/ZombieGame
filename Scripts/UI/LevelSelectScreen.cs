using System;
using System.Collections.Generic;
using System.Linq;
using BudgetDefense.App;
using BudgetDefense.Core.Data;
using BudgetDefense.Core.Models;
using Godot;

namespace BudgetDefense.UI;

public partial class LevelSelectScreen : AppScreen
{
    protected override void Build()
    {
        var margins = UiTheme.Margin(42, 24, 42, 24);
        AddChild(margins);
        margins.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var root = UiKit.VBox(16);
        margins.AddChild(root);

        // Header
        var header = UiKit.ScreenHeader("Trang chủ", () => App.ShowMainMenu(), "Chọn màn chơi",
            "Mỗi màn có một ngân sách riêng — tìm đội hình rẻ nhất để giữ nhà.", out _, out _);
        root.AddChild(header);

        header.AddChild(UiKit.Pill($"Đã chinh phục {App.Session.ClearedCount}/{App.Session.Db.Levels.Count}", UiColors.Mint, UiKit.MintBg, 13));
        var savingsPill = UiKit.Pill($"Tiết kiệm tốt nhất: {UiTheme.Money(App.Session.TotalBestSavings)}", UiColors.Gold, UiKit.GoldBg, 13);
        header.AddChild(savingsPill);

        // Level grid
        var grid = new GridContainer { Columns = 3 };
        grid.AddThemeConstantOverride("h_separation", 16);
        grid.AddThemeConstantOverride("v_separation", 16);
        grid.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        grid.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        root.AddChild(grid);

        foreach (var level in App.Session.Db.Levels)
        {
            grid.AddChild(BuildLevelCard(level));
        }

        // Footer legend
        var legend = UiKit.HBox(10);
        root.AddChild(legend);
        legend.AddChild(UiKit.Pill("Trong ngân sách", UiColors.Accent, UiKit.PositiveBg, 12));
        legend.AddChild(UiKit.Pill("Vượt ngân sách — không tính kỷ lục", UiColors.Gold, UiKit.GoldBg, 12));
        legend.AddChild(UiTheme.Spacer(0, 0, expandH: true));
        legend.AddChild(UiTheme.Label("Mọi màn đều có thể chơi ngay. Kỷ lục chỉ cập nhật khi thắng hợp lệ và rẻ hơn trước.", 13, UiColors.Faint));
    }

    private PanelContainer BuildLevelCard(LevelDefinition level)
    {
        var session = App.Session;
        var record = session.GetRecord(level.Id);
        int index = session.Db.GetLevelIndex(level.Id);
        bool cleared = record?.BestCost is not null;
        bool hasAttempts = record is not null && record.PlayCount > 0;

        var card = new PanelContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Stop,
        };
        var normalStyle = UiTheme.PanelStyle(UiColors.Surface, 24, UiColors.A(UiColors.Stroke, 0.72f), 1, 0, true);
        var hoverStyle = UiTheme.PanelStyle(new Color("#143A30"), 24, (cleared ? UiColors.Accent : UiColors.Gold).Darkened(0.25f), 2, 0, true);
        card.AddThemeStyleboxOverride("panel", normalStyle);
        card.MouseEntered += () => card.AddThemeStyleboxOverride("panel", hoverStyle);
        card.MouseExited += () => card.AddThemeStyleboxOverride("panel", normalStyle);

        var margin = UiTheme.Margin(20, 16, 20, 16);
        card.AddChild(margin);
        var col = UiKit.VBox(8);
        margin.AddChild(col);

        // Title row
        var top = UiKit.HBox(12);
        col.AddChild(top);

        var numberBox = new PanelContainer();
        numberBox.AddThemeStyleboxOverride("panel", UiTheme.PanelStyle(cleared ? UiKit.PositiveBg : UiKit.GoldBg, 14, cleared ? UiColors.A(UiColors.Accent, 0.5f) : UiColors.A(UiColors.Gold, 0.4f), 1, 0, false));
        numberBox.CustomMinimumSize = new Vector2(46, 46);
        var numberLabel = UiTheme.Heading((index + 1).ToString("00"), 20, cleared ? UiColors.Accent : UiColors.Gold, 800);
        numberLabel.HorizontalAlignment = HorizontalAlignment.Center;
        numberLabel.VerticalAlignment = VerticalAlignment.Center;
        numberBox.AddChild(numberLabel);
        top.AddChild(numberBox);

        var titles = UiKit.VBox(1);
        titles.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        titles.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        titles.AddChild(UiTheme.Label($"MÀN {index + 1:00}", 11, UiColors.Faint, 700));
        titles.AddChild(UiTheme.Heading(level.Name, 22, UiColors.Text, 800));
        top.AddChild(titles);

        string statusText = cleared ? "Đã chinh phục" : hasAttempts ? "Chưa hợp lệ" : "Chưa chơi";
        Color statusFg = cleared ? UiColors.Mint : hasAttempts ? UiColors.Gold : UiColors.Muted;
        Color statusBg = cleared ? UiKit.MintBg : hasAttempts ? UiKit.GoldBg : UiKit.NeutralBg;
        var status = UiKit.Pill(statusText, statusFg, statusBg, 12);
        status.SizeFlagsVertical = Control.SizeFlags.ShrinkBegin;
        top.AddChild(status);

        // Subtitle
        var subtitle = UiTheme.Label(level.Subtitle, 14, UiColors.Muted, 400, wrap: true);
        subtitle.CustomMinimumSize = new Vector2(0, 40);
        subtitle.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        col.AddChild(subtitle);

        // Budget + best row
        var budgetRow = UiKit.HBox(8);
        col.AddChild(budgetRow);
        budgetRow.AddChild(new ArtBadge { Icon = ArtIcon.Coin, Tint = UiColors.Gold, CustomMinimumSize = new Vector2(20, 20), ArtSizeFactor = 0.86f });
        budgetRow.AddChild(UiTheme.Label("Ngân sách", 13, UiColors.Muted, 500));
        budgetRow.AddChild(UiTheme.Label(UiTheme.Money(level.Budget), 21, UiColors.Gold, 800));
        budgetRow.AddChild(UiTheme.Spacer(0, 0, expandH: true));
        if (cleared)
        {
            budgetRow.AddChild(UiTheme.Label($"Kỷ lục: {UiTheme.Money(record!.BestCost!.Value)}", 15, UiColors.Accent, 700));
        }
        else
        {
            budgetRow.AddChild(UiTheme.Label("Kỷ lục: chưa có", 14, UiColors.Faint, 500));
        }

        // Savings bar
        var savingsRow = UiKit.HBox(10);
        col.AddChild(savingsRow);
        var bar = UiKit.Bar(UiColors.Accent, 8, 0);
        savingsRow.AddChild(bar);
        Label savingsLabel;
        if (cleared)
        {
            int saved = Math.Max(0, level.Budget - record!.BestCost!.Value);
            float pct = level.Budget <= 0 ? 0 : Mathf.Clamp((level.Budget - record.BestCost.Value) / (float)level.Budget, 0f, 1f);
            bar.Value = pct * 100f;
            savingsLabel = UiTheme.Label($"Tiết kiệm {UiTheme.Money(saved)} ({pct * 100f:0}%)", 13, UiColors.Accent, 600);
            savingsLabel.CustomMinimumSize = new Vector2(146, 0);
            savingsLabel.HorizontalAlignment = HorizontalAlignment.Right;
        }
        else
        {
            bar.Value = 0;
            savingsLabel = UiTheme.Label("Chưa có đội hình hợp lệ", 13, UiColors.Faint, 500);
            savingsLabel.CustomMinimumSize = new Vector2(146, 0);
            savingsLabel.HorizontalAlignment = HorizontalAlignment.Right;
        }

        savingsRow.AddChild(savingsLabel);

        // Best formation line
        string bestLine = cleared && record!.BestFormation.Count > 0
            ? "Đội hình tốt nhất: " + UiKit.FormationSummary(record.BestFormation, session.Db)
            : "Đội hình tốt nhất: —";
        var formationLabel = UiTheme.Label(bestLine, 13, cleared ? UiColors.Text : UiColors.Faint, 500);
        formationLabel.ClipText = true;
        formationLabel.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        formationLabel.CustomMinimumSize = new Vector2(0, 20);
        formationLabel.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        col.AddChild(formationLabel);

        // Zombie roster
        var roster = UiKit.HBox(8);
        col.AddChild(roster);
        roster.AddChild(UiTheme.Label("Zombie:", 13, UiColors.Faint, 500));
        var counts = new Dictionary<ZombieKind, int>();
        foreach (var spawn in level.Zombies)
        {
            counts[spawn.Kind] = counts.GetValueOrDefault(spawn.Kind) + 1;
        }

        foreach (ZombieKind kind in Enum.GetValues<ZombieKind>())
        {
            if (kind == ZombieKind.Imp) continue;
            if (!counts.TryGetValue(kind, out int count)) continue;
            var badge = new ArtBadge
            {
                ZombieKind = kind,
                CustomMinimumSize = new Vector2(34, 36),
                TimeOffset = index * 0.3f,
                TooltipText = $"{session.Db.GetZombie(kind).Name} ×{count}",
                MouseFilter = Control.MouseFilterEnum.Pass,
            };
            roster.AddChild(badge);
            var countLabel = UiTheme.Label($"×{count}", 12, UiColors.Muted, 600);
            roster.AddChild(countLabel);
            if (kind == ZombieKind.Giant)
            {
                var impBadge = new ArtBadge
                {
                    ZombieKind = ZombieKind.Imp,
                    CustomMinimumSize = new Vector2(26, 30),
                    TooltipText = "Imp do Khổng Lồ ném ra",
                    MouseFilter = Control.MouseFilterEnum.Pass,
                };
                roster.AddChild(impBadge);
                roster.AddChild(UiTheme.Label("Imp", 12, UiColors.Muted, 600));
            }

            roster.AddChild(UiKit.HGap(2));
        }

        roster.AddChild(UiTheme.Spacer(0, 0, expandH: true));

        // Tip for this level (fills the card with useful info instead of empty space)
        if (!string.IsNullOrWhiteSpace(level.Hint))
        {
            var hintBox = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            hintBox.AddThemeStyleboxOverride("panel", UiTheme.PanelStyle(UiColors.A(UiColors.Gold, 0.075f), 12, UiColors.A(UiColors.Gold, 0.22f), 1, 0, false));
            var hintMargin = UiTheme.Margin(12, 9, 12, 9);
            hintBox.AddChild(hintMargin);
            var hintRow = UiKit.HBox(8);
            hintMargin.AddChild(hintRow);
            var tipIcon = new ArtBadge { Icon = ArtIcon.Spark, Tint = UiColors.Gold, CustomMinimumSize = new Vector2(18, 18), ArtSizeFactor = 0.84f };
            tipIcon.SizeFlagsVertical = Control.SizeFlags.ShrinkBegin;
            hintRow.AddChild(tipIcon);
            var hintLabel = UiTheme.Label(level.Hint, 12, new Color("#E6D6A8"), 400, wrap: true);
            hintLabel.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            hintRow.AddChild(hintLabel);
            col.AddChild(hintBox);
        }

        // Push bottom row down so all cards align
        var push = new Control { SizeFlagsVertical = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore };
        col.AddChild(push);

        // Bottom actions
        var bottom = UiKit.HBox(8);
        col.AddChild(bottom);
        string statsText = record is null || record.PlayCount == 0
            ? "Chưa có lượt chơi"
            : $"{record.PlayCount} lượt  •  {record.WinCount} thắng";
        var statsLabel = UiTheme.Label(statsText, 12, UiColors.Faint, 500);
        statsLabel.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        statsLabel.ClipText = true;
        bottom.AddChild(statsLabel);
        bottom.AddChild(UiTheme.Spacer(0, 0, expandH: true));

        if (cleared && record!.BestFormation.Count > 0)
        {
            var bestButton = UiTheme.SubtleButton("Đội hình", 12, 38);
            bestButton.TooltipText = "Mở phòng chuẩn bị với đội hình đang giữ kỷ lục";
            bestButton.Pressed += () => App.ShowPreparation(level.Id, session.GetBestFormation(level.Id));
            bottom.AddChild(bestButton);
        }

        var play = UiTheme.PrimaryButton("Vào phòng thủ", 13, 40);
        play.CustomMinimumSize = new Vector2(128, 40);
        play.Pressed += () => App.ShowPreparation(level.Id);
        bottom.AddChild(play);

        return card;
    }
}
