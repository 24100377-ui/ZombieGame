namespace BudgetDefense.Core.Models;

public enum PlantKind
{
	Peashooter,
	PotatoMine,
	WallNut,
	Blover,
	Jalapeno,
	CherryBomb,
}

public enum ZombieKind
{
	Normal,
	Jumper,
	Shoveler,
	Giant,
	Imp,
}

public enum ZombieState
{
	Moving,
	AttackingPlant,
	Jumping,
	Digging,
	Emerging,
	Throwing,
	Stunned,
	Recovering,
	Dead,
}

public enum BattleOutcome
{
	None,
	Victory,
	Defeat,
}

public enum DamageSource
{
	Pea,
	PotatoMine,
	Jalapeno,
	CherryBomb,
	BloverWind,
	PlantCollision,
	FlingImpact,
	ZombieAttack,
	Debug,
}

public enum SimEventType
{
	BattleStarted,
	ZombieSpawned,
	ZombieMoveStarted,
	ZombieStateChanged,
	ZombieAttackedPlant,
	ZombieDamaged,
	ZombieDied,
	ZombieBreached,
	ZombieJumpStarted,
	ZombieJumpLanded,
	ZombieDigStarted,
	ZombieImpThrown,
	ZombieEmerged,
	ZombieStunned,
	ZombieKnockedBack,
	PlantFired,
	PlantArmed,
	PlantTriggered,
	PlantExploded,
	PlantWind,
	PlantDamaged,
	PlantFlung,
	PlantCollision,
	PlantDestroyed,
	PlantConsumed,
	BattleEnded,
}

public enum AttemptOutcome
{
	Defeat,
	OverBudget,
	Victory,
}
