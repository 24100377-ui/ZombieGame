using System;
using System.Collections.Generic;
using System.Linq;
using BudgetDefense.Core.Data;
using BudgetDefense.Core.Models;
using BudgetDefense.Core.Simulation;
using Godot;
using SimEngine = BudgetDefense.Core.Simulation.Simulation;

namespace BudgetDefense.UI;

/// <summary>
/// The lawn: a 3×9 grid rendered entirely with procedural vector art. In Preparation mode it handles
/// hover/click/right-click cell input for the formation editor. In Battle mode it renders a Simulation
/// state directly, which makes it equally suitable for live play and deterministic replay playback.
/// </summary>
public partial class BoardView : Control
{
    public enum BoardMode
    {
        Preparation,
        Battle,
    }

    private sealed class Fx
    {
        public string Kind = string.Empty;
        public int Row;
        public float X;
        public float X2;
        public float Value;
        public float Radius;
        public float Age;
        public float Duration = 0.5f;
        public Color Color = Colors.White;
        public string Text = string.Empty;
        public int Seed;
        public PlantKind? PlantKind;
    }

    private GameDatabase _db = null!;
    private LevelDefinition _level = null!;

    // Preparation state
    private List<FormationEntry> _prepFormation = new();
    private PlantKind? _brush;
    private Vector2I? _selectedCell;
    private Vector2I? _hoverCell;

    // Battle state
    private SimEngine? _sim;
    private int _eventCursor;
    private readonly List<Fx> _fx = new();
    private float _animTime;
    private int _fxSeed = 17;

    // Layout cache (valid after LayoutBoard())
    private float _gridX, _gridY, _colW, _rowH, _homeWidth;
    private Rect2 _homeRect;

    public BoardView()
    {
        MouseFilter = MouseFilterEnum.Stop;
        CustomMinimumSize = new Vector2(600, 360);
        FocusMode = FocusModeEnum.None;
    }

    public BoardMode Mode { get; private set; } = BoardMode.Preparation;
    public bool Paused { get; set; }

    public event Action<int, int>? CellLeftClicked;
    public event Action<int, int>? CellRightClicked;

    public override void _Ready()
    {
        MouseExited += OnMouseExited;
        Resized += QueueRedraw;
    }

    // ---------------------------------------------------------------------
    // Setup / state intake
    // ---------------------------------------------------------------------

    public void SetupPreparation(GameDatabase db, LevelDefinition level, IEnumerable<FormationEntry> formation, PlantKind? brush, Vector2I? selected)
    {
        _db = db;
        _level = level;
        Mode = BoardMode.Preparation;
        _sim = null;
        _fx.Clear();
        _prepFormation = formation.Select(e => e.Clone()).ToList();
        _brush = brush;
        _selectedCell = selected;
        _hoverCell = null;
        QueueRedraw();
    }

    public void SetPreparationState(IEnumerable<FormationEntry> formation, PlantKind? brush, Vector2I? selected)
    {
        _prepFormation = formation.Select(e => e.Clone()).ToList();
        _brush = brush;
        _selectedCell = selected;
        QueueRedraw();
    }

    public void SetupBattle(GameDatabase db, LevelDefinition level)
    {
        _db = db;
        _level = level;
        Mode = BoardMode.Battle;
        _prepFormation.Clear();
        _brush = null;
        _selectedCell = null;
        _hoverCell = null;
        _sim = null;
        _fx.Clear();
        _eventCursor = 0;
        QueueRedraw();
    }

    /// <summary>Shows a simulation state directly and clears transient effects (used after a replay seek).</summary>
    public void ShowSimulation(SimEngine sim)
    {
        _sim = sim;
        _eventCursor = sim.Events.Count;
        _fx.Clear();
        QueueRedraw();
    }

    /// <summary>Processes events appended to the simulation since the previous tick and spawns VFX for them.</summary>
    public void AfterSimulationStep(SimEngine sim, bool spawnEffects = true)
    {
        _sim = sim;
        int count = sim.Events.Count;
        if (_eventCursor > count) _eventCursor = count;
        for (int i = _eventCursor; i < count; i++)
        {
            if (spawnEffects)
            {
                SpawnFx(sim.Events[i]);
            }
        }

        _eventCursor = count;
        QueueRedraw();
    }

    private void OnMouseExited()
    {
        if (_hoverCell is not null)
        {
            _hoverCell = null;
            QueueRedraw();
        }
    }

    /// <summary>QA hook: forces the hovered cell (ghost plant + range preview) without moving the mouse.</summary>
    public void QaSetHover(Vector2I? cell)
    {
        _hoverCell = cell;
        QueueRedraw();
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (Mode != BoardMode.Preparation) return;

        if (@event is InputEventMouseMotion motion)
        {
            var cell = PixelToCell(motion.Position);
            if (cell != _hoverCell)
            {
                _hoverCell = cell;
                QueueRedraw();
            }
        }
        else if (@event is InputEventMouseButton button)
        {
            var cell = PixelToCell(button.Position);
            _hoverCell = cell;
            if (button.Pressed && cell is { } c)
            {
                if (button.ButtonIndex == MouseButton.Left)
                {
                    CellLeftClicked?.Invoke(c.X, c.Y);
                    AcceptEvent();
                }
                else if (button.ButtonIndex == MouseButton.Right)
                {
                    CellRightClicked?.Invoke(c.X, c.Y);
                    AcceptEvent();
                }
            }
        }
    }

    // ---------------------------------------------------------------------
    // Frame updates
    // ---------------------------------------------------------------------

    public override void _Process(double delta)
    {
        if (Mode == BoardMode.Preparation)
        {
            _animTime += (float)delta;
            QueueRedraw();
            return;
        }

        if (_sim is null) return;

        if (!Paused)
        {
            float dt = Mathf.Min((float)delta, 0.1f);
            if (_fx.Count > 0)
            {
                for (int i = _fx.Count - 1; i >= 0; i--)
                {
                    _fx[i].Age += dt;
                    if (_fx[i].Age >= _fx[i].Duration)
                    {
                        _fx.RemoveAt(i);
                    }
                }
            }

            QueueRedraw();
        }
    }

    // ---------------------------------------------------------------------
    // Layout helpers
    // ---------------------------------------------------------------------

    private void LayoutBoard()
    {
        if (_level is null) return;
        int rows = _level.Rows;
        int cols = _level.Columns;
        float pad = Mathf.Clamp(Size.Y * 0.035f, 10f, 22f);
        float availW = Size.X - pad * 2f;
        float availH = Size.Y - pad * 2f;
        float homeW = Mathf.Clamp(Size.X * 0.082f, 62f, 88f);

        float colW = (availW - homeW) / cols;
        float rowH = Mathf.Min(availH / rows, colW * 1.60f);
        if (rowH < colW * 1.22f)
        {
            colW = rowH / 1.22f;
        }

        float totalW = colW * cols + homeW;
        float totalH = rowH * rows;
        _homeWidth = homeW;
        _colW = colW;
        _rowH = rowH;
        _gridX = (Size.X - totalW) * 0.5f + homeW;
        _gridY = (Size.Y - totalH) * 0.5f;
        _homeRect = new Rect2(_gridX - homeW + 3, _gridY, homeW - 6, totalH);
    }

    private float XToPixel(float x) => _gridX + (x + 0.5f) * _colW;

    private float RowCenterY(int row) => _gridY + (row + 0.5f) * _rowH;

    private float RowGroundY(int row) => RowCenterY(row) + _rowH * 0.28f;

    private float PlantScale => _colW / 114f;

