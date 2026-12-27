using System;
using System.Collections.Generic;
using BudgetDefense.Core.Models;
using Godot;

namespace BudgetDefense.UI;

public enum ArtIcon
{
    Coin,
    Trophy,
    Clock,
    Skull,
    Warning,
    Check,
    Flag,
    Shield,
    Play,
    Pause,
    Leaf,
    Trash,
    Spark,
}

public struct PlantLook
{
    public float Time;
    public bool Armed;
    public float ArmProgress;
    /// <summary>&lt; 0 when idle, otherwise 0..1 trigger charge for consumables.</summary>
    public float TriggerProgress;
    public float Health;

    public static PlantLook Ready => new()
    {
        Time = 0,
        Armed = true,
        ArmProgress = 1f,
        TriggerProgress = -1f,
        Health = 1f,
    };
}

public struct ZombieLook
{
    public float Time;
    public ZombieState State;
    /// <summary>0..1 progress through the current timed state.</summary>
    public float StateProgress;
    public float MovePhase;
    public bool NoShadow;

    public static ZombieLook Idle => new()
    {
        Time = 0,
        State = ZombieState.Moving,
        StateProgress = 0f,
        MovePhase = 0f,
    };
}

/// <summary>
/// Hand-drawn-in-code vector art for every plant, zombie and icon. Everything is drawn with simple
/// CanvasItem primitives so the game ships without external sprite assets and stays crisp at any scale.
/// Plant and zombie art uses a local coordinate system with the origin at the ground contact point
/// and y pointing up (negative y). Entities are roughly 100 units tall.
/// </summary>
public static class Art
{
    private static readonly Color Shadow = new(0.0f, 0.04f, 0.03f, 0.30f);
    private const float Deg2Rad = Mathf.Pi / 180f;

    // ---------------------------------------------------------------------
    // Public entry points
    // ---------------------------------------------------------------------

    // Every entity is drawn through an explicit base transform (position / rotation / scale). Some
    // entities add a small local offset while animating (bob, jitter, emerging), so the helpers below
    // compose that offset ON TOP of the base instead of overwriting it with DrawSetTransform. Calling
    // DrawSetTransform with an absolute local vector inside a badge or a transformed board used to
    // throw animated art (zombies, cherry bomb) to the CanvasItem origin at 1:1 scale.
    [ThreadStatic] private static Vector2 _basePos;
    [ThreadStatic] private static float _baseRot;
    [ThreadStatic] private static Vector2 _baseScale = Vector2.One;

    /// <summary>Draws a plant with its ground contact point at <paramref name="position"/>.</summary>
    public static void DrawPlantAt(CanvasItem g, PlantKind kind, PlantLook look, Vector2 position, float rotation = 0f, Vector2? scale = null)
    {
        _basePos = position;
        _baseRot = rotation;
        _baseScale = scale ?? Vector2.One;
        try
        {
            g.DrawSetTransform(_basePos, _baseRot, _baseScale);
            DrawPlant(g, kind, look);
        }
        finally
        {
            g.DrawSetTransform(Vector2.Zero, 0, Vector2.One);
            _basePos = Vector2.Zero;
            _baseRot = 0f;
            _baseScale = Vector2.One;
        }
    }

    /// <summary>Draws a zombie with its ground contact point at <paramref name="position"/>.</summary>
    public static void DrawZombieAt(CanvasItem g, ZombieKind kind, ZombieLook look, Vector2 position, float rotation = 0f, Vector2? scale = null)
    {
        _basePos = position;
        _baseRot = rotation;
        _baseScale = scale ?? Vector2.One;
        try
        {
            g.DrawSetTransform(_basePos, _baseRot, _baseScale);
            DrawZombie(g, kind, look);
        }
        finally
        {
            g.DrawSetTransform(Vector2.Zero, 0, Vector2.One);
            _basePos = Vector2.Zero;
            _baseRot = 0f;
            _baseScale = Vector2.One;
        }
    }

    /// <summary>
    /// Sets the active draw transform to the entity base plus a small animation offset expressed in
    /// the entity's own local units.
    /// </summary>
    private static void SetLocalOffset(CanvasItem g, Vector2 localOffset, float localRotation = 0f)
    {
        var scaled = new Vector2(localOffset.X * _baseScale.X, localOffset.Y * _baseScale.Y);
        g.DrawSetTransform(_basePos + scaled.Rotated(_baseRot), _baseRot + localRotation, _baseScale);
    }

    public static void DrawPlantIcon(CanvasItem g, PlantKind kind, Vector2 center, float size, float time = 0f, bool armed = true, float armProgress = 1f, float health = 1f)
    {
        float s = size / 130f;
        var look = PlantLook.Ready;
        look.Time = time;
        look.Armed = armed;
        look.ArmProgress = armProgress;
        look.Health = health;
        DrawPlantAt(g, kind, look, center + new Vector2(0, size * 0.30f), 0f, new Vector2(s, s));
    }

    public static void DrawZombieIcon(CanvasItem g, ZombieKind kind, Vector2 center, float size, float time = 0f)
    {
        float s = size / 130f;
        var look = ZombieLook.Idle;
        look.Time = time;
        DrawZombieAt(g, kind, look, center + new Vector2(0, size * 0.30f), 0f, new Vector2(s, s));
    }

    private static void DrawPlant(CanvasItem g, PlantKind kind, PlantLook look)
    {
        switch (kind)
        {
            case PlantKind.Peashooter: DrawPeashooter(g, look); break;
            case PlantKind.PotatoMine: DrawPotatoMine(g, look); break;
            case PlantKind.WallNut: DrawWallNut(g, look); break;
            case PlantKind.Blover: DrawBlover(g, look); break;
            case PlantKind.Jalapeno: DrawJalapeno(g, look); break;
            case PlantKind.CherryBomb: DrawCherryBomb(g, look); break;
        }
    }

    private static void DrawZombie(CanvasItem g, ZombieKind kind, ZombieLook look)
    {
        switch (kind)
        {
            case ZombieKind.Normal: DrawNormalZombie(g, look); break;
            case ZombieKind.Jumper: DrawJumperZombie(g, look); break;
            case ZombieKind.Shoveler: DrawShovelerZombie(g, look); break;
            case ZombieKind.Giant: DrawGiantZombie(g, look); break;
            case ZombieKind.Imp: DrawImpZombie(g, look); break;
        }
    }

    // ---------------------------------------------------------------------
    // Primitive helpers
    // ---------------------------------------------------------------------

    public static Color Hex(string hex, float alpha = 1f)
    {
        var c = new Color(hex);
        c.A = alpha;
        return c;
    }

    public static Color WithAlpha(Color c, float alpha) => new(c.R, c.G, c.B, alpha);

    private static void Poly(CanvasItem g, Color color, params Vector2[] pts)
    {
        g.DrawColoredPolygon(pts, color);
    }

    private static void Ellipse(CanvasItem g, Vector2 center, float rx, float ry, Color color, int segments = 28)
    {
        if (rx <= 0.01f || ry <= 0.01f) return;
        var pts = new Vector2[segments];
        for (int i = 0; i < segments; i++)
        {
            float a = Mathf.Tau * i / segments;
            pts[i] = center + new Vector2(Mathf.Cos(a) * rx, Mathf.Sin(a) * ry);
        }

        g.DrawColoredPolygon(pts, color);
    }

    private static void RRect(CanvasItem g, float x, float y, float w, float h, float r, Color color)
    {
        if (w <= 0.01f || h <= 0.01f) return;
        // Keep the radius strictly below half of each side so corner endpoints never coincide.
        r = Mathf.Min(r, Mathf.Min(w, h) * 0.5f - 0.25f);
        if (r <= 0.1f)
        {
            g.DrawRect(new Rect2(x, y, w, h), color);
            return;
        }

        var pts = new List<Vector2>(28);
        void Corner(float cx, float cy, float start)
        {
            for (int i = 0; i <= 6; i++)
            {
                float a = start + Mathf.Pi * 0.5f * i / 6f;
                pts.Add(new Vector2(cx + Mathf.Cos(a) * r, cy + Mathf.Sin(a) * r));
            }
        }

        Corner(x + w - r, y + r, -Mathf.Pi * 0.5f);
        Corner(x + w - r, y + h - r, 0f);
        Corner(x + r, y + h - r, Mathf.Pi * 0.5f);
        Corner(x + r, y + r, Mathf.Pi);
        g.DrawColoredPolygon(pts.ToArray(), color);
    }

    private static Vector2 Rot(Vector2 p, float angle)
    {
        float c = Mathf.Cos(angle);
        float s = Mathf.Sin(angle);
        return new Vector2(p.X * c - p.Y * s, p.X * s + p.Y * c);
    }

    /// <summary>A leaf-like shape growing from base toward base + length * (cos angle, sin angle).</summary>
    private static void Leaf(CanvasItem g, Vector2 basePos, float length, float width, float angle, Color color, Color? vein = null)
    {
        // 12 unique vertices: 7 along the upper edge (base -> tip) and 5 back along the lower edge.
        // (Repeating the base/tip vertices makes Godot's polygon triangulator reject the shape.)
        var pts = new Vector2[12];
        for (int i = 0; i <= 6; i++)
        {
            float t = i / 6f;
            float w = Mathf.Sin(Mathf.Pi * t) * width * (0.55f + 0.45f * t);
            pts[i] = Rot(new Vector2(length * t, -w), angle) + basePos;
        }

        for (int i = 5; i >= 1; i--)
        {
            float t = i / 6f;
            float w = Mathf.Sin(Mathf.Pi * t) * width * (0.55f + 0.45f * t);
            pts[12 - i] = Rot(new Vector2(length * t, w * 0.72f), angle) + basePos;
        }

        g.DrawColoredPolygon(pts, color);
        if (vein is { } v)
        {
            var a = basePos + Rot(new Vector2(length * 0.08f, 0), angle);
            var b = basePos + Rot(new Vector2(length * 0.86f, 0), angle);
            g.DrawLine(a, b, v, 1.8f, true);
        }
    }

    private static void GroundShadow(CanvasItem g, float rx = 36f, float ry = 10f, float y = 2f)
    {
        Ellipse(g, new Vector2(0, y), rx, ry, Shadow);
    }

    private static void Blush(CanvasItem g, float x, float y, float r, Color color)
    {
        Ellipse(g, new Vector2(x, y), r, r * 0.6f, color);
    }

    // ---------------------------------------------------------------------
    // Plants
    // ---------------------------------------------------------------------

