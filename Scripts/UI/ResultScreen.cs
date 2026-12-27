using System;
using System.Collections.Generic;
using System.Linq;
using BudgetDefense.App;
using BudgetDefense.Core.Models;
using BudgetDefense.Core.Replay;
using BudgetDefense.Core.Save;
using Godot;

namespace BudgetDefense.UI;

/// <summary>
/// Full-screen outcome screen shown after every live battle (and when returning from a replay).
/// It clearly separates the three outcomes: valid Victory, OverBudget combat win (never a record)
/// and Defeat, and shows exactly how the Best Cost record changed.
/// </summary>
public partial class ResultScreen : AppScreen
{
    private AttemptResult _result = null!;
    private ReplayRecord _replay = null!;
    private LevelDefinition _level = null!;
    private LevelRecord? _record;

    /// <summary>True only when the "next level" action is offered (valid Victory with a next level).</summary>
    public bool HasNextLevelAction { get; private set; }

    protected override void Build()
    {
        var result = App.Session.LastResult;
        var replay = App.Session.LastReplay;
        string? levelId = App.Session.LastLevelId;

        if (result is null || replay is null || levelId is null)
        {
            BuildMissing();
            return;
        }

        _result = result;
        _replay = replay;
        _level = App.Session.Db.GetLevel(levelId);
        _record = App.Session.GetRecord(levelId);

        var outer = UiTheme.Margin(40, 18, 40, 22);
        AddChild(outer);
        outer.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var root = UiKit.VBox(14);
        outer.AddChild(root);

        BuildHeader(root);

        var main = UiKit.HBox(14);
        main.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        root.AddChild(main);

        main.AddChild(BuildOutcomeCard());
        main.AddChild(BuildRecordCard());

        BuildActions(root);
    }

    // ---------------------------------------------------------------------
    // Header
    // ---------------------------------------------------------------------

    private void BuildHeader(VBoxContainer root)
    {
        var header = UiKit.HBox(12);
        root.AddChild(header);

        var back = UiTheme.GhostButton("Chọn màn", 15, 44);
        back.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        back.Pressed += () => App.ShowLevelSelect();
        header.AddChild(back);

        var titles = UiKit.VBox(0);
        titles.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        titles.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        int index = App.Session.Db.GetLevelIndex(_level.Id);
        titles.AddChild(UiTheme.Label($"KẾT QUẢ TRẬN ĐẤU  •  MÀN {index + 1:00}/{App.Session.Db.Levels.Count:00}", 11, UiColors.Faint, 700));
        header.AddChild(titles);

        var titleRow = UiKit.HBox(10);
        titles.AddChild(titleRow);
        titleRow.AddChild(UiTheme.Heading(_level.Name, 25, UiColors.Text, 800));

        Color accent = UiKit.OutcomeColor(_result.Outcome);
        header.AddChild(UiKit.Pill(UiKit.OutcomeLabel(_result.Outcome), accent, UiKit.OutcomeBg(_result.Outcome), 13));
        header.AddChild(UiKit.Pill($"Chi phí {UiTheme.Money(_result.Cost)}/{UiTheme.Money(_result.Budget)} vàng",
            _result.Cost > _result.Budget ? UiColors.Gold : UiColors.Accent,
            _result.Cost > _result.Budget ? UiKit.GoldBg : UiKit.PositiveBg, 13));
    }

    // ---------------------------------------------------------------------
    // Left: outcome + cost + formation
    // ---------------------------------------------------------------------

