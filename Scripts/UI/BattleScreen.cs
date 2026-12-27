using System;
using System.Collections.Generic;
using System.Linq;
using BudgetDefense.App;
using BudgetDefense.Core.Models;
using BudgetDefense.Core.Replay;
using BudgetDefense.Core.Simulation;
using Godot;
using SimEngine = BudgetDefense.Core.Simulation.Simulation;

namespace BudgetDefense.UI;

/// <summary>
/// Battle screen used for both live combat and replay playback.
/// Live mode steps the deterministic simulation at 60 Hz with a speed multiplier; the formation is
/// locked and the player may only pause or change speed. Replay mode drives the same BoardView
/// through a ReplayPlayer so scrubbing, rewinding and restarting always reproduce the exact battle.
/// </summary>
public partial class BattleScreen : AppScreen
{
    private const int MaxFeedItems = 70;
    private const double EndDelaySeconds = 1.05;
    private static readonly double[] LiveSpeeds = { 0.5, 1.0, 2.0, 4.0 };
    private static readonly double[] ReplaySpeeds = { 0.25, 0.5, 1.0, 2.0, 4.0 };

    private LevelDefinition _level = null!;
    private bool _isReplay;
    private bool _allowOverBudget;
    private int _cost;
    private int _budget;

    // Live state
    private SimEngine? _liveSim;
    private bool _livePaused;
    private bool _liveFinished;
    private double _liveSpeed = 1.0;
    private double _accumulator;
    private double _endDelay;
    private bool _completed;

    // Replay state
    private ReplayPlayer? _player;
    private bool _replayPlaying;
    private double _replaySpeed = 1.0;
    private bool _sliderDragging;
    private bool _updatingSlider;

    // Shared
    private BoardView _board = null!;
    private int _feedIndex;
    private bool _hasFeedEntries;
    private int _feedTotal;

    // Header widgets
    private Button _backButton = null!;
    private PanelContainer _costPill = null!;
    private PanelContainer _statusPill = null!;

    // Live transport widgets
    private Button _playButton = null!;
    private readonly Dictionary<double, Button> _liveSpeedButtons = new();
    private Label _liveTimeLabel = null!;
    private Label _liveHintLabel = null!;
    private Control _liveBar = null!;

    // Replay transport widgets
    private Control _replayBar = null!;
    private HSlider _timelineSlider = null!;
    private Label _replayTimeLabel = null!;
    private Label _replayTotalLabel = null!;
    private Button _replayPlayButton = null!;
    private Button _restartButton = null!;
    private Button _stepBackButton = null!;
    private Button _stepForwardButton = null!;
    private Button _toEndButton = null!;
    private readonly Dictionary<double, Button> _replaySpeedButtons = new();

    // Sidebar widgets
    private Label _sideCostLabel = null!;
    private Label _sideBudgetLabel = null!;
    private ProgressBar _sideCostBar = null!;
    private Label _sideSaveLabel = null!;
    private PanelContainer _sideStatePill = null!;
    private Label _sideZombiesLabel = null!;
    private Label _sidePlantsLabel = null!;
    private Label _sideFormationLabel = null!;
    private Label _feedCountLabel = null!;
    private VBoxContainer _feedBox = null!;
    private Label? _feedPlaceholder;

    // Abandon confirmation overlay (live only)
    private ColorRect? _confirmOverlay;

    // Read-only accessors for the QA harness
    public bool IsReplayMode => _isReplay;
    public SimEngine? LiveSim => _liveSim;
    public ReplayPlayer? ReplayPlayer => _player;
    public BoardView Board => _board;
    public HSlider? TimelineSlider => _timelineSlider;
    public bool LivePaused => _livePaused;
    public bool ReplayPlaying => _replayPlaying;

    // ---------------------------------------------------------------------
    // Build
    // ---------------------------------------------------------------------

    protected override void Build()
    {
        _isReplay = App.PendingReplay is not null;

        if (_isReplay)
        {
            var replay = App.PendingReplay!;
            _level = App.Session.Db.GetLevel(replay.LevelId);
            _cost = replay.TotalCost;
            _budget = replay.Budget;
            _allowOverBudget = replay.AllowOverBudget;
            _player = new ReplayPlayer(App.Session.Db, replay);
        }
        else
        {
            _level = App.Session.Db.GetLevel(App.PendingBattleLevelId ?? App.Session.Db.Levels[0].Id);
            var formation = App.PendingBattleFormation ?? new List<FormationEntry>();
            _allowOverBudget = App.PendingBattleAllowOverBudget;
            _liveSim = new SimEngine(App.Session.Db, _level, formation, allowOverBudget: _allowOverBudget);
            _cost = (int)_liveSim.TotalCost;
            _budget = _liveSim.Budget;
        }

        var outer = UiTheme.Margin(24, 14, 24, 16);
        AddChild(outer);
        outer.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var root = UiKit.VBox(10);
        outer.AddChild(root);

        BuildHeader(root);

        var body = UiKit.HBox(14);
        body.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        root.AddChild(body);

        // Left: board + transport bar
        var left = UiKit.VBox(10);
        left.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        left.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        body.AddChild(left);

        var boardPanel = new PanelContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(640, 400),
        };
        boardPanel.AddThemeStyleboxOverride("panel", UiTheme.PanelStyle(new Color("#0D2A22"), 24, UiColors.A(UiColors.Stroke, 0.6f), 1, 0, true));
        left.AddChild(boardPanel);

        _board = new BoardView();
        _board.SetupBattle(App.Session.Db, _level);
        boardPanel.AddChild(_board);

        if (_isReplay)
        {
            BuildReplayBar(left);
        }
        else
        {
            BuildLiveBar(left);
        }

        // Right: info + live event feed
        BuildSidebar(body);

