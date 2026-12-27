using BudgetDefense.Core.Models;
using BudgetDefense.Core.Serialization;

namespace BudgetDefense.Core.Data;

/// <summary>
/// Immutable-in-practice game content loaded from JSON. All simulation and UI code reads tuning values
/// from here instead of hard-coding them.
/// </summary>
public sealed class GameDatabase
{
	private readonly Dictionary<PlantKind, PlantDefinition> _plants;
	private readonly Dictionary<ZombieKind, ZombieDefinition> _zombies;
	private readonly List<LevelDefinition> _levels;

	public GameDatabase(
		IEnumerable<PlantDefinition> plants,
		IEnumerable<ZombieDefinition> zombies,
		IEnumerable<LevelDefinition> levels)
	{
		_plants = plants.ToDictionary(p => p.Kind);
		_zombies = zombies.ToDictionary(z => z.Kind);
		_levels = levels
			.OrderBy(l => l.Order)
			.ThenBy(l => l.Id, StringComparer.Ordinal)
			.ToList();
		Validate();
	}

	public IReadOnlyList<LevelDefinition> Levels => _levels;

	public IReadOnlyCollection<PlantDefinition> Plants => _plants.Values;

	public IReadOnlyCollection<ZombieDefinition> Zombies => _zombies.Values;

	public PlantDefinition GetPlant(PlantKind kind) => _plants[kind];

	public ZombieDefinition GetZombie(ZombieKind kind) => _zombies[kind];

	public LevelDefinition GetLevel(string id)
	{
		return _levels.FirstOrDefault(l => string.Equals(l.Id, id, StringComparison.Ordinal))
			?? throw new KeyNotFoundException($"Không tìm thấy màn '{id}'.");
	}

	public LevelDefinition? GetNextLevel(string id)
	{
		int index = _levels.FindIndex(l => string.Equals(l.Id, id, StringComparison.Ordinal));
		return index >= 0 && index + 1 < _levels.Count ? _levels[index + 1] : null;
	}

	public int GetLevelIndex(string id)
	{
		return _levels.FindIndex(l => string.Equals(l.Id, id, StringComparison.Ordinal));
	}

	public static GameDatabase LoadFromJson(string plantsJson, string zombiesJson, string levelsJson)
	{
		var plants = CoreJson.Deserialize<List<PlantDefinition>>(plantsJson);
		var zombies = CoreJson.Deserialize<List<ZombieDefinition>>(zombiesJson);
		var levels = CoreJson.Deserialize<List<LevelDefinition>>(levelsJson);
		return new GameDatabase(plants, zombies, levels);
	}

	/// <summary>Returns a list of human-readable validation failures; empty means the formation is structurally valid.</summary>
	public List<string> ValidateFormation(LevelDefinition level, IEnumerable<FormationEntry> formation)
	{
		var errors = new List<string>();
		var occupied = new HashSet<(int Row, int Col)>();

		foreach (var entry in formation)
		{
			if (!_plants.ContainsKey(entry.Kind))
			{
				errors.Add($"Loại cây không tồn tại: {entry.Kind}.");
			}

			if (entry.Row < 0 || entry.Row >= level.Rows || entry.Col < 0 || entry.Col >= level.Columns)
			{
				errors.Add($"Ô ({entry.Row + 1},{entry.Col + 1}) nằm ngoài bản đồ.");
			}

			if (!occupied.Add((entry.Row, entry.Col)))
			{
				errors.Add($"Ô ({entry.Row + 1},{entry.Col + 1}) có nhiều hơn một cây.");
			}
		}

		return errors;
	}

	private void Validate()
	{
		var errors = new List<string>();

		foreach (PlantKind kind in Enum.GetValues<PlantKind>())
		{
			if (!_plants.ContainsKey(kind))
			{
				errors.Add($"Thiếu định nghĩa cây: {kind}.");
			}
		}

		foreach (ZombieKind kind in Enum.GetValues<ZombieKind>())
		{
			if (!_zombies.ContainsKey(kind))
			{
				errors.Add($"Thiếu định nghĩa zombie: {kind}.");
			}
		}

		foreach (var p in _plants.Values)
		{
			if (p.Cost < 0) errors.Add($"Cây {p.Id}: giá không được âm.");
			if (p.MaxHp <= 0) errors.Add($"Cây {p.Id}: MaxHp phải > 0.");
			if (p.Kind == PlantKind.Peashooter && (p.AttackInterval <= 0 || p.ProjectileSpeed <= 0 || p.AttackDamage <= 0))
			{
				errors.Add($"Cây {p.Id}: thông số bắn của Đậu Hà Lan không hợp lệ.");
			}
		}

		foreach (var z in _zombies.Values)
		{
			if (z.MaxHp <= 0) errors.Add($"Zombie {z.Id}: MaxHp phải > 0.");
			if (z.MoveSpeed <= 0) errors.Add($"Zombie {z.Id}: MoveSpeed phải > 0.");
			if (z.AttackInterval <= 0) errors.Add($"Zombie {z.Id}: AttackInterval phải > 0.");
			if (z.Kind == ZombieKind.Jumper && z.Jump is null) errors.Add($"Zombie {z.Id}: thiếu cấu hình Jump.");
			if (z.Kind == ZombieKind.Shoveler && z.Shovel is null) errors.Add($"Zombie {z.Id}: thiếu cấu hình Shovel.");
			if (z.Kind == ZombieKind.Giant && z.Giant is null) errors.Add($"Zombie {z.Id}: thiếu cấu hình Giant.");
		}

		var ids = new HashSet<string>(StringComparer.Ordinal);
		foreach (var level in _levels)
		{
			string prefix = $"Màn {level.Id}";
			if (string.IsNullOrWhiteSpace(level.Id) || !ids.Add(level.Id))
			{
				errors.Add($"Mã màn trống hoặc bị trùng: '{level.Id}'.");
			}

			if (level.Rows <= 0 || level.Columns <= 0) errors.Add($"{prefix}: kích thước bản đồ không hợp lệ.");
			if (level.Budget < 0) errors.Add($"{prefix}: ngân sách không được âm.");
			if (level.Zombies.Count == 0) errors.Add($"{prefix}: phải có ít nhất một zombie.");

			foreach (var spawn in level.Zombies)
			{
				if (!_zombies.ContainsKey(spawn.Kind)) errors.Add($"{prefix}: zombie không tồn tại {spawn.Kind}.");
				if (spawn.Row < 0 || spawn.Row >= level.Rows) errors.Add($"{prefix}: hàng spawn {spawn.Row} ngoài bản đồ.");
				if (spawn.Col < 0 || spawn.Col >= level.Columns) errors.Add($"{prefix}: cột spawn {spawn.Col} ngoài bản đồ.");
			}
		}

		if (errors.Count > 0)
		{
			throw new InvalidDataException("Dữ liệu game không hợp lệ:\n- " + string.Join("\n- ", errors));
		}
	}
}
