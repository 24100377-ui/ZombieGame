using BudgetDefense.Core.Models;
using BudgetDefense.Core.Simulation;
using SimEngine = BudgetDefense.Core.Simulation.Simulation;

namespace BudgetDefense.Core.Replay;

/// <summary>
/// Complete record of one deterministic battle. Playback recreates the simulation from the level,
/// the recorded formation and the simulation engine, so the event log is never a video/screenshot.
/// </summary>
public sealed class ReplayRecord
{
	public int Version { get; set; } = 1;
	public string LevelId { get; set; } = string.Empty;
	public string LevelName { get; set; } = string.Empty;
	public int Budget { get; set; }
	public int TotalCost { get; set; }
	public bool AllowOverBudget { get; set; }
	public bool Qualified { get; set; }
	public BattleOutcome Outcome { get; set; }
	public int TotalTicks { get; set; }
	public double Duration { get; set; }
	public string RecordedAtUtc { get; set; } = string.Empty;
	public List<FormationEntry> Formation { get; set; } = new();
	public List<SimEvent> Events { get; set; } = new();

	public AttemptOutcome GetAttemptOutcome()
	{
		if (Outcome != BattleOutcome.Victory) return AttemptOutcome.Defeat;
		return TotalCost <= Budget ? AttemptOutcome.Victory : AttemptOutcome.OverBudget;
	}

	public static ReplayRecord FromSimulation(SimEngine simulation, DateTime? recordedAtUtc = null)
	{
		var when = recordedAtUtc ?? DateTime.UtcNow;
		return new ReplayRecord
		{
			Version = 1,
			LevelId = simulation.Level.Id,
			LevelName = simulation.Level.Name,
			Budget = simulation.Budget,
			TotalCost = (int)simulation.TotalCost,
			AllowOverBudget = simulation.AllowOverBudget,
			Qualified = simulation.Outcome == BattleOutcome.Victory && simulation.TotalCost <= simulation.Budget,
			Outcome = simulation.Outcome,
			TotalTicks = simulation.CurrentTick,
			Duration = simulation.Time,
			RecordedAtUtc = when.ToString("o"),
			Formation = simulation.Formation.Select(e => e.Clone()).ToList(),
			Events = simulation.Events.Select(e => e.Clone()).ToList(),
		};
	}
}
