using BudgetDefense.Core.Replay;
using BudgetDefense.Core.Save;
using Godot;

namespace BudgetDefense.App;

/// <summary>Persists progress and the most recent replay under user:// using Core's shared JSON format.</summary>
public sealed class SaveService
{
    public SaveService(string progressPath = "user://progress.json", string replayPath = "user://last_replay.json")
    {
        ProgressPath = progressPath;
        ReplayPath = replayPath;
    }

    public string ProgressPath { get; }
    public string ReplayPath { get; }

    public SaveData LoadProgress()
    {
        if (!Godot.FileAccess.FileExists(ProgressPath)) return new SaveData();
        string json = Godot.FileAccess.GetFileAsString(ProgressPath);
        if (string.IsNullOrWhiteSpace(json)) return new SaveData();
        var save = ProgressService.DeserializeSave(json);
        // Make sure the dictionary comparer survives a round trip even if a hand-edited file is loaded.
        var normalized = new SaveData { Version = save.Version, Levels = new System.Collections.Generic.Dictionary<string, LevelRecord>(System.StringComparer.Ordinal) };
        foreach (var pair in save.Levels)
        {
            pair.Value.BestFormation ??= new();
            pair.Value.History ??= new();
            normalized.Levels[pair.Key] = pair.Value;
        }

        return normalized;
    }

    public void SaveProgress(SaveData data)
    {
        WriteText(ProgressPath, ProgressService.SerializeSave(data));
    }

    public void SaveLastReplay(ReplayRecord replay)
    {
        WriteText(ReplayPath, ProgressService.SerializeReplay(replay));
    }

    public ReplayRecord? LoadLastReplay()
    {
        if (!Godot.FileAccess.FileExists(ReplayPath)) return null;
        string json = Godot.FileAccess.GetFileAsString(ReplayPath);
        if (string.IsNullOrWhiteSpace(json)) return null;
        return ProgressService.DeserializeReplay(json);
    }

    /// <summary>Deletes the stored progress file if it exists (used by the isolated QA run).</summary>
    public void DeleteProgress() => DeleteIfExists(ProgressPath);

    public void DeleteLastReplay() => DeleteIfExists(ReplayPath);

    private static void DeleteIfExists(string path)
    {
        if (!Godot.FileAccess.FileExists(path)) return;
        try
        {
            Godot.DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(path));
        }
        catch (System.Exception ex)
        {
            GD.PushWarning($"Không thể xóa tệp {path}: {ex.Message}");
        }
    }

    private static void WriteText(string path, string text)
    {
        var file = Godot.FileAccess.Open(path, Godot.FileAccess.ModeFlags.Write);
        if (file is null)
        {
            GD.PushWarning($"Không thể ghi tệp {path}: {Godot.FileAccess.GetOpenError()}");
            return;
        }

        file.StoreString(text);
        file.Close();
    }
}