    private Vector2 CellCenter(Vector2I cell) => new(_gridX + (cell.Y + 0.5f) * _colW, RowCenterY(cell.X));

    private Rect2 CellRect(int row, int col) => new(_gridX + col * _colW, _gridY + row * _rowH, _colW, _rowH);

    private Vector2I? PixelToCell(Vector2 pos)
    {
        if (_level is null) return null;
        if (pos.X < _gridX || pos.Y < _gridY) return null;
        int col = (int)((pos.X - _gridX) / _colW);
        int row = (int)((pos.Y - _gridY) / _rowH);
        if (row < 0 || row >= _level.Rows || col < 0 || col >= _level.Columns) return null;
        return new Vector2I(row, col);
    }

    private FormationEntry? PrepPlantAt(int row, int col)
    {
        foreach (var e in _prepFormation)
        {
            if (e.Row == row && e.Col == col) return e;
        }

        return null;
    }

    // ---------------------------------------------------------------------
    // Drawing
    // ---------------------------------------------------------------------

    public override void _Draw()
    {
        if (_db is null || _level is null) return;
        LayoutBoard();

        DrawHomeStrip();
        DrawTiles();
        DrawRangeHints();

        if (Mode == BoardMode.Preparation)
        {
            DrawPreparationPlants();
        }
        else if (_sim is not null)
        {
            DrawBattleEntities();
        }

        if (Mode == BoardMode.Battle)
        {
            DrawEffects();
        }

        if (Mode == BoardMode.Preparation)
        {
            DrawPrepFooterCue();
        }
    }

    private static void RRect(CanvasItem g, float x, float y, float w, float h, float r, Color color)
    {
        // Zero-width/height rounded rects (e.g. a 0% progress bar) produce degenerate polygons.
        if (w <= 0.01f || h <= 0.01f) return;
        // Keep the corner radius strictly inside half of each side: at exactly half, the straight
        // edge collapses and two corner endpoints coincide, which breaks polygon triangulation.
        r = Mathf.Min(r, Mathf.Min(w, h) * 0.5f - 0.25f);
        if (r <= 0.1f)
        {
            g.DrawRect(new Rect2(x, y, w, h), color);
            return;
        }
        var pts = new List<Vector2>(28);
        void Corner(float cx, float cy, float start)
        {
            for (int i = 0; i <= 5; i++)
            {
                float a = start + Mathf.Pi * 0.5f * i / 5f;
                pts.Add(new Vector2(cx + Mathf.Cos(a) * r, cy + Mathf.Sin(a) * r));
            }
        }

        Corner(x + w - r, y + r, -Mathf.Pi * 0.5f);
        Corner(x + w - r, y + h - r, 0f);
        Corner(x + r, y + h - r, Mathf.Pi * 0.5f);
        Corner(x + r, y + r, Mathf.Pi);
        g.DrawColoredPolygon(pts.ToArray(), color);
    }

    private static void StrokeRRect(CanvasItem g, float x, float y, float w, float h, float r, Color color, float width)
    {
        if (w <= 0.01f || h <= 0.01f) return;
        r = Mathf.Min(r, Mathf.Min(w, h) * 0.5f - 0.25f);
        if (r <= 0.1f)
        {
            g.DrawRect(new Rect2(x, y, w, h), color, filled: false, width: width);
            return;
        }

        var pts = new List<Vector2>();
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
        pts.Add(pts[0]);
        g.DrawPolyline(pts.ToArray(), color, width, true);
    }

    private void DrawHomeStrip()
    {
        var r = _homeRect;
        RRect(this, r.Position.X, r.Position.Y, r.Size.X, r.Size.Y, 20, new Color(0.03f, 0.10f, 0.085f, 0.92f));
        StrokeRRect(this, r.Position.X, r.Position.Y, r.Size.X, r.Size.Y, 20, UiColors.A(UiColors.Stroke, 0.55f), 1.5f);

        // Wooden porch planks
        for (int i = 0; i < 6; i++)
        {
            float y = r.Position.Y + 14 + i * (r.Size.Y - 28) / 5f;
            DrawLine(new Vector2(r.Position.X + 12, y), new Vector2(r.End.X - 12, y), UiColors.A(UiColors.Stroke, 0.22f), 1.2f, true);
        }

        // Mini house emblem
        var c = new Vector2(r.Position.X + r.Size.X * 0.5f, r.Position.Y + r.Size.Y * 0.5f);
        float s = Mathf.Min(r.Size.X, r.Size.Y * 0.3f);
        var roof = new[]
        {
            c + new Vector2(-s * 0.48f, -s * 0.10f), c + new Vector2(0, -s * 0.55f), c + new Vector2(s * 0.48f, -s * 0.10f),
        };
        DrawColoredPolygon(roof, UiColors.Gold);
        RRect(this, c.X - s * 0.34f, c.Y - s * 0.08f, s * 0.68f, s * 0.52f, s * 0.08f, UiColors.Text);
        RRect(this, c.X - s * 0.10f, c.Y + s * 0.12f, s * 0.20f, s * 0.32f, s * 0.04f, new Color("#8A5A32"));
        DrawRect(new Rect2(c.X - s * 0.27f, c.Y + s * 0.02f, s * 0.13f, s * 0.13f), UiColors.A(UiColors.Mint, 0.8f));
        DrawRect(new Rect2(c.X + s * 0.14f, c.Y + s * 0.02f, s * 0.13f, s * 0.13f), UiColors.A(UiColors.Mint, 0.8f));

        // Label
        DrawString(UiTheme.FontBold, new Vector2(r.Position.X, r.Position.Y + 22), "NHÀ", HorizontalAlignment.Center, r.Size.X, 11, UiColors.A(UiColors.Muted, 0.85f));

        // Danger line on the house/lawn boundary
        var lineColor = UiColors.A(UiColors.Danger, 0.45f);
        float x = _gridX - 3;
        for (float y = _gridY + 8; y < _gridY + _rowH * _level.Rows - 8; y += 16)
        {
            DrawLine(new Vector2(x, y), new Vector2(x, Mathf.Min(y + 8, _gridY + _rowH * _level.Rows - 8)), lineColor, 2.2f, true);
        }
    }

