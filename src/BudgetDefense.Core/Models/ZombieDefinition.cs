namespace BudgetDefense.Core.Models;

public sealed class ZombieDefinition
{
	public ZombieKind Kind { get; set; }
	public string Id { get; set; } = string.Empty;
	public string Name { get; set; } = string.Empty;
	public string Role { get; set; } = string.Empty;
	public string Description { get; set; } = string.Empty;
	public string Ability { get; set; } = string.Empty;
	public double MaxHp { get; set; }
	public double MoveSpeed { get; set; }
	public double AttackDamage { get; set; }
	public double AttackInterval { get; set; }

	/// <summary>Normal, Jumper and Imp are pushed by wind. Giant and Shoveler ignore it.</summary>
	public bool WindVulnerable { get; set; }

	/// <summary>Only airborne-specialist zombies (Jumper) are removed outright by wind.</summary>
	public bool WindKilled { get; set; }

	public JumpSettings? Jump { get; set; }
	public ShovelSettings? Shovel { get; set; }
	public GiantSettings? Giant { get; set; }
}

public sealed class JumpSettings
{
	public int MaxJumps { get; set; } = 1;
	public double Duration { get; set; } = 0.75;
	/// <summary>Distance ahead of the zombie at which it proactively leaps over the first plant.</summary>
	public double TriggerRange { get; set; } = 0.75;
	/// <summary>Landing position is plantColumn - LandingBack.</summary>
	public double LandingBack { get; set; } = 0.65;
}

public sealed class ShovelSettings
{
	public double EmergeTime { get; set; } = 1.25;
	public int MaxUses { get; set; } = 2;
	public double Cooldown { get; set; } = 6.0;
	public double Windup { get; set; } = 0.45;
	public double Recover { get; set; } = 0.65;
	public double FlingDamage { get; set; } = 25.0;
	public double CollisionDamage { get; set; } = 40.0;
}

public sealed class GiantSettings
{
	/// <summary>X positions (from right to left) at which the giant stops to throw an imp.</summary>
	public List<double> ThrowTriggerXs { get; set; } = new();
	public double Windup { get; set; } = 0.9;
	public double ThrowDistance { get; set; } = 2.6;
	public double ThrowCooldown { get; set; } = 0.8;
	public double MinLandingX { get; set; } = 0.25;
}
