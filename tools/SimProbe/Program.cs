using System.Globalization;
using BudgetDefense.Core.Data;
using BudgetDefense.Core.Models;
using BudgetDefense.Core.Simulation;

// Small developer tool for balancing levels from the command line.
// Usage: dotnet run --project tools/SimProbe -- --level giant-step --formation "PotatoMine:1:7,PotatoMine:1:5" [--verbose]

string levelId = string.Empty;
string formationText = string.Empty;
string dataDir = "Data";
bool verbose = false;

for (int i = 0; i < args.Length; i++)
{
    switch (args[i])
    {
        case "--level":
            levelId = args[++i];
            break;
        case "--formation":
            formationText = args[++i];
            break;
        case "--data":
            dataDir = args[++i];
            break;
        case "--verbose":
            verbose = true;
            break;
    }
}

if (string.IsNullOrWhiteSpace(levelId))
{
    Console.WriteLine("Usage: SimProbe --level <id> --formation \"Peashooter:1:4,PotatoMine:0:4\" [--verbose] [--data Data]");
    return 1;
}

var db = GameDatabase.LoadFromJson(
    File.ReadAllText(Path.Combine(dataDir, "plants.json")),
    File.ReadAllText(Path.Combine(dataDir, "zombies.json")),
    File.ReadAllText(Path.Combine(dataDir, "levels.json")));

var level = db.GetLevel(levelId);
var entries = new List<FormationEntry>();
if (!string.IsNullOrWhiteSpace(formationText))
{
    foreach (string part in formationText.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
    {
        string[] bits = part.Split(':');
        var kind = Enum.Parse<PlantKind>(bits[0], ignoreCase: true);
        int row = int.Parse(bits[1], CultureInfo.InvariantCulture);
        int col = int.Parse(bits[2], CultureInfo.InvariantCulture);
        entries.Add(new FormationEntry(kind, row, col));
    }
}

var sim = new Simulation(db, level, entries, allowOverBudget: true);
sim.RunToEnd();
int ticks = sim.CurrentTick;

Console.WriteLine($"Level   : {level.Name} ({level.Id})  budget={level.Budget}");
Console.WriteLine($"Formation cost={FormationRules.TotalCost(entries, db)}  overBudget={sim.ExceedsBudget}");
Console.WriteLine($"Outcome : {sim.Outcome}  after {sim.Time:0.00}s ({ticks} ticks)  aliveZombies={sim.AliveZombieCount} remainingHp={sim.RemainingZombieHp}");
Console.WriteLine($"Plants  : {string.Join(", ", sim.Plants.Select(p => $"{p.Name}[{p.Row},{p.Col}] hp={p.Hp:0}"))}");
Console.WriteLine($"Zombies : {string.Join(", ", sim.Zombies.Select(z => $"{z.Name}#{z.Id} row={z.Row} x={z.X:0.00} hp={z.Hp:0} {z.State}"))}");
Console.WriteLine($"Events  : {sim.Events.Count}");

var important = new HashSet<SimEventType>
{
    SimEventType.BattleEnded, SimEventType.PlantArmed, SimEventType.PlantTriggered, SimEventType.PlantExploded,
    SimEventType.PlantConsumed, SimEventType.PlantFlung, SimEventType.PlantCollision, SimEventType.PlantDestroyed,
    SimEventType.PlantWind, SimEventType.ZombieJumpStarted, SimEventType.ZombieJumpLanded,
    SimEventType.ZombieDigStarted, SimEventType.ZombieEmerged, SimEventType.ZombieImpThrown,
    SimEventType.ZombieDied, SimEventType.ZombieBreached, SimEventType.ZombieKnockedBack,
};

foreach (var evt in sim.Events)
{
    if (verbose || important.Contains(evt.Type))
    {
        Console.WriteLine($"  [{evt.Tick,5} {evt.Time,6:0.00}s] {evt.Type,-22} {evt.Message}");
    }
}

if (args.Contains("--signature"))
{
    Console.WriteLine(sim.GetStateSignature());
}

return 0;