    private static void DrawPeashooter(CanvasItem g, PlantLook look)
    {
        float t = look.Time;
        float bob = Mathf.Sin(t * 2.6f) * 1.8f;
        float recoil = look.TriggerProgress >= 0 ? look.TriggerProgress : 0;

        GroundShadow(g, 38, 11, 2);

        // Base leaves
        Leaf(g, new Vector2(-6, -4), 42, 11, Mathf.Pi + 0.18f, Hex("#3AA85A"), Hex("#256F41"));
        Leaf(g, new Vector2(8, -4), 44, 12, -0.16f, Hex("#46BC67"), Hex("#2B7D49"));
        Leaf(g, new Vector2(0, -6), 34, 9, -0.72f, Hex("#52C873"), Hex("#2F8850"));

        // Stem
        g.DrawLine(new Vector2(-1, 0), new Vector2(-2, -48 + bob), Hex("#26723D"), 15f, true);
        g.DrawLine(new Vector2(-2, -2), new Vector2(-3, -46 + bob), Hex("#48B560"), 9f, true);
        g.DrawLine(new Vector2(-5, -10), new Vector2(-6, -38 + bob), Hex("#7CD982"), 2.4f, true);

        var head = new Vector2(-2 - recoil * 6, -68 + bob);
        // Back leaf / sprout
        Leaf(g, head + new Vector2(-20, -18), 23, 8, -2.25f, Hex("#3CA45B"), Hex("#236B3D"));

        // Snout tube
        RRect(g, head.X + 8, head.Y - 11, 48 - recoil * 5, 25, 11, Hex("#1F6B3A"));
        RRect(g, head.X + 9, head.Y - 10, 45 - recoil * 5, 21, 10, Hex("#4BBE63"));
        RRect(g, head.X + 14, head.Y - 8, 34 - recoil * 4, 6, 3, Hex("#7FE086", 0.9f));
        // Muzzle opening
        Ellipse(g, new Vector2(head.X + 47 - recoil * 5, head.Y + 1), 10, 12, Hex("#17522C"));
        Ellipse(g, new Vector2(head.X + 48 - recoil * 5, head.Y + 1), 6.5f, 8, Hex("#0D371D"));

        // Head
        Ellipse(g, head, 31, 30, Hex("#1F6B3A"));
        Ellipse(g, head, 28.5f, 27.5f, Hex("#55C76B"));
        Ellipse(g, head + new Vector2(-8, -10), 13, 8, Hex("#8BE88D", 0.85f));
        Ellipse(g, head + new Vector2(9, 15), 16, 8, Hex("#3FA756", 0.55f));

        // Face
        Ellipse(g, head + new Vector2(5, -3), 8.5f, 9.5f, Hex("#F7FBF2"));
        Ellipse(g, head + new Vector2(7.5f, -2), 4.4f, 5.2f, Hex("#14261D"));
        Ellipse(g, head + new Vector2(9, -4), 1.6f, 1.8f, Hex("#FFFFFF"));
        g.DrawLine(head + new Vector2(-4, -13), head + new Vector2(13, -10), Hex("#246B3C"), 2.8f, true);
        Blush(g, head.X - 9, head.Y + 9, 6, Hex("#F28D7C", 0.5f));

        // Trigger glow
        if (recoil > 0)
        {
            g.DrawArc(head + new Vector2(0, 0), 40 + recoil * 4, 0, Mathf.Tau, 28, Hex("#B8FF8A", (1 - recoil) * 0.55f), 3f, true);
        }
    }

    private static void DrawPotatoMine(CanvasItem g, PlantLook look)
    {
        float t = look.Time;
        GroundShadow(g, 46, 12, 3);

        if (!look.Armed)
        {
            // Mostly buried dome
            Ellipse(g, new Vector2(0, -6), 42, 16, Hex("#3D2718"));
            Ellipse(g, new Vector2(0, -8), 38, 13, Hex("#5B3B24"));
            Ellipse(g, new Vector2(-1, -20 - Mathf.Sin(t * 2f) * 0.6f), 25, 19, Hex("#A9763D"));
            Ellipse(g, new Vector2(-1, -22), 22, 16, Hex("#D2A05A"));
            Ellipse(g, new Vector2(-8, -28), 8, 5, Hex("#EBC07F", 0.8f));
            // sleepy eyes
            g.DrawArc(new Vector2(-10, -22), 5, 0.15f, Mathf.Pi - 0.15f, 8, Hex("#4B2D18"), 2.4f, true);
            g.DrawArc(new Vector2(8, -22), 5, 0.15f, Mathf.Pi - 0.15f, 8, Hex("#4B2D18"), 2.4f, true);
            // little sprout
            g.DrawLine(new Vector2(0, -36), new Vector2(2, -46), Hex("#3E9B54"), 3f, true);
            Leaf(g, new Vector2(2, -46), 12, 5, -0.5f, Hex("#69D37B"), Hex("#2D7B44"));

            // arming progress arc
            float p = Mathf.Clamp(look.ArmProgress, 0f, 1f);
            if (p < 0.999f)
            {
                g.DrawArc(new Vector2(0, -14), 42, -Mathf.Pi * 0.5f, -Mathf.Pi * 0.5f + Mathf.Tau * p, 36, Hex("#FFC857"), 4.5f, true);
                g.DrawCircle(new Vector2(0, -14), 47, Hex("#FFC857", 0.10f));
            }
            else
            {
                g.DrawArc(new Vector2(0, -14), 42, 0, Mathf.Tau, 36, Hex("#FFC857", 0.4f + 0.25f * Mathf.Sin(t * 5)), 3f, true);
            }

            return;
        }

        bool charging = look.TriggerProgress >= 0;
        float pulse = charging ? Mathf.Sin(look.TriggerProgress * Mathf.Pi) : 0f;
        float blink = 0.55f + 0.45f * Mathf.Sin(t * 8f);

        // Dirt mound
        Ellipse(g, new Vector2(0, -2), 45, 13, Hex("#3D2718"));
        Ellipse(g, new Vector2(0, -5), 40, 10, Hex("#624026"));
        Ellipse(g, new Vector2(-26, -7), 8, 5, Hex("#7A5231"));
        Ellipse(g, new Vector2(27, -6), 7, 4, Hex("#7A5231"));

        // Potato body
        Ellipse(g, new Vector2(0, -31), 35, 29, Hex("#6F4726"));
        Ellipse(g, new Vector2(0, -32), 32.5f, 26.5f, Hex("#D6A25B"));
        Ellipse(g, new Vector2(-2, -22), 26, 14, Hex("#B98343", 0.65f));
        Ellipse(g, new Vector2(-11, -43), 13, 8, Hex("#EFC684", 0.75f));
        // potato spots
        Ellipse(g, new Vector2(21, -40), 3, 2, Hex("#9E6E3B", 0.7f));
        Ellipse(g, new Vector2(-24, -28), 2.5f, 1.8f, Hex("#9E6E3B", 0.7f));
        Ellipse(g, new Vector2(13, -18), 2, 1.5f, Hex("#9E6E3B", 0.7f));

        // Face
        Ellipse(g, new Vector2(-11, -34), 6.5f, 7.5f, Hex("#F8F3E4"));
        Ellipse(g, new Vector2(11, -34), 6.5f, 7.5f, Hex("#F8F3E4"));
        Ellipse(g, new Vector2(-9.5f, -33), 3.2f, 4f, Hex("#1D2B1F"));
        Ellipse(g, new Vector2(12.5f, -33), 3.2f, 4f, Hex("#1D2B1F"));
        g.DrawLine(new Vector2(-19, -45), new Vector2(-4, -40), Hex("#5B361D"), 3.2f, true);
        g.DrawLine(new Vector2(19, -45), new Vector2(4, -40), Hex("#5B361D"), 3.2f, true);
        g.DrawArc(new Vector2(0, -22), 9, 0.15f, Mathf.Pi - 0.15f, 10, Hex("#4B2D18"), 2.8f, true);

        // Detonator antenna
        g.DrawLine(new Vector2(4, -54), new Vector2(8, -68), Hex("#4D5B52"), 3.2f, true);
        g.DrawCircle(new Vector2(8, -70), 7, Hex("#7A2D2D"));
        g.DrawCircle(new Vector2(8, -70), 5, Hex("#FF5A4F").Lerp(Hex("#FFD166"), blink));
        g.DrawCircle(new Vector2(8, -70), 2, Hex("#FFF3D0", 0.85f));
        Leaf(g, new Vector2(20, -53), 14, 5, -0.9f, Hex("#5BC56D"), Hex("#2F8348"));

        if (charging)
        {
            g.DrawArc(new Vector2(0, -32), 44 + pulse * 5, 0, Mathf.Tau, 36, Hex("#FFD166", 0.55f + blink * 0.35f), 4f, true);
            g.DrawCircle(new Vector2(0, -32), 52 + pulse * 4, Hex("#FFC857", 0.10f + pulse * 0.10f));
        }
        else
        {
            // armed halo
            g.DrawArc(new Vector2(0, -32), 43, 0, Mathf.Tau, 36, Hex("#FFC857", 0.22f + blink * 0.12f), 2.5f, true);
        }
    }

    private static void DrawWallNut(CanvasItem g, PlantLook look)
    {
        float t = look.Time;
        float health = Mathf.Clamp(look.Health, 0f, 1f);
        GroundShadow(g, 40, 11, 2);
        float squash = Mathf.Sin(t * 1.7f) * 1.2f;

        // Body
        Ellipse(g, new Vector2(0, -47), 36, 47 + squash, Hex("#6E431F"));
        Ellipse(g, new Vector2(0, -47), 33.5f, 44.5f + squash, Hex("#C1834A"));
        Ellipse(g, new Vector2(-11, -62), 13, 23, Hex("#E0A25E", 0.8f));
        Ellipse(g, new Vector2(13, -30), 18, 16, Hex("#9E6636", 0.55f));
        // Texture ridges
        g.DrawArc(new Vector2(0, -47), 29, 0.25f, 1.15f, 14, Hex("#8A5A2E", 0.4f), 2f, true);
        g.DrawArc(new Vector2(0, -47), 26, 2.2f, 2.9f, 14, Hex("#8A5A2E", 0.35f), 2f, true);

        // Top nub
        RRect(g, -5, -96, 10, 12, 4, Hex("#8E5A2C"));

        // Face
        Ellipse(g, new Vector2(-11, -56), 7.5f, 9, Hex("#F8F3E4"));
        Ellipse(g, new Vector2(11, -56), 7.5f, 9, Hex("#F8F3E4"));
        Ellipse(g, new Vector2(-10, -55), 3.8f, 4.8f, Hex("#1D2B1F"));
        Ellipse(g, new Vector2(12, -55), 3.8f, 4.8f, Hex("#1D2B1F"));
        g.DrawCircle(new Vector2(-9, -57), 1.4f, Hex("#FFFFFF"));
        g.DrawCircle(new Vector2(13, -57), 1.4f, Hex("#FFFFFF"));
        g.DrawLine(new Vector2(-20, -68), new Vector2(-5, -65), Hex("#6B421F"), 3f, true);
        g.DrawLine(new Vector2(20, -68), new Vector2(5, -65), Hex("#6B421F"), 3f, true);
        Blush(g, -23, -43, 5, Hex("#DD7A63", 0.45f));
        Blush(g, 23, -43, 5, Hex("#DD7A63", 0.45f));

        if (health > 0.66f)
        {
            g.DrawArc(new Vector2(0, -43), 10, 0.15f, Mathf.Pi - 0.15f, 12, Hex("#5B361D"), 3f, true);
        }
        else if (health > 0.33f)
        {
            g.DrawLine(new Vector2(-8, -39), new Vector2(8, -39), Hex("#5B361D"), 3f, true);
            g.DrawLine(new Vector2(18, -80), new Vector2(26, -67), Hex("#6E431F"), 2.6f, true);
            g.DrawLine(new Vector2(26, -67), new Vector2(21, -61), Hex("#6E431F"), 2.2f, true);
        }
        else
        {
            g.DrawArc(new Vector2(0, -33), 9, Mathf.Pi + 0.25f, Mathf.Tau - 0.25f, 12, Hex("#5B361D"), 3f, true);
            // cracks
            g.DrawLine(new Vector2(-26, -75), new Vector2(-17, -63), Hex("#5B361D"), 2.8f, true);
            g.DrawLine(new Vector2(-17, -63), new Vector2(-23, -54), Hex("#5B361D"), 2.4f, true);
            g.DrawLine(new Vector2(20, -84), new Vector2(27, -71), Hex("#5B361D"), 2.8f, true);
            g.DrawLine(new Vector2(27, -71), new Vector2(23, -62), Hex("#5B361D"), 2.4f, true);
            g.DrawLine(new Vector2(10, -18), new Vector2(16, -27), Hex("#5B361D"), 2.4f, true);
            // band-aid
            g.DrawLine(new Vector2(-27, -34), new Vector2(-15, -28), Hex("#F4D8B0"), 5.5f, true);
            g.DrawCircle(new Vector2(-21, -31), 2.2f, Hex("#D89B6E"));
        }
    }

