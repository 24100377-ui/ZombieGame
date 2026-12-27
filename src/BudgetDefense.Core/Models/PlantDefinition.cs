namespace BudgetDefense.Core.Models;

/// <summary>
/// Data-driven definition for one plant kind. Fields that do not apply to a kind are simply ignored
/// by that kind's behavior, which keeps the JSON schema small and easy to extend.
/// </summary>
public sealed class PlantDefinition
{
	public PlantKind Kind { get; set; }
	public string Id { get; set; } = string.Empty;
	public string Name { get; set; } = string.Empty;
	public string Role { get; set; } = string.Empty;
	public string Description { get; set; } = string.Empty;
	public string Ability { get; set; } = string.Empty;
	public int Cost { get; set; }
	public bool BlocksZombies { get; set; }
	public double MaxHp { get; set; }

	// Peashooter
	public double AttackDamage { get; set; }
	public double AttackInterval { get; set; }
	public double FirstShotDelay { get; set; }
	public double ProjectileSpeed { get; set; }
	public double AttackRange { get; set; }

	// Potato Mine
	public double ArmTime { get; set; }

	// Trigger / area fields shared by consumables
	public double TriggerRange { get; set; }
	public double ActivationDelay { get; set; }
	public double Damage { get; set; }
	public double EffectRadius { get; set; }
	public double Knockback { get; set; }
	public double EffectForward { get; set; }
	public double EffectBackward { get; set; }

	public bool IsConsumable => Kind is PlantKind.PotatoMine or PlantKind.Blover
		or PlantKind.Jalapeno or PlantKind.CherryBomb;
}
