using BudgetDefense.Core.Models;
using BudgetDefense.Core.Replay;
using BudgetDefense.Core.Serialization;

namespace BudgetDefense.Core.Save;

public static class ProgressService
{
    public const int MaxHistoryPerLevel = 30;

    /// <summary>
    /// Records one completed battle and updates Best Cost only for a valid (victory, within budget)
    /// attempt whose cost is strictly lower than the previous record.
    /// </summary>
    public static AttemptResult RecordBattle(SaveData save, LevelDefinition level, ReplayRecord replay, DateTime? nowUtc = null)
    {
        if (!save.Levels.TryGetValue(level.Id, out var record))
        {
            record = new LevelRecord();
            save.Levels[level.Id] = record;
        }

        var outcome = replay.GetAttemptOutcome();
        var when = (nowUtc ?? DateTime.UtcNow).ToString("o");

        record.PlayCount++;
        switch (outcome)
        {
            case AttemptOutcome.Victory:
                record.WinCount++;
                record.CombatWinCount++;
                break;
            case AttemptOutcome.OverBudget:
                record.CombatWinCount++;
                record.OverBudgetCount++;
                break;
            default:
                record.DefeatCount++;
                break;
        }

        record.LastPlayedUtc = when;

        int? previousBest = record.BestCost;
        bool isNewBest = false;
        if (outcome == AttemptOutcome.Victory && (record.BestCost is null || replay.TotalCost < record.BestCost.Value))
        {
            record.BestCost = replay.TotalCost;
            record.BestFormation = replay.Formation.Select(e => e.Clone()).ToList();
            isNewBest = true;
        }

        record.History.Insert(0, new AttemptRecord
        {
            LevelId = level.Id,
            AtUtc = when,
            Outcome = outcome,
            Cost = replay.TotalCost,
            Budget = replay.Budget,
            TotalTicks = replay.TotalTicks,
            PlantCount = replay.Formation.Count,
        });

        if (record.History.Count > MaxHistoryPerLevel)
        {
            record.History.RemoveRange(MaxHistoryPerLevel, record.History.Count - MaxHistoryPerLevel);
        }

        return new AttemptResult
        {
            Outcome = outcome,
            PreviousBest = previousBest,
            BestCost = record.BestCost,
            IsNewBest = isNewBest,
            Cost = replay.TotalCost,
            Budget = replay.Budget,
            Savings = Math.Max(0, replay.Budget - replay.TotalCost),
            Overspend = Math.Max(0, replay.TotalCost - replay.Budget),
        };
    }

    public static string SerializeSave(SaveData save) => CoreJson.Serialize(save);

    public static SaveData DeserializeSave(string json)
    {
        try
        {
            var save = CoreJson.Deserialize<SaveData>(json);
            save.Levels ??= new Dictionary<string, LevelRecord>(StringComparer.Ordinal);
            return save;
        }
        catch
        {
            return new SaveData();
        }
    }

    public static string SerializeReplay(ReplayRecord replay) => CoreJson.Serialize(replay);

    public static ReplayRecord? DeserializeReplay(string json)
    {
        try
        {
            return CoreJson.Deserialize<ReplayRecord>(json);
        }
        catch
        {
            return null;
        }
    }
}
