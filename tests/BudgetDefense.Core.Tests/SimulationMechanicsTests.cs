using BudgetDefense.Core.Models;
using BudgetDefense.Core.Serialization;
using BudgetDefense.Core.Simulation;
using Xunit;
using SimulationEngine = BudgetDefense.Core.Simulation.Simulation;

namespace BudgetDefense.Core.Tests;

public class SimulationMechanicsTests
{
    private static readonly (PlantKind, int, int)[] RushHourReference =
    {
        (PlantKind.PotatoMine, 0, 2),
        (PlantKind.PotatoMine, 0, 6),
        (PlantKind.PotatoMine, 1, 2),
        (PlantKind.PotatoMine, 1, 6),
        (PlantKind.PotatoMine, 1, 7),
        (PlantKind.Jalapeno, 2, 2),
        (PlantKind.PotatoMine, 2, 7),
    };

    [Fact]
    public void Peashooter_Kills_Normal_Zombie_And_Survives()
    {
        var level = TestWorld.Db.GetLevel("suburb-01");
        var sim = new SimulationEngine(TestWorld.Db, level, TestWorld.F((PlantKind.Peashooter, 1, 4)));

        sim.RunToEnd();

        Assert.Equal(BattleOutcome.Victory, sim.Outcome);
        Assert.Equal(100d, sim.TotalCost);
        Assert.False(sim.ExceedsBudget);
        Assert.Contains(sim.Events, e => e.Type == SimEventType.PlantFired);
        Assert.Contains(sim.Events, e => e.Type == SimEventType.ZombieDied && e.Source == DamageSource.Pea);
        var peashooter = Assert.Single(sim.Plants);
        Assert.Equal(120, peashooter.Hp, 3);
        Assert.Equal(0, sim.AliveZombieCount);
    }

    [Fact]
    public void PotatoMine_Does_Not_Trigger_At_Battle_Start_And_Respects_ArmTime()
    {
        var level = TestWorld.CustomLevel("arm-time", TestWorld.Z(ZombieKind.Normal, 1));
        var sim = TestWorld.Create(level, (PlantKind.PotatoMine, 1, 4));
        var mine = Assert.Single(sim.Plants);
        var zombie = Assert.Single(sim.Zombies);

        for (int i = 0; i < 299; i++) sim.Step();

        Assert.Equal(299, sim.CurrentTick);
        Assert.False(mine.Armed);
        Assert.False(mine.IsTriggered);
        Assert.Equal(100, zombie.Hp, 3);
        Assert.DoesNotContain(sim.Events, e => e.Type is SimEventType.PlantTriggered or SimEventType.PlantExploded);

        sim.Step(); // tick 300 = 5.0s
        Assert.Equal(300, sim.CurrentTick);
        Assert.True(mine.Armed);
        var armed = sim.Events.Single(e => e.Type == SimEventType.PlantArmed);
        Assert.Equal(300, armed.Tick);
        Assert.DoesNotContain(sim.Events, e => e.Type == SimEventType.PlantTriggered);

        sim.RunToEnd();
        Assert.Equal(BattleOutcome.Victory, sim.Outcome);
        var triggered = sim.Events.Single(e => e.Type == SimEventType.PlantTriggered);
        Assert.True(triggered.Tick > armed.Tick);
        Assert.Contains(sim.Events, e => e.Type == SimEventType.PlantExploded);
        Assert.Contains(sim.Events, e => e.Type == SimEventType.PlantConsumed);
    }

    [Fact]
    public void Jumper_Leaps_Over_Armed_Mine_And_Is_Immune_While_Airborne()
    {
        var level = TestWorld.CustomLevel("jump-over-mine", TestWorld.Z(ZombieKind.Jumper, 0));
        var sim = TestWorld.Create(level, (PlantKind.PotatoMine, 0, 4));

        sim.RunToEnd();

        Assert.Equal(BattleOutcome.Defeat, sim.Outcome);
        Assert.Contains(sim.Events, e => e.Type == SimEventType.PlantArmed);
        Assert.Contains(sim.Events, e => e.Type == SimEventType.ZombieJumpStarted);
        Assert.Contains(sim.Events, e => e.Type == SimEventType.ZombieJumpLanded);
        Assert.DoesNotContain(sim.Events, e => e.Type == SimEventType.PlantExploded);
        Assert.DoesNotContain(sim.Events, e => e.Type == SimEventType.ZombieDied);
    }

