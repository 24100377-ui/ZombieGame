using BudgetDefense.Core.Models;

namespace BudgetDefense.Core.Simulation;

public sealed class ZombieInstance
{
    public int Id { get; internal set; }
    public ZombieDefinition Definition { get; internal set; } = null!;
    public ZombieKind Kind => Definition.Kind;
    public string Name => Definition.Name;
    public int Row { get; internal set; }
    public double X { get; internal set; }
    public double PrevX { get; internal set; }
    public double Hp { get; internal set; }
    public double MaxHp { get; internal set; }
    public ZombieState State { get; internal set; } = ZombieState.Moving;
    public double StateTimer { get; internal set; }
    public double StateDuration { get; internal set; }
    public double AttackTimer { get; internal set; }
    public int? TargetPlantId { get; internal set; }
    public bool IsFromGiant { get; internal set; }

    // Jumper
    public int JumpsLeft { get; internal set; }
    public int JumpsUsed { get; internal set; }
    public double JumpStartX { get; internal set; }
    public double JumpLandX { get; internal set; }

    // Shoveler
    public int ShovelUsesLeft { get; internal set; }
    public double ShovelCooldown { get; internal set; }
    public int ShovelUsesDone { get; internal set; }

    // Giant
    public int ThrowsLeft { get; internal set; }
    public int ThrowsDone { get; internal set; }
    public double ThrowCooldown { get; internal set; }

    public bool IsAlive => State != ZombieState.Dead && Hp > 0;

    public double HealthFraction => MaxHp <= 0 ? 0 : Math.Clamp(Hp / MaxHp, 0.0, 1.0);

    public double StateProgress
    {
        get
        {
            if (StateDuration <= 0) return 0.0;
            return Math.Clamp(1.0 - StateTimer / StateDuration, 0.0, 1.0);
        }
    }

    /// <summary>
    /// Emerging Shovelers are underground; Jumping zombies are airborne. Plant damage is ignored in
    /// both cases except for Blover's wind, which specifically removes airborne Jumpers.
    /// </summary>
    public bool CanBeDamagedBy(DamageSource source)
    {
        if (!IsAlive) return false;
        if (State == ZombieState.Emerging && source != DamageSource.Debug) return false;
        if (State == ZombieState.Jumping && source != DamageSource.BloverWind && source != DamageSource.Debug) return false;
        return true;
    }

    public bool CanBeTargetedByPlants => IsAlive && State != ZombieState.Emerging;
}
