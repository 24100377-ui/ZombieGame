using BudgetDefense.Core.Data;
using BudgetDefense.Core.Models;
using BudgetDefense.Core.Simulation;

namespace BudgetDefense.Core.Tests;

/// <summary>Shared helpers for pure-C# tests. Tests never start Godot; they run the core engine directly.</summary>
public static class TestWorld
{
    public static readonly string Root = FindRoot();

    public static readonly GameDatabase Db = GameDatabase.LoadFromJson(
        File.ReadAllText(Path.Combine(Root, "Data", "plants.json")),
        File.ReadAllText(Path.Combine(Root, "Data", "zombies.json")),
        File.ReadAllText(Path.Combine(Root, "Data", "levels.json")));

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Data", "plants.json"))
                && File.Exists(Path.Combine(dir.FullName, "Data", "levels.json")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("Không tìm thấy thư mục Data của dự án từ thư mục test.");
    }

    public static LevelDefinition CustomLevel(string id, params ZombieSpawn[] spawns)
    {
        return new LevelDefinition
        {
            Id = id,
            Name = "Màn kiểm thử " + id,
            Order = 999,
            Rows = 3,
            Columns = 9,
            Budget = 100000,
            Hint = "test",
            Zombies = spawns.ToList(),
        };
    }

    public static ZombieSpawn Z(ZombieKind kind, int row, int col = 8, double offsetX = 0)
    {
        return new ZombieSpawn { Kind = kind, Row = row, Col = col, OffsetX = offsetX };
    }

    public static List<FormationEntry> F(params (PlantKind Kind, int Row, int Col)[] plants)
    {
        return plants.Select(p => new FormationEntry(p.Kind, p.Row, p.Col)).ToList();
    }

    public static Simulation.Simulation Create(LevelDefinition level, params (PlantKind Kind, int Row, int Col)[] plants)
    {
        return new Simulation.Simulation(Db, level, F(plants), allowOverBudget: true);
    }

    public static List<FormationEntry> ParseFormation(string spec)
    {
        var result = new List<FormationEntry>();
        foreach (string part in spec.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var bits = part.Split(':');
            result.Add(new FormationEntry(
                Enum.Parse<PlantKind>(bits[0], ignoreCase: true),
                int.Parse(bits[1]),
                int.Parse(bits[2])));
        }

        return result;
    }

    public static int RunUntil(Simulation.Simulation sim, Func<bool> predicate, int maxSeconds = 180)
    {
        int steps = 0;
        int limit = maxSeconds * 60;
        while (!predicate() && !sim.IsFinished && steps < limit)
        {
            sim.Step();
            steps++;
        }

        return steps;
    }
}
