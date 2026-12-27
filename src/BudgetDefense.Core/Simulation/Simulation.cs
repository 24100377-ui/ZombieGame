using System.Globalization;
using System.Text;
using BudgetDefense.Core.Data;
using BudgetDefense.Core.Models;

namespace BudgetDefense.Core.Simulation;

/// <summary>
/// Deterministic lane-defense simulation. Pure C#: no Godot types are referenced here.
/// The simulation advances in fixed 1/60s ticks and processes entities in stable ID order.
/// </summary>
public sealed partial class Simulation
{
    public const double Dt = SimConstants.FixedDt;

    private readonly GameDatabase _db;
    private readonly List<PlantInstance> _plants = new();
    private readonly List<ZombieInstance> _zombies = new();
    private readonly List<ProjectileInstance> _projectiles = new();
    private readonly List<ZombieInstance> _pendingImps = new();
    private readonly PlantInstance?[,] _grid;
    private readonly List<FormationEntry> _formation;

    private int _nextPlantId = 1;
    private int _nextZombieId = 1;
    private int _nextProjectileId = 1;

    public Simulation(
        GameDatabase database,
        LevelDefinition level,
        IEnumerable<FormationEntry> formation,
        bool allowOverBudget = false)
    {
        _db = database;
        Level = level;

        var entries = formation.Select(e => e.Clone()).ToList();
        var errors = database.ValidateFormation(level, entries);
        if (errors.Count > 0)
        {
            throw new ArgumentException("Đội hình không hợp lệ: " + string.Join(" ", errors));
        }

        _formation = FormationRules.Normalize(entries);
        TotalCost = FormationRules.TotalCost(_formation, database);
        Budget = level.Budget;
        ExceedsBudget = TotalCost > Budget;
        AllowOverBudget = allowOverBudget;

        if (ExceedsBudget && !allowOverBudget)
        {
            throw new InvalidOperationException(
                $"Đội hình vượt ngân sách ({TotalCost}/{Budget}) và chế độ thử nghiệm đang tắt.");
        }

        _grid = new PlantInstance?[level.Rows, level.Columns];

        foreach (var entry in _formation)
        {
            var def = database.GetPlant(entry.Kind);
            var plant = new PlantInstance
            {
                Id = _nextPlantId++,
                Definition = def,
                Row = entry.Row,
                Col = entry.Col,
                Hp = def.MaxHp,
                MaxHp = def.MaxHp,
                Cooldown = def.FirstShotDelay,
            };
            _plants.Add(plant);
            _grid[entry.Row, entry.Col] = plant;
        }

        _events.Add(new SimEvent
        {
            Tick = 0,
            Time = 0,
            Type = SimEventType.BattleStarted,
            Message = $"Bắt đầu trận: {level.Name} — {_formation.Count} cây, chi phí {TotalCost}/{Budget}.",
            Value = TotalCost,
        });

        foreach (var spawn in level.Zombies)
        {
            var zombie = CreateZombie(database.GetZombie(spawn.Kind), spawn.Row, SimConstants.ZombieSpawnX(spawn), isFromGiant: false);
            _zombies.Add(zombie);
            InitialZombieCount++;

            Emit(
                SimEventType.ZombieSpawned,
                $"{zombie.Name} xuất hiện ở hàng {spawn.Row + 1}, cột {spawn.Col + 1}.",
                zombieId: zombie.Id,
                zombieKind: zombie.Kind,
                row: zombie.Row,
                col: spawn.Col,
                x: zombie.X);

            if (zombie.State == ZombieState.Moving)
            {
                Emit(
                    SimEventType.ZombieMoveStarted,
                    $"{zombie.Name} bắt đầu di chuyển.",
                    zombieId: zombie.Id,
                    zombieKind: zombie.Kind,
                    row: zombie.Row,
                    x: zombie.X);
            }
            else if (zombie.State == ZombieState.Emerging)
            {
                Emit(
                    SimEventType.ZombieStateChanged,
                    $"{zombie.Name} đang đào đất để trồi lên.",
                    zombieId: zombie.Id,
                    zombieKind: zombie.Kind,
                    row: zombie.Row,
                    x: zombie.X);
            }
        }

        if (_zombies.Count == 0)
        {
            Finish(BattleOutcome.Victory);
        }
    }