    private void DrawTiles()
    {
        int rows = _level.Rows;
        int cols = _level.Columns;

        for (int row = 0; row < rows; row++)
        {
            for (int col = 0; col < cols; col++)
            {
                var rect = CellRect(row, col);
                var draw = new Rect2(rect.Position + new Vector2(3, 3), rect.Size - new Vector2(6, 6));

                bool even = (row + col) % 2 == 0;
                var baseColor = even ? new Color("#2D7059") : new Color("#296650");
                bool hover = _hoverCell is { } h && h.X == row && h.Y == col;
                bool selected = _selectedCell is { } s && s.X == row && s.Y == col;

                if (selected)
                {
                    baseColor = new Color("#3D8C6D");
                }
                else if (hover && Mode == BoardMode.Preparation)
                {
                    baseColor = new Color("#398468");
                }

                RRect(this, draw.Position.X, draw.Position.Y, draw.Size.X, draw.Size.Y, 12, baseColor);
                // top sun-lit edge + bottom shade
                DrawLine(draw.Position + new Vector2(13, 1.5f), draw.Position + new Vector2(draw.Size.X - 13, 1.5f), new Color(1, 1, 1, even ? 0.10f : 0.07f), 2f, true);
                DrawLine(draw.Position + new Vector2(14, draw.Size.Y - 1.8f), draw.Position + new Vector2(draw.Size.X - 14, draw.Size.Y - 1.8f), new Color(0, 0, 0, 0.13f), 2.2f, true);
                // grass tufts
                float gx = draw.Position.X + draw.Size.X * 0.18f + ((row * 7 + col * 13) % 5) * draw.Size.X * 0.13f;
                float gy = draw.Position.Y + draw.Size.Y * 0.82f;
                DrawLine(new Vector2(gx, gy), new Vector2(gx - 2.5f, gy - 6), new Color(0.76f, 0.92f, 0.66f, 0.13f), 1.5f, true);
                DrawLine(new Vector2(gx + 1.5f, gy), new Vector2(gx + 4, gy - 5), new Color(0.76f, 0.92f, 0.66f, 0.13f), 1.5f, true);

                if (selected)
                {
                    StrokeRRect(this, draw.Position.X + 1.5f, draw.Position.Y + 1.5f, draw.Size.X - 3, draw.Size.Y - 3, 12, UiColors.Gold, 3f);
                    StrokeRRect(this, draw.Position.X + 5, draw.Position.Y + 5, draw.Size.X - 10, draw.Size.Y - 10, 9, UiColors.A(UiColors.Gold, 0.25f), 5f);
                }
                else if (hover && Mode == BoardMode.Preparation)
                {
                    StrokeRRect(this, draw.Position.X + 1.5f, draw.Position.Y + 1.5f, draw.Size.X - 3, draw.Size.Y - 3, 12, UiColors.A(UiColors.Accent, 0.55f), 2f);
                }
            }
        }

        // Column numbers along the top row's top-left corner (small, subtle planning aid)
        if (Mode == BoardMode.Preparation)
        {
            for (int col = 0; col < cols; col++)
            {
                var r = CellRect(0, col);
                DrawString(UiTheme.FontSemiBold, new Vector2(r.Position.X + 10, r.Position.Y + 17), (col + 1).ToString(), HorizontalAlignment.Left, 30, 10, new Color(1, 1, 1, 0.22f));
            }
        }

        // Spawn arrows on the right edge
        float ex = _gridX + cols * _colW - 6;
        for (int row = 0; row < rows; row++)
        {
            float cy = RowGroundY(row) - _rowH * 0.34f;
            for (int k = 0; k < 2; k++)
            {
                float ax = ex + 3 + k * 7;
                DrawLine(new Vector2(ax + 5, cy - 5), new Vector2(ax, cy), new Color(1, 0.55f, 0.43f, 0.35f - k * 0.1f), 2.2f, true);
                DrawLine(new Vector2(ax + 5, cy + 5), new Vector2(ax, cy), new Color(1, 0.55f, 0.43f, 0.35f - k * 0.1f), 2.2f, true);
            }
        }
    }

    // ---------------------------------------------------------------------
    // Preparation content
    // ---------------------------------------------------------------------

    private void DrawPreparationPlants()
    {
        foreach (var entry in _prepFormation.OrderBy(e => e.Row).ThenBy(e => e.Col))
        {
            DrawPrepPlant(entry.Kind, entry.Row, entry.Col, ghost: false);
        }

        // Ghost preview for the active brush / moving plant
        PlantKind? ghostKind = null;
        if (_brush is { } brush && _hoverCell is { } hover && PrepPlantAt(hover.X, hover.Y) is null)
        {
            ghostKind = brush;
            DrawPrepPlant(brush, hover.X, hover.Y, ghost: true);
        }
        else if (_brush is null && _selectedCell is { } selected && _hoverCell is { } target && target != selected && PrepPlantAt(target.X, target.Y) is null)
        {
            var moving = PrepPlantAt(selected.X, selected.Y);
            if (moving is not null)
            {
                ghostKind = moving.Kind;
                DrawPrepPlant(moving.Kind, target.X, target.Y, ghost: true);
                var from = CellCenter(selected);
                var to = CellCenter(target);
                DrawDashedLine(from + new Vector2(0, _rowH * 0.26f), to + new Vector2(0, _rowH * 0.26f), UiColors.A(UiColors.Gold, 0.7f), 2.4f, 10f);
            }
        }
        _ = ghostKind;
    }

    private void DrawPrepPlant(PlantKind kind, int row, int col, bool ghost)
    {
        var pos = new Vector2(_gridX + (col + 0.5f) * _colW, RowGroundY(row));
        float scale = PlantScale * (kind == PlantKind.CherryBomb ? 1.02f : 1f);
        var look = PlantLook.Ready;
        look.Time = _animTime + row * 0.5f + col * 0.17f;
        look.TriggerProgress = -1f;
        Art.DrawPlantAt(this, kind, look, pos, 0f, new Vector2(scale, scale));

        if (ghost)
        {
            var rect = CellRect(row, col);
            var draw = new Rect2(rect.Position + new Vector2(3, 3), rect.Size - new Vector2(6, 6));
            // Wash the plant with the tile colour so the preview reads as translucent without needing modulate.
            RRect(this, draw.Position.X, draw.Position.Y, draw.Size.X, draw.Size.Y, 12, UiColors.A(UiColors.TileHover, 0.42f));
            StrokeRRect(this, draw.Position.X + 2, draw.Position.Y + 2, draw.Size.X - 4, draw.Size.Y - 4, 11, UiColors.Accent, 2.4f);
            var def = _db.GetPlant(kind);
            Art.DrawCostBadge(this, new Vector2(draw.End.X - 32, draw.Position.Y + 17), def.Cost.ToString(), UiColors.Accent, UiColors.Ink);
        }
        else
        {
            var def = _db.GetPlant(kind);
            var rect = CellRect(row, col);
            var badgeCenter = new Vector2(rect.End.X - 31, rect.Position.Y + 18);
            Color badgeBg = _selectedCell is { } s && s.X == row && s.Y == col ? UiColors.Gold : UiColors.A(UiColors.BgDeep, 0.88f);
            Color badgeFg = _selectedCell is { } s2 && s2.X == row && s2.Y == col ? UiColors.Ink : UiColors.Gold;
            Art.DrawCostBadge(this, badgeCenter, def.Cost.ToString(), badgeBg, badgeFg);
        }
    }

    private void DrawRangeHints()
    {
        if (Mode != BoardMode.Preparation) return;

        // Hovering a placed plant previews its range; hovering a ghost previews the brush's range.
        PlantKind? hintKind = null;
        int hintRow = 0, hintCol = 0;

        if (_hoverCell is { } hover)
        {
            var occupant = PrepPlantAt(hover.X, hover.Y);
            if (_brush is { } brush && occupant is null)
            {
                hintKind = brush;
                hintRow = hover.X;
                hintCol = hover.Y;
            }
            else if (occupant is not null)
            {
                hintKind = occupant.Kind;
                hintRow = hover.X;
                hintCol = hover.Y;
            }
        }

        if (hintKind is null && _selectedCell is { } sel && PrepPlantAt(sel.X, sel.Y) is { } selectedPlant)
        {
            hintKind = selectedPlant.Kind;
            hintRow = sel.X;
            hintCol = sel.Y;
        }

        if (hintKind is { } kind)
        {
            DrawRangeHint(kind, hintRow, hintCol);
        }
    }