    [Fact]
    public void Blover_Kills_Jumper_With_Wind_And_Consumes_Itself()
    {
        var level = TestWorld.CustomLevel("blover-jumper", TestWorld.Z(ZombieKind.Jumper, 0));
        var sim = TestWorld.Create(level, (PlantKind.Blover, 0, 6));

        sim.RunToEnd();

        Assert.Equal(BattleOutcome.Victory, sim.Outcome);
        Assert.Equal(50d, sim.TotalCost);
        Assert.Contains(sim.Events, e => e.Type == SimEventType.PlantWind);
        Assert.Contains(sim.Events, e => e.Type == SimEventType.ZombieDied && e.Source == DamageSource.BloverWind);
        Assert.DoesNotContain(sim.Events, e => e.Type == SimEventType.ZombieJumpStarted);
        Assert.Empty(sim.Plants);
    }

    [Fact]
    public void Blover_Pushes_Normal_Back_By_At_Most_Three_Cells_Capped_At_Right_Edge()
    {
        var level = TestWorld.CustomLevel("blover-normal", TestWorld.Z(ZombieKind.Normal, 0));
        var sim = TestWorld.Create(level, (PlantKind.Blover, 0, 4));

        TestWorld.RunUntil(sim, () => sim.Events.Any(e => e.Type == SimEventType.PlantWind), 30);

        var knock = sim.Events.Single(e => e.Type == SimEventType.ZombieKnockedBack);
        var zombie = Assert.Single(sim.Zombies);
        Assert.InRange(knock.Value!.Value, 0.01, 3.0);
        Assert.Equal(8.75, knock.X!.Value, 4);
        // After wind resolves in the plant phase, the zombie still gets its normal movement step in the same tick.
        Assert.InRange(zombie.X, 8.73, 8.75);
        Assert.True(zombie.IsAlive);
        Assert.Empty(sim.Plants);
    }

    [Fact]
    public void Blover_Does_Not_Trigger_On_Or_Affect_Giant()
    {
        var level = TestWorld.CustomLevel("blover-giant", TestWorld.Z(ZombieKind.Giant, 0));
        var sim = TestWorld.Create(level, (PlantKind.Blover, 0, 6));

        sim.RunToEnd();

        Assert.Equal(BattleOutcome.Defeat, sim.Outcome);
        Assert.DoesNotContain(sim.Events, e => e.Type == SimEventType.PlantWind);
        Assert.DoesNotContain(sim.Events, e => e.Type == SimEventType.PlantTriggered);
        var blover = Assert.Single(sim.Plants);
        Assert.True(blover.IsAlive);
    }

    [Fact]
    public void Jalapeno_Triggers_Once_And_Damages_Every_Zombie_In_Its_Row_Only()
    {
        var level = TestWorld.CustomLevel(
            "jalapeno-row",
            TestWorld.Z(ZombieKind.Normal, 1, 8),
            TestWorld.Z(ZombieKind.Normal, 1, 6),
            TestWorld.Z(ZombieKind.Normal, 1, 4),
            TestWorld.Z(ZombieKind.Normal, 0, 8));
        var sim = TestWorld.Create(level, (PlantKind.Jalapeno, 1, 5));

        TestWorld.RunUntil(sim, () => sim.Events.Any(e => e.Type == SimEventType.PlantExploded), 30);

        var deaths = sim.Events.Where(e => e.Type == SimEventType.ZombieDied).ToList();
        Assert.Equal(3, deaths.Count);
        Assert.All(deaths, d => Assert.Equal(DamageSource.Jalapeno, d.Source));
        Assert.All(deaths, d => Assert.Equal(1, d.Row));
        var untouched = Assert.Single(sim.Zombies);
        Assert.Equal(0, untouched.Row);
        Assert.Equal(100, untouched.Hp, 3);
        Assert.Empty(sim.Plants);
        Assert.Contains(sim.Events, e => e.Type == SimEventType.PlantConsumed);
    }