    private static void DrawBlover(CanvasItem g, PlantLook look)
    {
        float t = look.Time;
        bool active = look.TriggerProgress >= 0;
        float spin = t * (active ? 13f : 1.2f);
        float pulse = active ? Mathf.Sin(look.TriggerProgress * Mathf.Pi) : 0f;

        GroundShadow(g, 34, 9, 2);

        if (active)
        {
            g.DrawCircle(new Vector2(0, -62), 66 + pulse * 8, Hex("#8FF7DD", 0.08f + pulse * 0.06f));
        }

        // Base leaves
        Leaf(g, new Vector2(-2, -3), 34, 9, Mathf.Pi + 0.22f, Hex("#3DB996"), Hex("#1F7A65"));
        Leaf(g, new Vector2(2, -3), 34, 9, -0.22f, Hex("#57D8B4"), Hex("#268A73"));

        // Stem
        g.DrawLine(new Vector2(0, 0), new Vector2(0, -56), Hex("#1E6355"), 11f, true);
        g.DrawLine(new Vector2(0, -4), new Vector2(0, -54), Hex("#6FCBB6"), 6.5f, true);
        g.DrawCircle(new Vector2(0, -20), 6, Hex("#FFE08A"));
        g.DrawCircle(new Vector2(0, -20), 2.8f, Hex("#2A685B"));

        // Fan blades
        var hub = new Vector2(0, -66);
        for (int i = 0; i < 4; i++)
        {
            float a = spin + i * Mathf.Pi * 0.5f;
            var tip = hub + Rot(new Vector2(46, 0), a);
            var c1 = Hex("#E8FBF4");
            var c2 = Hex("#B7EEDD");
            var c3 = Hex("#8BDCC6");
            Leaf(g, hub + Rot(new Vector2(7, 0), a), 41, 13, a, i % 2 == 0 ? c1 : c2, c3);
            g.DrawCircle(tip, 3.5f, Hex("#FFFFFF", 0.85f));
        }

        // Hub
        g.DrawCircle(hub, 14, Hex("#1E6355"));
        g.DrawCircle(hub, 11, Hex("#8DE5CB"));
        g.DrawCircle(hub + new Vector2(-3, -3), 4, Hex("#D5FFF2", 0.85f));
        g.DrawCircle(hub + new Vector2(-4, 1), 1.7f, Hex("#133D35"));
        g.DrawCircle(hub + new Vector2(4, 1), 1.7f, Hex("#133D35"));
        g.DrawArc(hub + new Vector2(0, 3), 4, 0.2f, Mathf.Pi - 0.2f, 8, Hex("#133D35"), 1.5f, true);
    }

    private static void DrawJalapeno(CanvasItem g, PlantLook look)
    {
        float t = look.Time;
        bool active = look.TriggerProgress >= 0;
        float pulse = active ? Mathf.Sin(look.TriggerProgress * Mathf.Pi) : 0f;
        GroundShadow(g, 31, 9, 2);

        if (active)
        {
            for (int i = 0; i < 3; i++)
            {
                float off = (i - 1) * 17f;
                float wave = Mathf.Sin(t * 16f + i * 1.7f) * 4f;
                Leaf(g, new Vector2(off + wave, -26), 34 + pulse * 10, 11, -Mathf.Pi * 0.5f + (i - 1) * 0.15f, Hex("#FF8A3D", 0.85f), Hex("#FFD166", 0.8f));
                Leaf(g, new Vector2(off + wave, -24), 23 + pulse * 4, 8, -Mathf.Pi * 0.5f + (i - 1) * 0.2f, Hex("#FFE07A", 0.9f));
            }
        }

        // Stem
        g.DrawLine(new Vector2(2, -72), new Vector2(8, -92), Hex("#2D7A3F"), 6.5f, true);
        g.DrawLine(new Vector2(3, -74), new Vector2(8, -90), Hex("#55B963"), 3.5f, true);
        Leaf(g, new Vector2(6, -82), 22, 7, -0.55f, Hex("#5CC96D"), Hex("#2E7E44"));

        // Body (curvy pepper)
        Ellipse(g, new Vector2(-2, -43), 26, 38, Hex("#7C1820"));
        Ellipse(g, new Vector2(-3, -43), 23.5f, 35.5f, Hex("#E33F3C"));
        Ellipse(g, new Vector2(-12, -55), 7.5f, 18, Hex("#FF7A5E", 0.75f));
        Ellipse(g, new Vector2(9, -32), 11, 18, Hex("#B3282F", 0.55f));
        // curved tail tip
        Poly(g, Hex("#7C1820"), new Vector2(-15, -14), new Vector2(-6, -5), new Vector2(0, -9), new Vector2(-5, -22));
        Poly(g, Hex("#E33F3C"), new Vector2(-13, -14), new Vector2(-6, -7), new Vector2(-2, -9), new Vector2(-6, -20));

        // Face
        Ellipse(g, new Vector2(-12, -52), 7, 8.5f, Hex("#FFF8E7"));
        Ellipse(g, new Vector2(7, -52), 7, 8.5f, Hex("#FFF8E7"));
        Ellipse(g, new Vector2(-9.5f, -51), 3.3f, 4.2f, Hex("#231A13"));
        Ellipse(g, new Vector2(9.5f, -51), 3.3f, 4.2f, Hex("#231A13"));
        g.DrawLine(new Vector2(-21, -62), new Vector2(-4, -57), Hex("#5C1418"), 3.4f, true);
        g.DrawLine(new Vector2(17, -62), new Vector2(1, -57), Hex("#5C1418"), 3.4f, true);
        // grin
        RRect(g, -10, -42, 21, 9, 4, Hex("#65161B"));
        RRect(g, -7, -41, 15, 3, 1.5f, Hex("#FFF8E7"));
        if (active)
        {
            g.DrawArc(new Vector2(-2, -43), 40 + pulse * 5, 0, Mathf.Tau, 32, Hex("#FFB347", 0.7f), 4f, true);
        }
    }

    private static void DrawCherryBomb(CanvasItem g, PlantLook look)
    {
        float t = look.Time;
        bool active = look.TriggerProgress >= 0;
        float pulse = active ? Mathf.Sin(look.TriggerProgress * Mathf.Pi) : 0f;
        float jitter = active ? Mathf.Sin(t * 34f) * 2.2f : 0f;
        GroundShadow(g, 44, 11, 2);

        if (active)
        {
            g.DrawCircle(new Vector2(0, -42), 58 + pulse * 10, Hex("#FF6B5E", 0.10f + pulse * 0.10f));
        }

        SetLocalOffset(g, new Vector2(jitter, 0));

        // Stems
        g.DrawLine(new Vector2(-15, -56), new Vector2(0, -88), Hex("#2F6F3F"), 6f, true);
        g.DrawLine(new Vector2(17, -50), new Vector2(0, -88), Hex("#2F6F3F"), 6f, true);
        g.DrawLine(new Vector2(-15, -57), new Vector2(-1, -86), Hex("#58B967"), 3f, true);
        g.DrawLine(new Vector2(16, -51), new Vector2(1, -86), Hex("#58B967"), 3f, true);
        Leaf(g, new Vector2(0, -86), 28, 9, -0.45f, Hex("#63CE73"), Hex("#2F7C42"));

        // Left cherry
        var lc = new Vector2(-20, -37);
        Ellipse(g, lc, 27, 26, Hex("#771A26"));
        Ellipse(g, lc, 24.5f, 23.5f, Hex("#DD3B4D"));
        Ellipse(g, lc + new Vector2(-9, -9), 8, 5.5f, Hex("#FF8D95", 0.8f));
        Ellipse(g, lc + new Vector2(4, -5), 6.5f, 7.5f, Hex("#FFF8E7"));
        Ellipse(g, lc + new Vector2(14, -4), 6.5f, 7.5f, Hex("#FFF8E7"));
        Ellipse(g, lc + new Vector2(5.5f, -4), 3f, 3.8f, Hex("#231A13"));
        Ellipse(g, lc + new Vector2(15.5f, -4), 3f, 3.8f, Hex("#231A13"));
        g.DrawLine(lc + new Vector2(-2, -14), lc + new Vector2(11, -11), Hex("#5C1418"), 3f, true);
        g.DrawLine(lc + new Vector2(20, -13), lc + new Vector2(9, -11), Hex("#5C1418"), 3f, true);
        g.DrawArc(lc + new Vector2(9, 7), 7, Mathf.Pi + 0.2f, Mathf.Tau - 0.2f, 10, Hex("#5C1418"), 2.8f, true);

        // Right cherry
        var rc = new Vector2(20, -31);
        Ellipse(g, rc, 26, 25, Hex("#771A26"));
        Ellipse(g, rc, 23.5f, 22.5f, Hex("#F0525F"));
        Ellipse(g, rc + new Vector2(-8, -8), 7.5f, 5, Hex("#FF9AA2", 0.8f));
        Ellipse(g, rc + new Vector2(-6, -4), 6.5f, 7.5f, Hex("#FFF8E7"));
        Ellipse(g, rc + new Vector2(5, -4), 6.5f, 7.5f, Hex("#FFF8E7"));
        Ellipse(g, rc + new Vector2(-4.5f, -4), 3f, 3.8f, Hex("#231A13"));
        Ellipse(g, rc + new Vector2(6.5f, -4), 3f, 3.8f, Hex("#231A13"));
        g.DrawLine(rc + new Vector2(-13, -12), rc + new Vector2(0, -11), Hex("#5C1418"), 3f, true);
        g.DrawLine(rc + new Vector2(11, -11), rc + new Vector2(0, -13), Hex("#5C1418"), 3f, true);
        g.DrawArc(rc + new Vector2(0, 6), 7, Mathf.Pi + 0.2f, Mathf.Tau - 0.2f, 10, Hex("#5C1418"), 2.8f, true);

        SetLocalOffset(g, Vector2.Zero);

        if (active)
        {
            // Fuse sparkle
            var spark = new Vector2(0, -98);
            float r = 5 + pulse * 5;
            g.DrawCircle(spark, r + 4, Hex("#FFD166", 0.5f));
            g.DrawLine(spark + new Vector2(-r, 0), spark + new Vector2(r, 0), Hex("#FFF3C4"), 2.5f, true);
            g.DrawLine(spark + new Vector2(0, -r), spark + new Vector2(0, r), Hex("#FFF3C4"), 2.5f, true);
            g.DrawArc(new Vector2(0, -42), 48 + pulse * 6, 0, Mathf.Tau, 32, Hex("#FF8A7A", 0.65f), 4f, true);
        }
    }

    // ---------------------------------------------------------------------
    // Zombies
    // ---------------------------------------------------------------------

    private static void ZombieLegs(CanvasItem g, float swing, float yHip = -30f, float xSpread = 10f, float length = 28f, Color? pants = null, Color? shoe = null, float width = 11f)
    {
        var pc = pants ?? Hex("#27364B");
        var sc = shoe ?? Hex("#17212E");
        float lx = -xSpread + swing * 7f;
        float rx = xSpread - swing * 7f;
        g.DrawLine(new Vector2(lx, yHip), new Vector2(lx - 6, yHip + length), pc, width, true);
        g.DrawLine(new Vector2(rx, yHip), new Vector2(rx + 3, yHip + length), pc, width, true);
        // Shoes point toward home (left)
        RRect(g, lx - 18, yHip + length - 4, 22, 8, 4, sc);
        RRect(g, rx - 8, yHip + length - 4, 22, 8, 4, sc);
    }

