using BudgetDefense.Core.Data;

namespace BudgetDefense.Core.Models;

public sealed class LevelDefinition
{
	public string Id { get; set; } = string.Empty;
	public string Name { get; set; } = string.Empty;
	public string Subtitle { get; set; } = string.Empty;
	public int Order { get; set; }
	public int Rows { get; set; } = 3;
	public int Columns { get; set; } = 9;
	public int Budget { get; set; }
	public string Hint { get; set; } = string.Empty;
	public List<ZombieSpawn> Zombies { get; set; } = new();
}

public sealed class ZombieSpawn
{
	public ZombieKind Kind { get; set; }
	public int Row { get; set; }
	/// <summary>Zero-based column. Column 8 is the right-most cell of the 9-column board.</summary>
	public int Col { get; set; }
	/// <summary>Optional horizontal nudge (in grid cells) for stacked spawns.</summary>
	public double OffsetX { get; set; }
}

/// <summary>One selected plant during preparation. Rows and columns are zero-based.</summary>
public sealed class FormationEntry
{
	public PlantKind Kind { get; set; }
	public int Row { get; set; }
	public int Col { get; set; }

	public FormationEntry()
	{
	}

	public FormationEntry(PlantKind kind, int row, int col)
	{
		Kind = kind;
		Row = row;
		Col = col;
	}

	public FormationEntry Clone() => new(Kind, Row, Col);
}

public static class FormationRules
{
	public static List<FormationEntry> Normalize(IEnumerable<FormationEntry> entries)
	{
		return entries
			.OrderBy(e => e.Row)
			.ThenBy(e => e.Col)
			.Select(e => e.Clone())
			.ToList();
	}

	public static int TotalCost(IEnumerable<FormationEntry> entries, GameDatabase database)
	{
		return entries.Sum(e => database.GetPlant(e.Kind).Cost);
	}

	public static List<FormationEntry> FromGrid(int rows, int columns, PlantKind?[,] grid)
	{
		var result = new List<FormationEntry>();
		for (int r = 0; r < rows; r++)
		{
			for (int c = 0; c < columns; c++)
			{
				if (grid[r, c] is { } kind)
				{
					result.Add(new FormationEntry(kind, r, c));
				}
			}
		}

		return result;
	}
}