    private void DrawRangeHint(PlantKind kind, int row, int col)
    {
        var def = _db.GetPlant(kind);
        int rows = _level.Rows;
        int cols = _level.Columns;
        float x0 = _gridX;
        float x1 = _gridX + cols * _colW;

        void Band(int r, float fromX, float toX, Color fill, Color stroke, float width = 2f)
        {
            if (r < 0 || r >= rows) return;
            float left = Mathf.Max(x0, XToPixel(fromX));
            float right = Mathf.Min(x1, XToPixel(toX));
            if (right <= left) return;
            float top = _gridY + r * _rowH + 6;
            float h = _rowH - 12;
            RRect(this, left, top, right - left, h, 10, fill);
            StrokeRRect(this, left + 1, top + 1, right - left - 2, h - 2, 10, stroke, width);
        }

        switch (kind)
        {
            case PlantKind.Peashooter:
                Band(row, col + 0.45f, Mathf.Min(cols - 0.5f, col + (float)def.AttackRange), UiColors.A(UiColors.Accent, 0.07f), UiColors.A(UiColors.Accent, 0.4f));
                break;
            case PlantKind.WallNut:
                Band(row, col - 0.42f, col + 0.42f, UiColors.A(UiColors.Gold, 0.08f), UiColors.A(UiColors.Gold, 0.4f));
                break;
            case PlantKind.PotatoMine:
                DrawEllipseHint(new Vector2(XToPixel(col), RowCenterY(row)), (float)def.EffectRadius * _colW * 1.12f, _rowH * 0.42f, UiColors.A(UiColors.Gold, 0.13f), UiColors.A(UiColors.Gold, 0.75f), 2.2f);
                Band(row, col - (float)def.TriggerRange, col + (float)def.TriggerRange, UiColors.A(UiColors.Gold, 0.07f), UiColors.A(UiColors.Gold, 0.35f), 1.5f);
                break;
            case PlantKind.Blover:
                Band(row, col - (float)def.EffectBackward, col + (float)def.EffectForward, UiColors.A(UiColors.Mint, 0.09f), UiColors.A(UiColors.Mint, 0.55f));
                Band(row, col - (float)def.EffectBackward, col + (float)def.TriggerRange, UiColors.A(UiColors.Mint, 0.09f), UiColors.A(UiColors.Mint, 0.6f), 1.5f);
                break;
            case PlantKind.Jalapeno:
                Band(row, -0.5f, cols - 0.5f, UiColors.A(UiColors.Orange, 0.075f), UiColors.A(UiColors.Orange, 0.55f));
                Band(row, col - (float)def.EffectBackward, col + (float)def.TriggerRange, UiColors.A(UiColors.Orange, 0.10f), UiColors.A(UiColors.Gold, 0.7f), 1.6f);
                break;
            case PlantKind.CherryBomb:
                for (int dr = -1; dr <= 1; dr++)
                {
                    int rr = row + dr;
                    if (rr < 0 || rr >= rows) continue;
                    float rx = (float)def.EffectRadius * _colW * (dr == 0 ? 1.0f : 0.76f);
                    float cx = Mathf.Clamp(XToPixel(col), x0 + rx * 0.7f, x1 - rx * 0.7f);
                    DrawEllipseHint(new Vector2(cx, RowCenterY(rr)), rx, _rowH * 0.42f, UiColors.A(UiColors.Danger, dr == 0 ? 0.12f : 0.075f), UiColors.A(UiColors.Danger, dr == 0 ? 0.7f : 0.45f), 2f);
                }

                Band(row, col - (float)def.EffectBackward, col + (float)def.TriggerRange, UiColors.A(UiColors.Gold, 0.11f), UiColors.A(UiColors.Gold, 0.55f), 1.5f);
                break;
        }
    }

    private void DrawEllipseHint(Vector2 center, float rx, float ry, Color fill, Color stroke, float width)
    {
        const int segments = 44;
        var pts = new Vector2[segments + 1];
        for (int i = 0; i <= segments; i++)
        {
            float a = Mathf.Tau * i / segments;
            pts[i] = center + new Vector2(Mathf.Cos(a) * rx, Mathf.Sin(a) * ry);
        }

        DrawColoredPolygon(pts[..segments], fill);
        DrawPolyline(pts, stroke, width, true);
    }

    private void DrawPrepFooterCue()
    {
        // If nothing is placed yet, show a friendly hint over the empty field.
        if (_prepFormation.Count == 0)
        {
            var center = new Vector2(_gridX + _level.Columns * _colW * 0.5f, RowCenterY(1) - _rowH * 0.08f);
            float w = Mathf.Min(_colW * 5.4f, 420);
            RRect(this, center.X - w * 0.5f, center.Y - 27, w, 54, 27, UiColors.A(UiColors.BgDeep, 0.72f));
            StrokeRRect(this, center.X - w * 0.5f, center.Y - 27, w, 54, 27, UiColors.A(UiColors.Stroke, 0.8f), 1.5f);
            DrawString(UiTheme.FontSemiBold, new Vector2(center.X - w * 0.5f, center.Y + 6), "Chọn một loại cây rồi nhấp vào ô trống", HorizontalAlignment.Center, w, 14, UiColors.A(UiColors.Text, 0.92f));
        }
    }

    private void DrawDashedLine(Vector2 from, Vector2 to, Color color, float width, float dash)
    {
        float len = from.DistanceTo(to);
        if (len < 1) return;
        var dir = (to - from) / len;
        for (float d = 0; d < len; d += dash * 2)
        {
            var a = from + dir * d;
            var b = from + dir * Mathf.Min(len, d + dash);
            DrawLine(a, b, color, width, true);
        }
    }

    // ---------------------------------------------------------------------
    // Battle content
    // ---------------------------------------------------------------------

    private void DrawBattleEntities()
    {
        var sim = _sim!;
        float time = (float)sim.Time;

        // Plants
        foreach (var plant in sim.Plants.OrderBy(p => p.Row).ThenBy(p => p.Col))
        {
            var pos = new Vector2(_gridX + (plant.Col + 0.5f) * _colW, RowGroundY(plant.Row));
            float scale = PlantScale;
            var def = plant.Definition;
            float nudge = 1f;
            if (plant.Kind == PlantKind.CherryBomb) nudge = 1.02f;

            var look = new PlantLook
            {
                Time = time + plant.Row * 0.4f,
                Armed = plant.Armed,
                ArmProgress = (float)plant.ArmProgress,
                TriggerProgress = plant.IsTriggered ? (float)plant.TriggerProgress : -1f,
                Health = (float)plant.HealthFraction,
            };

            // Subtle pop when a consumable starts its fuse
            if (plant.IsTriggered)
            {
                float pulse = Mathf.Sin((float)plant.TriggerProgress * Mathf.Pi);
                scale *= 1f + pulse * 0.05f;
            }

            Art.DrawPlantAt(this, plant.Kind, look, pos, 0f, new Vector2(scale * nudge, scale * nudge));

            // Plant health bar (only while damaged or for blockers)
            if (plant.HealthFraction < 0.999f || plant.BlocksZombies)
            {
                float barW = Mathf.Clamp(_colW * 0.56f, 40, 72);
                float barY = pos.Y - 102f * scale - 10f;
                DrawHealthBar(new Vector2(pos.X - barW * 0.5f, barY), barW, 6f, (float)plant.HealthFraction, hiddenAtFull: plant.Kind == PlantKind.WallNut || plant.Kind == PlantKind.Peashooter);
            }

            // Arm progress pips for an unarmed Potato Mine
            if (plant.Kind == PlantKind.PotatoMine && !plant.Armed)
            {
                float barW = Mathf.Clamp(_colW * 0.5f, 36, 64);
                Vector2 p = new(pos.X - barW * 0.5f, pos.Y - 70f * scale);
                RRect(this, p.X, p.Y, barW, 6, 3, UiColors.A(UiColors.BgDeep, 0.8f));
                RRect(this, p.X, p.Y, barW * Mathf.Clamp((float)plant.ArmProgress, 0f, 1f), 6, 3, UiColors.Gold);
            }
        }

        // Projectiles
        foreach (var pea in sim.Projectiles)
        {
            if (!pea.Active) continue;
            var pos = new Vector2(XToPixel((float)pea.X), RowGroundY(pea.Row) - _rowH * 0.20f);
            float r = Mathf.Clamp(_colW * 0.085f, 6.5f, 10f);
            DrawCircle(pos, r * 1.9f, UiColors.A(UiColors.Accent, 0.16f));
            DrawCircle(pos, r + 2f, new Color("#1F6B3A"));
            DrawCircle(pos, r, new Color("#9AF07A"));
            DrawCircle(pos - new Vector2(r * 0.3f, r * 0.32f), r * 0.36f, new Color(1, 1, 1, 0.85f));
            DrawLine(pos - new Vector2(r * 2.4f, 0), pos - new Vector2(r * 0.8f, 0), UiColors.A(UiColors.Accent, 0.35f), r * 0.9f, true);
        }

        // Zombies: far ones (right) first, then nearer ones, row by row
        var zombies = sim.Zombies.OrderBy(z => z.Row).ThenByDescending(z => z.X).ThenByDescending(z => z.Id).ToList();
        foreach (var zombie in zombies)
        {
            DrawZombie(zombie, time);
        }
    }