    private Control BuildOutcomeCard()
    {
        Color accent = UiKit.OutcomeColor(_result.Outcome);
        Color tint = UiKit.OutcomeBg(_result.Outcome);
        ArtIcon icon = _result.Outcome switch
        {
            AttemptOutcome.Victory => ArtIcon.Trophy,
            AttemptOutcome.OverBudget => ArtIcon.Warning,
            _ => ArtIcon.Skull,
        };

        string eyebrow = _result.Outcome switch
        {
            AttemptOutcome.Victory => "KẾT QUẢ: HỢP LỆ",
            AttemptOutcome.OverBudget => "KẾT QUẢ: KHÔNG HỢP LỆ",
            _ => "KẾT QUẢ: THẤT BẠI",
        };
        string title = _result.Outcome switch
        {
            AttemptOutcome.Victory => "Chiến thắng hợp lệ!",
            AttemptOutcome.OverBudget => "Thắng trận, nhưng vượt ngân sách",
            _ => "Thất bại — nhà đã bị xâm nhập",
        };
        string subtitle = _result.Outcome switch
        {
            AttemptOutcome.Victory => "Toàn bộ zombie và Imp đã bị tiêu diệt, không con nào vào được nhà, và chi phí đội hình nằm trong ngân sách.",
            AttemptOutcome.OverBudget => "Bạn đã tiêu diệt hết zombie và giữ được ngôi nhà, nhưng chi phí vượt ngân sách. Trận này không được tính là vượt màn và không cập nhật kỷ lục.",
            _ => "Có zombie đã vượt qua hàng phòng thủ. Hãy xem lại diễn biến, điều chỉnh đội hình rồi thử lại.",
        };

        var box = UiKit.VBox(12);
        var card = new PanelContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 1.18f,
        };
        card.AddThemeStyleboxOverride("panel", UiTheme.PanelStyle(UiColors.Surface, 26, UiColors.A(UiColors.Stroke, 0.75f), 1, 0, true));
        card.AddChild(UiTheme.Margin(box, 26, 22, 26, 22));

        // --- Outcome hero ---
        var hero = UiKit.HBox(18);
        box.AddChild(hero);

