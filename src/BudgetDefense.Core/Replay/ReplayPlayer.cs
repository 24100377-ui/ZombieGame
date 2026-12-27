using BudgetDefense.Core.Data;
using SimEngine = BudgetDefense.Core.Simulation.Simulation;

namespace BudgetDefense.Core.Replay;

/// <summary>
/// Deterministic replay controller: replaying = building a fresh simulation from the stored formation
/// and stepping it. Seeking backwards resets the simulation and fast-forwards from tick 0.
/// </summary>
public sealed class ReplayPlayer
{
	public ReplayPlayer(GameDatabase database, ReplayRecord replay)
	{
		Database = database;
		Replay = replay;
		Reset();
	}

	public GameDatabase Database { get; }
	public ReplayRecord Replay { get; }
	public SimEngine Current { get; private set; } = null!;
	public int MaxTick => Replay.TotalTicks;
	public int CurrentTick => Current.CurrentTick;

	public void Reset()
	{
		var level = Database.GetLevel(Replay.LevelId);
		Current = new SimEngine(Database, level, Replay.Formation, allowOverBudget: true);
	}

	/// <summary>Repositions the simulation at an exact tick. Never seeks past the recorded end.</summary>
	public void Seek(int tick)
	{
		int target = Math.Clamp(tick, 0, MaxTick);

		if (target < Current.CurrentTick)
		{
			Reset();
		}

		while (Current.CurrentTick < target && !Current.IsFinished)
		{
			Current.Step();
		}
	}

	/// <summary>Advances one fixed tick. Returns false when the recorded end is already reached.</summary>
	public bool AdvanceTick()
	{
		if (Current.CurrentTick >= MaxTick || Current.IsFinished) return false;
		Current.Step();
		return true;
	}
}
