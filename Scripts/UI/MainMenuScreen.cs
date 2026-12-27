using BudgetDefense.App;
using Godot;

namespace BudgetDefense.UI;

public partial class MainMenuScreen : AppScreen
{
    private Control? _rulesOverlay;

    protected override void Build()
    {
        var margins = UiTheme.Margin(46, 28, 46, 26);
        AddChild(margins);
        margins.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var root = UiKit.VBox(18);
        margins.AddChild(root);

        // -----------------------------------------------------------------
        // Header
        // -----------------------------------------------------------------
        var header = UiKit.HBox(14);
        root.AddChild(header);

        var logoBox = new PanelContainer();
        logoBox.AddThemeStyleboxOverride("panel", UiTheme.PanelStyle(UiColors.SurfaceHi, 14, UiColors.Stroke, 1, 0, false));
        logoBox.CustomMinimumSize = new Vector2(48, 48);
        var logoArt = new ArtBadge { Icon = ArtIcon.Leaf, Tint = UiColors.Accent, CustomMinimumSize = new Vector2(30, 30), ArtSizeFactor = 0.86f };
        logoBox.AddChild(logoArt);
        header.AddChild(logoBox);

        var brand = UiKit.VBox(0);
        brand.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        var brandName = UiTheme.Label("BUDGET DEFENSE", 20, UiColors.Text, 800);
        var brandSub = UiTheme.Label("PUZZLE PHÒNG THỦ 2D", 11, UiColors.Faint, 600);
        brand.AddChild(brandName);
        brand.AddChild(brandSub);
        header.AddChild(brand);

        header.AddChild(UiTheme.Spacer(0, 0, expandH: true));

        var progressPill = UiKit.Pill($"Đã qua {App.Session.ClearedCount}/{App.Session.Db.Levels.Count} màn", UiColors.Mint, UiKit.MintBg, 13);
        header.AddChild(progressPill);
        var savedPill = UiKit.Pill("Tự động lưu tiến độ", UiColors.Muted, UiKit.NeutralBg, 13);
        header.AddChild(savedPill);

        // -----------------------------------------------------------------
        // Hero: copy on the left, illustrated board on the right
        // -----------------------------------------------------------------
        var hero = UiKit.HBox(34);
        hero.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        root.AddChild(hero);

        var left = UiKit.VBox(0);
        left.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        left.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        hero.AddChild(left);

        left.AddChild(UiTheme.Spacer(0, 0, expandV: true));

        var eyebrow = UiKit.Pill("PUZZLE PHÒNG THỦ 2D  •  6 MÀN CHƠI", UiColors.Gold, UiKit.GoldBg, 13);
        eyebrow.SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin;
        left.AddChild(eyebrow);
        left.AddChild(UiKit.VGap(16));

        var titleBudget = UiTheme.Heading("BUDGET", 96, UiColors.Text, 800);
        titleBudget.AddThemeConstantOverride("line_spacing", -24);
        left.AddChild(titleBudget);
        var titleDefense = UiTheme.Heading("DEFENSE", 96, UiColors.Accent, 800);
        titleDefense.AddThemeConstantOverride("line_spacing", -24);
        left.AddChild(titleDefense);

        left.AddChild(UiKit.VGap(10));
        var tagline = UiTheme.Heading("Ít tiền hơn. Vẫn thắng.", 28, UiColors.Text, 700);
        left.AddChild(tagline);
        left.AddChild(UiKit.VGap(10));

        var description = UiTheme.Label(
            "Trận đấu tự vận hành — bạn chỉ cần xếp đội hình. Hãy tìm cách tiêu diệt toàn bộ zombie, giữ ngôi nhà an toàn với chi phí thấp nhất có thể.",
            17, UiColors.Muted, 400, wrap: true);
        description.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        description.CustomMinimumSize = new Vector2(560, 0);
        left.AddChild(description);

        left.AddChild(UiKit.VGap(26));

        var actions = UiKit.HBox(12);
        var startButton = UiTheme.PrimaryButton("Bắt đầu chiến dịch", 18, 58);
        startButton.CustomMinimumSize = new Vector2(240, 58);
        startButton.Pressed += () => App.ShowLevelSelect();
        actions.AddChild(startButton);

        var rulesButton = UiTheme.SecondaryButton("Cách chơi", 16, 58);
        rulesButton.CustomMinimumSize = new Vector2(150, 58);
        rulesButton.Pressed += OpenRules;
        actions.AddChild(rulesButton);

        if (App.Session.HasStoredReplay)
        {
            var replayButton = UiTheme.GhostButton("Xem lại trận gần nhất", 15, 58);
            replayButton.Pressed += () =>
            {
                if (App.Session.LastReplay is { } replay)
                {
                    App.ShowReplay(replay, fromResult: false);
                }
            };
            actions.AddChild(replayButton);
        }

        left.AddChild(actions);
        left.AddChild(UiKit.VGap(22));

        // Compact stats strip
        var stats = UiKit.HBox(12);
        stats.AddChild(MakeStatCard("MÀN ĐÃ CHINH PHỤC", $"{App.Session.ClearedCount}/{App.Session.Db.Levels.Count}", "trên 6 màn", ArtIcon.Flag, UiColors.Mint));
        stats.AddChild(MakeStatCard("TỔNG TIỀN TIẾT KIỆM", UiTheme.Money(App.Session.TotalBestSavings), "so với ngân sách", ArtIcon.Coin, UiColors.Gold));
        stats.AddChild(MakeStatCard("LƯỢT ĐÃ CHƠI", App.Session.TotalPlayCount.ToString(), "trận đã ghi nhận", ArtIcon.Trophy, UiColors.Accent));
        left.AddChild(stats);

        left.AddChild(UiTheme.Spacer(0, 0, expandV: true));

        var footNote = UiTheme.Label("Mẹo: chuột phải để xóa cây  •  Phím cách để tạm dừng khi giao chiến", 13, UiColors.Faint, 400);
        left.AddChild(footNote);

        // Right: illustrated card
        var heroWrap = new Control
        {
            CustomMinimumSize = new Vector2(520, 560),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        heroWrap.SizeFlagsStretchRatio = 0.92f;
        hero.AddChild(heroWrap);

        var heroArt = new HeroArtView();
        heroWrap.AddChild(heroArt);
        heroArt.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var heroOverlay = UiTheme.Margin(26, 22, 26, 22);
        heroWrap.AddChild(heroOverlay);
        heroOverlay.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        heroOverlay.MouseFilter = Control.MouseFilterEnum.Ignore;

        var heroText = UiKit.VBox(4);
        heroOverlay.AddChild(heroText);
        var heroTop = UiKit.HBox(8);
        heroText.AddChild(heroTop);
        heroTop.AddChild(UiKit.Pill("KHU VƯỜN 03 HÀNG × 09 CỘT", UiColors.Text, new Color(0.03f, 0.11f, 0.09f, 0.72f), 12));
        heroTop.AddChild(UiTheme.Spacer(0, 0, expandH: true));
        heroTop.AddChild(UiKit.Pill("MINH HỌA", UiColors.Ink, UiColors.A(UiColors.Gold, 0.94f), 12));
        heroText.AddChild(UiKit.VGap(10));
        heroText.AddChild(UiTheme.Heading("Một đội hình.\nNhiều lời giải.", 26, UiColors.Text, 800));
        heroText.AddChild(UiTheme.Label("Nhưng chỉ một đội hình rẻ nhất.", 14, UiColors.A(UiColors.Text, 0.78f), 500));

        var heroBottom = UiTheme.Margin(22, 18, 22, 18);
        heroWrap.AddChild(heroBottom);
        heroBottom.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomWide);
        heroBottom.MouseFilter = Control.MouseFilterEnum.Ignore;
        var bottomRow = UiKit.HBox(10);
        heroBottom.AddChild(bottomRow);
        bottomRow.AddChild(UiKit.Pill("Mỗi cây đều có giá", UiColors.Text, new Color(0.03f, 0.11f, 0.09f, 0.72f), 13));
        bottomRow.AddChild(UiTheme.Spacer(0, 0, expandH: true));
        bottomRow.AddChild(UiKit.Pill("Thắng trong ngân sách = Kỷ lục", UiColors.Ink, UiColors.A(UiColors.Accent, 0.94f), 13));

        BuildRulesOverlay();
    }

