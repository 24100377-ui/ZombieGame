using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using BudgetDefense.Core.Models;
using BudgetDefense.Core.Replay;
using BudgetDefense.Core.Save;
using BudgetDefense.Core.Simulation;
using BudgetDefense.UI;
using Godot;
using SimEngine = BudgetDefense.Core.Simulation.Simulation;

namespace BudgetDefense.App;

/// <summary>
/// Automated end-to-end QA harness. Launched with "-- --qa=&lt;output dir&gt;" it uses an isolated save
/// (user://qa_progress.json + user://qa_replay.json), drives the real screens through seeding, preparation,
/// budget gating, live battles, results, retry, replay determinism and defeat, saves 12 PNG screenshots and
/// exits with code 0 only when every assertion passes.
/// </summary>
public partial class QaRunner : Node
{
    private const string RefSuburb = "PotatoMine:1:4";
    private const string RefTwoLanes = "PotatoMine:0:4,PotatoMine:2:4";
    private const string RefLeapFrog = "PotatoMine:0:4,Blover:1:6";
    private const string RefShovelCrew = "PotatoMine:0:6,PotatoMine:1:6,PotatoMine:1:7,PotatoMine:2:6";
    private const string RefGiantStep = "PotatoMine:0:4,PotatoMine:1:7,PotatoMine:1:6,PotatoMine:1:5,PotatoMine:1:4,PotatoMine:1:2,Blover:2:6";
    private const string OverBudgetSuburb = "Peashooter:1:2,Peashooter:1:1,WallNut:1:5";
    private const string PrepShotDraft = "PotatoMine:0:4,PotatoMine:1:6,Blover:2:6";

    public Main App { get; set; } = null!;
    public string OutputDir { get; set; } = string.Empty;

    private readonly List<string> _report = new();
    private readonly List<string> _failures = new();
    private string _outDir = string.Empty;
    private int _checkCount;
    private int _shotCount;

    public override void _Ready()
    {
        CallDeferred(nameof(StartRun));
    }

    private void StartRun()
    {
        _ = RunAsync();
    }

    private async Task RunAsync()
    {
        int exitCode = 0;
        try
        {
            _outDir = ResolveOutputDir(OutputDir);
            Directory.CreateDirectory(_outDir);
            Log($"Budget Defense QA run — {DateTime.Now:yyyy-MM-dd HH:mm:ss} — output: {_outDir}");
            await ExecuteAsync();
        }
        catch (Exception ex)
        {
            _failures.Add("Ngoại lệ không mong đợi: " + ex);
            GD.PrintErr("QA EXCEPTION: " + ex);
        }

        exitCode = _failures.Count == 0 ? 0 : 1;
        Log(string.Empty);
        Log($"Checks: {_checkCount}   Screenshots: {_shotCount}   Failures: {_failures.Count}");
        foreach (var failure in _failures)
        {
            Log("  FAILED: " + failure);
        }

        Log(exitCode == 0 ? "QA PASS" : "QA FAIL");
        try
        {
            File.WriteAllText(Path.Combine(_outDir, "qa-report.txt"), string.Join(System.Environment.NewLine, _report), new UTF8Encoding(false));
        }
        catch (Exception ex)
        {
            GD.PrintErr("QA report write failed: " + ex.Message);
        }

        GD.Print(exitCode == 0 ? "QA RESULT: PASS" : "QA RESULT: FAIL");
        GetTree().Quit(exitCode);
    }

    // ---------------------------------------------------------------------
    // Scenario
    // ---------------------------------------------------------------------