    private static void ZombieEyes(CanvasItem g, Vector2 center, float spacing, float size, float lookX, float lookY, bool angry = false, Color? eyeColor = null, Color? pupil = null)
    {
        var white = eyeColor ?? Hex("#F8F3E4");
        var dark = pupil ?? Hex("#12231B");
        for (int i = -1; i <= 1; i += 2)
        {
            var c = center + new Vector2(i * spacing, 0);
            Ellipse(g, c, size, size * 1.08f, white);
            Ellipse(g, c + new Vector2(lookX, lookY), size * 0.48f, size * 0.56f, dark);
            g.DrawCircle(c + new Vector2(lookX - size * 0.16f, lookY - size * 0.2f), size * 0.16f, Hex("#FFFFFF", 0.9f));
        }

        if (angry)
        {
            g.DrawLine(center + new Vector2(-spacing - size, -size * 1.45f), center + new Vector2(-spacing + size * 0.6f, -size * 0.9f), Hex("#17352A"), 2.7f, true);
            g.DrawLine(center + new Vector2(spacing + size, -size * 1.45f), center + new Vector2(spacing - size * 0.6f, -size * 0.9f), Hex("#17352A"), 2.7f, true);
        }
    }

    private static void DrawNormalZombie(CanvasItem g, ZombieLook look)
    {
        float t = look.Time;
        bool attacking = look.State == ZombieState.AttackingPlant;
        bool stunned = look.State == ZombieState.Stunned;
        float swing = look.State == ZombieState.Moving ? Mathf.Sin(t * 6.2f) : 0.15f;
        float bob = look.State == ZombieState.Moving ? Mathf.Abs(Mathf.Sin(t * 6.2f)) * 2.5f : 0f;
        float armSwing = attacking ? Mathf.Sin(t * 9.5f) * 26f : swing * 8f;

        if (!look.NoShadow) GroundShadow(g, 33, 10, 2);
        SetLocalOffset(g, new Vector2(0, -bob));

        // Back arm
        g.DrawLine(new Vector2(19, -64), new Vector2(30 , -42), Hex("#3C6D94"), 12f, true);
        g.DrawLine(new Vector2(30, -42), new Vector2(30, -30), Hex("#8ACB9F"), 9f, true);

        ZombieLegs(g, swing, -32, 10, 28, Hex("#2A3B53"), Hex("#182331"), 11.5f);

        // Shirt / torso
        RRect(g, -24, -76, 49, 48, 15, Hex("#1F3E5C"));
        RRect(g, -22, -76, 45, 45, 14, Hex("#5C93BE"));
        RRect(g, -22, -58, 45, 9, 0, Hex("#4B80A9", 0.6f));
        // shirt collar + tie
        Poly(g, Hex("#F4F2E8"), new Vector2(-13, -76), new Vector2(0, -64), new Vector2(13, -76), new Vector2(8, -80), new Vector2(0, -72), new Vector2(-8, -80));
        Poly(g, Hex("#D94B4B"), new Vector2(-4, -68), new Vector2(4, -68), new Vector2(6, -46), new Vector2(0, -40), new Vector2(-6, -46));
        g.DrawLine(new Vector2(-4, -68), new Vector2(4, -68), Hex("#A83232"), 2f, true);
        // badge
        RRect(g, 7, -60, 13, 9, 2, Hex("#F4F2E8"));
        g.DrawLine(new Vector2(10, -56), new Vector2(17, -56), Hex("#5C93BE"), 1.5f, true);

        // Front arm (swings / slams)
        var shoulder = new Vector2(-16, -66);
        var elbow = shoulder + Rot(new Vector2(-15, 12), -armSwing * Deg2Rad);
        var hand = elbow + Rot(new Vector2(-10, 13), armSwing * 0.55f * Deg2Rad);
        g.DrawLine(shoulder, elbow, Hex("#1F3E5C"), 14f, true);
        g.DrawLine(shoulder, elbow, Hex("#5C93BE"), 10.5f, true);
        g.DrawLine(elbow, hand, Hex("#8ACB9F"), 9f, true);
        g.DrawCircle(hand, 6, Hex("#8ACB9F"));

        // Neck
        RRect(g, -7, -84, 14, 12, 4, Hex("#6FAF87"));

        // Head
        var hc = new Vector2(-2, -96);
        Ellipse(g, hc, 24, 25, Hex("#2C6A4C"));
        Ellipse(g, hc, 22, 23, Hex("#8CCD9E"));
        Ellipse(g, hc + new Vector2(-6, -8), 10, 6, Hex("#B3E6BC", 0.65f));
        // hair
        Poly(g, Hex("#2F3B4B"), new Vector2(-24, -104), new Vector2(-20, -120), new Vector2(-8, -112), new Vector2(2, -121), new Vector2(8, -112), new Vector2(18, -116), new Vector2(21, -102), new Vector2(4, -107), new Vector2(-10, -104));
        // ear
        g.DrawCircle(new Vector2(20, -95), 6, Hex("#76B98B"));
        g.DrawCircle(new Vector2(20, -95), 3, Hex("#4F8D65"));

        // Face
        ZombieEyes(g, hc + new Vector2(-4, -3), 8.5f, 5.8f, -1.4f, 0.4f, angry: true);
        // nose
        g.DrawLine(hc + new Vector2(-6, 1), hc + new Vector2(-1, 5), Hex("#4F8D65"), 2.2f, true);
        // mouth
        if (attacking)
        {
            Ellipse(g, hc + new Vector2(-7, 12), 9, 6, Hex("#3B2230"));
            RRect(g, hc.X - 13, hc.Y + 8, 5, 4, 1, Hex("#F8F3E4"));
            RRect(g, hc.X - 6, hc.Y + 8, 5, 4, 1, Hex("#F8F3E4"));
        }
        else
        {
            RRect(g, hc.X - 15, hc.Y + 9, 21, 6, 2.5f, Hex("#3B2230"));
            RRect(g, hc.X - 12, hc.Y + 9.5f, 4, 3.5f, 1, Hex("#F8F3E4"));
            RRect(g, hc.X - 5, hc.Y + 9.5f, 4, 3.5f, 1, Hex("#F8F3E4"));
        }

        if (stunned)
        {
            DrawStunStars(g, new Vector2(0, -124), t, 22);
        }

        SetLocalOffset(g, Vector2.Zero);
    }

    private static void DrawStunStars(CanvasItem g, Vector2 center, float t, float radius)
    {
        for (int i = 0; i < 3; i++)
        {
            float a = t * 3f + i * Mathf.Tau / 3f;
            var p = center + new Vector2(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius * 0.35f);
            DrawStar4(g, p, 6.5f, Hex("#FFE27A"));
        }
    }

    private static void DrawStar4(CanvasItem g, Vector2 c, float r, Color color)
    {
        g.DrawColoredPolygon(new[]
        {
            c + new Vector2(0, -r), c + new Vector2(r * 0.28f, -r * 0.28f),
            c + new Vector2(r, 0), c + new Vector2(r * 0.28f, r * 0.28f),
            c + new Vector2(0, r), c + new Vector2(-r * 0.28f, r * 0.28f),
            c + new Vector2(-r, 0), c + new Vector2(-r * 0.28f, -r * 0.28f),
        }, color);
    }

    private static void DrawJumperZombie(CanvasItem g, ZombieLook look)
    {
        float t = look.Time;
        bool jumping = look.State == ZombieState.Jumping;
        bool attacking = look.State == ZombieState.AttackingPlant;
        float swing = look.State == ZombieState.Moving ? Mathf.Sin(t * 8.5f) : 0f;
        float bob = look.State == ZombieState.Moving ? Mathf.Abs(Mathf.Sin(t * 8.5f)) * 3f : 0f;

        if (!look.NoShadow) GroundShadow(g, 30, 9, 2);
        SetLocalOffset(g, new Vector2(0, -bob));

        // Legs
        if (jumping)
        {
            // Tucked legs
            g.DrawLine(new Vector2(-6, -32), new Vector2(-22, -22), Hex("#2A3B53"), 11f, true);
            g.DrawLine(new Vector2(-22, -22), new Vector2(-14, -5), Hex("#2A3B53"), 10f, true);
            g.DrawLine(new Vector2(8, -32), new Vector2(24, -24), Hex("#2A3B53"), 11f, true);
            g.DrawLine(new Vector2(24, -24), new Vector2(18, -8), Hex("#2A3B53"), 10f, true);
            RRect(g, -27, -11, 20, 9, 4, Hex("#FF9B4A"));
            RRect(g, 11, -14, 20, 9, 4, Hex("#FF9B4A"));
            g.DrawLine(new Vector2(-25, -6), new Vector2(-10, -6), Hex("#FFE0B0"), 2f, true);
            g.DrawLine(new Vector2(13, -9), new Vector2(28, -9), Hex("#FFE0B0"), 2f, true);
        }
        else
        {
            ZombieLegs(g, swing, -32, 11, 29, Hex("#2F3F5B"), Hex("#FF9B4A"), 11.5f);
            // white sneaker soles
            g.DrawLine(new Vector2(-24 + swing * 7, 2), new Vector2(-6 + swing * 7, 2), Hex("#FFF6E5"), 2.2f, true);
            g.DrawLine(new Vector2(1 - swing * 7, 2), new Vector2(19 - swing * 7, 2), Hex("#FFF6E5"), 2.2f, true);
        }

        // Back arm
        if (jumping)
        {
            g.DrawLine(new Vector2(18, -62), new Vector2(37, -78), Hex("#1F8378"), 11f, true);
            g.DrawLine(new Vector2(37, -78), new Vector2(44, -90), Hex("#8FD3A8"), 8.5f, true);
        }
        else
        {
            g.DrawLine(new Vector2(18, -62), new Vector2(34, -52 + swing * 5), Hex("#1F8378"), 11f, true);
            g.DrawLine(new Vector2(34, -52 + swing * 5), new Vector2(42, -44 + swing * 6), Hex("#8FD3A8"), 8.5f, true);
        }

        // Hoodie
        RRect(g, -23, -72, 47, 42, 14, Hex("#13544F"));
        RRect(g, -21, -72, 43, 39, 13, Hex("#2AA595"));
        RRect(g, -21, -49, 43, 8, 4, Hex("#1B7F74"));
        // zip + chest stripe
        g.DrawLine(new Vector2(0, -70), new Vector2(0, -33), Hex("#D7FFF4"), 2.6f, true);
        g.DrawLine(new Vector2(-15, -60), new Vector2(-6, -60), Hex("#F0FFF9"), 3f, true);
        g.DrawLine(new Vector2(6, -60), new Vector2(15, -60), Hex("#F0FFF9"), 3f, true);
        // drawstrings
        g.DrawLine(new Vector2(-6, -70), new Vector2(-7, -58), Hex("#F0FFF9"), 2f, true);
        g.DrawLine(new Vector2(6, -70), new Vector2(7, -58), Hex("#F0FFF9"), 2f, true);

        // Front arm
        var shoulder = new Vector2(-16, -64);
        var elbow = jumping
            ? shoulder + new Vector2(-14, -14)
            : shoulder + Rot(new Vector2(-15, 12), -swing * 22f * Deg2Rad);
        var hand = jumping
            ? elbow + new Vector2(-10, -12)
            : elbow + Rot(new Vector2(-9, 15), swing * 20f * Deg2Rad);
        g.DrawLine(shoulder, elbow, Hex("#13544F"), 13f, true);
        g.DrawLine(shoulder, elbow, Hex("#2AA595"), 9.5f, true);
        g.DrawLine(elbow, hand, Hex("#8FD3A8"), 8.5f, true);
        g.DrawCircle(hand, 5.5f, Hex("#8FD3A8"));

        // Head
        RRect(g, -6, -82, 12, 12, 4, Hex("#5E9F79"));
        var hc = new Vector2(-2, -94);
        Ellipse(g, hc, 23, 24, Hex("#245D45"));
        Ellipse(g, hc, 21, 22, Hex("#92D2A3"));
        Ellipse(g, hc + new Vector2(-6, -8), 9, 5.5f, Hex("#B9EBC4", 0.6f));
        g.DrawCircle(new Vector2(19, -92), 5.8f, Hex("#7ABD92"));
        g.DrawCircle(new Vector2(19, -92), 2.8f, Hex("#4F8D65"));

        // Hair spikes + headband
        Poly(g, Hex("#2E3947"), new Vector2(-22, -106), new Vector2(-17, -121), new Vector2(-9, -113), new Vector2(-2, -124), new Vector2(4, -113), new Vector2(13, -121), new Vector2(20, -107), new Vector2(4, -109), new Vector2(-10, -107));
        // headband
        g.DrawArc(hc, 21.5f, Mathf.Pi + 0.12f, Mathf.Tau - 0.12f, 18, Hex("#D9761E"), 7.5f, true);
        g.DrawArc(hc, 21.5f, Mathf.Pi + 0.12f, Mathf.Tau - 0.12f, 18, Hex("#FFB347"), 4.8f, true);
        // headband tails
        g.DrawLine(hc + new Vector2(21, -4), hc + new Vector2(37, 2 + Mathf.Sin(t * 9f) * 3), Hex("#FFB347"), 4.5f, true);
        g.DrawLine(hc + new Vector2(21, 0), hc + new Vector2(34, 11 + Mathf.Sin(t * 9f + 1f) * 3), Hex("#E58D2B"), 4f, true);

        // Face
        ZombieEyes(g, hc + new Vector2(-4, -3), 8.5f, 5.6f, -1.6f, 0.4f, angry: attacking);
        g.DrawLine(hc + new Vector2(-5, 2), hc + new Vector2(-1, 5), Hex("#4F8D65"), 2f, true);
        // cocky grin
        g.DrawArc(hc + new Vector2(-6, 9), 9, 0.12f, Mathf.Pi - 0.15f, 12, Hex("#38242E"), 3f, true);
        RRect(g, hc.X - 12, hc.Y + 14, 12, 3.5f, 1.5f, Hex("#F8F3E4"));
        // cheek bandage
        g.DrawLine(hc + new Vector2(9, 6), hc + new Vector2(14, 9), Hex("#F6D9B0"), 3.5f, true);

        // Motion arcs while jumping
        if (jumping)
        {
            for (int i = 0; i < 2; i++)
            {
                float y = -40 - i * 22;
                g.DrawArc(new Vector2(30, y), 16, -0.9f, 0.6f, 10, Hex("#E9FFF7", 0.45f), 2.5f, true);
            }
        }

        SetLocalOffset(g, Vector2.Zero);
    }

