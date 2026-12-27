using System;
using System.Collections.Generic;
using System.Linq;
using BudgetDefense.Core.Data;
using BudgetDefense.Core.Models;
using BudgetDefense.Core.Replay;
using BudgetDefense.Core.Save;
using SimEngine = BudgetDefense.Core.Simulation.Simulation;

namespace BudgetDefense.App;

/// <summary>
/// UI-facing state shared across screens: content database, persistent records, per-level formation
/// drafts and the outcome of the most recent battle. Gameplay rules stay in BudgetDefense.Core.
/// </summary>
public sealed class GameSession
{
    private readonly Dictionary<string, List<FormationEntry>> _drafts = new(StringComparer.Ordinal);

    public GameSession(GameDatabase database, SaveService storage, SaveData save)
    {
        Db = database;
        Storage = storage;
        Save = save;
    }

    public GameDatabase Db { get; }
    public SaveService Storage { get; }
    public SaveData Save { get; private set; }

    public ReplayRecord? LastReplay { get; private set; }
    public AttemptResult? LastResult { get; private set; }
    public string? LastLevelId { get; private set; }

    /// <summary>Whether the internal over-budget test mode is currently enabled in Preparation.</summary>
    public bool TestMode { get; set; }

    public LevelRecord? GetRecord(string levelId)
    {
        return Save.Levels.TryGetValue(levelId, out var record) ? record : null;
    }

    public bool IsCleared(string levelId) => GetRecord(levelId)?.BestCost is not null;

    public int ClearedCount => Db.Levels.Count(l => IsCleared(l.Id));

    public int TotalBestSavings
    {
        get
        {
            int total = 0;
            foreach (var level in Db.Levels)
            {
                var record = GetRecord(level.Id);
                if (record?.BestCost is { } best && best <= level.Budget)
                {
                    total += level.Budget - best;
                }
            }

            return total;
        }
    }

    public int TotalPlayCount => Save.Levels.Values.Sum(r => r.PlayCount);

    public int TotalValidWins => Save.Levels.Values.Sum(r => r.WinCount);

    public List<FormationEntry> GetDraft(string levelId)
    {
        if (_drafts.TryGetValue(levelId, out var draft))
        {
            return draft.Select(e => e.Clone()).ToList();
        }

        return new List<FormationEntry>();
    }

    public void SetDraft(string levelId, IEnumerable<FormationEntry> formation)
    {
        _drafts[levelId] = formation.Select(e => e.Clone()).ToList();
    }

    public List<FormationEntry> GetBestFormation(string levelId)
    {
        var record = GetRecord(levelId);
        return record is null ? new List<FormationEntry>() : record.BestFormation.Select(e => e.Clone()).ToList();
    }

    /// <summary>Records a finished live battle once: replay, history, Best Cost (valid only) and disk save.</summary>
    public AttemptResult CommitBattle(SimEngine sim, DateTime? nowUtc = null)
    {
        var now = nowUtc ?? DateTime.UtcNow;
        var replay = ReplayRecord.FromSimulation(sim, now);
        var result = ProgressService.RecordBattle(Save, sim.Level, replay, now);

        LastReplay = replay;
        LastResult = result;
        LastLevelId = sim.Level.Id;

        Storage.SaveProgress(Save);
        Storage.SaveLastReplay(replay);
        return result;
    }

    public bool HasStoredReplay => LastReplay is not null;

    public void SetLastReplay(ReplayRecord replay)
    {
        LastReplay = replay;
        LastLevelId = replay.LevelId;
    }
}
