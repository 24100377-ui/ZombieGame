using System;
using System.Collections.Generic;
using System.Linq;
using BudgetDefense.App;
using BudgetDefense.Core.Data;
using BudgetDefense.Core.Models;
using BudgetDefense.Core.Save;
using Godot;

namespace BudgetDefense.UI;

/// <summary>A selectable plant palette card. Handles its own hover/selected styling.</summary>
public partial class PlantCard : PanelContainer
{
    private readonly Label _nameLabel;
    private readonly Label _costLabel;
    private bool _hovered;
    private bool _selected;
    private readonly StyleBoxFlat _normalStyle;
    private readonly StyleBoxFlat _hoverStyle;
    private readonly StyleBoxFlat _selectedStyle;

    public PlantCard(PlantDefinition def, int timeIndex)
    {
        Kind = def.Kind;
        MouseFilter = MouseFilterEnum.Stop;
        MouseDefaultCursorShape = CursorShape.PointingHand;
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        CustomMinimumSize = new Vector2(0, 98);
        TooltipText = $"{def.Name} — {def.Cost} vàng\n{def.Ability}";

        _normalStyle = UiTheme.PanelStyle(UiColors.A(UiColors.SurfaceHi, 0.55f), 16, UiColors.A(UiColors.Stroke, 0.7f), 1, 0, false);
        _hoverStyle = UiTheme.PanelStyle(UiColors.A(new Color("#21594A"), 0.92f), 16, UiColors.A(UiColors.Accent, 0.65f), 1, 0, false);
        _selectedStyle = UiTheme.PanelStyle(new Color("#1E5643"), 16, UiColors.Accent, 2, 0, false);
        AddThemeStyleboxOverride("panel", _normalStyle);

        var margin = UiTheme.Margin(6, 8, 6, 8);
        AddChild(margin);
        var box = UiKit.VBox(3);
        margin.AddChild(box);

        var icon = new ArtBadge
        {
            PlantKind = def.Kind,
            CustomMinimumSize = new Vector2(44, 44),
            SizeFlagsHorizontal = SizeFlags.ShrinkCenter,
            ArtSizeFactor = 0.88f,
            TimeOffset = timeIndex * 0.9f + 0.4f,
        };
        box.AddChild(icon);

        _nameLabel = UiTheme.Label(def.Name, 12, UiColors.Text, 600);
        _nameLabel.HorizontalAlignment = HorizontalAlignment.Center;
        _nameLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        box.AddChild(_nameLabel);

        var costRow = UiKit.HBox(4);
        costRow.Alignment = BoxContainer.AlignmentMode.Center;
        costRow.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        costRow.AddChild(new ArtBadge { Icon = ArtIcon.Coin, Tint = UiColors.Gold, CustomMinimumSize = new Vector2(15, 15), ArtSizeFactor = 0.92f });
        _costLabel = UiTheme.Label(def.Cost.ToString(), 13, UiColors.Gold, 700);
        costRow.AddChild(_costLabel);
        box.AddChild(costRow);

        MouseEntered += () => { _hovered = true; ApplyStyle(); };
        MouseExited += () => { _hovered = false; ApplyStyle(); };
        GuiInput += OnGuiInput;
        ApplyStyle();
    }

    public PlantKind Kind { get; }

    public void SetSelected(bool selected)
    {
        _selected = selected;
        ApplyStyle();
    }

    private void OnGuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
        {
            Clicked?.Invoke(Kind);
            AcceptEvent();
        }
    }

    public event Action<PlantKind>? Clicked;

    private void ApplyStyle()
    {
        AddThemeStyleboxOverride("panel", _selected ? _selectedStyle : _hovered ? _hoverStyle : _normalStyle);
        _nameLabel.AddThemeColorOverride("font_color", _selected ? UiColors.Accent : UiColors.Text);
        _costLabel.AddThemeColorOverride("font_color", _selected ? UiColors.Gold : UiColors.Gold);
    }
}

public partial class PreparationScreen : AppScreen
{
    private LevelDefinition _level = null!;
    private List<FormationEntry> _formation = new();
    private PlantKind? _brush;
    private Vector2I? _selectedCell;

    private BoardView _board = null!;
    private readonly Dictionary<PlantKind, PlantCard> _cards = new();
    private VBoxContainer _detailBody = null!;
    private VBoxContainer _missionBody = null!;
    private VBoxContainer _bestBody = null!;
    private VBoxContainer _historyBody = null!;

    private Label _costLabel = null!;
    private Label _budgetTailLabel = null!;
    private Label _budgetStateLabel = null!;
    private PanelContainer _budgetStatePill = null!;
    private ProgressBar _budgetBar = null!;
    private Label _paletteHint = null!;
    private Label _startHint = null!;
    private Button _startButton = null!;
    private Button _clearButton = null!;
    private CheckBox _testCheck = null!;