    private void DrawZombie(ZombieInstance zombie, float time)
    {
        float scale = ZombieArtScale(zombie.Kind);
        float groundY = RowGroundY(zombie.Row);
        var groundPos = new Vector2(XToPixel((float)zombie.X), groundY);

        bool jumping = zombie.State == ZombieState.Jumping;
        float jumpProgress = (float)Math.Clamp(zombie.StateProgress, 0.0, 1.0);
        float lift = jumping ? Mathf.Sin(jumpProgress * Mathf.Pi) * _colW * 0.92f : 0f;
        float rot = jumping ? Mathf.Lerp(-0.22f, 0.16f, jumpProgress) : 0f;

        if (jumping)
        {
            // Separate ground shadow that stays on the lawn while the zombie arcs overhead.
            float shrink = 1f - Mathf.Sin(jumpProgress * Mathf.Pi) * 0.35f;
            DrawEllipse(groundPos + new Vector2(0, 2), 30f * scale * shrink, 9f * scale * shrink, new Color(0, 0.04f, 0.03f, 0.26f));
        }

        // Hit shake for zombies being attacked? Sim has no hit timer; keep animation deterministic from state.
        var pos = groundPos + new Vector2(0, -lift);
        var look = new ZombieLook
        {
            Time = time + zombie.Id * 0.37f,
            State = zombie.State,
            StateProgress = (float)zombie.StateProgress,
            NoShadow = jumping,
        };
        Art.DrawZombieAt(this, zombie.Kind, look, pos, rot, new Vector2(scale, scale));

        // Health bar
        float topUnits = zombie.Kind switch
        {
            ZombieKind.Normal => 124f,
            ZombieKind.Jumper => 128f,
            ZombieKind.Shoveler => 126f,
            ZombieKind.Giant => 150f,
            ZombieKind.Imp => 118f,
            _ => 124f,
        };
        float barW = zombie.Kind == ZombieKind.Giant ? Mathf.Clamp(_colW * 0.9f, 70, 110) : Mathf.Clamp(_colW * 0.62f, 46, 78);
        float barY = pos.Y - topUnits * scale - 10f;
        DrawHealthBar(new Vector2(pos.X - barW * 0.5f, barY), barW, 6.5f, (float)zombie.HealthFraction, hiddenAtFull: false);

        // Small condition chips under the bar for special states
        if (zombie.Kind == ZombieKind.Jumper && zombie.JumpsLeft == 0 && zombie.State == ZombieState.Moving)
        {
            // jumped already: subtle dashed outline of the bar
        }

        if (zombie.State == ZombieState.Digging)
        {
            float p = (float)Math.Clamp(zombie.StateProgress, 0.0, 1.0);
            DrawArc(new Vector2(pos.X, pos.Y - 60f * scale), 40f * scale, -2.4f, -2.4f + Mathf.Pi * 1.55f * p, 20, UiColors.Gold, 4f, true);
        }
    }

    private float ZombieArtScale(ZombieKind kind) => kind switch
    {
        ZombieKind.Giant => PlantScale * 1.38f,
        ZombieKind.Imp => PlantScale * 0.66f,
        ZombieKind.Jumper => PlantScale * 0.93f,
        ZombieKind.Shoveler => PlantScale * 0.95f,
        _ => PlantScale * 0.92f,
    };

    private void DrawHealthBar(Vector2 pos, float width, float height, float fraction, bool hiddenAtFull)
    {
        if (hiddenAtFull && fraction >= 0.999f) return;
        fraction = Mathf.Clamp(fraction, 0f, 1f);
        RRect(this, pos.X - 1.5f, pos.Y - 1.5f, width + 3f, height + 3f, 5, new Color(0.02f, 0.08f, 0.065f, 0.82f));
        Color fill = fraction > 0.5f ? UiColors.Accent : fraction > 0.25f ? UiColors.Gold : UiColors.Danger;
        if (fraction > 0.005f)
        {
            RRect(this, pos.X, pos.Y, Mathf.Max(height, width * fraction), height, 4, fill);
        }
    }

    private static void DrawEllipse(CanvasItem g, Vector2 center, float rx, float ry, Color color)
    {
        const int n = 24;
        var pts = new Vector2[n];
        for (int i = 0; i < n; i++)
        {
            float a = Mathf.Tau * i / n;
            pts[i] = center + new Vector2(Mathf.Cos(a) * rx, Mathf.Sin(a) * ry);
        }

        g.DrawColoredPolygon(pts, color);
    }

    // ---------------------------------------------------------------------
    // VFX from simulation events
    // ---------------------------------------------------------------------

    private static float Rnd(int seed)
    {
        unchecked
        {
            uint x = (uint)(seed * 747796405 + 2891336453);
            x = ((x >> (int)((x >> 28) + 4)) ^ x) * 277803737u;
            x = (x >> 22) ^ x;
            return (x & 0xFFFFFF) / 16777216f;
        }
    }

    private void AddFx(Fx fx)
    {
        fx.Seed = _fxSeed++;
        _fx.Add(fx);
        if (_fx.Count > 260)
        {
            _fx.RemoveRange(0, _fx.Count - 260);
        }
    }