    private async Task ExecuteAsync()
    {
        // -------------------------------------------------------------
        // 0. Seed a realistic isolated save through the real record path
        // -------------------------------------------------------------
        var seedTime = new DateTime(2026, 12, 27, 9, 0, 0, DateTimeKind.Utc);
        Seed("suburb-01", RefSuburb, 25, seedTime);
        Seed("two-lanes", RefTwoLanes, 50, seedTime.AddMinutes(5));
        Seed("leap-frog", RefLeapFrog, 75, seedTime.AddMinutes(10));
        Seed("shovel-crew", RefShovelCrew, 100, seedTime.AddMinutes(15));
        CheckEq(App.Session.ClearedCount, 4, "Bốn màn mồi đều có kỷ lục hợp lệ");

        // -------------------------------------------------------------
        // 1. Main menu + rules overlay
        // -------------------------------------------------------------
        App.ShowMainMenu();
        await Frames(3);
        await Seconds(0.45);
        var menu = App.CurrentScreen as MainMenuScreen;
        Check(menu is not null, "Màn hình chính mở sau khi khởi động");
        await Shot("01-main-menu.png");

        menu!.QaOpenRules();
        await Frames(2);
        Check(menu.RulesVisible, "Mở được lớp luật chơi");
        await Shot("02-rules.png");
        menu.QaCloseRules();
        await Frames(2);
        Check(!menu.RulesVisible, "Đóng được lớp luật chơi");

        // -------------------------------------------------------------
        // 2. Level select
        // -------------------------------------------------------------
        App.ShowLevelSelect();
        await Frames(3);
        await Seconds(0.45);
        Check(App.CurrentScreen is LevelSelectScreen, "Mở được màn chọn cấp độ");
        await Shot("03-level-select.png");

        // -------------------------------------------------------------
        // 3. Preparation screen with ghost plant + range hint
        // -------------------------------------------------------------
        App.ShowPreparation("giant-step", F(PrepShotDraft));
        await Frames(3);
        var prepShot = App.CurrentScreen as PreparationScreen;
        Check(prepShot is not null, "Mở được phòng chuẩn bị cho giant-step");
        prepShot!.QaSetBrush(PlantKind.CherryBomb);
        prepShot.QaSetHover(new Vector2I(1, 1));
        await Frames(2);
        await Seconds(0.45);
        CheckEq(FormationRules.TotalCost(prepShot.CurrentFormation, App.Session.Db), 100, "Đội hình mẫu trong phòng chuẩn bị có chi phí 100");
        Check(!prepShot.StartButton.Disabled, "Nút bắt đầu mở khi đội hình nằm trong ngân sách");
        await Shot("04-preparation.png");

        // -------------------------------------------------------------
        // 4. Over-budget gating in Preparation
        // -------------------------------------------------------------
        App.ShowPreparation("suburb-01", F(OverBudgetSuburb));
        await Frames(3);
        await Seconds(0.45);
        var prepOver = App.CurrentScreen as PreparationScreen;
        Check(prepOver is not null, "Mở lại phòng chuẩn bị suburb-01");
        CheckEq(FormationRules.TotalCost(prepOver!.CurrentFormation, App.Session.Db), 250, "Đội hình vượt ngân sách có chi phí 250/100");
        Check(prepOver.StartButton.Disabled, "Nút Bắt đầu bị khóa khi vượt ngân sách và chế độ thử nghiệm tắt");
        Check(!prepOver.TestModeChecked, "Chế độ thử nghiệm tắt theo mặc định");
        await Shot("05-preparation-over-budget.png");

        prepOver.QaTryStart();
        await Frames(2);
        Check(ReferenceEquals(App.CurrentScreen, prepOver), "Không thể bắt đầu trận khi vượt ngân sách nếu chưa bật chế độ thử nghiệm");
        Check(App.CurrentScreen is not BattleScreen, "Vẫn ở phòng chuẩn bị sau khi bấm bắt đầu bất hợp lệ");

        prepOver.QaSetTestMode(true);
        await Frames(2);
        await Seconds(0.45);
        Check(!prepOver.StartButton.Disabled, "Bật chế độ thử nghiệm mở khóa nút bắt đầu");
        Check(prepOver.TestModeChecked, "Ô chế độ thử nghiệm được đánh dấu");
        await Shot("06-preparation-testmode.png");

        prepOver.QaTryStart();
        var ob = App.CurrentScreen as BattleScreen;
        Check(ob is not null && !ob.IsReplayMode, "Bắt đầu được trận vượt ngân sách ở chế độ thử nghiệm");
        ob!.QaSetLivePaused(true);

        // -------------------------------------------------------------
        // 5. Live over-budget battle -> OverBudget result, no record change
        // -------------------------------------------------------------
        CheckEq(ob.LiveSim!.TotalCost, 250.0, "Chi phí trận thử nghiệm là 250");
        Check(ob.LiveSim.AllowOverBudget, "Cờ cho phép vượt ngân sách được truyền vào mô phỏng");
        ob.QaStepLiveTo(96, spawnEffects: false);
        ob.QaStepLiveTo(112, spawnEffects: true);
        await Frames(2);
        await Seconds(0.3);
        CheckEq(ob.LiveSim.CurrentTick, 112, "Tạm dừng và tua chính xác tới tick 112");
        Check(ob.LivePaused, "Trận đấu đang tạm dừng");
        await Shot("07-battle-live.png");

        ob.QaCompleteLive();
        await Frames(4);
        var overResult = App.CurrentScreen as ResultScreen;
        Check(overResult is not null, "Màn kết quả vượt ngân sách hiển thị sau khi kết thúc");
        await Seconds(0.45);
        Check(overResult!.HasNextLevelAction == false, "Thắng vượt ngân sách không hiện nút màn tiếp theo");
        await Shot("08-result-over-budget.png");

        var lr = App.Session.LastResult!;
        CheckEq(lr.Outcome, AttemptOutcome.OverBudget, "Kết quả lượt chơi là OverBudget");
        CheckEq(lr.Cost, 250, "Chi phí lượt chơi vượt ngân sách");
        CheckEq(lr.Budget, 100, "Ngân sách màn suburb-01");
        CheckEq(lr.Overspend, 150, "Số vàng vượt ngân sách");
        CheckEq(lr.BestCost, (int?)25, "BestCost sau trận vẫn là 25");
        CheckEq(lr.PreviousBest, (int?)25, "BestCost trước trận là 25");
        Check(!lr.IsNewBest, "Thắng vượt ngân sách không phải kỷ lục mới");

        var subRec = App.Session.GetRecord("suburb-01")!;
        CheckEq(subRec.BestCost, (int?)25, "Kỷ lục BestCost không đổi sau thắng vượt ngân sách");
        CheckEq(subRec.WinCount, 1, "WinCount chỉ đếm thắng hợp lệ");
        CheckEq(subRec.CombatWinCount, 2, "CombatWinCount có đếm thắng vượt ngân sách");
        CheckEq(subRec.OverBudgetCount, 1, "OverBudgetCount tăng lên 1");
        CheckEq(subRec.PlayCount, 2, "PlayCount tăng lên 2");
        CheckEq(subRec.DefeatCount, 0, "DefeatCount vẫn là 0");
        CheckEq(subRec.BestFormation.Count, 1, "Đội hình tốt nhất vẫn là đội hình cũ");
        CheckEq(subRec.BestFormation[0].Kind, PlantKind.PotatoMine, "Đội hình tốt nhất vẫn là Khoai Tây Nổ");

        var persisted1 = App.Storage.LoadProgress();
        Check(persisted1.Levels.ContainsKey("suburb-01"), "Tệp lưu có bản ghi suburb-01");
        var diskSub = persisted1.Levels["suburb-01"];
        CheckEq(diskSub.BestCost, (int?)25, "Đĩa lưu vẫn giữ BestCost 25");
        CheckEq(diskSub.OverBudgetCount, 1, "Đĩa lưu ghi nhận 1 lượt vượt ngân sách");
        CheckEq(diskSub.PlayCount, 2, "Đĩa lưu ghi nhận 2 lượt chơi");
        CheckEq(diskSub.History.Count, 2, "Lịch sử trên đĩa có 2 lượt");

        CheckEq(App.Session.LastReplay!.LevelId, "suburb-01", "Bản ghi xem lại thuộc trận vừa đấu");
        CheckEq(App.Session.LastReplay.GetAttemptOutcome(), AttemptOutcome.OverBudget, "Bản ghi xem lại phân loại OverBudget");

        // Retry keeps the draft formation
        overResult.QaRetry();
        await Frames(3);
        var retryPrep = App.CurrentScreen as PreparationScreen;
        Check(retryPrep is not null, "Thử lại mở lại phòng chuẩn bị");
        CheckEq(retryPrep!.CurrentFormation.Count, 3, "Thử lại giữ nguyên đội hình nháp (3 cây)");
        CheckEq(FormationRules.TotalCost(retryPrep.CurrentFormation, App.Session.Db), 250, "Đội hình nháp sau thử lại vẫn tốn 250");

        // -------------------------------------------------------------
        // 6. Valid reference solution on giant-step (live) -> Victory + new Best
        // -------------------------------------------------------------
        App.ShowPreparation("giant-step", F(RefGiantStep));
        await Frames(3);
        var prepGiant = App.CurrentScreen as PreparationScreen;
        Check(prepGiant is not null, "Mở phòng chuẩn bị giant-step với lời giải tham chiếu");
        prepGiant!.QaSetTestMode(false);
        prepGiant.QaSetBrush(null);
        prepGiant.QaSetHover(null);
        await Frames(1);
        CheckEq(FormationRules.TotalCost(prepGiant.CurrentFormation, App.Session.Db), 200, "Lời giải tham chiếu giant-step có chi phí 200/250");
        Check(!prepGiant.StartButton.Disabled, "Nút bắt đầu mở cho lời giải hợp lệ");

        prepGiant.QaTryStart();
        var live = App.CurrentScreen as BattleScreen;
        Check(live is not null && !live.IsReplayMode, "Vào trận trực tiếp giant-step");
        live!.QaSetLivePaused(true);
        CheckEq(live.LiveSim!.TotalCost, 200.0, "Mô phỏng trực tiếp ghi nhận chi phí 200");
        Check(!live.LiveSim.AllowOverBudget, "Trận hợp lệ không bật cờ vượt ngân sách");

        live.QaStepLiveTo(684, spawnEffects: false);
        live.QaStepLiveTo(712, spawnEffects: true);
        await Frames(2);
        await Seconds(0.3);
        CheckEq(live.LiveSim.CurrentTick, 712, "Tua trận giant-step tới tick 712");
        Check(!live.LiveSim.IsFinished, "Trận giant-step chưa kết thúc ở tick 712");
        await Shot("09-battle-giant-step.png");

        live.QaCompleteLive();
        await Frames(4);
        var winResult = App.CurrentScreen as ResultScreen;
        Check(winResult is not null, "Màn kết quả chiến thắng hiển thị");
        await Seconds(0.45);
        Check(winResult!.HasNextLevelAction, "Nút màn tiếp theo hiện sau thắng hợp lệ có màn kế");
        await Shot("10-result-victory.png");

        var wr = App.Session.LastResult!;
        CheckEq(wr.Outcome, AttemptOutcome.Victory, "Kết quả lượt chơi là Victory");
        CheckEq(wr.Cost, 200, "Chi phí trận thắng giant-step");
        CheckEq(wr.Budget, 250, "Ngân sách giant-step");
        CheckEq(wr.Savings, 50, "Tiết kiệm 50 vàng");
        CheckEq(wr.BestCost, (int?)200, "BestCost giant-step được thiết lập 200");
        Check(wr.PreviousBest is null, "Trước trận giant-step chưa có kỷ lục");
        Check(wr.IsNewBest, "Trận thắng đầu tiên là kỷ lục mới");

        var giantRec = App.Session.GetRecord("giant-step")!;
        CheckEq(giantRec.BestCost, (int?)200, "Bản ghi giant-step lưu BestCost 200");
        CheckEq(giantRec.WinCount, 1, "giant-step có 1 thắng hợp lệ");
        CheckEq(giantRec.PlayCount, 1, "giant-step có 1 lượt chơi");
        CheckEq(giantRec.BestFormation.Count, 7, "Đội hình tốt nhất giant-step có 7 cây");

        var replay = App.Session.LastReplay!;
        CheckEq(replay.LevelId, "giant-step", "Bản ghi xem lại thuộc giant-step");
        CheckEq(replay.Outcome, BattleOutcome.Victory, "Bản ghi ghi nhận Victory");
        CheckEq(replay.TotalTicks, 1093, "Bản ghi dài 1093 tick");
        CheckEq(replay.Events.Count, 49, "Bản ghi có 49 sự kiện");
        CheckEq(replay.GetAttemptOutcome(), AttemptOutcome.Victory, "Bản ghi phân loại Victory hợp lệ");

        // -------------------------------------------------------------
        // 7. Replay: seeking, drag preview, determinism, natural playback
        // -------------------------------------------------------------
        winResult.QaOpenReplay();
        await Frames(2);
        var rb = App.CurrentScreen as BattleScreen;
        Check(rb is not null && rb.IsReplayMode, "Mở được màn xem lại từ màn kết quả");
        rb!.QaSetReplayPlaying(false);
        await Frames(1);
        var rp = rb.ReplayPlayer!;
        CheckEq(rp.MaxTick, 1093, "Trình xem lại biết tổng thời lượng 1093 tick");
        Check(rb.TimelineSlider is not null, "Thanh trượt thời gian tồn tại");
        Check(!rb.ReplayPlaying, "Đã tạm dừng phát lại");

        rb.QaReplaySeek(700);
        await Frames(2);
        await Seconds(0.3);
        CheckEq(rp.CurrentTick, 700, "Tua bản ghi tới tick 700");
        Check(Math.Abs(rb.TimelineSlider!.Value - 700) < 0.01, "Con trượt thời gian khớp tick 700");
        string sig700 = Signature(rp.Current);
        await Shot("11-replay.png");

        // Drag preview should not seek until the drag ends.
        rb.QaSetSliderDragging(true);
        rb.QaSliderPreview(300);
        await Frames(1);
        CheckEq(rp.CurrentTick, 700, "Kéo con trượt chỉ xem trước, chưa thay đổi mô phỏng");
        Check(Math.Abs(rb.TimelineSlider.Value - 300) < 0.01, "Con trượt hiển thị mốc xem trước 300");
        rb.QaEndSliderDrag(300);
        await Frames(1);
        CheckEq(rp.CurrentTick, 300, "Thả con trượt tua đúng tới tick 300");
        string sig300 = Signature(rp.Current);

        // Backward / forward seeking must reproduce identical states.
        rb.QaReplaySeek(700);
        CheckEq(Signature(rp.Current), sig700, "Tua tới rồi lùi về 300 rồi tiến lại 700 cho trạng thái giống hệt");
        rb.QaReplaySeek(300);
        CheckEq(Signature(rp.Current), sig300, "Tua lùi về 300 tái tạo đúng trạng thái cũ");
        rb.QaReplaySeek(0);
        CheckEq(rp.CurrentTick, 0, "Tua về đầu bản ghi");
        Check(rp.Current.Events.Count > 0 && rp.Current.Events.Count < 15, "Ở tick 0 chỉ có các sự kiện khởi tạo");
        Check(rp.Current.Events.All(e => e.Tick == 0), "Mọi sự kiện ở tick 0 đều có mốc tick bằng 0");

        rb.QaReplaySeek(rp.MaxTick);
        await Frames(1);
        CheckEq(rp.CurrentTick, 1093, "Tua tới cuối bản ghi");
        Check(rp.Current.IsFinished, "Mô phỏng xem lại kết thúc ở cuối bản ghi");
        CheckEq(rp.Current.Outcome, BattleOutcome.Victory, "Mô phỏng xem lại kết thúc với Victory");
        Check(EventsEqual(rp.Current.Events, replay.Events), "Sự kiện dựng lại khớp 100% nhật ký gốc");
        Check(!rb.ReplayPlaying, "Phát lại tự dừng khi ở cuối bản ghi");
        string sigFinal = Signature(rp.Current);

        // Natural accelerated playback from the beginning must end in the exact same state.
        rb.QaReplaySeek(0);
        rb.QaSetReplaySpeed(4.0);
        rb.QaSetReplayPlaying(true);
        Check(rb.ReplayPlaying, "Bật phát lại tự động từ đầu");
        int guard = 0;
        while (rb.ReplayPlaying && guard < 1500)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            guard++;
        }

