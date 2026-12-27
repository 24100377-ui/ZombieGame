using BudgetDefense.Core.Models;

namespace BudgetDefense.Core.Simulation;

/// <summary>Fixed simulation constants. Gameplay tuning lives in Data/*.json, not here.</summary>
public static class SimConstants
{
    public const double FixedDt = 1.0 / 60.0;
    public const int TicksPerSecond = 60;

    /// <summary>A zombie spawns at spawnColumn + SpawnOffset (inside the right side of its cell).</summary>
    public const double SpawnOffset = 0.35;

    /// <summary>Horizontal gap at which a zombie reaches a blocking plant at integer column C (x = C + ContactRange).</summary>
    public const double ContactRange = 0.55;

    /// <summary>Home is the left edge of column 0. Crossing it loses the battle.</summary>
    public const double HomeX = -0.5;

    public const double PeaHitRadius = 0.22;

    public static double ZombieSpawnX(ZombieSpawn spawn) => spawn.Col + SpawnOffset + spawn.OffsetX;
}

public static class DamageSourceExtensions
{
    public static string ToVietnamese(this DamageSource source) => source switch
    {
        DamageSource.Pea => "đạn đậu",
        DamageSource.PotatoMine => "Khoai Tây Nổ",
        DamageSource.Jalapeno => "Ớt Lửa",
        DamageSource.CherryBomb => "Cherry Bomb",
        DamageSource.BloverWind => "Quạt",
        DamageSource.PlantCollision => "va chạm cây",
        DamageSource.FlingImpact => "cú hất",
        DamageSource.ZombieAttack => "zombie",
        _ => "hiệu ứng",
    };
}
