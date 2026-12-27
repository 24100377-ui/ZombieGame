using BudgetDefense.Core.Models;
using BudgetDefense.Core.Replay;
using BudgetDefense.Core.Save;
using BudgetDefense.Core.Serialization;
using Xunit;
using SimulationEngine = BudgetDefense.Core.Simulation.Simulation;

namespace BudgetDefense.Core.Tests;

public class ReplayAndSaveTests
{
    [Fact]
    public void Replay_Seek_And_Playback_Reconstruct_Exact_States_And_Events()
    {
        var level = TestWorld.Db.GetLevel("giant-step");
        var formation = TestWorld.F(
            (PlantKind.PotatoMine, 0, 4),
            (PlantKind.PotatoMine, 1, 7),
            (PlantKind.PotatoMine, 1, 6),
            (PlantKind.PotatoMine, 1, 5),
            (PlantKind.PotatoMine, 1, 4),
            (PlantKind.PotatoMine, 1, 2),
            (PlantKind.Blover, 2, 6));

        var original = new SimulationEngine(TestWorld.Db, level, formation);
        var signatures = new SortedDictionary<int, string> { [0] = original.GetStateSignature() };

        while (!original.IsFinished && original.CurrentTick < 60 * 180)
        {
            original.Step();
            if (original.CurrentTick % 60 == 0 || original.IsFinished)
            {
                signatures[original.CurrentTick] = original.GetStateSignature();
            }
        }

        Assert.Equal(BattleOutcome.Victory, original.Outcome);
        Assert.True(signatures.Count > 10);

        var fixedTime = new DateTime(2026, 12, 28, 8, 0, 0, DateTimeKind.Utc);
        var replay = ReplayRecord.FromSimulation(original, fixedTime);
        Assert.True(replay.Qualified);
        Assert.Equal(AttemptOutcome.Victory, replay.GetAttemptOutcome());
        Assert.Equal(original.CurrentTick, replay.TotalTicks);
        Assert.Equal(original.Events.Count, replay.Events.Count);
        Assert.Equal(original.Formation.Count, replay.Formation.Count);

        string json = ProgressService.SerializeReplay(replay);
        var loaded = ProgressService.DeserializeReplay(json);
        Assert.NotNull(loaded);
        Assert.Equal(replay.LevelId, loaded!.LevelId);
        Assert.Equal(replay.TotalTicks, loaded.TotalTicks);
        Assert.Equal(replay.Events.Count, loaded.Events.Count);

        var player = new ReplayPlayer(TestWorld.Db, loaded);
        Assert.Equal(signatures[0], player.Current.GetStateSignature());

        var checkpoints = signatures.ToList();
        foreach (var checkpoint in checkpoints)
        {
            player.Seek(checkpoint.Key);
            Assert.Equal(checkpoint.Key, player.CurrentTick);
            Assert.Equal(checkpoint.Value, player.Current.GetStateSignature());
        }

        // Seek backwards must reset and replay from tick 0.
        int middleTick = checkpoints[checkpoints.Count / 2].Key;
        player.Seek(middleTick);
        Assert.Equal(middleTick, player.CurrentTick);
        Assert.Equal(signatures[middleTick], player.Current.GetStateSignature());

        // Seeking to the end restores the final outcome and the complete event log.
        player.Seek(loaded.TotalTicks);
        Assert.Equal(loaded.Outcome, player.Current.Outcome);
        Assert.Equal((int)loaded.TotalCost, (int)player.Current.TotalCost);
        Assert.Equal(CoreJson.Serialize(loaded.Events), CoreJson.Serialize(player.Current.Events));
        Assert.False(player.AdvanceTick());
    }

    [Fact]
    public void Replay_Play_From_Start_With_AdvanceTick_Reaches_The_Same_Final_State()
    {
        var level = TestWorld.Db.GetLevel("rush-hour");
        var formation = TestWorld.ParseFormation(
            "PotatoMine:0:2,PotatoMine:0:6,PotatoMine:1:2,PotatoMine:1:6,PotatoMine:1:7,Jalapeno:2:2,PotatoMine:2:7");
        var original = new SimulationEngine(TestWorld.Db, level, formation);
        original.RunToEnd();
        var replay = ReplayRecord.FromSimulation(original, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));

        var player = new ReplayPlayer(TestWorld.Db, replay);
        int guard = 0;
        while (player.AdvanceTick() && guard < 100000)
        {
            guard++;
        }