    // Read-only accessors for the QA harness.
    public BoardView Board => _board;
    public Button StartButton => _startButton;
    public bool TestModeChecked => _testCheck.ButtonPressed;
    public IReadOnlyList<FormationEntry> CurrentFormation => _formation;

    protected override void Build()
    {
        _level = App.Session.Db.GetLevel(App.PendingPreparationLevelId ?? App.Session.Db.Levels[0].Id);
        _formation = App.Session.GetDraft(_level.Id);
        _brush = null;
        _selectedCell = null;

        var outer = UiTheme.Margin(32, 18, 32, 20);
        AddChild(outer);
        outer.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var root = UiKit.VBox(12);
        outer.AddChild(root);

        BuildHeader(root);

        var main = UiKit.HBox(16);
        main.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        root.AddChild(main);

        // -----------------------------------------------------------------
        // Left column: board + palette + action bar
        // -----------------------------------------------------------------
        var left = UiKit.VBox(10);
        left.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        left.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        main.AddChild(left);

        var boardPanel = new PanelContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(600, 360),
        };
        boardPanel.AddThemeStyleboxOverride("panel", UiTheme.PanelStyle(new Color("#0D2A22"), 24, UiColors.A(UiColors.Stroke, 0.6f), 1, 0, true));
        left.AddChild(boardPanel);

        _board = new BoardView();
        _board.SetupPreparation(App.Session.Db, _level, _formation, _brush, _selectedCell);
        _board.CellLeftClicked += OnCellLeftClicked;
        _board.CellRightClicked += OnCellRightClicked;
        boardPanel.AddChild(_board);

        BuildPalette(left);
        BuildActionBar(left);

        // -----------------------------------------------------------------
        // Right column: scrollable briefing / details / records / history
        // -----------------------------------------------------------------
        var scroll = new ScrollContainer
        {
            CustomMinimumSize = new Vector2(392, 0),
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.Auto,
            FollowFocus = false,
        };
        main.AddChild(scroll);

        var side = UiKit.VBox(10);
        side.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        scroll.AddChild(side);

        // Mission card
        _missionBody = UiKit.VBox(10);
        side.AddChild(UiKit.Card(_missionBody, UiColors.Surface, 16, 20, false, UiColors.A(UiColors.Stroke, 0.55f)));
        // Plant detail card
        _detailBody = UiKit.VBox(8);
        side.AddChild(UiKit.Card(_detailBody, UiColors.Surface, 16, 20, false, UiColors.A(UiColors.Stroke, 0.55f)));
        // Best record card
        _bestBody = UiKit.VBox(8);
        side.AddChild(UiKit.Card(_bestBody, UiColors.Surface, 16, 20, false, UiColors.A(UiColors.Stroke, 0.55f)));
        // History card
        _historyBody = UiKit.VBox(8);
        side.AddChild(UiKit.Card(_historyBody, UiColors.Surface, 16, 20, false, UiColors.A(UiColors.Stroke, 0.55f)));

