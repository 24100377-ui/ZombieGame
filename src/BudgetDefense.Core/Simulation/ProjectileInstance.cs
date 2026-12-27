namespace BudgetDefense.Core.Simulation;

public sealed class ProjectileInstance
{
    public int Id { get; internal set; }
    public int OwnerPlantId { get; internal set; }
    public int Row { get; internal set; }
    public double X { get; internal set; }
    public double PrevX { get; internal set; }
    public double Speed { get; internal set; }
    public double Damage { get; internal set; }
    public double MaxX { get; internal set; }
    public bool Active { get; internal set; } = true;
}
