using System.Text;
using System.Text.Json;
using ASCII_Hero.Client.Game.Browser;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Client.Game.Storage;

public interface IGameSaveStorage
{
    Task<string?> ReadAsync();
    Task WriteAsync(string data);
}

public sealed class GameSaveStorageException(string message, Exception innerException) : Exception(message, innerException);

public sealed record SavedWorldProgress(bool Completed, int HighScore, WorldCompletionRating BestMedal);

public sealed record GameSaveData(string InterfaceColor, string PresetId, Dictionary<string, SavedWorldProgress> Worlds)
{
    public TouchLayout TouchLayout { get; init; } = TouchLayout.Left;
}

/// <summary>Reads and writes the versioned browser save without replacing unreadable data.</summary>
public sealed class GameSaveStore(IGameSaveStorage storage)
{
    private const int CurrentVersion = 1;
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private bool _canSave;

    public async Task<GameSaveData?> LoadAsync()
    {
        _canSave = false;
        try
        {
            var json = await storage.ReadAsync();
            if (json is null)
            {
                _canSave = true;
                return null;
            }

            var data = Parse(json);
            _canSave = true;
            return data;
        }
        catch (GameSaveStorageException ex)
        {
            Console.Error.WriteLine($"Could not read game save; progress will not be saved this session: {ex.Message}");
        }
        catch (JsonException ex)
        {
            Console.Error.WriteLine($"Invalid or unsupported game save; existing data will not be overwritten: {ex.Message}");
        }
        return null;
    }

    public async Task SaveAsync(GameSaveData data)
    {
        if (!_canSave)
        {
            return;
        }

        var json = Serialize(data);
        await _writeLock.WaitAsync();
        try
        {
            await storage.WriteAsync(json);
        }
        catch (GameSaveStorageException ex)
        {
            Console.Error.WriteLine($"Could not save game progress; changes remain in memory: {ex.Message}");
        }
        finally
        {
            _writeLock.Release();
        }
    }

    private static GameSaveData Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object
            || !root.TryGetProperty("version", out var version) || version.ValueKind != JsonValueKind.Number
            || !version.TryGetInt32(out var number) || number != CurrentVersion)
        {
            throw new JsonException("Unknown or missing save version.");
        }
        if (!root.TryGetProperty("interfaceColor", out var color) || color.ValueKind != JsonValueKind.String
            || string.IsNullOrWhiteSpace(color.GetString())
            || !root.TryGetProperty("presetId", out var preset) || preset.ValueKind != JsonValueKind.String
            || string.IsNullOrWhiteSpace(preset.GetString())
            || !root.TryGetProperty("worlds", out var worlds) || worlds.ValueKind != JsonValueKind.Object)
        {
            throw new JsonException("Missing or invalid save settings.");
        }

        var touchLayout = TouchLayout.Left;
        if (root.TryGetProperty("touchLayout", out var layout)
            && (layout.ValueKind != JsonValueKind.String
                || !Enum.TryParse(layout.GetString(), out touchLayout) || !Enum.IsDefined(touchLayout)
                || touchLayout.ToString() != layout.GetString()))
        {
            throw new JsonException("Invalid touch layout.");
        }

        var result = new Dictionary<string, SavedWorldProgress>(StringComparer.Ordinal);
        foreach (var item in worlds.EnumerateObject())
        {
            var value = item.Value;
            if (string.IsNullOrWhiteSpace(item.Name) || value.ValueKind != JsonValueKind.Object
                || !value.TryGetProperty("completed", out var completed) || completed.ValueKind is not (JsonValueKind.True or JsonValueKind.False)
                || !value.TryGetProperty("highScore", out var score) || score.ValueKind != JsonValueKind.Number || !score.TryGetInt32(out var highScore) || highScore < 0
                || !value.TryGetProperty("bestMedal", out var medal) || medal.ValueKind != JsonValueKind.String
                || !Enum.TryParse<WorldCompletionRating>(medal.GetString(), out var rating) || !Enum.IsDefined(rating)
                || rating.ToString() != medal.GetString()
                || (!completed.GetBoolean() && rating != WorldCompletionRating.None)
                || !result.TryAdd(item.Name, new SavedWorldProgress(completed.GetBoolean(), highScore, rating)))
            {
                throw new JsonException($"Invalid progress for world '{item.Name}'.");
            }
        }
        return new GameSaveData(color.GetString()!, preset.GetString()!, result) { TouchLayout = touchLayout };
    }

    private static string Serialize(GameSaveData data)
    {
        if (!Enum.IsDefined(data.TouchLayout))
        {
            throw new ArgumentOutOfRangeException(nameof(data), "Invalid touch layout.");
        }
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            writer.WriteNumber("version", CurrentVersion);
            writer.WriteString("interfaceColor", data.InterfaceColor);
            writer.WriteString("presetId", data.PresetId);
            writer.WriteString("touchLayout", data.TouchLayout.ToString());
            writer.WriteStartObject("worlds");
            foreach (var (name, progress) in data.Worlds)
            {
                writer.WriteStartObject(name);
                writer.WriteBoolean("completed", progress.Completed);
                writer.WriteNumber("highScore", progress.HighScore);
                writer.WriteString("bestMedal", progress.BestMedal.ToString());
                writer.WriteEndObject();
            }
            writer.WriteEndObject();
            writer.WriteEndObject();
        }
        return Encoding.UTF8.GetString(stream.ToArray());
    }
}
