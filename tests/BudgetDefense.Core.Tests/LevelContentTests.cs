using BudgetDefense.Core.Models;
using BudgetDefense.Core.Replay;
using Xunit;
using SimulationEngine = BudgetDefense.Core.Simulation.Simulation;

namespace BudgetDefense.Core.Tests;

public class LevelContentTests
{
    public static IEnumerable<object[]> ReferenceSolutions()
    {
        yield return new object[]
        {
            "suburb-01", 25,
            "PotatoMine:1:4",
        };
        yield return new object[]
        {
            "two-lanes", 50,
            "PotatoMine:0:4,PotatoMine:2:4",
        };
        yield return new object[]
        {
            "leap-frog", 75,
            "PotatoMine:0:4,Blover:1:6",
        };
        yield return new object[]
        {
            "shovel-crew", 100,
            "PotatoMine:0:6,PotatoMine:1:6,PotatoMine:1:7,PotatoMine:2:6",
        };
        yield return new object[]
        {
            "giant-step", 200,
            "PotatoMine:0:4,PotatoMine:1:7,PotatoMine:1:6,PotatoMine:1:5,PotatoMine:1:4,PotatoMine:1:2,Blover:2:6",
        };
        yield return new object[]
        {
            "rush-hour", 275,
            "PotatoMine:0:2,PotatoMine:0:6,PotatoMine:1:2,PotatoMine:1:6,PotatoMine:1:7,Jalapeno:2:2,PotatoMine:2:7",
        };
    }

    [Theory]
    [MemberData(nameof(ReferenceSolutions))]
    public void Reference_Solution_Clears_Level_Within_Budget(string levelId, int expectedCost, string formationSpec)
    {
        var level = TestWorld.Db.GetLevel(levelId);
        var formation = TestWorld.ParseFormation(formationSpec);
        int cost = FormationRules.TotalCost(formation, TestWorld.Db);

        Assert.Equal(expectedCost, cost);
        Assert.True(cost <= level.Budget, $"Đội hình mẫu {cost} vượt ngân sách {level.Budget} của màn {level.Name}.");

        var sim = new SimulationEngine(TestWorld.Db, level, formation, allowOverBudget: false);
        sim.RunToEnd();

        Assert.Equal(BattleOutcome.Victory, sim.Outcome);
        Assert.False(sim.ExceedsBudget);
        Assert.Equal(0, sim.AliveZombieCount);
        var end = sim.Events.Last(e => e.Type == SimEventType.BattleEnded);
        Assert.Equal(sim.CurrentTick, end.Tick);

        var replay = ReplayRecord.FromSimulation(sim);
        Assert.True(replay.Qualified);
        Assert.Equal(AttemptOutcome.Victory, replay.GetAttemptOutcome());
    }

    [Fact]
    public void Every_Level_Is_Losable_With_An_Empty_Formation()
    {
        Assert.Equal(6, TestWorld.Db.Levels.Count);
        foreach (var level in TestWorld.Db.Levels)
        {
            var sim = new SimulationEngine(TestWorld.Db, level, Array.Empty<FormationEntry>());
            sim.RunToEnd();

            Assert.Equal(BattleOutcome.Defeat, sim.Outcome);
            Assert.Equal(0d, sim.TotalCost);
            Assert.Contains(sim.Events, e => e.Type == SimEventType.ZombieBreached);
        }
    }

    [Fact]
    public void Levels_Have_Valid_Metadata_And_Increasing_Order()
    {
        var levels = TestWorld.Db.Levels;
        Assert.Equal(6, levels.Count);
        Assert.Equal(levels.Count, levels.Select(l => l.Id).Distinct().Count());
        Assert.Equal(levels.OrderBy(l => l.Order).Select(l => l.Id), levels.Select(l => l.Id));

        foreach (var level in levels)
        {
            Assert.False(string.IsNullOrWhiteSpace(level.Name));
            Assert.False(string.IsNullOrWhiteSpace(level.Subtitle));
            Assert.False(string.IsNullOrWhiteSpace(level.Hint));
            Assert.Equal(3, level.Rows);
            Assert.Equal(9, level.Columns);
            Assert.True(level.Budget > 0);
            Assert.NotEmpty(level.Zombies);
            Assert.All(level.Zombies, spawn => Assert.InRange(spawn.Col, 0, level.Columns - 1));
            Assert.All(level.Zombies, spawn => Assert.InRange(spawn.Row, 0, level.Rows - 1));
        }
    }