        Assert.Equal(original.CurrentTick, player.CurrentTick);
        Assert.Equal(BattleOutcome.Victory, player.Current.Outcome);
        Assert.Equal(original.GetStateSignature(), player.Current.GetStateSignature());
        Assert.Equal(CoreJson.Serialize(replay.Events), CoreJson.Serialize(player.Current.Events));
        Assert.Equal(0, player.MaxTick - player.CurrentTick);
    }

    [Fact]
    public void Replay_Of_OverBudget_Victory_Is_Not_Qualified()
    {
        var level = new LevelDefinition
        {
            Id = "over-budget-replay",
            Name = "Vượt ngân sách",
            Rows = 3,
            Columns = 9,
            Budget = 100,
            Zombies = new List<ZombieSpawn> { new() { Kind = ZombieKind.Normal, Row = 1, Col = 8 } },
        };
        var formation = TestWorld.F(
            (PlantKind.Peashooter, 1, 3),
            (PlantKind.Peashooter, 1, 4));
        var sim = new SimulationEngine(TestWorld.Db, level, formation, allowOverBudget: true);
        sim.RunToEnd();

        Assert.Equal(BattleOutcome.Victory, sim.Outcome);
        Assert.True(sim.ExceedsBudget);

        var replay = ReplayRecord.FromSimulation(sim);
        Assert.False(replay.Qualified);
        Assert.Equal(AttemptOutcome.OverBudget, replay.GetAttemptOutcome());
    }

    [Fact]
    public void Progress_Updates_BestCost_Only_For_Valid_And_Cheaper_Victories()
    {
        var save = new SaveData();
        var level = new LevelDefinition { Id = "progress-level", Name = "Progress", Budget = 20 };
        var when = new DateTime(2026, 12, 28, 9, 0, 0, DateTimeKind.Utc);

        // 1. Combat victory but over budget: not qualified, no Best Cost.
        var r1 = ProgressService.RecordBattle(save, level, SyntheticReplay("progress-level", 20, 25, BattleOutcome.Victory, (PlantKind.Peashooter, 0, 0)), when);
        Assert.Equal(AttemptOutcome.OverBudget, r1.Outcome);
        Assert.False(r1.IsNewBest);
        Assert.Null(r1.BestCost);
        Assert.Null(r1.PreviousBest);
        Assert.Equal(5, r1.Overspend);
        Assert.Equal(0, r1.Savings);

        // 2. First valid victory sets the record.
        var firstValid = SyntheticReplay("progress-level", 20, 18, BattleOutcome.Victory, (PlantKind.WallNut, 0, 0));
        var r2 = ProgressService.RecordBattle(save, level, firstValid, when);
        Assert.Equal(AttemptOutcome.Victory, r2.Outcome);
        Assert.True(r2.IsNewBest);
        Assert.Equal(18, r2.BestCost);
        Assert.Null(r2.PreviousBest);
        Assert.Equal(2, r2.Savings);

        // 3. Equal cost is not a new record.
        var r3 = ProgressService.RecordBattle(save, level, SyntheticReplay("progress-level", 20, 18, BattleOutcome.Victory), when);
        Assert.False(r3.IsNewBest);
        Assert.Equal(18, r3.BestCost);
        Assert.Equal(18, r3.PreviousBest);

        // 4. More expensive valid victory does not replace the record.
        var r4 = ProgressService.RecordBattle(save, level, SyntheticReplay("progress-level", 20, 20, BattleOutcome.Victory), when);
        Assert.False(r4.IsNewBest);
        Assert.Equal(18, r4.BestCost);

        // 5. Strictly cheaper valid victory updates Best Cost AND Best Formation.
        var cheaperFormation = new[]
        {
            new FormationEntry(PlantKind.PotatoMine, 1, 2),
            new FormationEntry(PlantKind.PotatoMine, 1, 3),
        };
        var cheaper = new ReplayRecord
        {
            LevelId = "progress-level",
            Budget = 20,
            TotalCost = 15,
            Outcome = BattleOutcome.Victory,
            Formation = cheaperFormation.ToList(),
        };
        var r5 = ProgressService.RecordBattle(save, level, cheaper, when);
        Assert.True(r5.IsNewBest);
        Assert.Equal(15, r5.BestCost);
        Assert.Equal(18, r5.PreviousBest);

        var record = save.Levels["progress-level"];
        Assert.Equal(15, record.BestCost);
        Assert.Equal(cheaperFormation.Length, record.BestFormation.Count);
        Assert.Equal(cheaperFormation.Select(e => (e.Kind, e.Row, e.Col)), record.BestFormation.Select(e => (e.Kind, e.Row, e.Col)));

        // 6. Defeat and over-budget victory never change Best Cost or Best Formation.
        var r6 = ProgressService.RecordBattle(save, level, SyntheticReplay("progress-level", 20, 0, BattleOutcome.Defeat, (PlantKind.WallNut, 1, 1)), when);
        Assert.Equal(AttemptOutcome.Defeat, r6.Outcome);
        Assert.False(r6.IsNewBest);
        Assert.Equal(15, r6.BestCost);

        var r7 = ProgressService.RecordBattle(save, level, SyntheticReplay("progress-level", 20, 25, BattleOutcome.Victory, (PlantKind.Jalapeno, 2, 2)), when);
        Assert.Equal(AttemptOutcome.OverBudget, r7.Outcome);
        Assert.Equal(15, r7.BestCost);
        Assert.Equal(cheaperFormation.Length, record.BestFormation.Count);

        Assert.Equal(7, record.PlayCount);
        Assert.Equal(4, record.WinCount);          // valid victories only: steps 2, 3, 4, 5
        Assert.Equal(6, record.CombatWinCount);    // steps 1, 2, 3, 4, 5, 7
        Assert.Equal(2, record.OverBudgetCount);   // steps 1, 7
        Assert.Equal(1, record.DefeatCount);       // step 6
        Assert.Equal(7, record.History.Count);
        Assert.Equal(AttemptOutcome.OverBudget, record.History[0].Outcome);
        Assert.NotNull(record.LastPlayedUtc);
    }

    [Fact]
    public void Progress_History_Is_Capped_But_Counters_Keep_Counting()
    {
        var save = new SaveData();
        var level = new LevelDefinition { Id = "history-cap", Name = "Cap", Budget = 100 };
        for (int i = 0; i < 35; i++)
        {
            ProgressService.RecordBattle(save, level, SyntheticReplay("history-cap", 100, 0, BattleOutcome.Defeat));
        }

        var record = save.Levels["history-cap"];
        Assert.Equal(35, record.PlayCount);
        Assert.Equal(35, record.DefeatCount);
        Assert.Equal(ProgressService.MaxHistoryPerLevel, record.History.Count);
        Assert.Null(record.BestCost);
    }

    [Fact]
    public void Save_RoundTrip_Preserves_Records_And_Corrupt_Json_Returns_Empty_Save()
    {
        var save = new SaveData();
        var level = new LevelDefinition { Id = "save-level", Name = "Save", Budget = 100 };
        var replay = SyntheticReplay("save-level", 100, 25, BattleOutcome.Victory, (PlantKind.PotatoMine, 0, 4), (PlantKind.Blover, 1, 6));
        ProgressService.RecordBattle(save, level, replay, new DateTime(2026, 12, 28, 10, 0, 0, DateTimeKind.Utc));

        string json = ProgressService.SerializeSave(save);
        var loaded = ProgressService.DeserializeSave(json);

        var record = loaded.Levels["save-level"];
        Assert.Equal(1, record.PlayCount);
        Assert.Equal(1, record.WinCount);
        Assert.Equal(25, record.BestCost);
        Assert.Equal(2, record.BestFormation.Count);
        Assert.Contains("PotatoMine", json);
        Assert.Contains("Blover", json);

        Assert.Empty(ProgressService.DeserializeSave("not valid json {{{").Levels);
        Assert.Empty(ProgressService.DeserializeSave("null").Levels);
        Assert.Null(ProgressService.DeserializeReplay("not json"));
    }

    private static ReplayRecord SyntheticReplay(
        string levelId,
        int budget,
        int cost,
        BattleOutcome outcome,
        params (PlantKind Kind, int Row, int Col)[] plants)
    {
        var formation = TestWorld.F(plants);
        return new ReplayRecord
        {
            LevelId = levelId,
            LevelName = "Synthetic",
            Budget = budget,
            TotalCost = cost,
            Outcome = outcome,
            TotalTicks = 100,
            Duration = 100 / 60.0,
            Qualified = outcome == BattleOutcome.Victory && cost <= budget,
            Formation = formation,
            Events = new List<BudgetDefense.Core.Simulation.SimEvent>(),
        };
    }
}
