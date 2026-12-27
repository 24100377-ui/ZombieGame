using BudgetDefense.Core.Models;

namespace BudgetDefense.Core.Simulation;

public sealed class PlantInstance
{
    public int Id { get; internal set; }
    public PlantDefinition Definition { get; internal set; } = null!;
    public PlantKind Kind => Definition.Kind;
    public string Name => Definition.Name;
    public int Row { get; internal set; }
    public int Col { get; internal set; }
    public double Hp { get; internal set; }
    public double MaxHp { get; internal set; }
    public bool IsAlive { get; internal set; } = true;
    public bool BlocksZombies => Definition.BlocksZombies;

    // Potato Mine
    public bool Armed { get; internal set; }
    public double ArmTimer { get; internal set; }
    public double ArmProgress => Definition.ArmTime <= 0 ? 1.0 : Math.Clamp(ArmTimer / Definition.ArmTime, 0.0, 1.0);

    // Consumables
    public bool IsTriggered { get; internal set; }
    public double TriggerTimer { get; internal set; }
    public double TriggerDuration { get; internal set; }

    // Peashooter
    public double Cooldown { get; internal set; }

    public int TimesActivated { get; internal set; }

    public double HealthFraction => MaxHp <= 0 ? 0 : Math.Clamp(Hp / MaxHp, 0.0, 1.0);

    public double TriggerProgress
    {
        get
        {
            if (!IsTriggered || TriggerDuration <= 0) return IsTriggered ? 1.0 : 0.0;
            return Math.Clamp(1.0 - TriggerTimer / TriggerDuration, 0.0, 1.0);
        }
    }
}