        Check(!rb.ReplayPlaying, "Phát lại tự nhiên tự dừng khi hết bản ghi");
        CheckEq(rp.CurrentTick, 1093, "Phát lại tự nhiên đi hết 1093 tick");
        Check(EventsEqual(rp.Current.Events, replay.Events), "Phát lại tự nhiên tái tạo đúng toàn bộ sự kiện");
        CheckEq(Signature(rp.Current), sigFinal, "Chữ ký trạng thái cuối trùng khớp sau khi phát tự nhiên");

        // Pressing play at the very end restarts from the beginning.
        rb.QaSetReplayPlaying(true);
        Check(rb.ReplayPlaying && rp.CurrentTick == 0, "Bấm phát ở cuối bản ghi sẽ quay về đầu và phát lại");
        rb.QaSetReplayPlaying(false);
        await Frames(1);

        // Back from replay (opened from Result) returns to Result.
        rb.QaBack();
        await Frames(3);
        var backResult = App.CurrentScreen as ResultScreen;
        Check(backResult is not null, "Từ màn xem lại quay về màn kết quả");
        Check(backResult!.HasNextLevelAction, "Màn kết quả chiến thắng vẫn còn nút màn tiếp theo");

        // -------------------------------------------------------------
        // 8. Defeat with an empty formation on rush-hour
        // -------------------------------------------------------------
        App.ShowPreparation("rush-hour");
        await Frames(3);
        var emptyPrep = App.CurrentScreen as PreparationScreen;
        Check(emptyPrep is not null, "Mở phòng chuẩn bị rush-hour");
        CheckEq(emptyPrep!.CurrentFormation.Count, 0, "Màn rush-hour bắt đầu với đội hình trống");
        emptyPrep.QaSetTestMode(false);
        emptyPrep.QaTryStart();
        var defeatBattle = App.CurrentScreen as BattleScreen;
        Check(defeatBattle is not null && !defeatBattle.IsReplayMode, "Vào trận rush-hour với đội hình trống");
        defeatBattle!.QaCompleteLive();
        await Frames(4);
        var defeatResult = App.CurrentScreen as ResultScreen;
        Check(defeatResult is not null, "Màn kết quả thất bại hiển thị");
        await Seconds(0.45);
        Check(defeatResult!.HasNextLevelAction == false, "Thất bại không hiện nút màn tiếp theo");
        await Shot("12-result-defeat.png");