        var badge = new PanelContainer
        {
            CustomMinimumSize = new Vector2(112, 112),
            SizeFlagsVertical = Control.SizeFlags.ShrinkBegin,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        badge.AddThemeStyleboxOverride("panel", UiTheme.PanelStyle(tint, 30, UiColors.A(accent, 0.55f), 2, 0, false));
        badge.AddChild(new ArtBadge
        {
            Icon = icon,
            Tint = accent,
            ArtSizeFactor = 0.58f,
            CustomMinimumSize = new Vector2(104, 104),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        });
        hero.AddChild(badge);

        var heroText = UiKit.VBox(6);
        heroText.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        var eyebrowPill = UiKit.Pill(eyebrow, accent, tint, 12);
        eyebrowPill.SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin;
        heroText.AddChild(eyebrowPill);
        var titleLabel = UiTheme.Label(title, 38, UiColors.Text, 800, wrap: true);
        titleLabel.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        titleLabel.AddThemeConstantOverride("line_spacing", -6);
        heroText.AddChild(titleLabel);
        if (_result.Outcome == AttemptOutcome.OverBudget && _replay.AllowOverBudget)
        {
            var testPill = UiKit.Pill("Đã bật chế độ thử nghiệm cho phép vượt ngân sách", UiColors.Gold, UiKit.GoldBg, 11);
            testPill.SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin;
            heroText.AddChild(testPill);
        }

        var subtitleLabel = UiTheme.Label(subtitle, 14, UiColors.Muted, 400, wrap: true);
        subtitleLabel.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        heroText.AddChild(subtitleLabel);

        hero.AddChild(heroText);

        box.AddChild(UiKit.Divider(2, 2));

        // --- Cost block ---
        var costTop = UiKit.HBox(10);
        box.AddChild(costTop);

        var costValue = UiTheme.Heading(UiTheme.Money(_result.Cost), 54, _result.Outcome == AttemptOutcome.Defeat ? UiColors.Muted : accent, 800);
        costValue.AddThemeConstantOverride("line_spacing", -14);
        costValue.SizeFlagsVertical = Control.SizeFlags.ShrinkEnd;
        costTop.AddChild(costValue);

        var costTail = UiKit.VBox(0);
        costTail.SizeFlagsVertical = Control.SizeFlags.ShrinkEnd;
        var tailLabel = UiTheme.Label($"/ {UiTheme.Money(_result.Budget)} vàng", 15, UiColors.Muted, 600);
        costTail.AddChild(tailLabel);
        var tailCaption = UiTheme.Label(_result.Outcome == AttemptOutcome.Defeat ? "chi phí đội hình / ngân sách" : "chi phí đội hình / ngân sách màn chơi", 11, UiColors.Faint, 500);
        costTail.AddChild(tailCaption);
        costTop.AddChild(costTail);

        costTop.AddChild(UiTheme.Spacer(0, 0, expandH: true));

        float frac = _result.Budget <= 0 ? 0f : Mathf.Clamp(_result.Cost / (float)_result.Budget, 0f, 1f);
        var bar = UiKit.Bar(accent, 12, frac * 100f);
        bar.SizeFlagsVertical = Control.SizeFlags.ShrinkEnd;
        bar.CustomMinimumSize = new Vector2(170, 12);
        costTop.AddChild(bar);

        var savingsRow = UiKit.HBox(8);
        box.AddChild(savingsRow);
        string savingsText;
        Color savingsFg;
        Color savingsBg;
        if (_result.Outcome == AttemptOutcome.Victory)
        {
            savingsText = _result.Savings > 0
                ? $"Tiết kiệm {UiTheme.Money(_result.Savings)} vàng ({(int)Math.Round(frac * 100f)}% ngân sách được dùng)"
                : "Dùng vừa đủ toàn bộ ngân sách — vẫn là một trận thắng hợp lệ";
            savingsFg = _result.Savings > 0 ? UiColors.Accent : UiColors.Gold;
            savingsBg = _result.Savings > 0 ? UiKit.PositiveBg : UiKit.GoldBg;
        }
        else if (_result.Outcome == AttemptOutcome.OverBudget)
        {
            savingsText = $"Vượt ngân sách {UiTheme.Money(_result.Overspend)} vàng";
            savingsFg = UiColors.Gold;
            savingsBg = UiKit.GoldBg;
        }
        else
        {
            savingsText = "Trận thua không được xét kỷ lục hay ngân sách";
            savingsFg = UiColors.Danger;
            savingsBg = UiKit.DangerBg;
        }

        savingsRow.AddChild(UiKit.Pill(savingsText, savingsFg, savingsBg, 13));
        savingsRow.AddChild(UiTheme.Spacer(0, 0, expandH: true));

        string note = _result.Outcome switch
        {
            AttemptOutcome.Victory when _result.Savings > 0 => "Chi phí nằm trong ngân sách — đủ điều kiện cập nhật Chi phí Tốt nhất.",
            AttemptOutcome.Victory => "Chi phí bằng đúng ngân sách — vẫn hợp lệ.",
            AttemptOutcome.OverBudget => "Chiến thắng vượt ngân sách không bao giờ cập nhật Chi phí Tốt nhất.",
            _ => "Hãy thử lại — kỷ lục cũ (nếu có) được giữ nguyên.",
        };
        var noteLabel = UiTheme.Label(note, 12, UiColors.Faint, 500);
        noteLabel.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        savingsRow.AddChild(noteLabel);

        // --- Stats ---
        var stats = UiKit.HBox(10);
        box.AddChild(stats);
        stats.AddChild(BuildStat("THỜI GIAN TRẬN", UiKit.FormatTime(_replay.Duration), UiColors.Mint, ArtIcon.Clock));
        stats.AddChild(BuildStat("SỐ CÂY ĐÃ DÙNG", _replay.Formation.Count.ToString(), UiColors.Text, ArtIcon.Leaf));
        int? best = _record?.BestCost;
        stats.AddChild(BuildStat("KỶ LỤC HIỆN TẠI", best is { } b ? UiTheme.Money(b) : "Chưa có", best is null ? UiColors.Muted : UiColors.Accent, ArtIcon.Trophy));

        box.AddChild(UiKit.Divider(1, 1));

        // --- Formation chips ---
        var formationTop = UiKit.HBox(8);
        box.AddChild(formationTop);
        formationTop.AddChild(UiKit.SectionLabel("ĐỘI HÌNH ĐÃ DÙNG", UiColors.Muted));
        formationTop.AddChild(UiTheme.Spacer(0, 0, expandH: true));
        int totalPlants = _replay.Formation.Count;
        formationTop.AddChild(UiTheme.Label($"{totalPlants} cây  •  {UiTheme.Money(_result.Cost)} vàng", 12, UiColors.Faint, 600));

        var flow = new HFlowContainer();
        flow.AddThemeConstantOverride("h_separation", 8);
        flow.AddThemeConstantOverride("v_separation", 8);
        flow.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        box.AddChild(flow);

        if (_replay.Formation.Count == 0)
        {
            flow.AddChild(UiKit.Pill("Không có cây nào — đội hình trống", UiColors.Muted, UiKit.NeutralBg, 13));
        }
        else
        {
            var counts = new Dictionary<PlantKind, int>();
            foreach (var entry in _replay.Formation)
            {
                counts[entry.Kind] = counts.GetValueOrDefault(entry.Kind) + 1;
            }

            foreach (PlantKind kind in Enum.GetValues<PlantKind>())
            {
                if (!counts.TryGetValue(kind, out int count)) continue;
                var def = App.Session.Db.GetPlant(kind);
                flow.AddChild(BuildFormationChip(def, count));
            }
        }

        box.AddChild(UiKit.VGap(2));
        box.AddChild(UiTheme.Label("Mẹo: bấm “Thử lại” để mở lại phòng chuẩn bị với đúng đội hình này và tối ưu chi phí.", 12, UiColors.Faint, 500, wrap: true));

        return card;
    }

