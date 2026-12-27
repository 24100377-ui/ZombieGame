using BudgetDefense.Core.Models;

namespace BudgetDefense.Core.Simulation;

/// <summary>
/// One entry in the deterministic event log. Replays store these events; the simulation engine itself
/// is deterministic, so replaying runs the engine again from the stored formation.
/// </summary>
public sealed class SimEvent
{
    public int Tick { get; set; }
    public double Time { get; set; }
    public SimEventType Type { get; set; }
    public string Message { get; set; } = string.Empty;

    public int? PlantId { get; set; }
    public int? ZombieId { get; set; }
    public int? OtherPlantId { get; set; }
    public int? OtherZombieId { get; set; }
    public PlantKind? PlantKind { get; set; }
    public ZombieKind? ZombieKind { get; set; }
    public int? Row { get; set; }
    public int? Col { get; set; }
    public int? ToCol { get; set; }
    public double? X { get; set; }
    public double? Value { get; set; }
    public DamageSource? Source { get; set; }
    public bool? Flag { get; set; }

    public SimEvent Clone() => (SimEvent)MemberwiseClone();

    public string TimeLabel
    {
        get
        {
            int totalSeconds = (int)Math.Floor(Time);
            int minutes = totalSeconds / 60;
            double seconds = Time - minutes * 60;
            return $"{minutes:00}:{seconds:00.0}";
        }
    }
}