    public LevelDefinition Level { get; }
    public GameDatabase Database => _db;
    public IReadOnlyList<FormationEntry> Formation => _formation;
    public IReadOnlyList<PlantInstance> Plants => _plants;
    public IReadOnlyList<ZombieInstance> Zombies => _zombies;
    public IReadOnlyList<ProjectileInstance> Projectiles => _projectiles;
    public IReadOnlyList<SimEvent> Events => _events;
    private readonly List<SimEvent> _events = new();

    public int CurrentTick { get; private set; }
    public double Time => CurrentTick * Dt;
    public BattleOutcome Outcome { get; private set; } = BattleOutcome.None;
    public bool IsFinished => Outcome != BattleOutcome.None;
    public double TotalCost { get; }
    public int Budget { get; }
    public bool ExceedsBudget { get; }
    public bool AllowOverBudget { get; }
    public int InitialZombieCount { get; private set; }

    public int AliveZombieCount => _zombies.Count(z => z.IsAlive);
    public int RemainingZombieHp => (int)Math.Ceiling(_zombies.Where(z => z.IsAlive).Sum(z => z.Hp));

    /// <summary>Advances exactly one fixed tick. Calling this repeatedly always yields the same battle.</summary>
    public void Step()
    {
        if (IsFinished) return;

        CurrentTick++;
        UpdatePlants(Dt);
        UpdateProjectiles(Dt);
        UpdateZombies(Dt);
        FlushPendingImps();
        CleanupDead();

        if (Outcome == BattleOutcome.None)
        {
            CheckOutcome();
        }
    }

    /// <summary>Advances at most maxTicks and returns the number of ticks simulated.</summary>
    public int RunToEnd(int maxTicks = 60 * 300)
    {
        int steps = 0;
        while (!IsFinished && steps < maxTicks)
        {
            Step();
            steps++;
        }

        return steps;
    }

    public PlantInstance? GetPlantAt(int row, int col)
    {
        if (row < 0 || row >= Level.Rows || col < 0 || col >= Level.Columns) return null;
        var plant = _grid[row, col];
        return plant is { IsAlive: true } ? plant : null;
    }

    public PlantInstance? FindPlantById(int? id)
    {
        if (id is null) return null;
        foreach (var p in _plants)
        {
            if (p.Id == id.Value && p.IsAlive) return p;
        }

        return null;
    }

    public ZombieInstance? FindZombieById(int id)
    {
        foreach (var z in _zombies)
        {
            if (z.Id == id) return z;
        }

        return null;
    }

    private void CheckOutcome()
    {
        if (IsFinished) return;

        foreach (var zombie in _zombies)
        {
            if (zombie.IsAlive && zombie.X <= SimConstants.HomeX)
            {
                Breach(zombie);
                return;
            }
        }

        if (_zombies.All(z => !z.IsAlive))
        {
            Finish(BattleOutcome.Victory);
        }
    }

    private void Breach(ZombieInstance zombie)
    {
        if (IsFinished) return;

        Emit(
            SimEventType.ZombieBreached,
            $"{zombie.Name} đã vượt qua hàng phòng thủ và vào nhà!",
            zombieId: zombie.Id,
            zombieKind: zombie.Kind,
            row: zombie.Row,
            x: zombie.X);
        Finish(BattleOutcome.Defeat);
    }

    private void Finish(BattleOutcome outcome)
    {
        if (Outcome != BattleOutcome.None) return;
        Outcome = outcome;
        Emit(
            SimEventType.BattleEnded,
            outcome == BattleOutcome.Victory
                ? "Toàn bộ zombie và zombie con đã bị tiêu diệt!"
                : "Thất bại: có zombie đã vào nhà.",
            value: outcome == BattleOutcome.Victory ? TotalCost : null);
    }