    private static Control BuildStat(string caption, string value, Color color, ArtIcon icon)
    {
        var panel = new PanelContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            CustomMinimumSize = new Vector2(0, 70),
        };
        panel.AddThemeStyleboxOverride("panel", UiTheme.PanelStyle(UiKit.NeutralBg, 16, null, 0, 0, false));
        var margin = UiTheme.Margin(14, 9, 14, 9);
        panel.AddChild(margin);
        var row = UiKit.HBox(10);
        margin.AddChild(row);

        var iconBox = new PanelContainer
        {
            CustomMinimumSize = new Vector2(38, 38),
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        iconBox.AddThemeStyleboxOverride("panel", UiTheme.PanelStyle(UiColors.A(UiColors.BgDeep, 0.45f), 11, null, 0, 0, false));
        iconBox.AddChild(new ArtBadge { Icon = icon, Tint = color, ArtSizeFactor = 0.62f, CustomMinimumSize = new Vector2(34, 34), MouseFilter = Control.MouseFilterEnum.Ignore });
        row.AddChild(iconBox);

        var texts = UiKit.VBox(0);
        texts.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        texts.AddChild(UiTheme.Label(caption, 10, UiColors.Faint, 700));
        texts.AddChild(UiTheme.Heading(value, 21, color, 800));
        row.AddChild(texts);

        return panel;
    }

    private Control BuildFormationChip(PlantDefinition def, int count)
    {
        var panel = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        panel.AddThemeStyleboxOverride("panel", UiTheme.PanelStyle(UiKit.NeutralBg, 40, UiColors.A(UiColors.Stroke, 0.5f), 1, 0, false));
        var margin = UiTheme.Margin(6, 4, 13, 4);
        panel.AddChild(margin);
        var row = UiKit.HBox(7);
        margin.AddChild(row);
        row.AddChild(new ArtBadge
        {
            PlantKind = def.Kind,
            CustomMinimumSize = new Vector2(30, 30),
            ArtSizeFactor = 0.92f,
            TimeOffset = (int)def.Kind * 0.6f,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        });
        row.AddChild(UiTheme.Label(count > 1 ? $"{def.Name} ×{count}" : def.Name, 13, UiColors.Text, 600));
        row.AddChild(UiTheme.Label(UiTheme.Money(def.Cost * count), 12, UiColors.Gold, 700));
        return panel;
    }

    // ---------------------------------------------------------------------
    // Right: record card
    // ---------------------------------------------------------------------