        var dr = App.Session.LastResult!;
        CheckEq(dr.Outcome, AttemptOutcome.Defeat, "Kết quả lượt chơi là Defeat");
        CheckEq(dr.Cost, 0, "Đội hình trống có chi phí 0");
        Check(dr.BestCost is null, "Thất bại không tạo BestCost");
        Check(!dr.IsNewBest, "Thất bại không phải kỷ lục mới");
        CheckEq(App.Session.LastReplay!.LevelId, "rush-hour", "Bản ghi xem lại thuộc rush-hour");
        CheckEq(App.Session.LastReplay.Outcome, BattleOutcome.Defeat, "Bản ghi ghi nhận Defeat");

        var rushRec = App.Session.GetRecord("rush-hour");
        Check(rushRec is not null, "Có bản ghi thống kê rush-hour");
        Check(rushRec!.BestCost is null, "rush-hour vẫn chưa có kỷ lục sau thất bại");
        CheckEq(rushRec.BestFormation.Count, 0, "Không có đội hình tốt nhất sau thất bại");
        CheckEq(rushRec.PlayCount, 1, "rush-hour có 1 lượt chơi");
        CheckEq(rushRec.WinCount, 0, "rush-hour có 0 thắng hợp lệ");
        CheckEq(rushRec.CombatWinCount, 0, "rush-hour có 0 thắng chiến đấu");
        CheckEq(rushRec.DefeatCount, 1, "rush-hour có 1 thất bại");
        CheckEq(rushRec.History.Count, 1, "Lịch sử rush-hour có 1 lượt");