    private PanelContainer MakeStatCard(string caption, string value, string note, ArtIcon icon, Color accent)
    {
        var panel = new PanelContainer();
        panel.AddThemeStyleboxOverride("panel", UiTheme.PanelStyle(UiColors.A(UiColors.SurfaceHi, 0.68f), 18, UiColors.A(UiColors.Stroke, 0.55f), 1, 0, false));
        panel.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        panel.CustomMinimumSize = new Vector2(0, 92);

        var margin = UiTheme.Margin(16, 13, 16, 13);
        panel.AddChild(margin);
        var row = UiKit.HBox(12);
        margin.AddChild(row);

        var iconBox = new PanelContainer();
        iconBox.AddThemeStyleboxOverride("panel", UiTheme.PanelStyle(UiColors.A(accent, 0.14f), 12, null, 0, 0, false));
        iconBox.CustomMinimumSize = new Vector2(42, 42);
        iconBox.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        iconBox.AddChild(new ArtBadge { Icon = icon, Tint = accent, CustomMinimumSize = new Vector2(22, 22), ArtSizeFactor = 0.72f });
        row.AddChild(iconBox);

        var texts = UiKit.VBox(0);
        texts.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        texts.AddChild(UiTheme.Label(caption, 10, UiColors.Faint, 700));
        var valueLabel = UiTheme.Label(value, 24, accent, 800);
        valueLabel.AddThemeConstantOverride("line_spacing", -6);
        texts.AddChild(valueLabel);
        texts.AddChild(UiTheme.Label(note, 11, UiColors.Muted, 400));
        row.AddChild(texts);

        return panel;
    }