    private Control BuildRecordCard()
    {
        var box = UiKit.VBox(10);
        var card = new PanelContainer
        {
            CustomMinimumSize = new Vector2(438, 0),
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 0.82f,
        };
        card.AddThemeStyleboxOverride("panel", UiTheme.PanelStyle(UiColors.Surface, 26, UiColors.A(UiColors.Stroke, 0.75f), 1, 0, true));
        card.AddChild(UiTheme.Margin(box, 24, 22, 24, 22));

        var top = UiKit.HBox(8);
        box.AddChild(top);
        top.AddChild(UiKit.SectionLabel("KỶ LỤC & XẾP HẠNG", UiColors.Muted));
        top.AddChild(UiTheme.Spacer(0, 0, expandH: true));
        top.AddChild(UiKit.Pill(_result.Outcome == AttemptOutcome.Victory && _result.IsNewBest ? "Đã cập nhật" : "Giữ nguyên", 
            _result.Outcome == AttemptOutcome.Victory && _result.IsNewBest ? UiColors.Accent : UiColors.Muted,
            _result.Outcome == AttemptOutcome.Victory && _result.IsNewBest ? UiKit.PositiveBg : UiKit.NeutralBg, 11));

        // Record headline
        (ArtIcon icon, Color accent, Color tint, string title, string detail) = DescribeRecordChange();
        var row = UiKit.HBox(12);
        box.AddChild(row);

        var badge = new PanelContainer
        {
            CustomMinimumSize = new Vector2(56, 56),
            SizeFlagsVertical = Control.SizeFlags.ShrinkBegin,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        badge.AddThemeStyleboxOverride("panel", UiTheme.PanelStyle(tint, 18, UiColors.A(accent, 0.5f), 1, 0, false));
        badge.AddChild(new ArtBadge { Icon = icon, Tint = accent, ArtSizeFactor = 0.62f, CustomMinimumSize = new Vector2(50, 50), MouseFilter = Control.MouseFilterEnum.Ignore });
        row.AddChild(badge);

        var head = UiKit.VBox(3);
        head.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        var headTitle = UiTheme.Heading(title, 22, accent, 800);
        head.AddChild(headTitle);
        var headDetail = UiTheme.Label(detail, 13, UiColors.Muted, 400, wrap: true);
        headDetail.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        head.AddChild(headDetail);
        row.AddChild(head);

        // Best cost block
        var bestPanel = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        bestPanel.AddThemeStyleboxOverride("panel", UiTheme.PanelStyle(UiColors.A(UiColors.BgDeep, 0.55f), 18, UiColors.A(UiColors.Stroke, 0.5f), 1, 0, false));
        var bestMargin = UiTheme.Margin(16, 12, 16, 12);
        bestPanel.AddChild(bestMargin);
        var bestBox = UiKit.VBox(2);
        bestMargin.AddChild(bestBox);

        var bestTop = UiKit.HBox(8);
        bestBox.AddChild(bestTop);
        bestTop.AddChild(UiTheme.Label("CHI PHÍ TỐT NHẤT", 11, UiColors.Faint, 700));
        bestTop.AddChild(UiTheme.Spacer(0, 0, expandH: true));
        bestTop.AddChild(UiTheme.Label($"Ngân sách {UiTheme.Money(_result.Budget)}", 11, UiColors.Faint, 600));

        var bestRow = UiKit.HBox(8);
        bestBox.AddChild(bestRow);
        int? currentBest = _record?.BestCost;
        var bestValue = UiTheme.Heading(currentBest is { } cb ? UiTheme.Money(cb) : "Chưa có", currentBest is null ? 26 : 38, currentBest is null ? UiColors.Muted : UiColors.Accent, 800);
        bestValue.AddThemeConstantOverride("line_spacing", -8);
        bestRow.AddChild(bestValue);
        var bestTail = UiTheme.Label("vàng", 14, UiColors.Muted, 500);
        bestTail.SizeFlagsVertical = Control.SizeFlags.ShrinkEnd;
        bestTail.Visible = currentBest is not null;
        bestRow.AddChild(bestTail);
        bestRow.AddChild(UiTheme.Spacer(0, 0, expandH: true));
        if (currentBest is { } cur && cur <= _result.Budget)
        {
            var savePill = UiKit.Pill($"Tiết kiệm {UiTheme.Money(_result.Budget - cur)}", UiColors.Accent, UiKit.PositiveBg, 12);
            savePill.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
            bestRow.AddChild(savePill);
        }

        string prevText = _result.PreviousBest is { } prev
            ? $"Trước trận này: {UiTheme.Money(prev)} vàng"
            : "Trước trận này: chưa có kỷ lục";
        var prevLabel = UiTheme.Label(prevText, 12, UiColors.Faint, 500);
        bestBox.AddChild(prevLabel);

        box.AddChild(bestPanel);

        // Attempt stats
        var attempts = UiKit.HBox(8);
        box.AddChild(attempts);
        attempts.AddChild(BuildTinyStat("LƯỢT CHƠI MÀN", (_record?.PlayCount ?? 0).ToString(), UiColors.Text));
        attempts.AddChild(BuildTinyStat("THẮNG HỢP LỆ", (_record?.WinCount ?? 0).ToString(), UiColors.Accent));
        attempts.AddChild(BuildTinyStat("THẮNG CHIẾN ĐẤU", (_record?.CombatWinCount ?? 0).ToString(), UiColors.Gold));
        attempts.AddChild(BuildTinyStat("THẤT BẠI", (_record?.DefeatCount ?? 0).ToString(), UiColors.Muted));

        box.AddChild(UiKit.Divider(1, 1));

        // Rules reminder
        box.AddChild(UiKit.SectionLabel("CÁCH TÍNH KỶ LỤC", UiColors.Muted));
        box.AddChild(BuildRuleRow("Chỉ thắng hợp lệ (toàn bộ zombie và Imp bị tiêu diệt, không vào nhà, chi phí ≤ ngân sách) mới được cập nhật Chi phí Tốt nhất."));
        box.AddChild(BuildRuleRow($"Kỷ lục chỉ thay đổi khi chi phí thấp hơn kỷ lục hiện tại. Thắng vượt ngân sách vẫn được đếm là thắng chiến đấu nhưng không bao giờ là kỷ lục."));
        box.AddChild(BuildRuleRow("Lịch sử lưu 30 lượt gần nhất cho mỗi màn; bản ghi xem lại luôn là trận vừa kết thúc."));

        if (_result.Outcome == AttemptOutcome.OverBudget)
        {
            box.AddChild(UiKit.VGap(2));
            var callout = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            callout.AddThemeStyleboxOverride("panel", UiTheme.PanelStyle(UiKit.GoldBg, 16, UiColors.A(UiColors.Gold, 0.35f), 1, 0, false));
            var cm = UiTheme.Margin(14, 10, 14, 10);
            callout.AddChild(cm);
            var label = UiTheme.Label($"Bạn cần cắt giảm ít nhất {UiTheme.Money(_result.Overspend)} vàng để trận thắng này trở nên hợp lệ.", 13, new Color("#FFE6B0"), 500, wrap: true);
            label.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            cm.AddChild(label);
            box.AddChild(callout);
        }

        box.AddChild(UiTheme.Spacer(0, 0, expandV: true));

        var foot = UiTheme.Label($"Bản ghi: {_replay.Formation.Count} cây • {_replay.TotalTicks} tick • {UiKit.FormatTime(_replay.Duration)} • {UiKit.FormatDate(_replay.RecordedAtUtc)}", 11, UiColors.Faint, 500);
        box.AddChild(foot);

        return card;
    }

    private (ArtIcon Icon, Color Accent, Color Tint, string Title, string Detail) DescribeRecordChange()
    {
        var r = _result;
        if (r.Outcome == AttemptOutcome.Victory)
        {
            if (r.IsNewBest)
            {
                string detail = r.PreviousBest is { } prev
                    ? (prev > r.Cost
                        ? $"Tuyệt vời! Bạn đã giảm {UiTheme.Money(prev - r.Cost)} vàng so với kỷ lục cũ ({UiTheme.Money(prev)} vàng)."
                        : "Kỷ lục đầu tiên của màn này đã được thiết lập.")
                    : "Đây là kỷ lục hợp lệ đầu tiên của màn này. Hãy thử tìm đội hình rẻ hơn nữa!";
                return (ArtIcon.Trophy, UiColors.Accent, UiKit.PositiveBg, "Kỷ lục mới!", detail);
            }

            int bestNow = r.BestCost ?? r.Cost;
            string notBest = r.Cost == bestNow
                ? $"Bạn vừa lặp lại đúng kỷ lục hiện tại ({UiTheme.Money(bestNow)} vàng). Chưa rẻ hơn nên kỷ lục không thay đổi — thử cắt bớt một cây xem sao!"
                : $"Đội hình này tốn hơn kỷ lục hiện tại {UiTheme.Money(r.Cost - bestNow)} vàng. Hãy thử bớt cây hoặc đổi vị trí để tiết kiệm hơn.";
            return (ArtIcon.Shield, UiColors.Gold, UiKit.GoldBg, "Chưa phá kỷ lục", notBest);
        }

        if (r.Outcome == AttemptOutcome.OverBudget)
        {
            string detail = $"Chi phí vượt ngân sách {UiTheme.Money(r.Overspend)} vàng. Thắng vượt ngân sách không bao giờ được tính là vượt màn hay cập nhật Chi phí Tốt nhất.";
            if (r.BestCost is null) detail += " Màn này vẫn chưa có kỷ lục hợp lệ.";
            return (ArtIcon.Warning, UiColors.Gold, UiKit.GoldBg, "Không tính kỷ lục", detail);
        }

        string defeatDetail = r.BestCost is { } keep
            ? $"Kỷ lục {UiTheme.Money(keep)} vàng của màn này được giữ nguyên. Xem lại trận đấu để tìm chỗ đội hình bị chọc thủng, rồi thử lại nhé."
            : "Màn này vẫn chưa có kỷ lục hợp lệ. Xem lại trận đấu để tìm chỗ đội hình bị chọc thủng, rồi thử lại nhé.";
        return (ArtIcon.Skull, UiColors.Danger, UiKit.DangerBg, "Không tính kỷ lục", defeatDetail);
    }

    private static Control BuildTinyStat(string caption, string value, Color color)
    {
        var panel = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore };
        panel.AddThemeStyleboxOverride("panel", UiTheme.PanelStyle(UiKit.NeutralBg, 14, null, 0, 0, false));
        var margin = UiTheme.Margin(10, 7, 8, 7);
        panel.AddChild(margin);
        var box = UiKit.VBox(0);
        margin.AddChild(box);
        var captionLabel = UiTheme.Label(caption, 9, UiColors.Faint, 700);
        captionLabel.ClipText = true;
        box.AddChild(captionLabel);
        box.AddChild(UiTheme.Heading(value, 21, color, 800));
        return panel;
    }