    [Fact]
    public void CherryBomb_Hits_Only_Adjacent_Rows_And_Radius_Not_Jumping_Zombies()
    {
        var level = TestWorld.CustomLevel(
            "cherry-blast",
            TestWorld.Z(ZombieKind.Normal, 1, 5), // id 1: adjacent row, inside blast
            TestWorld.Z(ZombieKind.Normal, 0, 4), // id 2: same row, inside blast
            TestWorld.Z(ZombieKind.Normal, 2, 5), // id 3: two rows away, outside
            TestWorld.Z(ZombieKind.Normal, 1, 7)); // id 4: adjacent row but outside radius
        var sim = TestWorld.Create(level, (PlantKind.CherryBomb, 0, 5));

        TestWorld.RunUntil(sim, () => sim.Events.Any(e => e.Type == SimEventType.PlantExploded), 30);

        var deaths = sim.Events.Where(e => e.Type == SimEventType.ZombieDied).ToList();
        Assert.Equal(2, deaths.Count);
        Assert.All(deaths, d => Assert.Equal(DamageSource.CherryBomb, d.Source));
        Assert.Equal(new[] { 1, 2 }, deaths.Select(d => d.ZombieId!.Value).OrderBy(id => id).ToArray());
        Assert.Equal(new[] { 3, 4 }, sim.Zombies.Select(z => z.Id).OrderBy(id => id).ToArray());
        Assert.All(sim.Zombies, z => Assert.Equal(100, z.Hp, 3));
        Assert.Empty(sim.Plants);
    }

    [Fact]
    public void Shoveler_Emerges_Flings_Plant_Into_Empty_Cell_Then_Recovers_Moves_And_Attacks()
    {
        var level = TestWorld.CustomLevel("shovel-fling", TestWorld.Z(ZombieKind.Shoveler, 1));
        var sim = TestWorld.Create(level, (PlantKind.WallNut, 1, 3));

        TestWorld.RunUntil(sim, () => sim.Events.Any(e => e.Type == SimEventType.PlantFlung), 60);

        var flung = sim.Events.Single(e => e.Type == SimEventType.PlantFlung);
        Assert.Equal(3, flung.Col);
        Assert.Equal(2, flung.ToCol);
        var wall = sim.GetPlantAt(1, 2);
        Assert.NotNull(wall);
        Assert.Null(sim.GetPlantAt(1, 3));
        Assert.Equal(475, wall!.Hp, 3);
        Assert.Equal(2, wall.Col);
        var shoveler = Assert.Single(sim.Zombies);
        Assert.Equal(1, shoveler.ShovelUsesDone);
        Assert.Equal(ZombieState.Recovering, shoveler.State);
        Assert.True(shoveler.ShovelCooldown > 0);

        int indexOfFling = sim.Events.ToList().IndexOf(flung);
        TestWorld.RunUntil(sim, () => sim.Events.Skip(indexOfFling).Any(e => e.Type == SimEventType.ZombieAttackedPlant), 30);

        var after = sim.Events.Skip(indexOfFling).ToList();
        var move = after.First(e => e.Type == SimEventType.ZombieMoveStarted);
        var attack = after.First(e => e.Type == SimEventType.ZombieAttackedPlant);
        Assert.True(flung.Tick < move.Tick);
        Assert.True(move.Tick < attack.Tick);
        Assert.Equal(2, attack.Col);
        Assert.Equal(2, wall.Col);
        Assert.Equal(450, wall.Hp, 3);
    }