    private bool ApplyDamage(ZombieInstance zombie, double amount, DamageSource source, int? sourcePlantId = null)
    {
        if (amount <= 0 || !zombie.CanBeDamagedBy(source)) return false;

        double actual = Math.Min(zombie.Hp, amount);
        zombie.Hp -= actual;
        if (zombie.Hp <= 0.000001)
        {
            zombie.Hp = 0;
        }

        Emit(
            SimEventType.ZombieDamaged,
            source == DamageSource.BloverWind
                ? $"{zombie.Name} bị gió thổi bay!"
                : $"{zombie.Name} nhận {actual:0} sát thương ({source.ToVietnamese()}).",
            zombieId: zombie.Id,
            zombieKind: zombie.Kind,
            plantId: sourcePlantId,
            row: zombie.Row,
            x: zombie.X,
            value: actual,
            source: source);

        if (zombie.Hp <= 0)
        {
            zombie.State = ZombieState.Dead;
            zombie.StateTimer = 0;
            zombie.TargetPlantId = null;
            Emit(
                SimEventType.ZombieDied,
                $"{zombie.Name} bị tiêu diệt bởi {source.ToVietnamese()}.",
                zombieId: zombie.Id,
                zombieKind: zombie.Kind,
                plantId: sourcePlantId,
                row: zombie.Row,
                x: zombie.X,
                source: source);
        }

        return true;
    }

    private void ApplyPlantDamage(PlantInstance plant, double amount, DamageSource source, ZombieInstance? attacker = null)
    {
        if (!plant.IsAlive || amount <= 0) return;

        double actual = Math.Min(plant.Hp, amount);
        plant.Hp = Math.Max(0, plant.Hp - actual);

        Emit(
            SimEventType.PlantDamaged,
            $"{plant.Name} nhận {actual:0} sát thương ({source.ToVietnamese()}).",
            plantId: plant.Id,
            plantKind: plant.Kind,
            zombieId: attacker?.Id,
            row: plant.Row,
            col: plant.Col,
            value: actual,
            source: source);

        if (plant.Hp <= 0.000001)
        {
            DestroyPlant(plant, source);
        }
    }

    private void DestroyPlant(PlantInstance plant, DamageSource source)
    {
        if (!plant.IsAlive) return;

        plant.IsAlive = false;
        ClearGridSlot(plant);
        Emit(
            SimEventType.PlantDestroyed,
            $"{plant.Name} đã bị phá hủy ({source.ToVietnamese()}).",
            plantId: plant.Id,
            plantKind: plant.Kind,
            row: plant.Row,
            col: plant.Col,
            source: source);
    }

    private void ConsumePlant(PlantInstance plant, string message)
    {
        if (!plant.IsAlive) return;

        plant.IsAlive = false;
        plant.TimesActivated++;
        ClearGridSlot(plant);
        Emit(
            SimEventType.PlantConsumed,
            message,
            plantId: plant.Id,
            plantKind: plant.Kind,
            row: plant.Row,
            col: plant.Col);
    }

    private void ClearGridSlot(PlantInstance plant)
    {
        if (plant.Row >= 0 && plant.Row < Level.Rows && plant.Col >= 0 && plant.Col < Level.Columns)
        {
            if (ReferenceEquals(_grid[plant.Row, plant.Col], plant))
            {
                _grid[plant.Row, plant.Col] = null;
            }
        }
    }

    private void CleanupDead()
    {
        for (int i = _plants.Count - 1; i >= 0; i--)
        {
            if (!_plants[i].IsAlive)
            {
                ClearGridSlot(_plants[i]);
                _plants.RemoveAt(i);
            }
        }

        _zombies.RemoveAll(z => !z.IsAlive);
        _projectiles.RemoveAll(p => !p.Active);
    }