    private void SpawnFx(SimEvent evt)
    {
        float x = (float)(evt.X ?? (evt.Col ?? 0));
        int row = evt.Row ?? 0;

        switch (evt.Type)
        {
            case SimEventType.PlantTriggered:
                AddFx(new Fx { Kind = "ring", Row = row, X = evt.Col ?? 0, Color = TriggerColor(evt.PlantKind), Duration = 0.45f, Radius = 30f });
                break;
            case SimEventType.PlantArmed:
                AddFx(new Fx { Kind = "sparkle", Row = row, X = evt.Col ?? 0, Color = UiColors.Gold, Duration = 0.7f, Radius = 46f });
                break;
            case SimEventType.PlantExploded:
            {
                var def = evt.PlantKind is { } pk ? _db.GetPlant(pk) : null;
                if (evt.PlantKind == PlantKind.Jalapeno)
                {
                    AddFx(new Fx { Kind = "fire", Row = row, X = evt.Col ?? 0, Color = UiColors.Orange, Duration = 0.75f });
                }
                else if (evt.PlantKind == PlantKind.CherryBomb)
                {
                    AddFx(new Fx { Kind = "blast", Row = row, X = evt.Col ?? 0, Radius = (float)(def?.EffectRadius ?? 1.35), Color = new Color("#FF7766"), Duration = 0.68f });
                }
                else
                {
                    AddFx(new Fx { Kind = "blast", Row = row, X = evt.Col ?? 0, Radius = (float)(def?.EffectRadius ?? 0.6), Color = UiColors.Gold, Duration = 0.55f });
                }

                break;
            }
            case SimEventType.PlantWind:
            {
                var def = evt.PlantKind is { } pk ? _db.GetPlant(pk) : null;
                AddFx(new Fx { Kind = "wind", Row = row, X = evt.Col ?? 0, X2 = evt.Col ?? 0, Value = (float)(def?.EffectForward ?? 3.25), Radius = (float)(def?.EffectBackward ?? 0.5), Color = UiColors.Mint, Duration = 0.65f });
                break;
            }
            case SimEventType.ZombieKnockedBack:
                AddFx(new Fx { Kind = "knock", Row = row, X = x, X2 = x - (float)(evt.Value ?? 3), Color = UiColors.Mint, Duration = 0.5f });
                AddFx(new Fx { Kind = "dust", Row = row, X = x, Color = new Color("#B9F5E4"), Duration = 0.45f, Radius = 26f });
                break;
            case SimEventType.ZombieJumpStarted:
            case SimEventType.ZombieJumpLanded:
                AddFx(new Fx { Kind = "dust", Row = row, X = x, Color = new Color("#D8F0D2"), Duration = 0.45f, Radius = evt.Type == SimEventType.ZombieJumpLanded ? 34f : 24f });
                break;
            case SimEventType.ZombieDigStarted:
                AddFx(new Fx { Kind = "dig", Row = row, X = x, Color = UiColors.Gold, Duration = 0.45f, Radius = 30f });
                break;
            case SimEventType.PlantFlung:
                AddFx(new Fx { Kind = "fling", Row = row, X = evt.Col ?? 0, X2 = evt.ToCol ?? 0, Color = UiColors.Gold, Duration = 0.42f, PlantKind = evt.PlantKind });
                break;
            case SimEventType.PlantCollision:
                AddFx(new Fx { Kind = "collision", Row = row, X = evt.Col ?? 0, Text = "VA CHẠM!", Color = UiColors.Danger, Duration = 0.65f });
                break;
            case SimEventType.PlantDestroyed:
                AddFx(new Fx { Kind = "poof", Row = row, X = evt.Col ?? 0, Color = new Color("#D7A66B"), Duration = 0.5f, Radius = 34f });
                break;
            case SimEventType.ZombieImpThrown:
                AddFx(new Fx { Kind = "impArc", Row = row, X = x, X2 = x + 2.6f, Color = new Color("#FFD166"), Duration = 0.55f });
                AddFx(new Fx { Kind = "poof", Row = row, X = x, Color = new Color("#C9C2B8"), Duration = 0.45f, Radius = 24f });
                break;
            case SimEventType.ZombieEmerged:
                AddFx(new Fx { Kind = "dust", Row = row, X = x, Color = new Color("#C59B6D"), Duration = 0.55f, Radius = 34f });
                break;
            case SimEventType.ZombieSpawned:
                AddFx(new Fx { Kind = "dust", Row = row, X = x, Color = new Color("#CFE3D3"), Duration = 0.45f, Radius = 22f });
                break;
            case SimEventType.ZombieDied:
                AddFx(new Fx { Kind = "poof", Row = row, X = x, Color = ZombiePoofColor(evt.ZombieKind), Duration = 0.6f, Radius = evt.ZombieKind == ZombieKind.Giant ? 56f : 30f });
                break;
            case SimEventType.ZombieDamaged:
                if (evt.Source == DamageSource.BloverWind)
                {
                    AddFx(new Fx { Kind = "damage", Row = row, X = x, Text = "THỔI BAY!", Color = UiColors.Mint, Duration = 0.9f });
                }
                else if (evt.Value is { } dmg && dmg >= 1)
                {
                    Color c = evt.Source is DamageSource.PotatoMine or DamageSource.Jalapeno or DamageSource.CherryBomb ? UiColors.Gold : new Color("#FFF0A8");
                    AddFx(new Fx { Kind = "damage", Row = row, X = x, Text = $"-{dmg:0}", Color = c, Duration = 0.72f });
                    if (evt.Source == DamageSource.Pea)
                    {
                        AddFx(new Fx { Kind = "hit", Row = row, X = x, Color = UiColors.Accent, Duration = 0.25f });
                    }
                }

                break;
            case SimEventType.PlantDamaged:
                if (evt.Value is { } pd && pd >= 1)
                {
                    AddFx(new Fx { Kind = "damagePlant", Row = row, X = evt.Col ?? 0, Text = $"-{pd:0}", Color = UiColors.Danger, Duration = 0.72f });
                }

                break;
            case SimEventType.ZombieAttackedPlant:
                if (evt.Col is { } targetCol)
                {
                    AddFx(new Fx { Kind = "hit", Row = row, X = targetCol + 0.25f, Color = new Color("#FFD0A0"), Duration = 0.25f });
                }

                break;
            case SimEventType.ZombieBreached:
                AddFx(new Fx { Kind = "breach", Row = row, X = x, Color = UiColors.Danger, Duration = 1.2f });
                break;
        }
    }

    private static Color TriggerColor(PlantKind? kind) => kind switch
    {
        PlantKind.Blover => UiColors.Mint,
        PlantKind.Jalapeno => UiColors.Orange,
        PlantKind.CherryBomb => UiColors.Danger,
        PlantKind.PotatoMine => UiColors.Gold,
        _ => UiColors.Accent,
    };

    private static Color ZombiePoofColor(ZombieKind? kind) => kind switch
    {
        ZombieKind.Giant => new Color("#B7A6DE"),
        ZombieKind.Imp => new Color("#F2B455"),
        ZombieKind.Jumper => new Color("#7CE0CF"),
        ZombieKind.Shoveler => new Color("#FFD166"),
        _ => new Color("#9BD8B0"),
    };