    [Fact]
    public void Shoveler_Collision_When_Destination_Occupied_Keeps_Both_Plants_And_Damages_Both()
    {
        var level = TestWorld.CustomLevel("shovel-collision", TestWorld.Z(ZombieKind.Shoveler, 1));
        var sim = TestWorld.Create(level, (PlantKind.WallNut, 1, 2), (PlantKind.WallNut, 1, 1));

        TestWorld.RunUntil(sim, () => sim.Events.Any(e => e.Type == SimEventType.PlantCollision), 60);

        var collision = sim.Events.Single(e => e.Type == SimEventType.PlantCollision);
        Assert.Equal(2, collision.Col);
        Assert.Equal(1, collision.ToCol);
        Assert.DoesNotContain(sim.Events, e => e.Type == SimEventType.PlantFlung);

        var target = sim.GetPlantAt(1, 2);
        var occupant = sim.GetPlantAt(1, 1);
        Assert.NotNull(target);
        Assert.NotNull(occupant);
        Assert.NotSame(target, occupant);
        Assert.Equal(2, target!.Col);
        Assert.Equal(1, occupant!.Col);
        Assert.Equal(460, target.Hp, 3);
        Assert.Equal(460, occupant.Hp, 3);
        Assert.Equal(target.Id, collision.PlantId);
        Assert.Equal(occupant.Id, collision.OtherPlantId);
        Assert.Equal(1, Assert.Single(sim.Zombies).ShovelUsesDone);
    }

    [Fact]
    public void Shoveler_Attacks_Normally_When_Blocking_Plant_Is_At_First_Column()
    {
        var level = TestWorld.CustomLevel("shovel-col0", TestWorld.Z(ZombieKind.Shoveler, 1));
        var sim = TestWorld.Create(level, (PlantKind.WallNut, 1, 0));

        TestWorld.RunUntil(sim, () => sim.Events.Any(e => e.Type == SimEventType.ZombieAttackedPlant), 90);

        Assert.DoesNotContain(sim.Events, e => e.Type is SimEventType.PlantFlung or SimEventType.PlantCollision or SimEventType.ZombieDigStarted);
        var wall = sim.GetPlantAt(1, 0);
        Assert.NotNull(wall);
        Assert.Equal(475, wall!.Hp, 3);
        Assert.Equal(0, Assert.Single(sim.Zombies).ShovelUsesDone);
        Assert.Equal(ZombieState.AttackingPlant, Assert.Single(sim.Zombies).State);
    }

    [Fact]
    public void Giant_Throws_Imp_Which_Counts_As_Alive_And_Must_Die_For_Victory()
    {
        var level = TestWorld.CustomLevel("giant-only", TestWorld.Z(ZombieKind.Giant, 0));
        var sim = TestWorld.Create(
            level,
            (PlantKind.PotatoMine, 0, 7),
            (PlantKind.PotatoMine, 0, 6),
            (PlantKind.PotatoMine, 0, 5),
            (PlantKind.PotatoMine, 0, 4),
            (PlantKind.PotatoMine, 0, 2));

        TestWorld.RunUntil(sim, () => sim.Events.Any(e => e.Type == SimEventType.ZombieImpThrown), 60);

        var thrown = sim.Events.Single(e => e.Type == SimEventType.ZombieImpThrown);
        var imp = Assert.Single(sim.Zombies, z => z.Kind == ZombieKind.Imp);
        Assert.Equal(2, sim.AliveZombieCount);
        Assert.True(imp.IsFromGiant);
        Assert.Equal(50, imp.Hp, 3);
        Assert.Equal(3.4, imp.X, 1);
        Assert.Equal(imp.Id, thrown.OtherZombieId);

        sim.RunToEnd();

        Assert.Equal(BattleOutcome.Victory, sim.Outcome);
        Assert.Equal(0, sim.AliveZombieCount);
        var impDeath = sim.Events.Single(e => e.Type == SimEventType.ZombieDied && e.ZombieKind == ZombieKind.Imp);
        var end = sim.Events.Last(e => e.Type == SimEventType.BattleEnded);
        Assert.True(impDeath.Tick > thrown.Tick);
        Assert.True(end.Tick >= impDeath.Tick);
    }

