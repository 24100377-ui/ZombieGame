using BudgetDefense.Core.Models;

namespace BudgetDefense.Core.Save;

public sealed class SaveData
{
    public int Version { get; set; } = 1;
    public Dictionary<string, LevelRecord> Levels { get; set; } = new(StringComparer.Ordinal);
}

public sealed class LevelRecord
{
    /// <summary>Lowest cost among VALID victories only. Null until the first qualified clear.</summary>
    public int? BestCost { get; set; }
    public List<FormationEntry> BestFormation { get; set; } = new();
    public int PlayCount { get; set; }
    /// <summary>Number of qualified clears (victory + within budget).</summary>
    public int WinCount { get; set; }
    /// <summary>Victories in combat, including over-budget victories.</summary>
    public int CombatWinCount { get; set; }
    public int OverBudgetCount { get; set; }
    public int DefeatCount { get; set; }
    public string? LastPlayedUtc { get; set; }
    public List<AttemptRecord> History { get; set; } = new();
}

public sealed class AttemptRecord
{
    public string LevelId { get; set; } = string.Empty;
    public string AtUtc { get; set; } = string.Empty;
    public AttemptOutcome Outcome { get; set; }
    public int Cost { get; set; }
    public int Budget { get; set; }
    public int TotalTicks { get; set; }
    public int PlantCount { get; set; }
}

public sealed class AttemptResult
{
    public AttemptOutcome Outcome { get; init; }
    public int? PreviousBest { get; init; }
    public int? BestCost { get; init; }
    public bool IsNewBest { get; init; }
    public int Cost { get; init; }
    public int Budget { get; init; }
    public int Savings { get; init; }
    public int Overspend { get; init; }
}