        BuildStaticSideCards();
        RefreshAll();
    }

    private void BuildHeader(VBoxContainer root)
    {
        var header = UiKit.HBox(14);
        root.AddChild(header);

        var back = UiTheme.GhostButton("Chọn màn", 15, 44);
        back.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        back.Pressed += () => App.ShowLevelSelect();
        header.AddChild(back);

        var titles = UiKit.VBox(0);
        titles.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        titles.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        titles.AddChild(UiTheme.Label($"PHÒNG CHUẨN BỊ  •  MÀN {_level.Order:00}/{App.Session.Db.Levels.Count:00}", 11, UiColors.Faint, 700));
        var titleRow = UiKit.HBox(10);
        titleRow.AddChild(UiTheme.Heading(_level.Name, 27, UiColors.Text, 800));
        titleRow.AddChild(UiKit.Pill(_level.Subtitle, UiColors.Muted, UiKit.NeutralBg, 12, 11, 4));
        titles.AddChild(titleRow);
        header.AddChild(titles);

        var budgetPill = UiKit.Pill($"Ngân sách {UiTheme.Money(_level.Budget)} vàng", UiColors.Gold, UiKit.GoldBg, 14);
        header.AddChild(budgetPill);
        var record = App.Session.GetRecord(_level.Id);
        if (record?.BestCost is { } best)
        {
            header.AddChild(UiKit.Pill($"Kỷ lục {UiTheme.Money(best)}", UiColors.Accent, UiKit.PositiveBg, 14));
        }
    }

    private void BuildPalette(VBoxContainer left)
    {
        var palettePanel = new PanelContainer();
        palettePanel.AddThemeStyleboxOverride("panel", UiTheme.PanelStyle(UiColors.Surface, 20, UiColors.A(UiColors.Stroke, 0.5f), 1, 0, false));
        left.AddChild(palettePanel);

        var margin = UiTheme.Margin(14, 10, 14, 12);
        palettePanel.AddChild(margin);
        var box = UiKit.VBox(8);
        margin.AddChild(box);

        var top = UiKit.HBox(10);
        box.AddChild(top);
        top.AddChild(UiKit.SectionLabel("CHỌN CÂY ĐỂ ĐẶT", UiColors.Muted));
        top.AddChild(UiTheme.Spacer(0, 0, expandH: true));
        _paletteHint = UiTheme.Label("Chọn một loại cây để bắt đầu xếp đội hình.", 12, UiColors.Faint, 500);
        _paletteHint.HorizontalAlignment = HorizontalAlignment.Right;
        top.AddChild(_paletteHint);

        var row = UiKit.HBox(8);
        row.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        box.AddChild(row);

        int index = 0;
        foreach (PlantKind kind in Enum.GetValues<PlantKind>())
        {
            var def = App.Session.Db.GetPlant(kind);
            var card = new PlantCard(def, index++);
            card.Clicked += OnPaletteClicked;
            _cards[kind] = card;
            row.AddChild(card);
        }
    }

    private void BuildActionBar(VBoxContainer left)
    {
        var actionPanel = new PanelContainer();
        actionPanel.AddThemeStyleboxOverride("panel", UiTheme.PanelStyle(UiColors.Surface, 20, UiColors.A(UiColors.Stroke, 0.5f), 1, 0, false));
        left.AddChild(actionPanel);

        var margin = UiTheme.Margin(18, 12, 16, 12);
        actionPanel.AddChild(margin);
        var vbox = UiKit.VBox(5);
        margin.AddChild(vbox);

        var row = UiKit.HBox(12);
        vbox.AddChild(row);

        // Budget cluster
        var budgetBox = UiKit.VBox(4);
        budgetBox.CustomMinimumSize = new Vector2(290, 0);
        row.AddChild(budgetBox);

        var budgetTop = UiKit.HBox(8);
        budgetBox.AddChild(budgetTop);
        _costLabel = UiTheme.Label("0", 24, UiColors.Accent, 800);
        budgetTop.AddChild(_costLabel);
        _budgetTailLabel = UiTheme.Label($"/ {UiTheme.Money(_level.Budget)} vàng", 13, UiColors.Muted, 500);
        _budgetTailLabel.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        budgetTop.AddChild(_budgetTailLabel);
        budgetTop.AddChild(UiTheme.Spacer(0, 0, expandH: true));
        _budgetStateLabel = UiTheme.Label("", 12, UiColors.Accent, 700);
        _budgetStatePill = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        _budgetStatePill.AddChild(_budgetStateLabel);
        _budgetStatePill.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        budgetTop.AddChild(_budgetStatePill);

        _budgetBar = UiKit.Bar(UiColors.Accent, 9, 0);
        budgetBox.AddChild(_budgetBar);

        row.AddChild(UiTheme.Spacer(0, 0, expandH: true));

        // Test mode checkbox
        _testCheck = new CheckBox
        {
            Text = "Chế độ thử nghiệm",
            ButtonPressed = App.Session.TestMode,
            TooltipText = "Cho phép bắt đầu trận đấu dù đội hình vượt ngân sách. Thắng kiểu này không được tính là vượt màn và không cập nhật kỷ lục.",
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            FocusMode = Control.FocusModeEnum.None,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
        };
        _testCheck.AddThemeColorOverride("font_color", UiColors.Muted);
        _testCheck.AddThemeColorOverride("font_hover_color", UiColors.Text);
        _testCheck.AddThemeColorOverride("font_pressed_color", UiColors.Gold);
        _testCheck.AddThemeColorOverride("font_hover_pressed_color", UiColors.Gold);
        _testCheck.AddThemeFontOverride("font", UiTheme.FontMedium);
        _testCheck.AddThemeFontSizeOverride("font_size", 13);
        _testCheck.Toggled += OnTestModeToggled;
        row.AddChild(_testCheck);

        _clearButton = UiTheme.SecondaryButton("Xóa hết", 14, 46);
        _clearButton.TooltipText = "Xóa toàn bộ đội hình đang xếp";
        _clearButton.Pressed += OnClearPressed;
        row.AddChild(_clearButton);

        _startButton = UiTheme.PrimaryButton("Bắt đầu trận đấu", 16, 48);
        _startButton.CustomMinimumSize = new Vector2(196, 48);
        _startButton.Pressed += OnStartPressed;
        row.AddChild(_startButton);

        _startHint = UiTheme.Label("", 12, UiColors.Muted, 500);
        vbox.AddChild(_startHint);
    }

    private void BuildStaticSideCards()
    {
        // ---------------- Mission briefing ----------------
        var mission = _missionBody;
        var mTop = UiKit.HBox(8);
        mission.AddChild(mTop);
        mTop.AddChild(UiKit.SectionLabel("NHIỆM VỤ", UiColors.Gold));
        mTop.AddChild(UiTheme.Spacer(0, 0, expandH: true));
        mTop.AddChild(UiKit.Pill($"Ngân sách {UiTheme.Money(_level.Budget)}", UiColors.Gold, UiKit.GoldBg, 11, 10, 4));

        var counts = new Dictionary<ZombieKind, int>();
        foreach (var spawn in _level.Zombies)
        {
            counts[spawn.Kind] = counts.GetValueOrDefault(spawn.Kind) + 1;
        }

        var roster = UiKit.VBox(8);
        mission.AddChild(roster);
        foreach (ZombieKind kind in Enum.GetValues<ZombieKind>())
        {
            if (kind == ZombieKind.Imp) continue;
            if (!counts.TryGetValue(kind, out int count)) continue;
            var def = App.Session.Db.GetZombie(kind);
            roster.AddChild(BuildZombieBriefRow(def, $"×{count}", def.Description));
            if (kind == ZombieKind.Giant)
            {
                var imp = App.Session.Db.GetZombie(ZombieKind.Imp);
                roster.AddChild(BuildZombieBriefRow(imp, "khi ném", "Do Khổng Lồ ném ra. Phải bị tiêu diệt thì trận đấu mới thắng."));
            }
        }

        // Hint panel
        var hintPanel = new PanelContainer();
        hintPanel.AddThemeStyleboxOverride("panel", UiTheme.PanelStyle(UiKit.GoldBg, 14, UiColors.A(UiColors.Gold, 0.28f), 1, 0, false));
        var hintMargin = UiTheme.Margin(12, 10, 12, 10);
        hintPanel.AddChild(hintMargin);
        var hintBox = UiKit.VBox(3);
        hintMargin.AddChild(hintBox);
        hintBox.AddChild(UiTheme.Label("GỢI Ý CHIẾN THUẬT", 10, UiColors.Gold, 700));
        var hintText = UiTheme.Label(_level.Hint, 13, new Color("#FFE6B0"), 400, wrap: true);
        hintText.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        hintBox.AddChild(hintText);
        mission.AddChild(hintPanel);

        var note = UiTheme.Label("Rê chuột lên từng zombie để xem toàn bộ kỹ năng.", 11, UiColors.Faint, 400, wrap: true);
        mission.AddChild(note);
    }

    private Control BuildZombieBriefRow(ZombieDefinition def, string countText, string description)
    {
        var row = UiKit.HBox(10);
        var badgeBox = new PanelContainer
        {
            CustomMinimumSize = new Vector2(46, 48),
            SizeFlagsVertical = Control.SizeFlags.ShrinkBegin,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        badgeBox.AddThemeStyleboxOverride("panel", UiTheme.PanelStyle(UiKit.NeutralBg, 12, null, 0, 0, false));
        badgeBox.AddChild(new ArtBadge
        {
            ZombieKind = def.Kind,
            CustomMinimumSize = new Vector2(42, 44),
            ArtSizeFactor = 0.92f,
            TooltipText = $"{def.Name}\n{def.Ability}",
            MouseFilter = Control.MouseFilterEnum.Pass,
        });
        row.AddChild(badgeBox);

        var text = UiKit.VBox(1);
        text.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        var title = UiKit.HBox(6);
        title.AddChild(UiTheme.Label(def.Name, 14, UiColors.Text, 700));
        title.AddChild(UiKit.Pill(countText, UiColors.Text, UiKit.NeutralBg, 10, 7, 2));
        title.AddChild(UiTheme.Spacer(0, 0, expandH: true));
        title.AddChild(UiTheme.Label($"HP {def.MaxHp:0}", 11, UiColors.Muted, 600));
        text.AddChild(title);

        string statsLine = def.Kind switch
        {
            ZombieKind.Giant => $"{def.Role}  •  tốc độ {def.MoveSpeed:0.00} ô/giây  •  ném Imp",
            ZombieKind.Jumper => $"{def.Role}  •  tốc độ {def.MoveSpeed:0.00} ô/giây  •  nhảy 1 lần",
            ZombieKind.Shoveler => $"{def.Role}  •  tốc độ {def.MoveSpeed:0.00} ô/giây  •  hất cây {def.Shovel?.MaxUses ?? 2} lần",
            ZombieKind.Imp => $"{def.Role}  •  tốc độ {def.MoveSpeed:0.00} ô/giây  •  đột kích nhanh",
            _ => $"{def.Role}  •  tốc độ {def.MoveSpeed:0.00} ô/giây",
        };
        text.AddChild(UiTheme.Label(statsLine, 11, UiColors.Faint, 500));
        var desc = UiTheme.Label(description, 12, UiColors.Muted, 400, wrap: true);
        desc.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        text.AddChild(desc);
        row.AddChild(text);
        return row;
    }

    // ---------------------------------------------------------------------
    // Interactions
    // ---------------------------------------------------------------------

    private void OnPaletteClicked(PlantKind kind)
    {
        if (_brush == kind)
        {
            _brush = null;
        }
        else
        {
            _brush = kind;
            _selectedCell = null;
        }

        RefreshAll();
    }

    private FormationEntry? OccupantAt(int row, int col)
    {
        return _formation.FirstOrDefault(e => e.Row == row && e.Col == col);
    }

    private void OnCellLeftClicked(int row, int col)
    {
        var occupant = OccupantAt(row, col);
        var cell = new Vector2I(row, col);

        if (_brush is { } brush)
        {
            if (occupant is null)
            {
                _formation.Add(new FormationEntry(brush, row, col));
                _selectedCell = null;
            }
            else
            {
                _brush = null;
                _selectedCell = cell;
            }

            CommitDraftAndRefresh();
            return;
        }

        if (occupant is not null)
        {
            _selectedCell = _selectedCell == cell ? null : cell;
            CommitDraftAndRefresh();
            return;
        }

        if (_selectedCell is { } from)
        {
            var moving = OccupantAt(from.X, from.Y);
            if (moving is not null)
            {
                moving.Row = row;
                moving.Col = col;
                _selectedCell = cell;
                CommitDraftAndRefresh();
            }
        }
    }

    private void OnCellRightClicked(int row, int col)
    {
        var occupant = OccupantAt(row, col);
        if (occupant is not null)
        {
            _formation.Remove(occupant);
            if (_selectedCell is { } sel && sel.X == row && sel.Y == col)
            {
                _selectedCell = null;
            }
        }
        else
        {
            _brush = null;
            _selectedCell = null;
        }

        CommitDraftAndRefresh();
    }

    private void OnTestModeToggled(bool pressed)
    {
        App.Session.TestMode = pressed;
        RefreshBudgetUi();
    }

    private void OnClearPressed()
    {
        _formation.Clear();
        _brush = null;
        _selectedCell = null;
        CommitDraftAndRefresh();
    }

    private void OnUseBestPressed()
    {
        var best = App.Session.GetBestFormation(_level.Id);
        if (best.Count == 0) return;
        _formation = best;
        _brush = null;
        _selectedCell = null;
        CommitDraftAndRefresh();
    }

    private void OnStartPressed()
    {
        int cost = FormationRules.TotalCost(_formation, App.Session.Db);
        if (cost > _level.Budget && !App.Session.TestMode)
        {
            RefreshBudgetUi();
            return;
        }

        App.Session.SetDraft(_level.Id, _formation);
        App.ShowBattle(_level.Id, _formation, allowOverBudget: cost > _level.Budget);
    }

    private void CommitDraftAndRefresh()
    {
        App.Session.SetDraft(_level.Id, _formation);
        RefreshAll();
    }

    // ---------------------------------------------------------------------
    // Refresh
    // ---------------------------------------------------------------------

    private void RefreshAll()
    {
        _formation = FormationRules.Normalize(_formation);
        if (_selectedCell is { } sel && OccupantAt(sel.X, sel.Y) is null)
        {
            _selectedCell = null;
        }

        _board.SetPreparationState(_formation, _brush, _selectedCell);

        foreach (var pair in _cards)
        {
            pair.Value.SetSelected(_brush == pair.Key);
        }

        if (_brush is { } brush)
        {
            _paletteHint.Text = $"Đang cầm {App.Session.Db.GetPlant(brush).Name} — nhấp ô trống để đặt, nhấp cây đã có để chọn.";
            _paletteHint.AddThemeColorOverride("font_color", UiColors.Accent);
        }
        else if (_selectedCell is { } cell && OccupantAt(cell.X, cell.Y) is { } selected)
        {
            _paletteHint.Text = $"Đã chọn {App.Session.Db.GetPlant(selected.Kind).Name} tại hàng {cell.X + 1}, cột {cell.Y + 1} — nhấp ô trống để di chuyển, chuột phải để xóa.";
            _paletteHint.AddThemeColorOverride("font_color", UiColors.Gold);
        }
        else
        {
            _paletteHint.Text = "Chọn một loại cây để bắt đầu xếp đội hình.";
            _paletteHint.AddThemeColorOverride("font_color", UiColors.Faint);
        }

        RefreshBudgetUi();
        RefreshDetailCard();
        RefreshBestCard();
        RefreshHistoryCard();
    }

    private void RefreshBudgetUi()
    {
        int cost = FormationRules.TotalCost(_formation, App.Session.Db);
        int budget = _level.Budget;
        bool over = cost > budget;
        bool test = App.Session.TestMode;

        _costLabel.Text = UiTheme.Money(cost);
        _costLabel.AddThemeColorOverride("font_color", over ? UiColors.Danger : cost == budget ? UiColors.Gold : UiColors.Accent);
        _budgetTailLabel.Text = $"/ {UiTheme.Money(budget)} vàng";

        Color stateFg;
        Color stateBg;
        string stateText;
        if (over)
        {
            stateFg = UiColors.Danger;
            stateBg = UiKit.DangerBg;
            stateText = $"Vượt {UiTheme.Money(cost - budget)}";
            _budgetStateLabel.AddThemeColorOverride("font_color", stateFg);
            _budgetStatePill.AddThemeStyleboxOverride("panel", UiKit.PillStyle(stateBg));
        }
        else if (cost == budget)
        {
            stateFg = UiColors.Gold;
            stateBg = UiKit.GoldBg;
            stateText = "Vừa đủ ngân sách";
            _budgetStateLabel.AddThemeColorOverride("font_color", stateFg);
            _budgetStatePill.AddThemeStyleboxOverride("panel", UiKit.PillStyle(stateBg));
        }
        else
        {
            stateFg = UiColors.Accent;
            stateBg = UiKit.PositiveBg;
            stateText = cost == 0 ? "Chưa dùng đồng nào" : $"Còn dư {UiTheme.Money(budget - cost)}";
            _budgetStateLabel.AddThemeColorOverride("font_color", stateFg);
            _budgetStatePill.AddThemeStyleboxOverride("panel", UiKit.PillStyle(stateBg));
        }

        _budgetStateLabel.Text = stateText;

        float frac = budget <= 0 ? 0f : Mathf.Clamp(cost / (float)budget, 0f, 1f);
        _budgetBar.Value = frac * 100f;
        var fill = new StyleBoxFlat
        {
            BgColor = over ? UiColors.Danger : cost == budget ? UiColors.Gold : UiColors.Accent,
            CornerRadiusTopLeft = 8,
            CornerRadiusTopRight = 8,
            CornerRadiusBottomLeft = 8,
            CornerRadiusBottomRight = 8,
        };
        _budgetBar.AddThemeStyleboxOverride("fill", fill);

        _testCheck.ButtonPressed = test;
        _startButton.Disabled = over && !test;
        _clearButton.Disabled = _formation.Count == 0;

        if (_formation.Count == 0)
        {
            _startButton.Text = "Bắt đầu trận đấu";
            _startHint.Text = "Chưa có cây nào — zombie sẽ đi thẳng vào nhà. Hãy đặt ít nhất một cây.";
            _startHint.AddThemeColorOverride("font_color", UiColors.Muted);
        }
        else if (over && !test)
        {
            _startButton.Text = "Bắt đầu trận đấu";
            _startHint.Text = $"Đội hình vượt ngân sách {UiTheme.Money(cost - budget)} vàng. Hãy bớt cây hoặc bật “Chế độ thử nghiệm” để vẫn bắt đầu.";
            _startHint.AddThemeColorOverride("font_color", UiColors.Danger);
        }
        else if (over && test)
        {
            _startButton.Text = "Bắt đầu (thử nghiệm)";
            _startHint.Text = $"Chế độ thử nghiệm đang bật: vượt {UiTheme.Money(cost - budget)} vàng. Trận thắng sẽ không được tính là vượt màn và không cập nhật kỷ lục.";
            _startHint.AddThemeColorOverride("font_color", UiColors.Gold);
        }
        else
        {
            _startButton.Text = "Bắt đầu trận đấu";
            _startHint.Text = cost == budget
                ? $"Đội hình {_formation.Count} cây dùng đúng toàn bộ ngân sách. Bấm bắt đầu khi bạn đã sẵn sàng."
                : $"Đội hình {_formation.Count} cây còn dư {UiTheme.Money(budget - cost)} vàng. Bấm bắt đầu khi bạn đã sẵn sàng.";
            _startHint.AddThemeColorOverride("font_color", UiColors.Muted);
        }
    }

    private void RefreshDetailCard()
    {
        UiTheme.ClearChildren(_detailBody);
        _detailBody.AddChild(UiKit.SectionLabel("CHI TIẾT CÂY", UiColors.Muted));

        PlantKind? kind = _brush;
        string context = "Sẵn sàng đặt";
        if (kind is null && _selectedCell is { } cell && OccupantAt(cell.X, cell.Y) is { } selected)
        {
            kind = selected.Kind;
            context = $"Đang chọn tại hàng {cell.X + 1}, cột {cell.Y + 1}";
        }

        if (kind is null)
        {
            var emptyBox = UiKit.VBox(6);
            emptyBox.AddChild(UiTheme.Label("Chưa chọn cây nào", 15, UiColors.Text, 700));
            emptyBox.AddChild(UiTheme.Label("Chọn một thẻ cây bên dưới để xem vai trò, chi phí và vùng kích hoạt. Khi cây được chọn, vùng ảnh hưởng của nó sẽ hiện trên bàn cờ.", 13, UiColors.Muted, 400, wrap: true));
            _detailBody.AddChild(emptyBox);
            return;
        }

        var def = App.Session.Db.GetPlant(kind.Value);
        var top = UiKit.HBox(12);
        _detailBody.AddChild(top);

        var iconBox = new PanelContainer { CustomMinimumSize = new Vector2(62, 62), SizeFlagsVertical = Control.SizeFlags.ShrinkBegin };
        iconBox.AddThemeStyleboxOverride("panel", UiTheme.PanelStyle(UiKit.PositiveBg, 15, null, 0, 0, false));
        iconBox.AddChild(new ArtBadge { PlantKind = def.Kind, CustomMinimumSize = new Vector2(56, 56), ArtSizeFactor = 0.9f, TimeOffset = 0.8f });
        top.AddChild(iconBox);

        var head = UiKit.VBox(2);
        head.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        head.AddChild(UiTheme.Heading(def.Name, 20, UiColors.Text, 800));
        var roleRow = UiKit.HBox(6);
        roleRow.AddChild(UiKit.Pill(def.Role, UiColors.Mint, UiKit.MintBg, 11, 9, 3));
        roleRow.AddChild(UiKit.Pill(context, UiColors.Muted, UiKit.NeutralBg, 11, 9, 3));
        head.AddChild(roleRow);
        var costRow = UiKit.HBox(6);
        costRow.AddChild(UiTheme.Label($"{def.Cost} vàng", 15, UiColors.Gold, 700));
        costRow.AddChild(UiTheme.Label($"•  HP {def.MaxHp:0}  •  {(def.BlocksZombies ? "Chặn zombie" : "Không chặn zombie")}", 12, UiColors.Muted, 500));
        head.AddChild(costRow);
        top.AddChild(head);

        var desc = UiTheme.Label(def.Description, 13, UiColors.Muted, 400, wrap: true);
        desc.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _detailBody.AddChild(desc);

        _detailBody.AddChild(UiKit.Divider(2, 2));
        _detailBody.AddChild(UiKit.SectionLabel("KHẢ NĂNG", UiColors.Accent));
        var ability = UiTheme.Label(def.Ability, 13, UiColors.Text, 400, wrap: true);
        ability.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        ability.AddThemeColorOverride("font_color", new Color("#D8E8DF"));
        _detailBody.AddChild(ability);
    }

    private void RefreshBestCard()
    {
        UiTheme.ClearChildren(_bestBody);
        var top = UiKit.HBox(8);
        _bestBody.AddChild(top);
        top.AddChild(UiKit.SectionLabel("KỶ LỤC TỐT NHẤT", UiColors.Accent));
        top.AddChild(UiTheme.Spacer(0, 0, expandH: true));

        var record = App.Session.GetRecord(_level.Id);
        if (record?.BestCost is not { } best)
        {
            _bestBody.AddChild(UiTheme.Label("Chưa có kỷ lục hợp lệ", 15, UiColors.Text, 700));
            _bestBody.AddChild(UiTheme.Label("Thắng trận với chi phí không vượt ngân sách để thiết lập kỷ lục đầu tiên. Thắng vượt ngân sách không được tính.", 13, UiColors.Muted, 400, wrap: true));
            return;
        }

        top.AddChild(UiKit.Pill(record.PlayCount == 1 ? "1 lượt chơi" : $"{record.PlayCount} lượt chơi", UiColors.Muted, UiKit.NeutralBg, 11, 9, 3));

        var valueRow = UiKit.HBox(8);
        _bestBody.AddChild(valueRow);
        valueRow.AddChild(UiTheme.Heading(UiTheme.Money(best), 30, UiColors.Accent, 800));
        var ofBudget = UiTheme.Label($"/ {UiTheme.Money(_level.Budget)} vàng", 14, UiColors.Muted, 500);
        ofBudget.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        valueRow.AddChild(ofBudget);
        valueRow.AddChild(UiTheme.Spacer(0, 0, expandH: true));
        valueRow.AddChild(UiKit.Pill($"Tiết kiệm {UiTheme.Money(Math.Max(0, _level.Budget - best))}", UiColors.Accent, UiKit.PositiveBg, 12));

        if (record.BestFormation.Count > 0)
        {
            var formationLabel = UiTheme.Label(UiKit.FormationSummary(record.BestFormation, App.Session.Db), 13, UiColors.Text, 500, wrap: true);
            formationLabel.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            _bestBody.AddChild(formationLabel);
        }

        var actions = UiKit.HBox(8);
        _bestBody.AddChild(actions);
        var useBest = UiTheme.SecondaryButton("Dùng đội hình tốt nhất", 13, 38);
        useBest.Pressed += OnUseBestPressed;
        actions.AddChild(useBest);
        actions.AddChild(UiTheme.Spacer(0, 0, expandH: true));
        var wins = UiTheme.Label($"{record.WinCount} thắng hợp lệ  •  {record.CombatWinCount} thắng chiến đấu", 11, UiColors.Faint, 500);
        wins.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        actions.AddChild(wins);
    }

    private void RefreshHistoryCard()
    {
        UiTheme.ClearChildren(_historyBody);
        var top = UiKit.HBox(8);
        _historyBody.AddChild(top);
        top.AddChild(UiKit.SectionLabel("LỊCH SỬ GẦN ĐÂY", UiColors.Muted));
        top.AddChild(UiTheme.Spacer(0, 0, expandH: true));

        var record = App.Session.GetRecord(_level.Id);
        if (record is null || record.History.Count == 0)
        {
            top.AddChild(UiKit.Pill("0 lượt", UiColors.Muted, UiKit.NeutralBg, 11, 9, 3));
            _historyBody.AddChild(UiTheme.Label("Chưa có lượt chơi nào cho màn này. Mỗi lần bắt đầu và kết thúc trận đấu sẽ được ghi vào lịch sử (tối đa 30 lượt gần nhất).", 13, UiColors.Muted, 400, wrap: true));
            return;
        }

        top.AddChild(UiKit.Pill($"{record.PlayCount} lượt", UiColors.Muted, UiKit.NeutralBg, 11, 9, 3));
        var summary = UiKit.HBox(6);
        _historyBody.AddChild(summary);
        summary.AddChild(UiKit.Pill($"{record.WinCount} hợp lệ", UiColors.Accent, UiKit.PositiveBg, 11, 9, 3));
        if (record.OverBudgetCount > 0) summary.AddChild(UiKit.Pill($"{record.OverBudgetCount} vượt ngân sách", UiColors.Gold, UiKit.GoldBg, 11, 9, 3));
        if (record.DefeatCount > 0) summary.AddChild(UiKit.Pill($"{record.DefeatCount} thất bại", UiColors.Danger, UiKit.DangerBg, 11, 9, 3));

        int shown = 0;
        foreach (var attempt in record.History.Take(5))
        {
            var row = UiKit.HBox(8);
            _historyBody.AddChild(row);

            var dot = new PanelContainer { CustomMinimumSize = new Vector2(9, 9), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
            dot.AddThemeStyleboxOverride("panel", UiKit.PillStyle(UiKit.OutcomeColor(attempt.Outcome)));
            row.AddChild(dot);

            var text = UiKit.VBox(0);
            text.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            text.AddChild(UiTheme.Label($"{UiKit.OutcomeLabel(attempt.Outcome)}  •  {UiTheme.Money(attempt.Cost)}/{UiTheme.Money(attempt.Budget)} vàng", 13, UiKit.OutcomeColor(attempt.Outcome), 600));
            text.AddChild(UiTheme.Label($"{UiKit.FormatTime(attempt.TotalTicks / 60.0)}  •  {attempt.PlantCount} cây  •  {UiKit.FormatDate(attempt.AtUtc)}", 11, UiColors.Faint, 400));
            row.AddChild(text);

            string delta = attempt.Outcome switch
            {
                AttemptOutcome.Victory => $"+{Math.Max(0, attempt.Budget - attempt.Cost)}",
                AttemptOutcome.OverBudget => $"-{Math.Max(0, attempt.Cost - attempt.Budget)}",
                _ => "—",
            };
            var deltaLabel = UiTheme.Label(delta, 12, UiKit.OutcomeColor(attempt.Outcome), 700);
            deltaLabel.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
            row.AddChild(deltaLabel);
            shown++;
        }

        if (record.History.Count > shown)
        {
            _historyBody.AddChild(UiTheme.Label($"… và {record.History.Count - shown} lượt cũ hơn trong lịch sử đã lưu.", 11, UiColors.Faint));
        }
    }

    // ---------------------------------------------------------------------
    // Keyboard shortcuts
    // ---------------------------------------------------------------------

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true, Echo: false } key) return;

        if (key.Keycode == Key.Delete || key.Keycode == Key.Backspace)
        {
            if (_selectedCell is { } cell && OccupantAt(cell.X, cell.Y) is { } occupant)
            {
                _formation.Remove(occupant);
                _selectedCell = null;
                CommitDraftAndRefresh();
                GetViewport().SetInputAsHandled();
            }
        }
        else if (key.Keycode == Key.Escape)
        {
            if (_brush is not null || _selectedCell is not null)
            {
                _brush = null;
                _selectedCell = null;
                RefreshAll();
                GetViewport().SetInputAsHandled();
            }
        }
    }

    // ---------------------------------------------------------------------
    // QA harness hooks
    // ---------------------------------------------------------------------

    /// <summary>Selects a palette brush (or clears it) exactly like clicking a plant card.</summary>
    public void QaSetBrush(PlantKind? kind)
    {
        _brush = kind;
        if (kind is not null)
        {
            _selectedCell = null;
        }

        RefreshAll();
    }

    /// <summary>Forces the hovered board cell so ghost art and range hints appear in screenshots.</summary>
    public void QaSetHover(Vector2I? cell)
    {
        _board.QaSetHover(cell);
    }

    /// <summary>Flips the internal test-mode flag and refreshes the budget/action bar.</summary>
    public void QaSetTestMode(bool enabled)
    {
        App.Session.TestMode = enabled;
        RefreshBudgetUi();
    }

    /// <summary>Invokes the same handler as pressing the Start Battle button.</summary>
    public void QaTryStart() => OnStartPressed();

    /// <summary>Selects a placed plant cell (or clears the selection).</summary>
    public void QaSelectCell(Vector2I? cell)
    {
        _selectedCell = cell;
        _brush = null;
        RefreshAll();
    }
}