    [Fact]
    public void Giant_Imp_Lands_To_The_Right_Of_An_Occupied_Landing_Cell()
    {
        var level = TestWorld.CustomLevel("giant-occupied", TestWorld.Z(ZombieKind.Giant, 0));
        var sim = TestWorld.Create(level, (PlantKind.WallNut, 0, 3));

        TestWorld.RunUntil(sim, () => sim.Events.Any(e => e.Type == SimEventType.ZombieImpThrown), 60);

        var thrown = sim.Events.Single(e => e.Type == SimEventType.ZombieImpThrown);
        var imp = Assert.Single(sim.Zombies, z => z.Kind == ZombieKind.Imp);
        var wall = sim.GetPlantAt(0, 3);
        Assert.True(thrown.Flag);
        Assert.Equal(3, thrown.Col);
        Assert.Equal(3.6, thrown.X!.Value, 2);
        Assert.Equal(3.6, imp.X, 2);
        Assert.NotNull(wall);
        Assert.Equal(3, wall!.Col);
        Assert.Equal(500, wall.Hp, 3);
        Assert.Null(sim.GetPlantAt(0, 4));
    }

    [Fact]
    public void OverBudget_Formation_Is_Rejected_Unless_Test_Mode_Is_Enabled()
    {
        var level = TestWorld.Db.GetLevel("suburb-01");
        var tooExpensive = TestWorld.F(
            (PlantKind.Peashooter, 1, 3),
            (PlantKind.Peashooter, 1, 4));

        var ex = Assert.Throws<InvalidOperationException>(() =>
            new SimulationEngine(TestWorld.Db, level, tooExpensive));
        Assert.Contains("ngân sách", ex.Message, StringComparison.OrdinalIgnoreCase);

        var testMode = new SimulationEngine(TestWorld.Db, level, tooExpensive, allowOverBudget: true);
        Assert.True(testMode.ExceedsBudget);
        Assert.Equal(200d, testMode.TotalCost);
        Assert.Equal(100, testMode.Budget);
    }

    [Fact]
    public void Invalid_Formations_Are_Rejected()
    {
        var level = TestWorld.Db.GetLevel("suburb-01");

        Assert.Throws<ArgumentException>(() =>
            new SimulationEngine(TestWorld.Db, level, TestWorld.F(
                (PlantKind.WallNut, 1, 4),
                (PlantKind.WallNut, 1, 4)), allowOverBudget: true));

        Assert.Throws<ArgumentException>(() =>
            new SimulationEngine(TestWorld.Db, level, TestWorld.F(
                (PlantKind.WallNut, 3, 0)), allowOverBudget: true));

        Assert.Throws<ArgumentException>(() =>
            new SimulationEngine(TestWorld.Db, level, TestWorld.F(
                (PlantKind.WallNut, 0, 9)), allowOverBudget: true));
    }

    [Fact]
    public void Simulation_Is_Deterministic_And_Independent_Of_Input_Order()
    {
        var level = TestWorld.Db.GetLevel("rush-hour");

        var simA = new SimulationEngine(TestWorld.Db, level, TestWorld.F(RushHourReference));
        var reversed = RushHourReference.Reverse().ToArray();
        var simB = new SimulationEngine(TestWorld.Db, level, TestWorld.F(reversed));

        Assert.Equal(simA.GetStateSignature(), simB.GetStateSignature());
        Assert.Equal(
            simA.Formation.Select(x => (x.Kind, x.Row, x.Col)),
            simB.Formation.Select(x => (x.Kind, x.Row, x.Col)));

        int guard = 0;
        while (!simA.IsFinished && !simB.IsFinished && guard < 60 * 120)
        {
            simA.Step();
            simB.Step();
            if (guard % 30 == 0)
            {
                Assert.Equal(simA.GetStateSignature(), simB.GetStateSignature());
            }

            guard++;
        }

        Assert.Equal(BattleOutcome.Victory, simA.Outcome);
        Assert.Equal(simA.Outcome, simB.Outcome);
        Assert.Equal(simA.CurrentTick, simB.CurrentTick);
        Assert.Equal(simA.GetStateSignature(), simB.GetStateSignature());
        Assert.Equal(CoreJson.Serialize(simA.Events), CoreJson.Serialize(simB.Events));
        Assert.Equal(275d, simA.TotalCost);
    }