    private void DrawEffects()
    {
        // Soft explosion glows first, then crisp rings/particles and floating text last.
        foreach (var fx in _fx)
        {
            float p = Mathf.Clamp(fx.Age / fx.Duration, 0f, 1f);
            float fade = 1f - p;
            switch (fx.Kind)
            {
                case "ring":
                {
                    float radius = Mathf.Lerp(fx.Radius * 0.55f, fx.Radius * 1.8f, EaseOut(p));
                    var center = new Vector2(XToPixel(fx.X), RowCenterY(fx.Row) - _rowH * 0.06f);
                    DrawArc(center, radius, 0, Mathf.Tau, 36, Art.WithAlpha(fx.Color, fade * 0.85f), 3.5f, true);
                    break;
                }
                case "sparkle":
                {
                    var center = new Vector2(XToPixel(fx.X), RowCenterY(fx.Row) - _rowH * 0.12f);
                    for (int i = 0; i < 8; i++)
                    {
                        float a = Mathf.Tau * i / 8f + Rnd(fx.Seed + i) * 0.5f;
                        float r0 = Mathf.Lerp(fx.Radius * 0.3f, fx.Radius * 1.3f, EaseOut(p));
                        var pos = center + new Vector2(Mathf.Cos(a) * r0, Mathf.Sin(a) * r0 * 0.72f);
                        DrawCircle(pos, 3.2f * fade + 0.8f, Art.WithAlpha(fx.Color, fade));
                    }

                    break;
                }
                case "blast":
                {
                    var center = new Vector2(XToPixel(fx.X), RowCenterY(fx.Row) + _rowH * 0.04f);
                    float maxR = fx.Radius * _colW * 1.15f;
                    float r = Mathf.Lerp(maxR * 0.25f, maxR * 1.12f, EaseOut(p));
                    DrawEllipse(this, center, r, r * 0.80f, Art.WithAlpha(fx.Color, 0.26f * fade));
                    DrawEllipse(this, center, r * 0.66f, r * 0.53f, Art.WithAlpha(new Color("#FFE08A"), 0.5f * fade * fade));
                    DrawArc(center, r, 0, Mathf.Tau, 40, Art.WithAlpha(new Color("#FFF3C4"), fade * 0.9f), 4f, true);
                    for (int i = 0; i < 14; i++)
                    {
                        float a = Rnd(fx.Seed + i * 3) * Mathf.Tau;
                        float dist = maxR * Mathf.Lerp(0.3f, 1.25f, Rnd(fx.Seed + i * 3 + 1)) * EaseOut(p);
                        var pos = center + new Vector2(Mathf.Cos(a) * dist, Mathf.Sin(a) * dist * 0.72f - 24f * p * p);
                        float size = Mathf.Lerp(4.5f, 1f, p) * (0.6f + Rnd(fx.Seed + i * 3 + 2));
                        DrawCircle(pos, size, Art.WithAlpha(i % 2 == 0 ? fx.Color : new Color("#FFE08A"), fade));
                    }

                    break;
                }
                case "fire":
                {
                    float x0 = _gridX;
                    float x1 = _gridX + _level.Columns * _colW;
                    float top = _gridY + fx.Row * _rowH;
                    float h = _rowH;
                    float reveal = Mathf.Min(1f, p * 3.2f);
                    DrawRect(new Rect2(x0, top + 4, (x1 - x0) * reveal, h - 8), Art.WithAlpha(new Color("#FF7A3D"), 0.34f * fade + 0.08f));
                    DrawRect(new Rect2(x0, top + h * 0.34f, (x1 - x0) * reveal, h * 0.32f), Art.WithAlpha(new Color("#FFD166"), 0.38f * fade));
                    int count = 16;
                    for (int i = 0; i < count; i++)
                    {
                        float xt = x0 + (x1 - x0) * (i + 0.5f) / count;
                        float flick = Mathf.Sin((fx.Seed + i) * 12.9898f + p * 34f) * 0.5f + 0.5f;
                        float flameH = h * (0.42f + 0.34f * flick) * (0.4f + 0.6f * fade);
                        var basePos = new Vector2(xt, top + h * 0.78f);
                        DrawColoredPolygon(new[]
                        {
                            basePos + new Vector2(-13, 0), basePos + new Vector2(-6, -flameH * 0.55f), basePos + new Vector2(0, -flameH),
                            basePos + new Vector2(7, -flameH * 0.5f), basePos + new Vector2(13, 0),
                        }, Art.WithAlpha(i % 2 == 0 ? UiColors.Orange : new Color("#FFD166"), fade * 0.72f));
                        DrawColoredPolygon(new[]
                        {
                            basePos + new Vector2(-6, 0), basePos + new Vector2(0, -flameH * 0.6f), basePos + new Vector2(6, 0),
                        }, Art.WithAlpha(new Color("#FFF1A8"), fade * 0.75f));
                    }

                    break;
                }
                case "wind":
                {
                    float from = fx.X - fx.Radius;
                    float to = fx.X + fx.Value;
                    float left = XToPixel(from);
                    float right = XToPixel(to);
                    float top = _gridY + fx.Row * _rowH + 7;
                    float h = _rowH - 14;
                    RRect(this, left, top, right - left, h, 12, Art.WithAlpha(fx.Color, 0.10f * fade + 0.025f));
                    // Sweep highlight from blover toward the right
                    float sweepW = (right - left) * 0.34f;
                    float sweepX = Mathf.Lerp(left - sweepW * 0.4f, right - sweepW * 0.6f, EaseOut(p));
                    RRect(this, Mathf.Max(left, sweepX), top + 6, Mathf.Min(sweepW, right - Mathf.Max(left, sweepX)), h - 12, 10, Art.WithAlpha(new Color("#DFFFF7"), 0.13f * fade));
                    for (int i = 0; i < 6; i++)
                    {
                        float yy = top + h * (0.16f + 0.14f * i);
                        float phase = Rnd(fx.Seed + i) * 0.5f;
                        float lp = Mathf.Clamp(p * 1.3f - phase * 0.5f, 0f, 1f);
                        float xEnd = Mathf.Lerp(left + 12, right - 8, lp);
                        float streakLen = Mathf.Lerp(40f, 110f, Rnd(fx.Seed + i + 9));
                        float xStart = Mathf.Max(left + 8, xEnd - streakLen);
                        if (xEnd - xStart > 12)
                        {
                            float wave = Mathf.Sin((lp + i) * 12f) * 4f;
                            DrawArc(new Vector2((xStart + xEnd) * 0.5f, yy + wave), Mathf.Max(12f, (xEnd - xStart) * 0.5f), -0.6f, 0.6f, 14, Art.WithAlpha(i % 2 == 0 ? new Color("#E8FFF9") : fx.Color, fade * 0.65f), 2.8f, true);
                        }
                    }

                    break;
                }
                case "knock":
                {
                    float fromX = XToPixel(fx.X2);
                    float toX = XToPixel(fx.X);
                    float y = RowCenterY(fx.Row) - _rowH * 0.14f;
                    int arcs = 4;
                    for (int i = 0; i < arcs; i++)
                    {
                        float yy = y - 20f + i * 14f;
                        float xEnd = Mathf.Lerp(fromX, toX, EaseOut(p));
                        float xStart = Mathf.Lerp(fromX, xEnd, 0.55f);
                        float midX = Mathf.Lerp(xStart, xEnd, 0.5f + 0.08f * i);
                        DrawArc(new Vector2((xStart + xEnd) * 0.5f, yy - 12f - i * 4f), Mathf.Max(10f, (xEnd - xStart) * 0.5f), -0.5f, 0.5f, 14, Art.WithAlpha(new Color("#D8FFF5"), fade * 0.7f), 3f, true);
                    }

                    // Arrowhead
                    float tipX = Mathf.Lerp(fromX, toX, EaseOut(p));
                    float tipY = RowCenterY(fx.Row) - _rowH * 0.14f;
                    DrawLine(new Vector2(tipX + 8, tipY - 8), new Vector2(tipX, tipY), Art.WithAlpha(UiColors.Mint, fade * 0.8f), 3f, true);
                    DrawLine(new Vector2(tipX + 8, tipY + 8), new Vector2(tipX, tipY), Art.WithAlpha(UiColors.Mint, fade * 0.8f), 3f, true);
                    break;
                }
                case "dust":
                {
                    var center = new Vector2(XToPixel(fx.X), RowGroundY(fx.Row) - 3);
                    for (int i = 0; i < 7; i++)
                    {
                        float a = Mathf.Pi + Rnd(fx.Seed + i) * Mathf.Pi;
                        float dist = fx.Radius * (0.5f + 0.8f * Rnd(fx.Seed + i + 20)) * EaseOut(p);
                        var pos = center + new Vector2(Mathf.Cos(a) * dist, Mathf.Sin(a) * dist * 0.5f - 6f * p);
                        DrawCircle(pos, Mathf.Lerp(6f, 1.5f, p), Art.WithAlpha(fx.Color, fade * 0.55f));
                    }

                    break;
                }
                case "poof":
                {
                    var center = new Vector2(XToPixel(fx.X), RowCenterY(fx.Row));
                    for (int i = 0; i < 10; i++)
                    {
                        float a = Mathf.Tau * Rnd(fx.Seed + i);
                        float dist = fx.Radius * (0.35f + 0.95f * Rnd(fx.Seed + i + 30)) * EaseOut(p);
                        var pos = center + new Vector2(Mathf.Cos(a) * dist, Mathf.Sin(a) * dist * 0.8f - 22f * p);
                        float r = Mathf.Lerp(fx.Radius * 0.28f, fx.Radius * 0.08f, p) * (0.6f + 0.6f * Rnd(fx.Seed + i + 50));
                        DrawCircle(pos, r, Art.WithAlpha(fx.Color, fade * 0.62f));
                    }

                    break;
                }
                case "fling":
                {
                    var from = new Vector2(XToPixel(fx.X), RowGroundY(fx.Row) - _rowH * 0.14f);
                    var to = new Vector2(XToPixel(fx.X2), RowGroundY(fx.Row) - _rowH * 0.14f);
                    float pp = EaseOut(p);
                    var pos = from.Lerp(to, pp) + new Vector2(0, -Mathf.Sin(pp * Mathf.Pi) * _rowH * 0.52f);
                    // dotted arc
                    for (int i = 0; i < 8; i++)
                    {
                        float t = i / 7f * pp;
                        var pt = from.Lerp(to, t) + new Vector2(0, -Mathf.Sin(t * Mathf.Pi) * _rowH * 0.52f);
                        DrawCircle(pt, 3f * (0.5f + 0.5f * fade), Art.WithAlpha(UiColors.Gold, fade * 0.6f));
                    }

                    // spinning leaf burst at the flying plant's location
                    for (int i = 0; i < 5; i++)
                    {
                        float a = p * 9f + i * Mathf.Tau / 5f;
                        var lp = pos + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 13f;
                        DrawCircle(lp, 3.5f, Art.WithAlpha(i % 2 == 0 ? new Color("#B8F28A") : UiColors.Gold, fade * 0.9f));
                    }

                    break;
                }
                case "collision":
                {
                    var center = new Vector2(XToPixel(fx.X), RowCenterY(fx.Row) - _rowH * 0.1f);
                    DrawStar(this, center, Mathf.Lerp(12f, 34f, EaseOut(p)), Art.WithAlpha(UiColors.Gold, 0.8f * fade));
                    DrawStar(this, center, Mathf.Lerp(6f, 22f, EaseOut(p)), Art.WithAlpha(UiColors.Danger, 0.85f * fade));
                    DrawString(UiTheme.FontExtraBold, new Vector2(center.X - 80, center.Y - 36 - p * 26f), fx.Text, HorizontalAlignment.Center, 160, 16, Art.WithAlpha(UiColors.Danger, fade));
                    break;
                }
                case "dig":
                {
                    var center = new Vector2(XToPixel(fx.X), RowCenterY(fx.Row));
                    DrawArc(center, fx.Radius, -2.5f, -2.5f + Mathf.Pi * 1.4f * EaseOut(p), 20, Art.WithAlpha(fx.Color, fade * 0.85f), 3.2f, true);
                    break;
                }
                case "impArc":
                {
                    var from = new Vector2(XToPixel(fx.X2), RowGroundY(fx.Row) - _rowH * 0.1f);
                    var to = new Vector2(XToPixel(fx.X), RowGroundY(fx.Row) - _rowH * 0.05f);
                    for (int i = 0; i < 9; i++)
                    {
                        float t = i / 8f * Mathf.Min(1f, p * 1.2f);
                        var pt = from.Lerp(to, t) + new Vector2(0, -Mathf.Sin(t * Mathf.Pi) * _rowH * 0.95f);
                        DrawCircle(pt, 3.6f * (0.4f + 0.6f * fade), Art.WithAlpha(fx.Color, fade * 0.65f));
                    }

                    break;
                }
                case "damage":
                {
                    float y = RowCenterY(fx.Row) - _rowH * 0.26f - 28f * EaseOut(p);
                    float x = XToPixel(fx.X);
                    float scale = fx.Text.Length > 4 ? 0.82f : 1f;
                    DrawString(UiTheme.FontExtraBold, new Vector2(x - 60, y), fx.Text, HorizontalAlignment.Center, 120, (int)(18 * scale), new Color(0.02f, 0.08f, 0.06f, fade * 0.75f));
                    DrawString(UiTheme.FontExtraBold, new Vector2(x - 60, y - 1.5f), fx.Text, HorizontalAlignment.Center, 120, (int)(18 * scale), Art.WithAlpha(fx.Color, Mathf.Min(1f, fade * 1.5f)));
                    break;
                }
                case "damagePlant":
                {
                    float y = RowCenterY(fx.Row) - _rowH * 0.1f - 26f * EaseOut(p);
                    float x = XToPixel(fx.X) + 16f;
                    DrawString(UiTheme.FontExtraBold, new Vector2(x - 40, y), fx.Text, HorizontalAlignment.Center, 80, 15, Art.WithAlpha(new Color("#3A1010"), fade * 0.8f));
                    DrawString(UiTheme.FontExtraBold, new Vector2(x - 40, y - 1.5f), fx.Text, HorizontalAlignment.Center, 80, 15, Art.WithAlpha(fx.Color, Mathf.Min(1f, fade * 1.5f)));
                    break;
                }
                case "hit":
                {
                    var center = new Vector2(XToPixel(fx.X), RowCenterY(fx.Row) - _rowH * 0.12f);
                    float r = Mathf.Lerp(4f, 15f, EaseOut(p));
                    for (int i = 0; i < 5; i++)
                    {
                        float a = i * Mathf.Tau / 5f + fx.Seed;
                        DrawLine(center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r * 0.5f, center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r, Art.WithAlpha(fx.Color, fade * 0.8f), 2.4f, true);
                    }

                    break;
                }
                case "breach":
                {
                    float alpha = fade * 0.5f;
                    DrawRect(new Rect2(0, 0, Size.X, Size.Y), Art.WithAlpha(UiColors.Danger, alpha * 0.35f));
                    DrawString(UiTheme.FontExtraBold, new Vector2(0, Size.Y * 0.5f - 20), "ZOMBIE VÀO NHÀ!", HorizontalAlignment.Center, Size.X, 40, Art.WithAlpha(UiColors.Danger, Mathf.Min(1f, fade * 1.4f)));
                    break;
                }
            }
        }
    }

    private static float EaseOut(float t) => 1f - (1f - t) * (1f - t);
    private static float EaseOut(float t, float power) => 1f - Mathf.Pow(1f - t, power);

    private static void DrawStar(CanvasItem g, Vector2 c, float r, Color color)
    {
        var pts = new Vector2[8];
        for (int i = 0; i < 8; i++)
        {
            float a = -Mathf.Pi * 0.5f + i * Mathf.Pi * 0.25f;
            float rr = i % 2 == 0 ? r : r * 0.32f;
            pts[i] = c + new Vector2(Mathf.Cos(a) * rr, Mathf.Sin(a) * rr);
        }

        g.DrawColoredPolygon(pts, color);
    }
}