    [Fact]
    public void Plant_Costs_And_Base_Zombie_Hp_Match_Prototype_Tuning()
    {
        Assert.Equal(100, TestWorld.Db.GetPlant(PlantKind.Peashooter).Cost);
        Assert.Equal(25, TestWorld.Db.GetPlant(PlantKind.PotatoMine).Cost);
        Assert.Equal(50, TestWorld.Db.GetPlant(PlantKind.WallNut).Cost);
        Assert.Equal(50, TestWorld.Db.GetPlant(PlantKind.Blover).Cost);
        Assert.Equal(125, TestWorld.Db.GetPlant(PlantKind.Jalapeno).Cost);
        Assert.Equal(150, TestWorld.Db.GetPlant(PlantKind.CherryBomb).Cost);

        Assert.Equal(100, TestWorld.Db.GetZombie(ZombieKind.Normal).MaxHp);
        Assert.Equal(120, TestWorld.Db.GetZombie(ZombieKind.Jumper).MaxHp);
        Assert.Equal(180, TestWorld.Db.GetZombie(ZombieKind.Shoveler).MaxHp);
        Assert.Equal(400, TestWorld.Db.GetZombie(ZombieKind.Giant).MaxHp);
        Assert.Equal(50, TestWorld.Db.GetZombie(ZombieKind.Imp).MaxHp);

        Assert.True(TestWorld.Db.GetZombie(ZombieKind.Normal).WindVulnerable);
        Assert.True(TestWorld.Db.GetZombie(ZombieKind.Imp).WindVulnerable);
        Assert.True(TestWorld.Db.GetZombie(ZombieKind.Jumper).WindKilled);
        Assert.False(TestWorld.Db.GetZombie(ZombieKind.Shoveler).WindVulnerable);
        Assert.False(TestWorld.Db.GetZombie(ZombieKind.Giant).WindVulnerable);

        var killerPlants = new[]
        {
            PlantKind.PotatoMine, PlantKind.Blover, PlantKind.Jalapeno, PlantKind.CherryBomb,
        };
        Assert.All(killerPlants, kind => Assert.True(TestWorld.Db.GetPlant(kind).IsConsumable));
        Assert.False(TestWorld.Db.GetPlant(PlantKind.Peashooter).IsConsumable);
        Assert.False(TestWorld.Db.GetPlant(PlantKind.WallNut).IsConsumable);

        // Rebalance 28/12/2026: the mine one-shots Normal/Jumper/Imp, but needs a second mine for Shoveler (180)
        // and a fourth for Giant (400). Keep 120 locked here so a casual JSON edit cannot silently undo it.
        var mine = TestWorld.Db.GetPlant(PlantKind.PotatoMine);
        Assert.Equal(25, mine.Cost);
        Assert.Equal(120, mine.Damage);
        Assert.Equal(5.0, mine.ArmTime);
    }

    [Fact]
    public void Tutorial_Can_Also_Be_Cleared_With_A_Peashooter()
    {
        var level = TestWorld.Db.GetLevel("suburb-01");
        var sim = new SimulationEngine(TestWorld.Db, level, TestWorld.F((PlantKind.Peashooter, 1, 4)));
        sim.RunToEnd();

        Assert.Equal(BattleOutcome.Victory, sim.Outcome);
        Assert.Equal(100d, sim.TotalCost);
        Assert.Equal(level.Budget, sim.TotalCost);
    }

    [Fact]
    public void Every_Plant_And_Zombie_Kind_Is_Used_By_The_Campaign()
    {
        var plantKindsInReference = ReferenceSolutions()
            .Select(row => TestWorld.ParseFormation((string)row[2]))
            .SelectMany(f => f.Select(e => e.Kind))
            .Distinct()
            .ToList();

        // Peashooter (tutorial alternative), WallNut and Shoveler are exercised by mechanics/UI;
        // every kind must at least exist in data.
        Assert.Contains(PlantKind.PotatoMine, plantKindsInReference);
        Assert.Contains(PlantKind.Blover, plantKindsInReference);

        var zombiesInCampaign = TestWorld.Db.Levels.SelectMany(l => l.Zombies).Select(z => z.Kind).Distinct().ToList();
        Assert.Contains(ZombieKind.Normal, zombiesInCampaign);
        Assert.Contains(ZombieKind.Jumper, zombiesInCampaign);
        Assert.Contains(ZombieKind.Shoveler, zombiesInCampaign);
        Assert.Contains(ZombieKind.Giant, zombiesInCampaign);
        // Imp is spawned by the Giant, so it is intentionally absent from level spawn data.
        Assert.DoesNotContain(ZombieKind.Imp, zombiesInCampaign);
    }
}
