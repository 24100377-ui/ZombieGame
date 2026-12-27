using System;
using System.Collections.Generic;
using System.Linq;
using BudgetDefense.Core.Data;
using BudgetDefense.Core.Models;
using BudgetDefense.Core.Replay;
using BudgetDefense.UI;
using Godot;

namespace BudgetDefense.App;

/// <summary>
/// Application shell and scene router. Owns the content database, persistent session and the
/// background layer; every screen is a separate scene swapped into the content host.
/// All gameplay rules live in BudgetDefense.Core, this layer only presents and routes.
/// </summary>
public partial class Main : Control
{
    private Control _content = null!;
    private Control _fatalLayer = null!;

    public GameSession Session { get; private set; } = null!;
    public SaveService Storage { get; private set; } = null!;
    public AppScreen? CurrentScreen { get; private set; }

    // Parameters passed to the screen currently being swapped in.
    public string? PendingPreparationLevelId { get; private set; }
    public string? PendingBattleLevelId { get; private set; }
    public List<FormationEntry>? PendingBattleFormation { get; private set; }
    public bool PendingBattleAllowOverBudget { get; private set; }
    public ReplayRecord? PendingReplay { get; private set; }
    public bool PendingReplayFromResult { get; private set; }

    /// <summary>Non-null when launched with "--qa=&lt;output dir&gt;" (see QaRunner).</summary>
    public string? QaOutputDir { get; private set; }
    public QaRunner? Qa { get; private set; }
    public bool IsQaMode => QaOutputDir is not null;

    public override void _Ready()
    {
        UiTheme.Initialize();

        // Full-rect procedural background.
        var background = new BackgroundLayer { Name = "Background" };
        AddChild(background);
        background.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        _content = new Control
        {
            Name = "Content",
            MouseFilter = MouseFilterEnum.Ignore,
        };
        AddChild(_content);
        _content.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        _fatalLayer = new Control { Name = "Fatal", Visible = false, MouseFilter = MouseFilterEnum.Stop };
        AddChild(_fatalLayer);
        _fatalLayer.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        try
        {
            Boot();
        }
        catch (Exception ex)
        {
            GD.PushError($"Không thể khởi động Budget Defense: {ex}");
            ShowFatal(ex.Message);
        }
    }

    private void Boot()
    {
        QaOutputDir = ParseQaDir();
        Storage = QaOutputDir is not null
            ? new SaveService("user://qa_progress.json", "user://qa_replay.json")
            : new SaveService();

        if (QaOutputDir is not null)
        {
            // Every QA run starts from a clean, isolated progress file.
            Storage.DeleteProgress();
            Storage.DeleteLastReplay();
        }

        string plantsJson = Godot.FileAccess.GetFileAsString("res://Data/plants.json");
        string zombiesJson = Godot.FileAccess.GetFileAsString("res://Data/zombies.json");
        string levelsJson = Godot.FileAccess.GetFileAsString("res://Data/levels.json");
        var db = GameDatabase.LoadFromJson(plantsJson, zombiesJson, levelsJson);

        Session = new GameSession(db, Storage, Storage.LoadProgress());
        var storedReplay = Storage.LoadLastReplay();
        if (storedReplay is not null && db.Levels.Any(l => l.Id == storedReplay.LevelId))
        {
            Session.SetLastReplay(storedReplay);
        }

        if (QaOutputDir is not null)
        {
            Qa = new QaRunner { Name = "QaRunner", App = this, OutputDir = QaOutputDir };
            AddChild(Qa);
            return;
        }

        ShowMainMenu();
    }

    private string? ParseQaDir()
    {
        foreach (var arg in OS.GetCmdlineUserArgs().Concat(OS.GetCmdlineArgs()))
        {
            const string prefix = "--qa=";
            if (arg.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                string dir = arg[prefix.Length..].Trim('"');
                return string.IsNullOrWhiteSpace(dir) ? "user://qa_shots" : dir;
            }
        }

        return null;
    }

    // ---------------------------------------------------------------------
    // Routes
    // ---------------------------------------------------------------------

    public void ShowMainMenu()
    {
        ClearPending();
        Swap<MainMenuScreen>("res://Scenes/MainMenu.tscn");
    }

    public void ShowLevelSelect()
    {
        ClearPending();
        Swap<LevelSelectScreen>("res://Scenes/LevelSelect.tscn");
    }

    public void ShowPreparation(string levelId, IReadOnlyList<FormationEntry>? initialDraft = null)
    {
        ClearPending();
        PendingPreparationLevelId = levelId;
        if (initialDraft is not null)
        {
            Session.SetDraft(levelId, initialDraft);
        }

        Swap<PreparationScreen>("res://Scenes/Preparation.tscn");
    }

    public void ShowBattle(string levelId, IReadOnlyList<FormationEntry> formation, bool allowOverBudget)
    {
        ClearPending();
        PendingBattleLevelId = levelId;
        PendingBattleFormation = formation.Select(e => e.Clone()).ToList();
        PendingBattleAllowOverBudget = allowOverBudget;
        Session.SetDraft(levelId, formation);
        Swap<BattleScreen>("res://Scenes/Battle.tscn");
    }

    public void ShowReplay(ReplayRecord replay, bool fromResult)
    {
        ClearPending();
        PendingReplay = replay;
        PendingReplayFromResult = fromResult;
        Swap<BattleScreen>("res://Scenes/Battle.tscn");
    }

    public void ShowResult()
    {
        ClearPending();
        Swap<ResultScreen>("res://Scenes/Result.tscn");
    }

    private void ClearPending()
    {
        PendingPreparationLevelId = null;
        PendingBattleLevelId = null;
        PendingBattleFormation = null;
        PendingBattleAllowOverBudget = false;
        PendingReplay = null;
        PendingReplayFromResult = false;
    }

    private T Swap<T>(string scenePath) where T : AppScreen
    {
        if (CurrentScreen is not null)
        {
            _content.RemoveChild(CurrentScreen);
            CurrentScreen.QueueFree();
            CurrentScreen = null;
        }

        var packed = GD.Load<PackedScene>(scenePath);
        if (packed is null)
        {
            throw new InvalidOperationException($"Không tìm thấy scene {scenePath}.");
        }

        var screen = packed.Instantiate<T>();
        screen.App = this;
        screen.Name = typeof(T).Name;
        _content.AddChild(screen);
        CurrentScreen = screen;
        return screen;
    }

    // ---------------------------------------------------------------------
    // Fatal error fallback
    // ---------------------------------------------------------------------

    private void ShowFatal(string message)
    {
        UiTheme.ClearChildren(_fatalLayer);
        _fatalLayer.Visible = true;

        var bg = new ColorRect { Color = UiColors.BgDeep };
        _fatalLayer.AddChild(bg);
        bg.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var center = new CenterContainer();
        _fatalLayer.AddChild(center);
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 10);
        center.AddChild(box);
        box.AddChild(UiTheme.Heading("Không thể tải dữ liệu trò chơi", 28, UiColors.Danger));
        box.AddChild(UiTheme.Label(message, 15, UiColors.Text, 400, wrap: true));
    }
}