    private static void DrawShovelerZombie(CanvasItem g, ZombieLook look)
    {
        float t = look.Time;
        bool emerging = look.State == ZombieState.Emerging;
        bool digging = look.State == ZombieState.Digging;
        bool attacking = look.State == ZombieState.AttackingPlant;
        float swing = look.State == ZombieState.Moving ? Mathf.Sin(t * 5.6f) : 0.1f;
        float bob = look.State == ZombieState.Moving ? Mathf.Abs(Mathf.Sin(t * 5.6f)) * 2f : 0f;

        if (!look.NoShadow) GroundShadow(g, 36, 10, 2);

        float emergeOffset = emerging ? (1f - Mathf.Clamp(look.StateProgress, 0f, 1f)) * 34f : 0f;
        SetLocalOffset(g, new Vector2(0, -bob + emergeOffset));

        // Shovel transform helper: draws handle + blade along local +x rotated by angle.
        void DrawShovel(Vector2 hand, float angle)
        {
            var dir = Rot(Vector2.Right, angle);
            var norm = Rot(Vector2.Up, angle);
            var end = hand + dir * 50f;
            g.DrawLine(hand - dir * 16f, end, Hex("#4A3320"), 7f, true);
            g.DrawLine(hand - dir * 14f, end - dir * 4f, Hex("#9B7146"), 4f, true);
            // blade: tapered spade at the end
            var b0 = end - dir * 3f;
            var b1 = end + dir * 22f + norm * 12f;
            var b2 = end + dir * 29f;
            var b3 = end + dir * 22f - norm * 12f;
            Poly(g, Hex("#4C5B63"), b0, b1, b2, b3);
            Poly(g, Hex("#B7C7CD"), b0 + dir * 3f, b1 - dir * 3f - norm * 1.5f, b2 - dir * 5f, b3 - dir * 3f + norm * 1.5f);
            g.DrawLine(b0 + dir * 4f, b2 - dir * 4f, Hex("#E4F1F4", 0.8f), 2f, true);
        }

        // Back arm + shovel when not digging
        if (!digging)
        {
            g.DrawLine(new Vector2(18, -64), new Vector2(31, -50), Hex("#C9822A"), 13f, true);
            g.DrawLine(new Vector2(31, -50), new Vector2(30, -35), Hex("#8FD3A8"), 9f, true);
            DrawShovel(new Vector2(30, -35), (-72f + swing * 4f) * Deg2Rad);
        }

        // Legs (hidden while emerging)
        if (!emerging)
        {
            ZombieLegs(g, swing, -32, 11, 28, Hex("#3B4652"), Hex("#3B2B1E"), 12f);
            // boots soles
            g.DrawLine(new Vector2(-25 + swing * 7, 2), new Vector2(-5 + swing * 7, 2), Hex("#20160F"), 2.2f, true);
            g.DrawLine(new Vector2(1 - swing * 7, 2), new Vector2(21 - swing * 7, 2), Hex("#20160F"), 2.2f, true);
        }

        // Torso with hi-vis vest
        RRect(g, -24, -74, 49, 46, 13, Hex("#5E4A30"));
        RRect(g, -22, -74, 45, 44, 12, Hex("#E7A33E"));
        // vest V and stripes
        Poly(g, Hex("#6B8C93"), new Vector2(-9, -74), new Vector2(0, -58), new Vector2(9, -74));
        g.DrawLine(new Vector2(-21, -50), new Vector2(21, -50), Hex("#FFF2C4"), 5f, true);
        g.DrawLine(new Vector2(-16, -70), new Vector2(-16, -34), Hex("#D28A29"), 2.4f, true);
        g.DrawLine(new Vector2(16, -70), new Vector2(16, -34), Hex("#D28A29"), 2.4f, true);
        // belt
        RRect(g, -23, -36, 47, 8, 3, Hex("#3C3128"));
        RRect(g, -5, -37, 11, 10, 2, Hex("#F1C95A"));

        // Front arm + shovel (digging pose changes angle over progress)
        if (digging)
        {
            float p = Mathf.Clamp(look.StateProgress, 0f, 1f);
            float angle = Mathf.Lerp(-2.15f, -0.25f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp((p - 0.18f) / 0.72f, 0f, 1f)));
            var sh = new Vector2(-15, -62);
            var eh = sh + Rot(new Vector2(-8, 14), angle + 0.9f);
            var hd = sh + Rot(new Vector2(-4, 28), angle + 0.9f);
            g.DrawLine(sh, eh, Hex("#C9822A"), 14f, true);
            g.DrawLine(sh, eh, Hex("#F2B450"), 10.5f, true);
            g.DrawLine(eh, hd, Hex("#8FD3A8"), 9.5f, true);
            g.DrawCircle(hd, 6, Hex("#8FD3A8"));
            DrawShovel(hd, angle);
        }
        else
        {
            var shoulder = new Vector2(-17, -64);
            var elbow = shoulder + Rot(new Vector2(-12, 12), -swing * 14f * Deg2Rad);
            var hand = elbow + Rot(new Vector2(-8, 10), (swing * 8f + (attacking ? Mathf.Sin(t * 8f) * 18f : 0f)) * Deg2Rad);
            g.DrawLine(shoulder, elbow, Hex("#C9822A"), 14f, true);
            g.DrawLine(shoulder, elbow, Hex("#F2B450"), 10.5f, true);
            g.DrawLine(elbow, hand, Hex("#8FD3A8"), 9.5f, true);
            g.DrawCircle(hand, 6, Hex("#8FD3A8"));
        }

        // Neck + Head
        if (!emerging)
        {
            RRect(g, -6, -82, 12, 11, 4, Hex("#6FAF87"));
        }

        var hc = new Vector2(-2, -93);
        Ellipse(g, hc, 23, 24, Hex("#245D45"));
        Ellipse(g, hc, 21, 22, Hex("#8FD0A0"));
        Ellipse(g, hc + new Vector2(-6, -6), 9, 5.5f, Hex("#B8EAC3", 0.6f));
        g.DrawCircle(new Vector2(19, -91), 5.5f, Hex("#79BC91"));
        g.DrawCircle(new Vector2(19, -91), 2.6f, Hex("#4F8D65"));

        // Face
        ZombieEyes(g, hc + new Vector2(-4, -2), 8.2f, 5.4f, -1.3f, 0.5f, angry: digging || attacking);
        g.DrawLine(hc + new Vector2(-6, 3), hc + new Vector2(-1, 6), Hex("#4F8D65"), 2.2f, true);
        // moustache
        Poly(g, Hex("#3F3A32"), new Vector2(-17, 9), new Vector2(-7, 6), new Vector2(-2, 9), new Vector2(3, 6), new Vector2(13, 9), new Vector2(8, 14), new Vector2(-11, 14));
        RRect(g, hc.X - 10, hc.Y + 14, 15, 4, 2, Hex("#F8F3E4"));

        // Hard hat
        g.DrawArc(hc + new Vector2(0, -10), 25, Mathf.Pi + 0.02f, Mathf.Tau - 0.02f, 20, Hex("#B97816"), 15f, true);
        g.DrawArc(hc + new Vector2(0, -10), 25, Mathf.Pi + 0.06f, Mathf.Tau - 0.06f, 20, Hex("#FFD24C"), 11.5f, true);
        RRect(g, -34, -108, 68, 8, 4, Hex("#B97816"));
        RRect(g, -32, -110, 64, 7, 3.5f, Hex("#FFD95E"));
        RRect(g, -5, -121, 9, 18, 3, Hex("#F2B735"));
        g.DrawLine(new Vector2(-26, -111), new Vector2(-15, -118), Hex("#FFF1B5", 0.9f), 3f, true);

        SetLocalOffset(g, Vector2.Zero);

