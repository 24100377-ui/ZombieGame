using Godot;

namespace BudgetDefense.App;

/// <summary>Base class for every routed screen. Screens are scene roots attached below Main's content layer.</summary>
public abstract partial class AppScreen : Control
{
    public Main App { get; set; } = null!;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        Build();
    }

    protected abstract void Build();
}