    private void FlushPendingImps()
    {
        if (_pendingImps.Count == 0) return;
        _zombies.AddRange(_pendingImps);
        _pendingImps.Clear();
    }

    private SimEvent Emit(
        SimEventType type,
        string message,
        int? plantId = null,
        int? zombieId = null,
        int? otherPlantId = null,
        int? otherZombieId = null,
        PlantKind? plantKind = null,
        ZombieKind? zombieKind = null,
        int? row = null,
        int? col = null,
        int? toCol = null,
        double? x = null,
        double? value = null,
        DamageSource? source = null,
        bool? flag = null)
    {
        var evt = new SimEvent
        {
            Tick = CurrentTick,
            Time = Time,
            Type = type,
            Message = message,
            PlantId = plantId,
            ZombieId = zombieId,
            OtherPlantId = otherPlantId,
            OtherZombieId = otherZombieId,
            PlantKind = plantKind,
            ZombieKind = zombieKind,
            Row = row,
            Col = col,
            ToCol = toCol,
            X = x,
            Value = value,
            Source = source,
            Flag = flag,
        };
        _events.Add(evt);
        return evt;
    }

    /// <summary>
    /// A compact, culture-independent fingerprint of the full simulation state. Used by tests to prove
    /// determinism and replay equivalence.
    /// </summary>
    public string GetStateSignature()
    {
        var inv = CultureInfo.InvariantCulture;
        var sb = new StringBuilder();
        sb.Append("t=").Append(CurrentTick).Append(";o=").Append((int)Outcome).Append(";c=").Append(TotalCost).Append('|');

        foreach (var p in _plants)
        {
            sb.Append("P").Append(p.Id).Append(':').Append((int)p.Kind).Append(',')
                .Append(p.Row).Append(',').Append(p.Col).Append(',').Append(p.Hp.ToString("F3", inv)).Append(',')
                .Append(p.Armed ? 1 : 0).Append(p.IsTriggered ? 1 : 0).Append(p.IsAlive ? 1 : 0).Append(',')
                .Append(p.ArmTimer.ToString("F3", inv)).Append(',').Append(p.TriggerTimer.ToString("F3", inv)).Append(',')
                .Append(p.Cooldown.ToString("F3", inv)).Append(';');
        }

        foreach (var z in _zombies)
        {
            sb.Append("Z").Append(z.Id).Append(':').Append((int)z.Kind).Append(',')
                .Append(z.Row).Append(',').Append(z.X.ToString("F5", inv)).Append(',').Append(z.Hp.ToString("F3", inv)).Append(',')
                .Append((int)z.State).Append(',').Append(z.StateTimer.ToString("F4", inv)).Append(',')
                .Append(z.AttackTimer.ToString("F4", inv)).Append(',').Append(z.TargetPlantId?.ToString(inv) ?? "-").Append(',')
                .Append(z.JumpsLeft).Append(',').Append(z.JumpsUsed).Append(',').Append(z.JumpStartX.ToString("F4", inv)).Append(',').Append(z.JumpLandX.ToString("F4", inv)).Append(',')
                .Append(z.ShovelUsesLeft).Append(',').Append(z.ShovelCooldown.ToString("F4", inv)).Append(',').Append(z.ShovelUsesDone).Append(',')
                .Append(z.ThrowsLeft).Append(',').Append(z.ThrowsDone).Append(',').Append(z.ThrowCooldown.ToString("F4", inv)).Append(',')
                .Append(z.IsFromGiant ? 1 : 0).Append(';');
        }

        foreach (var pr in _projectiles)
        {
            sb.Append("R").Append(pr.Id).Append(':').Append(pr.Row).Append(',').Append(pr.X.ToString("F4", inv)).Append(',')
                .Append(pr.Damage.ToString("F1", inv)).Append(',').Append(pr.Active ? 1 : 0).Append(';');
        }

        return sb.ToString();
    }
}