        // -------------------------------------------------------------
        // 9. Final persistence audit (save + replay on disk)
        // -------------------------------------------------------------
        var persisted = App.Storage.LoadProgress();
        CheckEq(persisted.Levels.Count, 6, "Tệp lưu cuối cùng có đủ 6 màn");
        CheckEq(persisted.Levels["suburb-01"].BestCost, (int?)25, "suburb-01 trên đĩa: BestCost 25");
        CheckEq(persisted.Levels["two-lanes"].BestCost, (int?)50, "two-lanes trên đĩa: BestCost 50");
        CheckEq(persisted.Levels["leap-frog"].BestCost, (int?)75, "leap-frog trên đĩa: BestCost 75");
        CheckEq(persisted.Levels["shovel-crew"].BestCost, (int?)100, "shovel-crew trên đĩa: BestCost 100");
        CheckEq(persisted.Levels["giant-step"].BestCost, (int?)200, "giant-step trên đĩa: BestCost 200");
        Check(persisted.Levels["giant-step"].History.Count == 1, "giant-step trên đĩa có 1 lượt trong lịch sử");
        CheckEq(persisted.Levels["rush-hour"].BestCost, (int?)null, "rush-hour trên đĩa: chưa có kỷ lục");
        CheckEq(persisted.Levels["rush-hour"].DefeatCount, 1, "rush-hour trên đĩa: 1 thất bại");
        CheckEq(persisted.Levels["suburb-01"].History.Count, 2, "suburb-01 trên đĩa: 2 lượt trong lịch sử");
        CheckEq(persisted.Levels["suburb-01"].History[0].Outcome, AttemptOutcome.OverBudget, "Lượt mới nhất của suburb-01 là OverBudget");
        CheckEq(persisted.Levels["giant-step"].History[0].Outcome, AttemptOutcome.Victory, "Lượt mới nhất của giant-step là Victory");