        // Initialize simulation presentation
        if (_isReplay)
        {
            var sim = _player!.Current;
            _board.ShowSimulation(sim);
            RebuildReplayFeed(sim);
            _feedIndex = sim.Events.Count;
            _replayPlaying = true;
            SyncReplayUi();
            UpdateReplayTransport();
            UpdateSidebarForSim(sim);
        }
        else
        {
            _board.ShowSimulation(_liveSim!);
            EnsureFeedPlaceholder();
            SyncLiveEventsToFeed();
            UpdateLiveInfo();
            ApplyLivePausedState();
            UpdateStatusPill();
        }
    }

    private void BuildHeader(VBoxContainer root)
    {
        var header = UiKit.HBox(12);
        root.AddChild(header);

        _backButton = UiTheme.GhostButton(_isReplay ? "Quay lại" : "Rời trận", 15, 44);
        _backButton.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        _backButton.Pressed += OnBackPressed;
        header.AddChild(_backButton);

        var titles = UiKit.VBox(0);
        titles.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        titles.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        int index = App.Session.Db.GetLevelIndex(_level.Id);
        string kicker = _isReplay ? "XEM LẠI TRẬN ĐẤU" : "GIAO CHIẾN TRỰC TIẾP";
        titles.AddChild(UiTheme.Label($"{kicker}  •  MÀN {index + 1:00}/{App.Session.Db.Levels.Count:00}", 11, UiColors.Faint, 700));
        var titleRow = UiKit.HBox(10);
        var title = UiTheme.Heading(_level.Name, 24, UiColors.Text, 800);
        title.ClipText = true;
        title.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        titleRow.AddChild(title);
        titles.AddChild(titleRow);
        header.AddChild(titles);

        header.AddChild(UiKit.Pill(_isReplay ? "Bản ghi tất định" : "Đội hình đã khóa", _isReplay ? UiColors.Purple : UiColors.Muted, _isReplay ? UiKit.PurpleBg : UiKit.NeutralBg, 12));

        _costPill = UiKit.Pill("", UiColors.Muted, fontSize: 13);
        header.AddChild(_costPill);

        _statusPill = UiKit.Pill("", UiColors.Muted, fontSize: 13);
        header.AddChild(_statusPill);

        UpdateCostPill();
    }

    private void UpdateCostPill()
    {
        Color fg = _cost > _budget ? UiColors.Gold : UiColors.Accent;
        Color bg = _cost > _budget ? UiKit.GoldBg : UiKit.PositiveBg;
        SetPill(_costPill, $"Chi phí {UiTheme.Money(_cost)}/{UiTheme.Money(_budget)} vàng", fg, bg);
    }

    // ---------------------------------------------------------------------
    // Live transport bar
    // ---------------------------------------------------------------------

    private void BuildLiveBar(VBoxContainer left)
    {
        var panel = new PanelContainer();
        panel.AddThemeStyleboxOverride("panel", UiTheme.PanelStyle(UiColors.Surface, 20, UiColors.A(UiColors.Stroke, 0.5f), 1, 0, false));
        left.AddChild(panel);

        var margin = UiTheme.Margin(16, 10, 16, 10);
        panel.AddChild(margin);
        var box = UiKit.VBox(6);
        margin.AddChild(box);
        _liveBar = box;

        var row = UiKit.HBox(10);
        box.AddChild(row);

        _playButton = UiTheme.PrimaryButton("Tạm dừng", 15, 44);
        _playButton.CustomMinimumSize = new Vector2(138, 44);
        _playButton.Pressed += () =>
        {
            if (_liveFinished || _completed) return;
            _livePaused = !_livePaused;
            ApplyLivePausedState();
        };
        row.AddChild(_playButton);

        var speedLabel = UiTheme.Label("Tốc độ", 12, UiColors.Faint, 600);
        speedLabel.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        row.AddChild(speedLabel);

        foreach (double speed in LiveSpeeds)
        {
            var button = MakeSpeedButton(speed, _liveSpeed, () => SetLiveSpeed(speed));
            _liveSpeedButtons[speed] = button;
            row.AddChild(button);
        }

        row.AddChild(UiTheme.Spacer(0, 0, expandH: true));

        var clock = new ArtBadge { Icon = ArtIcon.Clock, Tint = UiColors.Mint, CustomMinimumSize = new Vector2(20, 20), ArtSizeFactor = 0.8f, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        row.AddChild(clock);
        _liveTimeLabel = UiTheme.Heading("00:00.0", 22, UiColors.Text, 800);
        _liveTimeLabel.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        row.AddChild(_liveTimeLabel);

        _liveHintLabel = UiTheme.Label("Trận đấu tự vận hành theo bước cố định 60 Hz. Bạn không thể can thiệp — chỉ có thể tạm dừng và đổi tốc độ. Phím cách: tạm dừng.", 12, UiColors.Faint, 500);
        _liveHintLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _liveHintLabel.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        box.AddChild(_liveHintLabel);
    }

    private Button MakeSpeedButton(double speed, double current, Action onPressed)
    {
        var button = new Button { Text = SpeedLabel(speed) };
        ApplySpeedButtonStyle(button, Math.Abs(speed - current) < 1e-9);
        button.TooltipText = $"Tốc độ {SpeedLabel(speed)}";
        button.Pressed += onPressed;
        return button;
    }

    private static string SpeedLabel(double speed)
    {
        string text = speed.ToString("0.##", System.Globalization.CultureInfo.GetCultureInfo("vi-VN"));
        return text + "×";
    }

    private static void ApplySpeedButtonStyle(Button button, bool active)
    {
        UiTheme.ApplyButton(button, active ? UiButtonKind.Gold : UiButtonKind.Subtle, 13, 38);
        button.CustomMinimumSize = new Vector2(56, 38);
    }

    private void SetLiveSpeed(double speed)
    {
        if (_liveFinished || _completed) return;
        _liveSpeed = speed;
        foreach (var pair in _liveSpeedButtons)
        {
            ApplySpeedButtonStyle(pair.Value, Math.Abs(pair.Key - _liveSpeed) < 1e-9);
        }
    }

    private void ApplyLivePausedState()
    {
        if (_board is not null)
        {
            _board.Paused = _livePaused || (_confirmOverlay?.Visible ?? false);
        }

        if (_playButton is not null && !_liveFinished)
        {
            UiTheme.ApplyButton(_playButton, _livePaused ? UiButtonKind.Primary : UiButtonKind.Secondary, 15, 44);
            _playButton.Text = _livePaused ? "Tiếp tục" : "Tạm dừng";
            _playButton.CustomMinimumSize = new Vector2(138, 44);
        }

        UpdateStatusPill();
    }

    // ---------------------------------------------------------------------
    // Replay transport bar
    // ---------------------------------------------------------------------

    private void BuildReplayBar(VBoxContainer left)
    {
        var panel = new PanelContainer();
        panel.AddThemeStyleboxOverride("panel", UiTheme.PanelStyle(UiColors.Surface, 20, UiColors.A(UiColors.Stroke, 0.5f), 1, 0, false));
        left.AddChild(panel);

        var margin = UiTheme.Margin(16, 10, 16, 12);
        panel.AddChild(margin);
        var box = UiKit.VBox(8);
        margin.AddChild(box);
        _replayBar = box;

        // Timeline row
        var timelineRow = UiKit.HBox(10);
        box.AddChild(timelineRow);

        _replayTimeLabel = UiTheme.Label("00:00.0", 15, UiColors.Text, 700);
        _replayTimeLabel.CustomMinimumSize = new Vector2(62, 0);
        _replayTimeLabel.HorizontalAlignment = HorizontalAlignment.Right;
        _replayTimeLabel.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        timelineRow.AddChild(_replayTimeLabel);

        _timelineSlider = new HSlider
        {
            MinValue = 0,
            MaxValue = Math.Max(1, _player!.MaxTick),
            Step = 1,
            Value = 0,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            CustomMinimumSize = new Vector2(200, 30),
            FocusMode = Control.FocusModeEnum.None,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
            TooltipText = "Kéo để tua đến bất kỳ thời điểm nào trong trận đấu",
        };
        var track = new StyleBoxFlat
        {
            BgColor = UiColors.A(UiColors.BgDeep, 0.9f),
            CornerRadiusTopLeft = 5,
            CornerRadiusTopRight = 5,
            CornerRadiusBottomLeft = 5,
            CornerRadiusBottomRight = 5,
            ContentMarginTop = 5,
            ContentMarginBottom = 5,
        };
        var fill = new StyleBoxFlat
        {
            BgColor = UiColors.Accent,
            CornerRadiusTopLeft = 5,
            CornerRadiusTopRight = 5,
            CornerRadiusBottomLeft = 5,
            CornerRadiusBottomRight = 5,
            ContentMarginTop = 5,
            ContentMarginBottom = 5,
        };
        _timelineSlider.AddThemeStyleboxOverride("slider", track);
        _timelineSlider.AddThemeStyleboxOverride("grabber_area", fill);
        _timelineSlider.AddThemeStyleboxOverride("grabber_area_highlight", fill);
        _timelineSlider.ValueChanged += OnTimelineValueChanged;
        _timelineSlider.DragStarted += OnSliderDragStarted;
        _timelineSlider.DragEnded += OnSliderDragEnded;
        timelineRow.AddChild(_timelineSlider);

        _replayTotalLabel = UiTheme.Label("00:00.0", 15, UiColors.Muted, 600);
        _replayTotalLabel.CustomMinimumSize = new Vector2(62, 0);
        _replayTotalLabel.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        timelineRow.AddChild(_replayTotalLabel);

        // Controls row
        var controls = UiKit.HBox(8);
        box.AddChild(controls);

        _restartButton = UiTheme.SubtleButton("Về đầu & phát", 13, 40);
        _restartButton.TooltipText = "Đặt lại về giây 0 và phát lại từ đầu";
        _restartButton.Pressed += () =>
        {
            SeekTo(0);
            _replayPlaying = true;
            _accumulator = 0;
            UpdateReplayTransport();
        };
        controls.AddChild(_restartButton);

        _stepBackButton = UiTheme.SubtleButton("−1 giây", 13, 40);
        _stepBackButton.TooltipText = "Lùi lại 1 giây (phím ←)";
        _stepBackButton.Pressed += () => SeekTo((_player?.CurrentTick ?? 0) - 60);
        controls.AddChild(_stepBackButton);

        _replayPlayButton = UiTheme.GoldButton("Tạm dừng", 14, 42);
        _replayPlayButton.CustomMinimumSize = new Vector2(128, 42);
        _replayPlayButton.TooltipText = "Phát / tạm dừng (phím cách)";
        _replayPlayButton.Pressed += ToggleReplayPlay;
        controls.AddChild(_replayPlayButton);

        _stepForwardButton = UiTheme.SubtleButton("+1 giây", 13, 40);
        _stepForwardButton.TooltipText = "Tiến tới 1 giây (phím →)";
        _stepForwardButton.Pressed += () => SeekTo((_player?.CurrentTick ?? 0) + 60);
        controls.AddChild(_stepForwardButton);

        _toEndButton = UiTheme.SubtleButton("Đến cuối", 13, 40);
        _toEndButton.TooltipText = "Tua tới thời điểm kết thúc trận đấu";
        _toEndButton.Pressed += () => SeekTo(_player?.MaxTick ?? 0);
        controls.AddChild(_toEndButton);

        controls.AddChild(UiTheme.Spacer(0, 0, expandH: true));

        var speedLabel = UiTheme.Label("Tốc độ", 12, UiColors.Faint, 600);
        speedLabel.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        controls.AddChild(speedLabel);

        foreach (double speed in ReplaySpeeds)
        {
            var button = MakeSpeedButton(speed, _replaySpeed, () => SetReplaySpeed(speed));
            _replaySpeedButtons[speed] = button;
            controls.AddChild(button);
        }
    }

    private void SetReplaySpeed(double speed)
    {
        _replaySpeed = speed;
        foreach (var pair in _replaySpeedButtons)
        {
            ApplySpeedButtonStyle(pair.Value, Math.Abs(pair.Key - _replaySpeed) < 1e-9);
        }
    }

    private void OnSliderDragStarted()
    {
        _sliderDragging = true;
    }

    private void OnSliderDragEnded(bool valueChanged)
    {
        _sliderDragging = false;
        if (_timelineSlider is null) return;
        SeekTo((int)Math.Round(_timelineSlider.Value));
    }

    private void OnTimelineValueChanged(double value)
    {
        if (_updatingSlider || _timelineSlider is null) return;
        int tick = (int)Math.Round(value);
        if (_sliderDragging)
        {
            // Preview the time while dragging; the actual seek happens when the drag ends.
            _replayTimeLabel.Text = UiKit.FormatTime(tick / 60.0);
            return;
        }

        SeekTo(tick);
    }

    private void ToggleReplayPlay()
    {
        var player = _player!;
        if (!_replayPlaying && (player.CurrentTick >= player.MaxTick || player.Current.IsFinished))
        {
            // Pressing play at the end restarts from the beginning.
            SeekTo(0);
        }

        _replayPlaying = !_replayPlaying;
        _accumulator = 0;
        UpdateReplayTransport();
    }

    private void SeekTo(int tick)
    {
        var player = _player;
        if (player is null) return;
        tick = Math.Clamp(tick, 0, player.MaxTick);

        player.Seek(tick);
        var sim = player.Current;
        _accumulator = 0;
        _board.ShowSimulation(sim);
        RebuildReplayFeed(sim);
        _feedIndex = sim.Events.Count;

        if (tick >= player.MaxTick || sim.IsFinished)
        {
            _replayPlaying = false;
        }

        SyncReplayUi();
        UpdateReplayTransport();
        UpdateSidebarForSim(sim);
    }

    private void SyncReplayUi()
    {
        var player = _player!;
        var sim = player.Current;
        int tick = sim.CurrentTick;

        _updatingSlider = true;
        if (_timelineSlider is not null)
        {
            _timelineSlider.MaxValue = Math.Max(1, player.MaxTick);
            _timelineSlider.SetValueNoSignal(tick);
            _timelineSlider.Value = tick;
        }

        _updatingSlider = false;
        _replayTimeLabel.Text = UiKit.FormatTime(tick / 60.0);
        _replayTotalLabel.Text = UiKit.FormatTime(player.MaxTick / 60.0);
    }

    private void UpdateReplayTransport()
    {
        var player = _player!;
        bool atEnd = player.CurrentTick >= player.MaxTick || player.Current.IsFinished;
        bool playing = _replayPlaying && !atEnd;
        _replayPlayButton.Text = playing ? "Tạm dừng" : atEnd ? "Phát lại" : "Phát";
        UiTheme.ApplyButton(_replayPlayButton, UiButtonKind.Gold, 14, 42);
        _replayPlayButton.CustomMinimumSize = new Vector2(128, 42);
        UpdateStatusPill();
    }

    // ---------------------------------------------------------------------
    // Sidebar
    // ---------------------------------------------------------------------

    private void BuildSidebar(HBoxContainer body)
    {
        var side = UiKit.VBox(10);
        side.CustomMinimumSize = new Vector2(356, 0);
        side.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        body.AddChild(side);

        // ---------------- Info card ----------------
        var info = UiKit.VBox(7);
        side.AddChild(UiKit.Card(info, UiColors.Surface, 14, 18, false, UiColors.A(UiColors.Stroke, 0.55f)));

        var infoTop = UiKit.HBox(8);
        info.AddChild(infoTop);
        infoTop.AddChild(UiKit.SectionLabel("TÌNH HÌNH", UiColors.Muted));
        infoTop.AddChild(UiTheme.Spacer(0, 0, expandH: true));
        _sideStatePill = UiKit.Pill("", UiColors.Accent, UiKit.PositiveBg, 11, 10, 4);
        infoTop.AddChild(_sideStatePill);

        var costRow = UiKit.HBox(8);
        info.AddChild(costRow);
        _sideCostLabel = UiTheme.Heading(UiTheme.Money(_cost), 30, UiColors.Text, 800);
        _sideCostLabel.AddThemeConstantOverride("line_spacing", -8);
        costRow.AddChild(_sideCostLabel);
        _sideBudgetLabel = UiTheme.Label($"/ {UiTheme.Money(_budget)} vàng", 13, UiColors.Muted, 500);
        _sideBudgetLabel.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        costRow.AddChild(_sideBudgetLabel);

        _sideCostBar = UiKit.Bar(UiColors.Accent, 9, 0);
        info.AddChild(_sideCostBar);

        _sideSaveLabel = UiTheme.Label("", 12, UiColors.Muted, 500, wrap: true);
        _sideSaveLabel.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        info.AddChild(_sideSaveLabel);

        info.AddChild(UiKit.Divider(1, 1));

        var stats = UiKit.HBox(8);
        info.AddChild(stats);
        stats.AddChild(BuildMiniStat("ZOMBIE CÒN LẠI", out _sideZombiesLabel, UiColors.Danger));
        stats.AddChild(BuildMiniStat("CÂY CÒN TRỤ", out _sidePlantsLabel, UiColors.Accent));

        info.AddChild(UiKit.Divider(1, 1));

        info.AddChild(UiKit.SectionLabel("ĐỘI HÌNH ĐÃ KHÓA", UiColors.Muted));
        _sideFormationLabel = UiTheme.Label("", 13, UiColors.Text, 500, wrap: true);
        _sideFormationLabel.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        info.AddChild(_sideFormationLabel);

        // ---------------- Feed card ----------------
        var feed = UiKit.VBox(8);
        var feedCard = UiKit.Card(feed, UiColors.Surface, 14, 18, false, UiColors.A(UiColors.Stroke, 0.55f));
        feedCard.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        side.AddChild(feedCard);

        var feedTop = UiKit.HBox(8);
        feed.AddChild(feedTop);
        feedTop.AddChild(UiKit.SectionLabel("DIỄN BIẾN", UiColors.Muted));
        feedTop.AddChild(UiTheme.Spacer(0, 0, expandH: true));
        _feedCountLabel = UiTheme.Label("0 sự kiện", 11, UiColors.Faint, 600);
        _feedCountLabel.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        feedTop.AddChild(_feedCountLabel);

        var scroll = new ScrollContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.Auto,
            FollowFocus = false,
            CustomMinimumSize = new Vector2(0, 120),
        };
        feed.AddChild(scroll);

        _feedBox = UiKit.VBox(7);
        _feedBox.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        scroll.AddChild(_feedBox);

        EnsureFeedPlaceholder();
    }

    private Control BuildMiniStat(string caption, out Label valueLabel, Color color)
    {
        var panel = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore };
        panel.AddThemeStyleboxOverride("panel", UiTheme.PanelStyle(UiKit.NeutralBg, 12, null, 0, 0, false));
        var margin = UiTheme.Margin(10, 6, 10, 6);
        panel.AddChild(margin);
        var box = UiKit.VBox(0);
        margin.AddChild(box);
        box.AddChild(UiTheme.Label(caption, 10, UiColors.Faint, 700));
        valueLabel = UiTheme.Heading("0", 20, color, 800);
        box.AddChild(valueLabel);
        return panel;
    }

    // ---------------------------------------------------------------------
    // Feed
    // ---------------------------------------------------------------------

    private static bool IsFeedWorthy(SimEvent evt) => evt.Type switch
    {
        SimEventType.PlantFired => false,
        SimEventType.ZombieMoveStarted => false,
        SimEventType.ZombieAttackedPlant => false,
        SimEventType.PlantDamaged => false,
        SimEventType.ZombieDamaged => evt.Source != DamageSource.Pea,
        _ => true,
    };

    private static Color FeedColor(SimEvent evt) => evt.Type switch
    {
        SimEventType.ZombieDied => UiColors.Accent,
        SimEventType.ZombieBreached => UiColors.Danger,
        SimEventType.BattleEnded => UiColors.Gold,
        SimEventType.PlantExploded => UiColors.Gold,
        SimEventType.PlantWind => UiColors.Mint,
        SimEventType.PlantTriggered or SimEventType.PlantArmed => UiColors.Gold,
        SimEventType.PlantFlung or SimEventType.ZombieKnockedBack or SimEventType.ZombieImpThrown => UiColors.Mint,
        SimEventType.PlantCollision or SimEventType.PlantDestroyed or SimEventType.PlantConsumed => UiColors.Orange,
        SimEventType.ZombieDamaged => UiColors.Gold,
        SimEventType.BattleStarted => UiColors.Text,
        _ => UiColors.Blue,
    };

    private void EnsureFeedPlaceholder()
    {
        if (_hasFeedEntries) return;
        UiTheme.ClearChildren(_feedBox);
        _feedPlaceholder = UiTheme.Label("Chưa có diễn biến nào. Các sự kiện quan trọng của trận đấu sẽ xuất hiện tại đây.", 13, UiColors.Faint, 400, wrap: true);
        _feedPlaceholder.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _feedBox.AddChild(_feedPlaceholder);
        _feedCountLabel.Text = "0 sự kiện";
    }

    private void ResetFeed()
    {
        UiTheme.ClearChildren(_feedBox);
        _hasFeedEntries = false;
        _feedTotal = 0;
        _feedPlaceholder = null;
    }

    private void PushFeedEntry(SimEvent evt, bool newestAtTop)
    {
        if (!_hasFeedEntries)
        {
            UiTheme.ClearChildren(_feedBox);
            _hasFeedEntries = true;
            _feedPlaceholder = null;
        }

        Color color = FeedColor(evt);

        var row = UiKit.HBox(8);
        row.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;

        var dot = new PanelContainer
        {
            CustomMinimumSize = new Vector2(8, 8),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        dot.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = color,
            CornerRadiusTopLeft = 4,
            CornerRadiusTopRight = 4,
            CornerRadiusBottomLeft = 4,
            CornerRadiusBottomRight = 4,
        });
        var dotWrap = UiTheme.Margin(dot, 1, 5, 0, 0);
        dotWrap.SizeFlagsVertical = Control.SizeFlags.ShrinkBegin;
        dotWrap.MouseFilter = Control.MouseFilterEnum.Ignore;
        row.AddChild(dotWrap);

        var text = UiKit.VBox(0);
        text.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        text.AddChild(UiTheme.Label(evt.TimeLabel, 10, UiColors.Faint, 600));
        var message = UiTheme.Label(evt.Message, 12, color.Lerp(UiColors.Text, 0.58f), 500, wrap: true);
        message.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        message.AddThemeConstantOverride("line_spacing", 0);
        text.AddChild(message);
        row.AddChild(text);

        _feedBox.AddChild(row);
        if (newestAtTop)
        {
            _feedBox.MoveChild(row, 0);
        }

        while (_feedBox.GetChildCount() > MaxFeedItems)
        {
            var last = _feedBox.GetChild(_feedBox.GetChildCount() - 1);
            _feedBox.RemoveChild(last);
            last.QueueFree();
        }

        _feedTotal++;
        _feedCountLabel.Text = $"{_feedTotal} sự kiện";
    }

    /// <summary>Streams new live simulation events into the feed (newest at top).</summary>
    private void SyncLiveEventsToFeed()
    {
        if (_liveSim is null) return;
        var events = _liveSim.Events;
        for (int i = _feedIndex; i < events.Count; i++)
        {
            var evt = events[i];
            if (IsFeedWorthy(evt))
            {
                PushFeedEntry(evt, newestAtTop: true);
            }
        }

        _feedIndex = events.Count;
    }

    /// <summary>Rebuilds the feed up to the replay simulation's current tick (newest at top).</summary>
    private void RebuildReplayFeed(SimEngine sim)
    {
        ResetFeed();
        var events = sim.Events;
        for (int i = events.Count - 1; i >= 0; i--)
        {
            var evt = events[i];
            if (evt.Tick <= sim.CurrentTick && IsFeedWorthy(evt))
            {
                PushFeedEntry(evt, newestAtTop: false);
            }
        }

        if (!_hasFeedEntries)
        {
            EnsureFeedPlaceholder();
        }
    }

    private void AppendReplayEventsToFeed(SimEngine sim)
    {
        var events = sim.Events;
        for (int i = _feedIndex; i < events.Count; i++)
        {
            var evt = events[i];
            if (IsFeedWorthy(evt))
            {
                PushFeedEntry(evt, newestAtTop: true);
            }
        }

        _feedIndex = events.Count;
    }

    // ---------------------------------------------------------------------
    // Sidebar content
    // ---------------------------------------------------------------------

    private void UpdateSidebarForSim(SimEngine sim)
    {
        bool over = _cost > _budget;
        bool equal = _cost == _budget;

        _sideCostLabel.Text = UiTheme.Money(_cost);
        _sideCostLabel.AddThemeColorOverride("font_color", over ? UiColors.Gold : equal ? UiColors.Gold : UiColors.Accent);
        _sideBudgetLabel.Text = $"/ {UiTheme.Money(_budget)} vàng";

        float frac = _budget <= 0 ? 0f : Mathf.Clamp(_cost / (float)_budget, 0f, 1f);
        _sideCostBar.Value = frac * 100f;
        var fillColor = over || equal ? UiColors.Gold : UiColors.Accent;
        _sideCostBar.AddThemeStyleboxOverride("fill", new StyleBoxFlat
        {
            BgColor = fillColor,
            CornerRadiusTopLeft = 8,
            CornerRadiusTopRight = 8,
            CornerRadiusBottomLeft = 8,
            CornerRadiusBottomRight = 8,
        });

        if (over)
        {
            SetPill(_sideStatePill, "Vượt ngân sách", UiColors.Gold, UiKit.GoldBg);
            _sideSaveLabel.Text = $"Vượt {UiTheme.Money(_cost - _budget)} vàng — thắng cũng không được tính là vượt màn hay cập nhật kỷ lục.";
            _sideSaveLabel.AddThemeColorOverride("font_color", UiColors.Gold);
        }
        else if (equal)
        {
            SetPill(_sideStatePill, "Vừa đủ ngân sách", UiColors.Gold, UiKit.GoldBg);
            _sideSaveLabel.Text = "Dùng đúng toàn bộ ngân sách — vẫn là một trận thắng hợp lệ nếu tiêu diệt hết zombie.";
            _sideSaveLabel.AddThemeColorOverride("font_color", UiColors.Muted);
        }
        else
        {
            SetPill(_sideStatePill, "Trong ngân sách", UiColors.Accent, UiKit.PositiveBg);
            _sideSaveLabel.Text = $"Tiết kiệm {UiTheme.Money(_budget - _cost)} vàng so với ngân sách nếu thắng trận này.";
            _sideSaveLabel.AddThemeColorOverride("font_color", UiColors.Muted);
        }

        _sideZombiesLabel.Text = sim.AliveZombieCount.ToString();
        _sidePlantsLabel.Text = sim.Plants.Count(p => p.IsAlive).ToString();
        _sideFormationLabel.Text = UiKit.FormationSummary(sim.Formation, App.Session.Db);
    }

    private void UpdateLiveInfo()
    {
        if (_liveSim is null) return;
        UpdateSidebarForSim(_liveSim);
        _liveTimeLabel.Text = UiKit.FormatTime(_liveSim.Time);
        _liveHintLabel.Text = _liveSim.IsFinished
            ? "Trận đấu đã kết thúc. Đang tổng hợp kết quả..."
            : _livePaused
                ? "Đã tạm dừng. Trận đấu tiếp tục đúng trạng thái cũ khi bạn bấm “Tiếp tục” (phím cách)."
                : "Trận đấu tự vận hành theo bước cố định 60 Hz. Bạn không thể can thiệp — chỉ có thể tạm dừng và đổi tốc độ. Phím cách: tạm dừng.";
    }

    private void UpdateStatusPill()
    {
        if (_statusPill is null) return;

        if (_isReplay)
        {
            var player = _player!;
            bool atEnd = player.CurrentTick >= player.MaxTick || player.Current.IsFinished;
            if (_replayPlaying && !atEnd)
            {
                SetPill(_statusPill, "Đang phát lại", UiColors.Purple, UiKit.PurpleBg);
            }
            else if (atEnd)
            {
                var outcome = player.Replay.GetAttemptOutcome();
                SetPill(_statusPill, "Đã xem hết", UiKit.OutcomeColor(outcome), UiKit.OutcomeBg(outcome));
            }
            else
            {
                SetPill(_statusPill, "Tạm dừng", UiColors.Muted, UiKit.NeutralBg);
            }

            return;
        }

        if (_liveFinished && _liveSim is not null)
        {
            if (_liveSim.Outcome == BattleOutcome.Victory)
            {
                if (_cost > _budget)
                {
                    SetPill(_statusPill, "Thắng — vượt ngân sách", UiColors.Gold, UiKit.GoldBg);
                }
                else
                {
                    SetPill(_statusPill, "Chiến thắng hợp lệ", UiColors.Accent, UiKit.PositiveBg);
                }
            }
            else
            {
                SetPill(_statusPill, "Thất bại", UiColors.Danger, UiKit.DangerBg);
            }
        }
        else if (_livePaused)
        {
            SetPill(_statusPill, "Tạm dừng", UiColors.Gold, UiKit.GoldBg);
        }
        else
        {
            SetPill(_statusPill, "Đang giao chiến", UiColors.Mint, UiKit.MintBg);
        }
    }

    private static void SetPill(PanelContainer pill, string text, Color fg, Color bg)
    {
        foreach (var child in pill.GetChildren())
        {
            if (child is Label label)
            {
                label.Text = text;
            }
        }

        UiKit.RetintPill(pill, fg, bg);
    }

    // ---------------------------------------------------------------------
    // Frame loop
    // ---------------------------------------------------------------------

    public override void _Process(double delta)
    {
        if (_completed) return;
        double dt = Math.Min(delta, 0.1);

        if (_isReplay)
        {
            ProcessReplay(dt);
        }
        else
        {
            ProcessLive(dt);
        }
    }

    private void ProcessLive(double dt)
    {
        var sim = _liveSim;
        if (sim is null) return;

        if (sim.IsFinished)
        {
            _endDelay += dt;
            if (_endDelay >= EndDelaySeconds)
            {
                CompleteLive();
            }

            return;
        }

        if (_livePaused || (_confirmOverlay?.Visible ?? false)) return;

        _accumulator += dt * 60.0 * _liveSpeed;
        int steps = 0;
        int maxSteps = (int)Math.Ceiling(40 * Math.Max(1.0, _liveSpeed));
        while (_accumulator >= 1.0 && !sim.IsFinished && steps < maxSteps)
        {
            sim.Step();
            _accumulator -= 1.0;
            steps++;
        }

        if (_accumulator > 1200) _accumulator = 0;
        if (steps == 0) return;

        SyncLiveEventsToFeed();
        _board.AfterSimulationStep(sim, spawnEffects: true);
        UpdateLiveInfo();

        if (sim.IsFinished)
        {
            OnLiveFinished();
        }
    }

    private void OnLiveFinished()
    {
        _liveFinished = true;
        _accumulator = 0;
        _endDelay = 0;
        _board.Paused = false;
        _playButton.Disabled = true;
        foreach (var button in _liveSpeedButtons.Values)
        {
            button.Disabled = true;
        }

        UpdateStatusPill();
    }

    private void CompleteLive()
    {
        if (_completed) return;
        _completed = true;
        CallDeferred(nameof(CommitAndShowResult));
    }

    private void CommitAndShowResult()
    {
        if (_liveSim is null) return;
        App.Session.CommitBattle(_liveSim);
        App.ShowResult();
    }

    private void ProcessReplay(double dt)
    {
        var player = _player;
        if (player is null || !_replayPlaying) return;
        var sim = player.Current;

        if (sim.CurrentTick >= player.MaxTick || sim.IsFinished)
        {
            _replayPlaying = false;
            UpdateReplayTransport();
            return;
        }

        _accumulator += dt * 60.0 * _replaySpeed;
        int steps = 0;
        int maxSteps = (int)Math.Ceiling(120 * Math.Max(1.0, _replaySpeed));
        while (_accumulator >= 1.0 && steps < maxSteps && player.AdvanceTick())
        {
            _accumulator -= 1.0;
            steps++;
        }

        if (_accumulator > 4000) _accumulator = 0;
        if (steps == 0) return;

        AppendReplayEventsToFeed(sim);
        _board.AfterSimulationStep(sim, spawnEffects: true);
        SyncReplayUi();
        UpdateSidebarForSim(sim);

        if (sim.CurrentTick >= player.MaxTick || sim.IsFinished)
        {
            _replayPlaying = false;
            _accumulator = 0;
            UpdateReplayTransport();
        }
    }

    // ---------------------------------------------------------------------
    // Navigation
    // ---------------------------------------------------------------------

    private void OnBackPressed()
    {
        if (_isReplay)
        {
            if (App.PendingReplayFromResult)
            {
                App.ShowResult();
            }
            else
            {
                App.ShowMainMenu();
            }

            return;
        }

        if (_completed) return;
        OpenConfirm();
    }

    private void OpenConfirm()
    {
        if (_confirmOverlay is null) return;
        _accumulator = 0;
        _confirmOverlay.Visible = true;
        _board.Paused = true;
        UpdateStatusPill();
    }

    private void CloseConfirm()
    {
        if (_confirmOverlay is null) return;
        _confirmOverlay.Visible = false;
        _board.Paused = _livePaused;
    }

    private void AbandonBattle()
    {
        _completed = true;
        App.ShowPreparation(_level.Id);
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true, Echo: false } key) return;

        if (_isReplay)
        {
            if (key.Keycode == Key.Space)
            {
                ToggleReplayPlay();
                GetViewport().SetInputAsHandled();
            }
            else if (key.Keycode == Key.Left)
            {
                SeekTo((_player?.CurrentTick ?? 0) - 60);
                GetViewport().SetInputAsHandled();
            }
            else if (key.Keycode == Key.Right)
            {
                SeekTo((_player?.CurrentTick ?? 0) + 60);
                GetViewport().SetInputAsHandled();
            }
            else if (key.Keycode == Key.Home)
            {
                SetReplaySpeed(_replaySpeed);
                SeekTo(0);
                GetViewport().SetInputAsHandled();
            }
            else if (key.Keycode == Key.Escape)
            {
                OnBackPressed();
                GetViewport().SetInputAsHandled();
            }

            return;
        }

        if (key.Keycode == Key.Space)
        {
            if (!_liveFinished && !_completed && !(_confirmOverlay?.Visible ?? false))
            {
                _livePaused = !_livePaused;
                ApplyLivePausedState();
            }

            GetViewport().SetInputAsHandled();
        }
        else if (key.Keycode == Key.Escape)
        {
            if (_confirmOverlay?.Visible == true)
            {
                CloseConfirm();
            }
            else if (!_completed)
            {
                OpenConfirm();
            }

            GetViewport().SetInputAsHandled();
        }
    }

    // ---------------------------------------------------------------------
    // QA harness hooks
    // ---------------------------------------------------------------------

    public void QaSetLivePaused(bool paused)
    {
        if (_liveFinished) return;
        _livePaused = paused;
        ApplyLivePausedState();
    }

    public void QaSetLiveSpeed(double speed) => SetLiveSpeed(speed);

    /// <summary>Steps a paused live battle to an absolute tick (or until it ends) without waiting for real time.</summary>
    public void QaStepLiveTo(int tick, bool spawnEffects = true)
    {
        var sim = _liveSim;
        if (sim is null || _completed) return;
        while (sim.CurrentTick < tick && !sim.IsFinished)
        {
            sim.Step();
        }

        SyncLiveEventsToFeed();
        _board.AfterSimulationStep(sim, spawnEffects: spawnEffects);
        UpdateLiveInfo();
        if (sim.IsFinished)
        {
            OnLiveFinished();
        }
        else
        {
            UpdateStatusPill();
        }
    }

    /// <summary>Finishes the live battle immediately, commits the record and routes to the Result screen.</summary>
    public void QaCompleteLive()
    {
        var sim = _liveSim;
        if (sim is null || _completed) return;
        if (!sim.IsFinished)
        {
            sim.RunToEnd();
            SyncLiveEventsToFeed();
            _board.AfterSimulationStep(sim, spawnEffects: false);
            UpdateLiveInfo();
        }

        CompleteLive();
    }

    public void QaSetReplayPlaying(bool playing)
    {
        if (_isReplay && _replayPlaying != playing)
        {
            ToggleReplayPlay();
        }
    }

    public void QaSetReplaySpeed(double speed) => SetReplaySpeed(speed);

    public void QaReplaySeek(int tick) => SeekTo(tick);

    public void QaSetSliderDragging(bool dragging)
    {
        _sliderDragging = dragging;
    }

    /// <summary>Lets the QA harness simulate a slider drag: preview while dragging then seek on release.</summary>
    public void QaSliderPreview(int tick)
    {
        _updatingSlider = true;
        _timelineSlider!.Value = Math.Clamp(tick, 0, _player!.MaxTick);
        _updatingSlider = false;
        _replayTimeLabel.Text = UiKit.FormatTime(Math.Clamp(tick, 0, _player.MaxTick) / 60.0);
    }

    public void QaEndSliderDrag(int tick)
    {
        _sliderDragging = false;
        _updatingSlider = true;
        _timelineSlider!.Value = Math.Clamp(tick, 0, _player!.MaxTick);
        _updatingSlider = false;
        SeekTo(tick);
    }

    public void QaOpenConfirm() => OpenConfirm();
    public void QaCloseConfirm() => CloseConfirm();
    public bool ConfirmVisible => _confirmOverlay?.Visible ?? false;
    public void QaBack() => OnBackPressed();

    // ---------------------------------------------------------------------
    // Abandon confirmation overlay
    // ---------------------------------------------------------------------

    public override void _Ready()
    {
        base._Ready();
        if (_isReplay) return;

        var overlay = new ColorRect
        {
            Color = new Color(0.015f, 0.055f, 0.045f, 0.84f),
            MouseFilter = MouseFilterEnum.Stop,
            Visible = false,
        };
        AddChild(overlay);
        overlay.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _confirmOverlay = overlay;

        var center = new CenterContainer();
        overlay.AddChild(center);
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var panel = new PanelContainer();
        panel.AddThemeStyleboxOverride("panel", UiTheme.PanelStyle(UiColors.Surface, 24, UiColors.Stroke, 1, 0, true));
        panel.CustomMinimumSize = new Vector2(540, 0);
        center.AddChild(panel);

        var margin = UiTheme.Margin(28, 24, 28, 24);
        panel.AddChild(margin);
        var box = UiKit.VBox(10);
        margin.AddChild(box);

        box.AddChild(UiKit.SectionLabel("RỜI TRẬN ĐẤU", UiColors.Gold));
        box.AddChild(UiTheme.Heading("Hủy trận đang diễn ra?", 26, UiColors.Text, 800));
        var body = UiTheme.Label("Trận đấu này sẽ không được ghi vào lịch sử, không cập nhật kỷ lục và không lưu bản ghi xem lại. Đội hình của bạn vẫn được giữ trong phòng chuẩn bị.", 14, UiColors.Muted, 400, wrap: true);
        body.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        box.AddChild(body);
        box.AddChild(UiKit.VGap(4));

        var buttons = UiKit.HBox(10);
        box.AddChild(buttons);
        buttons.AddChild(UiTheme.Spacer(0, 0, expandH: true));
        var stay = UiTheme.PrimaryButton("Ở lại tiếp tục", 15, 46);
        stay.CustomMinimumSize = new Vector2(160, 46);
        stay.Pressed += CloseConfirm;
        buttons.AddChild(stay);
        var leave = UiTheme.DangerButton("Rời trận", 15, 46);
        leave.CustomMinimumSize = new Vector2(130, 46);
        leave.Pressed += AbandonBattle;
        buttons.AddChild(leave);
    }
}
