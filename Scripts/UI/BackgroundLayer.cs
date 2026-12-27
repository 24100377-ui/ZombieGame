using Godot;

namespace BudgetDefense.UI;

/// <summary>Full-rect procedural background with a deep garden gradient and soft organic shapes.</summary>
public partial class BackgroundLayer : Control
{
    private GradientTexture2D? _gradient;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Resized += QueueRedraw;

        var gradient = new Gradient
        {
            Colors = new[]
            {
                new Color("#05130F"),
                new Color("#0B2820"),
                new Color("#123B30"),
            },
            Offsets = new[] { 0.0f, 0.55f, 1.0f },
        };
        _gradient = new GradientTexture2D
        {
            Gradient = gradient,
            Width = 128,
            Height = 128,
            Fill = GradientTexture2D.FillEnum.Linear,
            FillFrom = new Vector2(0, 0),
            FillTo = new Vector2(1, 1),
        };
        QueueRedraw();
    }

    public override void _Draw()
    {
        var rect = new Rect2(Vector2.Zero, Size);
        if (_gradient is not null)
        {
            DrawTextureRect(_gradient, rect, false);
        }
        else
        {
            DrawRect(rect, UiColors.BgDeep);
        }

        float w = Size.X;
        float h = Size.Y;

        // Warm glow top-right and mint glow bottom-left.
        DrawCircle(new Vector2(w * 0.92f, h * 0.06f), Mathf.Min(w, h) * 0.34f, new Color(1f, 0.78f, 0.34f, 0.055f));
        DrawCircle(new Vector2(w * 0.08f, h * 0.97f), Mathf.Min(w, h) * 0.38f, new Color(0.38f, 0.89f, 0.71f, 0.05f));
        DrawCircle(new Vector2(w * 0.56f, h * 0.42f), Mathf.Min(w, h) * 0.28f, new Color(0.58f, 0.9f, 0.44f, 0.025f));

        // Subtle dotted texture in the upper-left, drawn cheaply.
        var dot = new Color(1, 1, 1, 0.035f);
        for (int y = 0; y < 6; y++)
        {
            for (int x = 0; x < 9; x++)
            {
                DrawCircle(new Vector2(46 + x * 26, 48 + y * 26), 1.6f, dot);
            }
        }

        // Soft concentric rings near bottom-right for depth.
        var ringColor = new Color(0.56f, 0.9f, 0.44f, 0.04f);
        for (int i = 0; i < 4; i++)
        {
            DrawArc(new Vector2(w * 0.97f, h * 0.98f), 150 + i * 68, 0, Mathf.Tau, 80, ringColor, 2.0f, true);
        }
    }
}