        // Dirt mound while emerging
        if (emerging)
        {
            float p = Mathf.Clamp(look.StateProgress, 0f, 1f);
            Ellipse(g, new Vector2(0, 3), 42 - p * 6, 15 - p * 3, Hex("#4A2F1C"));
            Ellipse(g, new Vector2(0, 0), 34 - p * 8, 10, Hex("#6A462B"));
            Ellipse(g, new Vector2(-24, -3), 9, 5, Hex("#7F5635"));
            Ellipse(g, new Vector2(24, -2), 7, 4, Hex("#7F5635"));
            if (p > 0.45f)
            {
                g.DrawCircle(new Vector2(-30, -14), 3 + Mathf.Sin(t * 9f) * 1.5f, Hex("#7A5231"));
            }
        }
    }

    private static void DrawGiantZombie(CanvasItem g, ZombieLook look)
    {
        float t = look.Time;
        bool throwing = look.State == ZombieState.Throwing;
        bool attacking = look.State == ZombieState.AttackingPlant;
        float swing = look.State == ZombieState.Moving ? Mathf.Sin(t * 3.7f) : 0.08f;
        float bob = look.State == ZombieState.Moving ? Mathf.Abs(Mathf.Sin(t * 3.7f)) * 3f : 0f;
        float armSwing = attacking ? Mathf.Sin(t * 5.5f) * 20f : 0f;

        if (!look.NoShadow) GroundShadow(g, 48, 14, 2);
        SetLocalOffset(g, new Vector2(0, -bob));

        // Back arm (carries sack normally, raises imp while throwing)
        if (throwing)
        {
            float p = Mathf.Clamp(look.StateProgress, 0f, 1f);
            float armAngle = Mathf.Lerp(-2.55f, -1.55f, Mathf.SmoothStep(0f, 1f, p));
            var sh = new Vector2(28, -88);
            var el = sh + Rot(new Vector2(0, 36), armAngle + 0.25f);
            var hd = el + Rot(new Vector2(0, 30), armAngle);
            g.DrawLine(sh, el, Hex("#364A63"), 21f, true);
            g.DrawLine(sh, el, Hex("#5A7FA3"), 16f, true);
            g.DrawLine(el, hd, Hex("#79B891"), 17f, true);
            g.DrawCircle(hd, 11, Hex("#84C59C"));
            // little imp silhouette in hand
            var ic = hd + new Vector2(-10, -14);
            g.DrawCircle(ic, 12, Hex("#6FA67E"));
            Poly(g, Hex("#D9A441"), ic + new Vector2(-12, -4), ic + new Vector2(-22, -12), ic + new Vector2(-11, -12));
            Poly(g, Hex("#D9A441"), ic + new Vector2(12, -4), ic + new Vector2(22, -12), ic + new Vector2(11, -12));
            g.DrawCircle(ic + new Vector2(-4, -1), 2.2f, Hex("#FFF6D8"));
            g.DrawCircle(ic + new Vector2(4, -1), 2.2f, Hex("#FFF6D8"));
            g.DrawCircle(ic + new Vector2(-4, -1), 1.1f, Hex("#2A1F17"));
            g.DrawCircle(ic + new Vector2(4, -1), 1.1f, Hex("#2A1F17"));
        }
        else
        {
            // Sack on back
            Ellipse(g, new Vector2(36, -74), 25, 30, Hex("#5A4632"));
            Ellipse(g, new Vector2(34, -76), 22, 27, Hex("#B08A5B"));
            g.DrawLine(new Vector2(27, -99), new Vector2(40, -104), Hex("#6B5338"), 5f, true);
            g.DrawLine(new Vector2(20, -84), new Vector2(47, -66), Hex("#80643F"), 3f, true);
            // peeking imp ears from sack
            Poly(g, Hex("#6FA67E"), new Vector2(19, -94), new Vector2(12, -105), new Vector2(25, -99));
            Poly(g, Hex("#6FA67E"), new Vector2(34, -99), new Vector2(36, -111), new Vector2(43, -98));
            g.DrawCircle(new Vector2(28, -93), 10, Hex("#7DB48B"));
            g.DrawCircle(new Vector2(25, -94), 2, Hex("#1E2B21"));
            g.DrawCircle(new Vector2(32, -94), 2, Hex("#1E2B21"));
            // back arm holding sack strap
            g.DrawLine(new Vector2(24, -86), new Vector2(36, -63), Hex("#364A63"), 20f, true);
            g.DrawLine(new Vector2(24, -86), new Vector2(36, -63), Hex("#5A7FA3"), 15f, true);
        }

        // Legs
        ZombieLegs(g, swing, -38, 17, 36, Hex("#3B3C57"), Hex("#251F2A"), 19f);
        g.DrawLine(new Vector2(-38 + swing * 10, 2), new Vector2(-8 + swing * 10, 2), Hex("#18131B"), 3f, true);
        g.DrawLine(new Vector2(10 - swing * 10, 2), new Vector2(40 - swing * 10, 2), Hex("#18131B"), 3f, true);

        // Torso (big)
        RRect(g, -37, -93, 75, 62, 23, Hex("#22364D"));
        RRect(g, -34, -93, 69, 58, 21, Hex("#486A8E"));
        Ellipse(g, new Vector2(4, -58), 26, 21, Hex("#3E5D7E", 0.7f));
        // shirt straps / overalls
        RRect(g, -30, -68, 60, 9, 3, Hex("#6B4A33"));
        RRect(g, -7, -69, 14, 12, 3, Hex("#D9AE4A"));
        g.DrawLine(new Vector2(-22, -92), new Vector2(-18, -68), Hex("#6B4A33"), 8f, true);
        g.DrawLine(new Vector2(22, -92), new Vector2(18, -68), Hex("#6B4A33"), 8f, true);
        // torn hem
        Poly(g, Hex("#486A8E"), new Vector2(-36, -42), new Vector2(35, -42), new Vector2(30, -34), new Vector2(20, -40), new Vector2(8, -33), new Vector2(-4, -40), new Vector2(-18, -34), new Vector2(-36, -40));

        // Front arm (huge, slams forward)
        var shoulder = new Vector2(-27, -84);
        var elbow = shoulder + Rot(new Vector2(-22, 18), (-armSwing - 8f) * Deg2Rad);
        var hand = elbow + Rot(new Vector2(-14, 25), (armSwing * 0.7f - 8f) * Deg2Rad);
        g.DrawLine(shoulder, elbow, Hex("#22364D"), 24f, true);
        g.DrawLine(shoulder, elbow, Hex("#486A8E"), 19f, true);
        g.DrawLine(elbow, hand, Hex("#79B891"), 18f, true);
        g.DrawCircle(hand, 13, Hex("#84C59C"));
        // knuckle lines
        g.DrawLine(hand + new Vector2(-7, 4), hand + new Vector2(-2, 9), Hex("#4F8D65"), 2.2f, true);
        g.DrawLine(hand + new Vector2(0, 2), hand + new Vector2(5, 7), Hex("#4F8D65"), 2.2f, true);

        // Head
        RRect(g, -15, -100, 30, 8, 4, Hex("#598D6E"));
        var hc = new Vector2(-2, -112);
        Ellipse(g, hc, 30, 30, Hex("#224C3A"));
        Ellipse(g, hc, 27.5f, 27.5f, Hex("#84C096"));
        Ellipse(g, hc + new Vector2(-8, -10), 12, 7, Hex("#AEDDB9", 0.55f));
        // ears
        Ellipse(g, new Vector2(-29, -110), 6, 9, Hex("#6FAA84"));
        Ellipse(g, new Vector2(25, -110), 6, 9, Hex("#6FAA84"));
        // heavy brow ridge
        RRect(g, -25, -126, 46, 9, 4.5f, Hex("#4F8D65"));
        // Face
        ZombieEyes(g, hc + new Vector2(-4, -4), 10.5f, 6.2f, -1.6f, 0.6f, angry: true, eyeColor: Hex("#FFF3C4"), pupil: Hex("#1F2A1F"));
        // nose
        Ellipse(g, hc + new Vector2(-5, 5), 6.5f, 4.5f, Hex("#5F9A78"));
        // massive underbite jaw
        RRect(g, hc.X - 22, hc.Y + 11, 42, 17, 8, Hex("#1F3B2E"));
        RRect(g, hc.X - 20, hc.Y + 12, 38, 7, 3.5f, Hex("#EDE5CE"));
        g.DrawLine(hc + new Vector2(-8, -6), hc + new Vector2(-8, -4), Hex("#EDE5CE"), 2f, true);
        g.DrawLine(hc + new Vector2(0, 12), hc + new Vector2(0, 19), Hex("#B7AB90"), 2f, true);
        g.DrawLine(hc + new Vector2(-9, 12), hc + new Vector2(-9, 18), Hex("#B7AB90"), 1.8f, true);
        g.DrawLine(hc + new Vector2(9, 12), hc + new Vector2(9, 18), Hex("#B7AB90"), 1.8f, true);
        // scar
        g.DrawLine(hc + new Vector2(12, -17), hc + new Vector2(20, -9), Hex("#3D7357"), 2.6f, true);
        // tiny scalp hair
        Poly(g, Hex("#3D4B44"), new Vector2(-14, -137), new Vector2(-4, -147), new Vector2(3, -138), new Vector2(12, -144), new Vector2(17, -133), new Vector2(-12, -134));

        if (throwing)
        {
            float p = Mathf.Clamp(look.StateProgress, 0f, 1f);
            float pulse = Mathf.Sin(p * Mathf.Pi);
            g.DrawArc(hc + new Vector2(0, 0), 46 + pulse * 6, 0, Mathf.Tau, 32, Hex("#FFD166", 0.7f * pulse + 0.2f), 4f, true);
        }

        SetLocalOffset(g, Vector2.Zero);
    }

    private static void DrawImpZombie(CanvasItem g, ZombieLook look)
    {
        float t = look.Time;
        bool attacking = look.State == ZombieState.AttackingPlant;
        float swing = look.State == ZombieState.Moving ? Mathf.Sin(t * 12f) : 0.1f;
        float bob = look.State == ZombieState.Moving ? Mathf.Abs(Mathf.Sin(t * 12f)) * 2.5f : 0f;

        if (!look.NoShadow) GroundShadow(g, 25, 8, 2);
        SetLocalOffset(g, new Vector2(0, -bob));

        ZombieLegs(g, swing, -24, 8, 21, Hex("#6B3E28"), Hex("#2A1F1A"), 8.5f);

        // Back arm
        g.DrawLine(new Vector2(14, -48), new Vector2(25, -38 + swing * 4), Hex("#D07E2A"), 9f, true);
        g.DrawCircle(new Vector2(26, -36 + swing * 4), 5.5f, Hex("#93D2A5"));

        // Ragged tunic
        RRect(g, -19, -57, 39, 36, 11, Hex("#6B3A1D"));
        RRect(g, -17, -57, 35, 33, 10, Hex("#D68732"));
        Poly(g, Hex("#D68732"), new Vector2(-17, -27), new Vector2(-9, -21), new Vector2(-1, -27), new Vector2(8, -21), new Vector2(17, -27), new Vector2(17, -30), new Vector2(-17, -30));
        g.DrawLine(new Vector2(-12, -48), new Vector2(12, -34), Hex("#8F5221"), 3.5f, true);
        // rope belt
        g.DrawLine(new Vector2(-17, -32), new Vector2(17, -32), Hex("#F2D9A0"), 3f, true);

        // Front arm
        var shoulder = new Vector2(-12, -50);
        var elbow = shoulder + Rot(new Vector2(-12, 9), (-swing * 25f - (attacking ? Mathf.Sin(t * 14f) * 25f : 0f)) * Deg2Rad);
        var hand = elbow + Rot(new Vector2(-7, 10), swing * 15f * Deg2Rad);
        g.DrawLine(shoulder, elbow, Hex("#D07E2A"), 10.5f, true);
        g.DrawLine(elbow, hand, Hex("#93D2A5"), 7.5f, true);
        g.DrawCircle(hand, 5, Hex("#93D2A5"));

        // Head (big)
        var hc = new Vector2(-2, -72);
        // pointy ears
        Poly(g, Hex("#2C6A4C"), hc + new Vector2(-20, -2), hc + new Vector2(-39, -17), hc + new Vector2(-18, -15));
        Poly(g, Hex("#8FD0A0"), hc + new Vector2(-21, -4), hc + new Vector2(-34, -14), hc + new Vector2(-19, -12));
        Poly(g, Hex("#2C6A4C"), hc + new Vector2(20, -2), hc + new Vector2(39, -17), hc + new Vector2(18, -15));
        Poly(g, Hex("#8FD0A0"), hc + new Vector2(21, -4), hc + new Vector2(34, -14), hc + new Vector2(19, -12));
        // tuft of hair
        Poly(g, Hex("#4D2C17"), hc + new Vector2(-12, -18), hc + new Vector2(-15, -33), hc + new Vector2(-4, -23), hc + new Vector2(1, -36), hc + new Vector2(6, -23), hc + new Vector2(16, -31), hc + new Vector2(12, -17));
        Ellipse(g, hc, 24, 23, Hex("#245D45"));
        Ellipse(g, hc, 21.5f, 20.5f, Hex("#94D3A4"));
        Ellipse(g, hc + new Vector2(-6, -8), 9, 5, Hex("#BCEEC6", 0.6f));

        // Face - chaotic grin
        ZombieEyes(g, hc + new Vector2(-4, -3), 8.5f, 6f, 1.2f, 0.6f, angry: true, eyeColor: Hex("#FFF8E0"), pupil: Hex("#7A2E1B"));
        g.DrawLine(hc + new Vector2(-5, 3), hc + new Vector2(-1, 5), Hex("#4F8D65"), 2f, true);
        Ellipse(g, hc + new Vector2(0, 12), 13, 7.5f, Hex("#3B2230"));
        RRect(g, hc.X - 10, hc.Y + 8, 6, 5, 1.5f, Hex("#FFF8E0"));
        RRect(g, hc.X - 1, hc.Y + 8, 6, 5, 1.5f, Hex("#FFF8E0"));
        RRect(g, hc.X + 7, hc.Y + 9, 4, 4, 1.2f, Hex("#FFF8E0"));

        SetLocalOffset(g, Vector2.Zero);
    }

    // ---------------------------------------------------------------------
    // Small icons for HUD and cards
    // ---------------------------------------------------------------------

    public static void DrawIcon(CanvasItem g, ArtIcon icon, Vector2 center, float size, Color? tint = null)
    {
        float s = size / 48f;
        g.DrawSetTransform(center, 0, new Vector2(s, s));
        var t = tint ?? UiColors.Text;
        switch (icon)
        {
            case ArtIcon.Coin:
                g.DrawCircle(new Vector2(0, 2), 20, Hex("#8A4D08", 0.4f));
                g.DrawCircle(new Vector2(0, 0), 20, Hex("#A35E10"));
                g.DrawCircle(new Vector2(0, 0), 17.5f, Hex("#FFC857"));
                g.DrawCircle(new Vector2(-3, -4), 12, Hex("#FFE08A", 0.75f));
                g.DrawArc(new Vector2(0, 0), 13.5f, 0, Mathf.Tau, 24, Hex("#D98A1C"), 2.4f, true);
                g.DrawLine(new Vector2(-5, -5), new Vector2(5, 5), Hex("#9B5A12"), 3.5f, true);
                g.DrawLine(new Vector2(5, -5), new Vector2(-5, 5), Hex("#9B5A12"), 3.5f, true);
                break;
            case ArtIcon.Trophy:
                g.DrawColoredPolygon(new[] { new Vector2(-14, -18), new Vector2(14, -18), new Vector2(10, 2), new Vector2(0, 8), new Vector2(-10, 2) }, Hex("#FFC857"));
                g.DrawArc(new Vector2(-14, -10), 8, Mathf.Pi * 0.5f, Mathf.Pi * 1.5f, 12, Hex("#FFC857"), 4f, true);
                g.DrawArc(new Vector2(14, -10), 8, -Mathf.Pi * 0.5f, Mathf.Pi * 0.5f, 12, Hex("#FFC857"), 4f, true);
                g.DrawRect(new Rect2(-3, 7, 6, 9), Hex("#E5A138"));
                g.DrawRect(new Rect2(-12, 15, 24, 6), Hex("#B87922"));
                g.DrawLine(new Vector2(-8, -13), new Vector2(-6, -2), Hex("#FFF0B8"), 2.5f, true);
                break;
            case ArtIcon.Clock:
                g.DrawCircle(new Vector2(0, 0), 20, t);
                g.DrawCircle(new Vector2(0, 0), 16, Hex("#0E2C24"));
                g.DrawLine(new Vector2(0, 0), new Vector2(0, -10), t, 3.2f, true);
                g.DrawLine(new Vector2(0, 0), new Vector2(7, 4), t, 3.2f, true);
                g.DrawCircle(new Vector2(0, 0), 2.6f, t);
                break;
            case ArtIcon.Skull:
                g.DrawCircle(new Vector2(0, -3), 18, t);
                g.DrawRect(new Rect2(-10, 7, 20, 12), t);
                g.DrawCircle(new Vector2(-7, -3), 5, Hex("#0E2C24"));
                g.DrawCircle(new Vector2(7, -3), 5, Hex("#0E2C24"));
                g.DrawColoredPolygon(new[] { new Vector2(0, 3), new Vector2(-3, 8), new Vector2(3, 8) }, Hex("#0E2C24"));
                g.DrawLine(new Vector2(-5, 12), new Vector2(-5, 18), Hex("#0E2C24"), 2.2f, true);
                g.DrawLine(new Vector2(0, 12), new Vector2(0, 18), Hex("#0E2C24"), 2.2f, true);
                g.DrawLine(new Vector2(5, 12), new Vector2(5, 18), Hex("#0E2C24"), 2.2f, true);
                break;
            case ArtIcon.Warning:
                g.DrawColoredPolygon(new[] { new Vector2(0, -20), new Vector2(21, 17), new Vector2(-21, 17) }, t);
                g.DrawLine(new Vector2(0, -8), new Vector2(0, 6), Hex("#2A1C08"), 4f, true);
                g.DrawCircle(new Vector2(0, 12), 2.6f, Hex("#2A1C08"));
                break;
            case ArtIcon.Check:
                g.DrawArc(new Vector2(0, 0), 19, 0, Mathf.Tau, 28, t, 4.5f, true);
                g.DrawPolyline(new[] { new Vector2(-9, 1), new Vector2(-2, 8), new Vector2(10, -6) }, t, 4.5f, true);
                break;
            case ArtIcon.Flag:
                g.DrawLine(new Vector2(-11, -19), new Vector2(-11, 19), t, 4f, true);
                g.DrawColoredPolygon(new[] { new Vector2(-9, -17), new Vector2(17, -9), new Vector2(-9, 1) }, t);
                break;
            case ArtIcon.Shield:
                g.DrawColoredPolygon(new[] { new Vector2(0, -21), new Vector2(18, -14), new Vector2(16, 5), new Vector2(0, 21), new Vector2(-16, 5), new Vector2(-18, -14) }, t);
                g.DrawPolyline(new[] { new Vector2(-8, -1), new Vector2(-1, 6), new Vector2(9, -7) }, Hex("#0E2C24"), 4f, true);
                break;
            case ArtIcon.Play:
                g.DrawColoredPolygon(new[] { new Vector2(-10, -15), new Vector2(16, 0), new Vector2(-10, 15) }, t);
                break;
            case ArtIcon.Pause:
                g.DrawRect(new Rect2(-13, -14, 9, 28), t);
                g.DrawRect(new Rect2(4, -14, 9, 28), t);
                break;
            case ArtIcon.Leaf:
                Leaf(g, new Vector2(-13, 12), 36, 15, -0.75f, t, Hex("#0E2C24", 0.5f));
                break;
            case ArtIcon.Trash:
                g.DrawRect(new Rect2(-12, -11, 24, 5), t);
                g.DrawRect(new Rect2(-4, -17, 8, 5), t);
                g.DrawColoredPolygon(new[] { new Vector2(-10, -4), new Vector2(10, -4), new Vector2(7, 18), new Vector2(-7, 18) }, t);
                g.DrawLine(new Vector2(-4, 1), new Vector2(-3, 13), Hex("#0E2C24"), 2.2f, true);
                g.DrawLine(new Vector2(4, 1), new Vector2(3, 13), Hex("#0E2C24"), 2.2f, true);
                break;
            case ArtIcon.Spark:
                DrawStar4(g, Vector2.Zero, 19, t);
                DrawStar4(g, new Vector2(13, -12), 8, t);
                break;
        }

        g.DrawSetTransform(Vector2.Zero, 0, Vector2.One);
    }

    // ---------------------------------------------------------------------
    // Decorative hero illustration (home menu)
    // ---------------------------------------------------------------------

    public static void DrawHeroScene(CanvasItem g, Vector2 origin, Vector2 size, float time)
    {
        // Self-contained little lane diorama: 3×9 lawn, porch + home on the left, a row of plants and
        // zombies on each lane, then a hedge in the foreground. Everything is laid out inside the
        // card rectangle, leaving the top band for the overlay copy and the bottom for legend pills.
        float w = size.X;
        float h = size.Y;
        if (w < 160f || h < 240f) return;

        // Soft ambient light blobs behind the scene.
        g.DrawCircle(origin + new Vector2(w * 0.30f, h * 0.48f), w * 0.36f, Hex("#2FA37A", 0.055f));
        g.DrawCircle(origin + new Vector2(w * 0.78f, h * 0.62f), w * 0.30f, Hex("#8FF7DD", 0.035f));

        // Vertical layout: top band reserved for the title overlay, bottom band for the pills.
        float topReserved = Mathf.Max(176f, h * 0.225f);
        float bottomReserved = 74f;
        float stageTop = origin.Y + topReserved;
        float stageBottom = origin.Y + h - bottomReserved;

        float left = origin.X + w * 0.115f;
        float right = origin.X + w * 0.965f;
        int cols = 9;
        float cellW = (right - left) / cols;
        float rowH = Mathf.Clamp(cellW * 1.30f, 44f, 96f);
        if (rowH * 3f > stageBottom - stageTop) rowH = (stageBottom - stageTop) / 3f;
        float lawnH = rowH * 3f;
        float lawnTop = stageTop + Mathf.Max(0f, stageBottom - stageTop - lawnH) * 0.40f;
        float lawnBottom = lawnTop + lawnH;

        float CellX(float col) => left + col * cellW;
        float RowGroundY(int row) => lawnTop + (row + 0.5f) * rowH + rowH * 0.24f;

        // Sun sitting on the horizon at the right, above the lawn.
        float sunR = Mathf.Clamp(cellW * 0.70f, 24f, 56f);
        var sunCenter = new Vector2(origin.X + w * 0.83f, lawnTop - rowH * 0.36f);
        g.DrawCircle(sunCenter, sunR * 2.0f, Hex("#FFC857", 0.06f));
        g.DrawCircle(sunCenter, sunR * 1.42f, Hex("#FFC857", 0.10f));
        g.DrawCircle(sunCenter, sunR, Hex("#FFD574", 0.92f));
        g.DrawCircle(sunCenter + new Vector2(-sunR * 0.28f, -sunR * 0.28f), sunR * 0.42f, Hex("#FFE7A8", 0.55f));

        // Ground plate under porch + lawn.
        float pathW = cellW * 0.86f;
        float pathX = left - pathW - cellW * 0.17f;
        float platePad = cellW * 0.17f;
        RRect(g, pathX - platePad * 0.55f, lawnTop - platePad * 0.65f, (right - pathX) + platePad * 1.2f, lawnH + platePad * 2.1f, 22, Hex("#071A16", 0.60f));

        // Porch strip + home icon.
        RRect(g, pathX, lawnTop + 3, pathW, lawnH - 6, 13, Hex("#0A211B", 0.96f));
        RRect(g, pathX + 5, lawnTop + 9, pathW - 10, lawnH - 18, 9, Hex("#153F34"));
        float homeX = pathX + pathW * 0.5f;
        float homeBase = RowGroundY(1) - rowH * 0.06f;
        float homeW = Mathf.Min(pathW * 0.66f, 36f);
        float homeH = homeW * 0.92f;
        // house body
        RRect(g, homeX - homeW * 0.5f, homeBase - homeH, homeW, homeH, 5, Hex("#F4E3B2"));
        RRect(g, homeX - homeW * 0.5f, homeBase - homeH * 0.18f, homeW, homeH * 0.18f, 4, Hex("#D8C28D"));
        // roof
        Poly(g, Hex("#C9782E"), new Vector2(homeX - homeW * 0.64f, homeBase - homeH), new Vector2(homeX, homeBase - homeH * 1.52f), new Vector2(homeX + homeW * 0.64f, homeBase - homeH));
        Poly(g, Hex("#E9A04A"), new Vector2(homeX - homeW * 0.46f, homeBase - homeH * 1.04f), new Vector2(homeX - homeW * 0.06f, homeBase - homeH * 1.34f), new Vector2(homeX - homeW * 0.02f, homeBase - homeH * 1.04f));
        // chimney
        RRect(g, homeX + homeW * 0.22f, homeBase - homeH * 1.46f, homeW * 0.18f, homeH * 0.40f, 2, Hex("#8E5225"));
        // door + window
        RRect(g, homeX - homeW * 0.16f, homeBase - homeH * 0.62f, homeW * 0.32f, homeH * 0.62f, 3, Hex("#8C5A2E"));
        g.DrawCircle(new Vector2(homeX + homeW * 0.08f, homeBase - homeH * 0.30f), Mathf.Max(1.4f, homeW * 0.045f), Hex("#FFD574"));
        RRect(g, homeX - homeW * 0.40f, homeBase - homeH * 0.78f, homeW * 0.18f, homeW * 0.18f, 2, Hex("#8BD8D0"));
        // warm porch light
        g.DrawCircle(new Vector2(homeX, homeBase - homeH * 0.18f), homeW * 0.95f, Hex("#FFD574", 0.05f));

        // Lawn tiles (3 rows × 9 columns, checker tinted).
        float gap = Mathf.Max(2.5f, cellW * 0.06f);
        var tileA = new Color(0.16f, 0.44f, 0.34f, 0.96f);
        var tileB = new Color(0.13f, 0.37f, 0.29f, 0.96f);
        float tileR = Mathf.Min(11f, cellW * 0.18f);
        for (int r = 0; r < 3; r++)
        {
            for (int c = 0; c < cols; c++)
            {
                float tx = left + c * cellW + gap * 0.5f;
                float ty = lawnTop + r * rowH + gap * 0.5f;
                var col = (r + c) % 2 == 0 ? tileA : tileB;
                RRect(g, tx, ty, cellW - gap, rowH - gap, tileR, col);
                // faint top sheen on each tile
                RRect(g, tx + 3, ty + 3, cellW - gap - 6, Mathf.Max(2f, (rowH - gap) * 0.14f), Mathf.Min(4f, tileR), Hex("#FFFFFF", 0.035f));
                // tiny grass tick
                float tickX = tx + (cellW - gap) * 0.5f;
                float tickY = ty + (rowH - gap) * 0.66f;
                g.DrawLine(new Vector2(tickX - 4, tickY - 2), new Vector2(tickX, tickY + 2), Hex("#FFFFFF", 0.07f), 1.6f, true);
                g.DrawLine(new Vector2(tickX + 4, tickY - 2), new Vector2(tickX, tickY + 2), Hex("#FFFFFF", 0.07f), 1.6f, true);
            }
        }

        // Small "doorway" chevrons on the right edge: zombies enter from there.
        for (int r = 0; r < 3; r++)
        {
            float cy = RowGroundY(r) - rowH * 0.34f;
            for (int k = 0; k < 2; k++)
            {
                float ax = right + 5 + k * 5;
                g.DrawLine(new Vector2(ax + 4, cy - 4), new Vector2(ax, cy), Hex("#FF8A7A", 0.32f - k * 0.1f), 2f, true);
                g.DrawLine(new Vector2(ax + 4, cy + 4), new Vector2(ax, cy), Hex("#FF8A7A", 0.32f - k * 0.1f), 2f, true);
            }
        }

        float unit = cellW / 98f;

        void Plant(PlantKind kind, int col, int row, Func<PlantLook> makeLook, float scaleMul = 1f)
        {
            var pos = new Vector2(CellX(col + 0.5f), RowGroundY(row));
            float s = unit * scaleMul;
            DrawPlantAt(g, kind, makeLook(), pos, 0f, new Vector2(s, s));
        }

        void Zombie(ZombieKind kind, float col, int row, float scaleMul = 1f, ZombieState state = ZombieState.Moving, float lift = 0f)
        {
            var pos = new Vector2(CellX(col), RowGroundY(row) - lift);
            var look = new ZombieLook { Time = time + col * 1.3f, State = state, StateProgress = 0.45f, NoShadow = lift > 0.5f };
            float s = unit * scaleMul;
            DrawZombieAt(g, kind, look, pos, 0f, new Vector2(s, s));
        }

        // ---------------- Row 0: Peashooter + Wall-nut hold the lane against an office zombie
        Plant(PlantKind.Peashooter, 1, 0, () =>
        {
            var look = PlantLook.Ready;
            look.Time = time + 0.3f;
            return look;
        });
        Plant(PlantKind.WallNut, 3, 0, () =>
        {
            var look = PlantLook.Ready;
            look.Time = time + 0.8f;
            return look;
        });
        Zombie(ZombieKind.Normal, 4.42f, 0);

        // Peas in flight toward the zombie.
        float peaY = RowGroundY(0) - rowH * 0.58f;
        for (int i = 0; i < 3; i++)
        {
            float px = CellX(2.18f + i * 0.46f);
            float py = peaY + Mathf.Sin(time * 3.2f + i * 1.3f) * 1.6f;
            float pr = Mathf.Max(3.2f, cellW * 0.085f);
            g.DrawCircle(new Vector2(px, py), pr * 1.8f, Hex("#9BFF8A", 0.20f));
            g.DrawCircle(new Vector2(px, py), pr, Hex("#6BE06B"));
            g.DrawCircle(new Vector2(px - pr * 0.3f, py - pr * 0.3f), pr * 0.45f, Hex("#D6FFD0", 0.9f));
        }

        // ---------------- Row 1: armed Potato Mine + spinning Blover catch a Jumper mid-leap
        Plant(PlantKind.PotatoMine, 2, 1, () =>
        {
            var look = PlantLook.Ready;
            look.Time = time + 1.1f;
            return look;
        });
        Plant(PlantKind.Blover, 4, 1, () =>
        {
            var look = PlantLook.Ready;
            look.Time = time;
            look.TriggerProgress = 0.45f;
            return look;
        });

        // Wind arcs streaming right from the Blover.
        var windHub = new Vector2(CellX(4.55f), RowGroundY(1) - 66f * unit);
        for (int i = 0; i < 3; i++)
        {
            float rr = cellW * (0.86f + i * 0.40f);
            float start = -0.62f + i * 0.10f;
            g.DrawArc(windHub, rr, start, start + 1.05f, 20, Hex("#C7FFF1", 0.44f - i * 0.11f), Mathf.Max(2f, 3.2f * unit), true);
        }

        // Jumper: airborne (tucked legs from the art) with a ground shadow left behind.
        {
            float jx = CellX(5.62f);
            float jumpT = 0.5f + 0.34f * Mathf.Sin(time * 1.2f);
            float lift = Mathf.Sin(Mathf.Clamp(jumpT, 0f, 1f) * Mathf.Pi) * cellW * 0.86f;
            float shadowShrink = 1f - Mathf.Sin(Mathf.Clamp(jumpT, 0f, 1f) * Mathf.Pi) * 0.35f;
            Ellipse(g, new Vector2(jx, RowGroundY(1) + 3f), 30f * unit * shadowShrink, 9f * unit * shadowShrink, Shadow);
            Zombie(ZombieKind.Jumper, 5.62f, 1, 0.95f, ZombieState.Jumping, lift);
        }

        // ---------------- Row 2: Cherry Bomb about to pop, a thrown Imp and the Giant behind it
        Plant(PlantKind.CherryBomb, 1, 2, () =>
        {
            var look = PlantLook.Ready;
            look.Time = time + 0.5f;
            look.TriggerProgress = 0.35f;
            return look;
        });
        Zombie(ZombieKind.Imp, 3.12f, 2, 0.74f);
        Zombie(ZombieKind.Giant, 5.72f, 2, 1.22f);

        // ---------------- Foreground hedge overlapping the lawn's bottom edge
        float fgBottom = origin.Y + h - 16f;
        float moundY = lawnBottom + rowH * 0.16f;
        float bandH = fgBottom - moundY;
        if (bandH > 40f)
        {
            float bandX = left - 8f;
            float bandW = right - bandX + 8f;
            // Base strip of the hedge; the mounds below sit on its top edge and hide the seams.
            RRect(g, bandX, moundY, bandW, bandH, 26f, Hex("#0C2A21", 0.97f));
            RRect(g, bandX + 8f, moundY + 18f, bandW - 16f, bandH - 26f, 20f, Hex("#103428", 0.88f));
            float[] fx = { 0.07f, 0.20f, 0.34f, 0.49f, 0.64f, 0.79f, 0.93f };
            for (int i = 0; i < fx.Length; i++)
            {
                float cx = origin.X + w * fx[i];
                float r = Mathf.Min(w * 0.07f, 48f) * (0.90f + 0.16f * ((i * 5) % 3));
                float ry = r * 0.80f;
                float cy = moundY - ry * 0.12f;
                // contact shadow, body, then a light crown so the mound reads as foliage
                Ellipse(g, new Vector2(cx, cy + 6f), r * 1.24f, ry, Hex("#08201A", 0.55f));
                Ellipse(g, new Vector2(cx, cy), r * 1.18f, ry, i % 2 == 0 ? Hex("#18523F") : Hex("#144638"));
                Ellipse(g, new Vector2(cx - r * 0.24f, cy - ry * 0.36f), r * 0.70f, ry * 0.52f, Hex("#237460", 0.50f));
                // blossom resting on the crown
                string blossom = i % 3 == 0 ? "#FFD574" : i % 3 == 1 ? "#8FF7DD" : "#FF9B8A";
                var bpos = new Vector2(cx + r * 0.10f, cy - ry * 0.62f);
                float br = Mathf.Max(3.2f, cellW * 0.075f);
                g.DrawCircle(bpos, br * 2.0f, Hex(blossom, 0.18f));
                g.DrawCircle(bpos, br, Hex(blossom, 0.95f));
                g.DrawCircle(bpos + new Vector2(-br * 0.3f, -br * 0.3f), br * 0.38f, Hex("#FFFFFF", 0.75f));
            }
        }
    }

    /// <summary>Small cost bubble drawn in art coordinates (used by BoardView).</summary>
    public static void DrawCostBadge(CanvasItem g, Vector2 center, string text, Color bg, Color fg, float scale = 1f)
    {
        float width = 26 + text.Length * 8.5f;
        RRect(g, center.X - width * 0.5f, center.Y - 11, width, 22, 11, WithAlpha(bg, 0.92f));
        g.DrawCircle(new Vector2(center.X - width * 0.5f + 11, center.Y), 4.5f, Hex("#FFC857"));
        g.DrawLine(new Vector2(center.X - width * 0.5f + 9, center.Y), new Vector2(center.X - width * 0.5f + 13, center.Y), Hex("#9B5A12"), 1.5f, true);
        g.DrawString(UiTheme.FontBold, new Vector2(center.X - width * 0.5f + 18, center.Y + 5), text, HorizontalAlignment.Left, width - 22, 12, fg);
    }
}