        var diskReplay = App.Storage.LoadLastReplay();
        Check(diskReplay is not null, "Đọc lại được bản ghi xem lại cuối từ đĩa");
        CheckEq(diskReplay?.LevelId, "rush-hour", "Bản ghi trên đĩa thuộc trận vừa kết thúc (rush-hour)");
        CheckEq(diskReplay?.Outcome, BattleOutcome.Defeat, "Bản ghi trên đĩa ghi nhận Defeat");
        Check(diskReplay is not null && EventsEqual(diskReplay.Events, App.Session.LastReplay.Events), "Sự kiện trong bản ghi trên đĩa khớp bản ghi trong bộ nhớ");
    }

    // ---------------------------------------------------------------------
    // Helpers
    // ---------------------------------------------------------------------

    private static string ResolveOutputDir(string dir)
    {
        if (dir.StartsWith("user://", StringComparison.Ordinal) || dir.StartsWith("res://", StringComparison.Ordinal))
        {
            return ProjectSettings.GlobalizePath(dir);
        }

        return Path.IsPathRooted(dir) ? dir : Path.GetFullPath(dir);
    }

    private static List<FormationEntry> F(string spec)
    {
        return spec.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(part => part.Split(':'))
            .Select(bits => new FormationEntry(Enum.Parse<PlantKind>(bits[0]), int.Parse(bits[1], CultureInfo.InvariantCulture), int.Parse(bits[2], CultureInfo.InvariantCulture)))
            .ToList();
    }

    private void Seed(string levelId, string spec, int expectedBest, DateTime whenUtc)
    {
        var level = App.Session.Db.GetLevel(levelId);
        var sim = new SimEngine(App.Session.Db, level, F(spec), allowOverBudget: false);
        sim.RunToEnd();
        CheckEq(sim.Outcome, BattleOutcome.Victory, $"Mồi {levelId}: lời giải tham chiếu thắng trận");
        var result = App.Session.CommitBattle(sim, whenUtc);
        CheckEq(result.Outcome, AttemptOutcome.Victory, $"Mồi {levelId}: kết quả là Victory hợp lệ");
        CheckEq(result.BestCost, (int?)expectedBest, $"Mồi {levelId}: BestCost = {expectedBest}");
        Check(result.IsNewBest, $"Mồi {levelId}: thiết lập kỷ lục mới");
    }

    private async Task Frames(int count = 2)
    {
        for (int i = 0; i < count; i++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }

    private async Task Seconds(double seconds)
    {
        await ToSignal(GetTree().CreateTimer(seconds, processAlways: true), SceneTreeTimer.SignalName.Timeout);
    }

    private async Task Shot(string fileName)
    {
        await Frames(2);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture().GetImage();
        string path = Path.Combine(_outDir, fileName);
        var error = image.SavePng(path);
        Check(error == Error.Ok, $"Lưu ảnh {fileName} ({image.GetWidth()}×{image.GetHeight()})");
        if (error == Error.Ok)
        {
            _shotCount++;
            Log($"SHOT {fileName} {image.GetWidth()}x{image.GetHeight()}");
        }
    }

    private void Check(bool condition, string description)
    {
        _checkCount++;
        if (condition)
        {
            Log("PASS " + description);
            return;
        }

        _failures.Add(description);
        Log("FAIL " + description);
        GD.PrintErr("QA FAIL: " + description);
    }

    private void CheckEq<T>(T actual, T expected, string description)
    {
        bool equal = EqualityComparer<T>.Default.Equals(actual, expected);
        Check(equal, equal ? description : $"{description} — thực tế: {actual}, mong đợi: {expected}");
    }

    private void Log(string line)
    {
        _report.Add(line);
        if (line.StartsWith("PASS ", StringComparison.Ordinal)) return;
        GD.Print(line);
    }

    /// <summary>Compact state fingerprint used to compare replay states across seeks and playback.</summary>
    private static string Signature(SimEngine sim)
    {
        var inv = CultureInfo.InvariantCulture;
        string zombies = string.Join("|", sim.Zombies.Where(z => z.IsAlive)
            .Select(z => $"{z.Id}@{z.X.ToString("0.0000", inv)}:{z.Hp.ToString("0.###", inv)}:{z.State}"));
        string plants = string.Join("|", sim.Plants.Where(p => p.IsAlive)
            .Select(p => $"{p.Id}@{p.Row},{p.Col}:{p.Hp.ToString("0.###", inv)}:{p.Armed}"));
        string projectiles = string.Join("|", sim.Projectiles.Where(p => p.Active)
            .Select(p => $"{p.Id}@{p.X.ToString("0.0000", inv)}"));
        var tail = sim.Events.Skip(Math.Max(0, sim.Events.Count - 4))
            .Select(e => $"{e.Tick}:{e.Type}:{e.Message}");
        return string.Join(";", new[]
        {
            sim.CurrentTick.ToString(inv),
            sim.Outcome.ToString(),
            sim.Events.Count.ToString(inv),
            sim.AliveZombieCount.ToString(inv),
            zombies,
            plants,
            projectiles,
            string.Join("~", tail),
        });
    }

    private static bool EventsEqual(IReadOnlyList<SimEvent> a, IReadOnlyList<SimEvent> b)
    {
        if (a.Count != b.Count) return false;
        for (int i = 0; i < a.Count; i++)
        {
            if (a[i].Tick != b[i].Tick || a[i].Type != b[i].Type || a[i].Message != b[i].Message ||
                a[i].Value != b[i].Value || a[i].X != b[i].X || a[i].Row != b[i].Row || a[i].Col != b[i].Col)
            {
                return false;
            }
        }

        return true;
    }
}