    [Fact]
    public void Simulation_Can_Run_Twice_With_Identical_Results()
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

        var first = new SimulationEngine(TestWorld.Db, level, formation);
        var second = new SimulationEngine(TestWorld.Db, level, formation);
        first.RunToEnd();
        second.RunToEnd();

        Assert.Equal(BattleOutcome.Victory, first.Outcome);
        Assert.Equal(first.GetStateSignature(), second.GetStateSignature());
        Assert.Equal(CoreJson.Serialize(first.Events), CoreJson.Serialize(second.Events));
    }

    [Fact]
    public void PotatoMine_Blast_Leaves_Shoveler_At_60_And_Giant_At_40_After_Three_Hits()
    {
        // 120 damage: Shoveler (180 HP) survives one blast with 60 HP and dies to a second mine.
        var shovelLevel = TestWorld.CustomLevel("mine-vs-shoveler", TestWorld.Z(ZombieKind.Shoveler, 1));
        var shovelSim = TestWorld.Create(shovelLevel, (PlantKind.PotatoMine, 1, 4), (PlantKind.PotatoMine, 1, 2));
        TestWorld.RunUntil(shovelSim, () => shovelSim.Events.Any(e => e.Type == SimEventType.PlantExploded), 60);
        var shoveler = Assert.Single(shovelSim.Zombies, z => z.Kind == ZombieKind.Shoveler);
        Assert.True(shoveler.IsAlive);
        Assert.Equal(60, shoveler.Hp, 3);
        var shovelHit = Assert.Single(shovelSim.Events, e => e.Type == SimEventType.ZombieDamaged && e.Source == DamageSource.PotatoMine);
        Assert.Equal(120, shovelHit.Value!.Value, 3);

        shovelSim.RunToEnd();
        Assert.Equal(BattleOutcome.Victory, shovelSim.Outcome);
        Assert.Equal(2, shovelSim.Events.Count(e => e.Type == SimEventType.PlantExploded));

        // Giant (400 HP) survives three mines (360 damage) with 40 HP; a fourth blast finishes it.
        var giantLevel = TestWorld.CustomLevel("mine-vs-giant", TestWorld.Z(ZombieKind.Giant, 0));
        var giantSim = TestWorld.Create(
            giantLevel,
            (PlantKind.PotatoMine, 0, 7),
            (PlantKind.PotatoMine, 0, 6),
            (PlantKind.PotatoMine, 0, 5),
            (PlantKind.PotatoMine, 0, 4),
            (PlantKind.PotatoMine, 0, 2));
        TestWorld.RunUntil(giantSim, () => giantSim.Events.Count(e => e.Type == SimEventType.ZombieDamaged && e.Source == DamageSource.PotatoMine && e.ZombieKind == ZombieKind.Giant) == 3, 60);
        var giant = Assert.Single(giantSim.Zombies, z => z.Kind == ZombieKind.Giant);
        Assert.True(giant.IsAlive);
        Assert.Equal(40, giant.Hp, 3);

        giantSim.RunToEnd();
        Assert.Equal(BattleOutcome.Victory, giantSim.Outcome);
        Assert.Equal(0, giantSim.AliveZombieCount);
        var giantHits = giantSim.Events
            .Where(e => e.Type == SimEventType.ZombieDamaged && e.Source == DamageSource.PotatoMine && e.ZombieId == giant.Id)
            .ToList();
        Assert.Equal(4, giantHits.Count);
        Assert.All(giantHits.Take(3), hit => Assert.Equal(120, hit.Value!.Value, 3));
        Assert.Equal(40, giantHits[3].Value!.Value, 3); // the killing blast only reports the 40 HP left
    }
}