    private static Control BuildRuleRow(string text)
    {
        var row = UiKit.HBox(8);
        row.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        var dot = new PanelContainer
        {
            CustomMinimumSize = new Vector2(6, 6),
            SizeFlagsVertical = Control.SizeFlags.ShrinkBegin,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        dot.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = UiColors.A(UiColors.Mint, 0.85f),
            CornerRadiusTopLeft = 3,
            CornerRadiusTopRight = 3,
            CornerRadiusBottomLeft = 3,
            CornerRadiusBottomRight = 3,
        });
        var wrap = UiTheme.Margin(dot, 1, 6, 0, 0);
        wrap.SizeFlagsVertical = Control.SizeFlags.ShrinkBegin;
        wrap.MouseFilter = Control.MouseFilterEnum.Ignore;
        row.AddChild(wrap);

        var label = UiTheme.Label(text, 12, UiColors.Muted, 400, wrap: true);
        label.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        row.AddChild(label);
        return row;
    }

    // ---------------------------------------------------------------------
    // Bottom actions
    // ---------------------------------------------------------------------

    private void BuildActions(VBoxContainer root)
    {
        var row = UiKit.HBox(10);
        root.AddChild(row);

        var retry = UiTheme.PrimaryButton("Thử lại", 16, 52);
        retry.CustomMinimumSize = new Vector2(170, 52);
        retry.TooltipText = "Mở lại phòng chuẩn bị với đúng đội hình vừa dùng";
        retry.Pressed += () => App.ShowPreparation(_level.Id);
        row.AddChild(retry);

        var replayButton = UiTheme.SecondaryButton("Xem lại trận đấu", 15, 52);
        replayButton.CustomMinimumSize = new Vector2(186, 52);
        replayButton.TooltipText = "Xem lại diễn biến tất định, có thể tua, lùi và đổi tốc độ";
        replayButton.Pressed += () =>
        {
            if (App.Session.LastReplay is { } replay)
            {
                App.ShowReplay(replay, fromResult: true);
            }
        };
        row.AddChild(replayButton);

        // Next level opens only after a valid Victory with a next level available.
        if (_result.Outcome == AttemptOutcome.Victory && App.Session.Db.GetNextLevel(_level.Id) is { } next)
        {
            var nextButton = UiTheme.GoldButton($"Màn tiếp theo: {next.Name}", 15, 52);
            nextButton.TooltipText = $"Mở phòng chuẩn bị cho màn {next.Order:00}: {next.Name}";
            nextButton.Pressed += () => App.ShowPreparation(next.Id);
            row.AddChild(nextButton);
            HasNextLevelAction = true;
        }

        row.AddChild(UiTheme.Spacer(0, 0, expandH: true));

        var choose = UiTheme.GhostButton("Chọn màn khác", 15, 52);
        choose.Pressed += () => App.ShowLevelSelect();
        row.AddChild(choose);

        var home = UiTheme.GhostButton("Trang chủ", 15, 52);
        home.Pressed += () => App.ShowMainMenu();
        row.AddChild(home);
    }

    // QA hooks: invoke the same navigation as the "Thử lại" and "Xem lại trận đấu" buttons.
    public void QaRetry()
    {
        if (_level is not null)
        {
            App.ShowPreparation(_level.Id);
        }
    }

    public void QaOpenReplay()
    {
        if (App.Session.LastReplay is { } replay)
        {
            App.ShowReplay(replay, fromResult: true);
        }
    }

    // ---------------------------------------------------------------------
    // Fallback when there is no finished battle in memory
    // ---------------------------------------------------------------------

    private void BuildMissing()
    {
        var margins = UiTheme.Margin(32, 24, 32, 24);
        AddChild(margins);
        margins.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var center = new CenterContainer();
        margins.AddChild(center);

        var panel = new PanelContainer { CustomMinimumSize = new Vector2(620, 0) };
        panel.AddThemeStyleboxOverride("panel", UiTheme.PanelStyle(UiColors.Surface, 24, UiColors.Stroke, 1, 0, true));
        center.AddChild(panel);

        var margin = UiTheme.Margin(30, 26, 30, 26);
        panel.AddChild(margin);
        var box = UiKit.VBox(12);
        margin.AddChild(box);

        box.AddChild(UiKit.SectionLabel("KẾT QUẢ TRẬN ĐẤU", UiColors.Gold));
        box.AddChild(UiTheme.Heading("Chưa có kết quả trận đấu nào", 30, UiColors.Text, 800));
        var text = UiTheme.Label("Hãy chọn một màn chơi, xếp đội hình và bắt đầu trận đấu. Kết quả, kỷ lục và bản ghi xem lại sẽ xuất hiện tại đây sau khi trận đấu kết thúc.", 15, UiColors.Muted, 400, wrap: true);
        text.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        box.AddChild(text);

        var row = UiKit.HBox(10);
        box.AddChild(row);
        var levels = UiTheme.PrimaryButton("Chọn màn chơi", 15, 48);
        levels.Pressed += () => App.ShowLevelSelect();
        row.AddChild(levels);
        var home = UiTheme.SecondaryButton("Trang chủ", 15, 48);
        home.Pressed += () => App.ShowMainMenu();
        row.AddChild(home);
    }
}