    private void BuildRulesOverlay()
    {
        var overlay = new ColorRect
        {
            Color = new Color(0.015f, 0.055f, 0.045f, 0.82f),
            MouseFilter = Control.MouseFilterEnum.Stop,
            Visible = false,
        };
        AddChild(overlay);
        overlay.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _rulesOverlay = overlay;

        var center = new CenterContainer();
        overlay.AddChild(center);
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var panel = new PanelContainer();
        panel.AddThemeStyleboxOverride("panel", UiTheme.PanelStyle(UiColors.Surface, 26, UiColors.Stroke, 1, 0, true));
        panel.CustomMinimumSize = new Vector2(760, 0);
        center.AddChild(panel);

        var margin = UiTheme.Margin(30, 26, 30, 26);
        panel.AddChild(margin);
        var box = UiKit.VBox(14);
        margin.AddChild(box);

        var top = UiKit.HBox(12);
        box.AddChild(top);
        var titles = UiKit.VBox(2);
        titles.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        titles.AddChild(UiKit.SectionLabel("LUẬT CHƠI", UiColors.Gold));
        titles.AddChild(UiTheme.Heading("Cách chơi Budget Defense", 28, UiColors.Text, 800));
        top.AddChild(titles);
        var close = UiTheme.GhostButton("Đóng", 14, 40);
        close.SizeFlagsVertical = Control.SizeFlags.ShrinkBegin;
        close.Pressed += CloseRules;
        top.AddChild(close);

        box.AddChild(UiKit.Divider());

        var rules = new[]
        {
            ("1", "Chuẩn bị", "Chọn cây trong thanh công cụ, nhấp ô trống để đặt. Nhấp cây đã đặt để chọn rồi nhấp ô trống khác để di chuyển; nhấp chuột phải hoặc phím Delete để xóa. Tiền chuẩn bị không giới hạn, nhưng chi phí đội hình phải nằm trong ngân sách màn chơi."),
            ("2", "Giao chiến", "Khi bắt đầu, đội hình bị khóa và trận đấu tự vận hành theo từng bước cố định. Bạn có thể tạm dừng và đổi tốc độ, nhưng không thể can thiệp vào trận đấu."),
            ("3", "Thắng hợp lệ", "Bạn thắng khi toàn bộ zombie và Imp do Khổng Lồ ném ra đều bị tiêu diệt, không con nào vào được nhà, và tổng chi phí không vượt ngân sách. Chỉ khi đó kỷ lục Chi phí Tốt nhất mới được cập nhật."),
            ("4", "Thắng nhưng vượt ngân sách", "Nếu tiêu diệt hết zombie nhưng chi phí vượt ngân sách, trận đấu vẫn thắng về mặt chiến đấu nhưng không được tính là vượt màn và không bao giờ cập nhật kỷ lục. Bật “Chế độ thử nghiệm” trong phòng chuẩn bị nếu muốn tự kiểm chứng."),
            ("5", "Xem lại trận đấu", "Mỗi trận đấu được ghi lại thành nhật ký sự kiện tất định. Bạn có thể xem lại, tua đến bất kỳ mốc thời gian nào, lùi lại, đổi tốc độ hoặc chơi lại từ đầu — kết quả luôn giống hệt trận gốc."),
        };

        foreach (var (num, title, body) in rules)
        {
            var row = UiKit.HBox(14);
            var numPill = new PanelContainer();
            numPill.AddThemeStyleboxOverride("panel", UiKit.PillStyle(UiKit.GoldBg));
            numPill.CustomMinimumSize = new Vector2(34, 34);
            numPill.SizeFlagsVertical = Control.SizeFlags.ShrinkBegin;
            var numLabel = UiTheme.Label(num, 15, UiColors.Gold, 800);
            numLabel.HorizontalAlignment = HorizontalAlignment.Center;
            numPill.AddChild(numLabel);
            row.AddChild(numPill);

            var text = UiKit.VBox(2);
            text.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            text.AddChild(UiTheme.Label(title, 16, UiColors.Text, 700));
            text.AddChild(UiTheme.Label(body, 14, UiColors.Muted, 400, wrap: true));
            row.AddChild(text);
            box.AddChild(row);
        }

        box.AddChild(UiKit.Divider());
        var footer = UiKit.HBox(12);
        footer.AddChild(UiTheme.Label("Mẹo: ghi chú kỷ lục chỉ tính các trận thắng hợp lệ.", 13, UiColors.Faint));
        footer.AddChild(UiTheme.Spacer(0, 0, expandH: true));
        var ok = UiTheme.PrimaryButton("Đã hiểu", 15, 44);
        ok.Pressed += CloseRules;
        footer.AddChild(ok);
        box.AddChild(footer);
    }

    private void OpenRules()
    {
        if (_rulesOverlay is not null) _rulesOverlay.Visible = true;
    }

    private void CloseRules()
    {
        if (_rulesOverlay is not null) _rulesOverlay.Visible = false;
    }

    // QA hooks
    public void QaOpenRules() => OpenRules();
    public void QaCloseRules() => CloseRules();
    public bool RulesVisible => _rulesOverlay?.Visible ?? false;

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is InputEventKey { Pressed: true, Keycode: Key.Escape } && _rulesOverlay is { Visible: true })
        {
            CloseRules();
            GetViewport().SetInputAsHandled();
        }
    }
}
