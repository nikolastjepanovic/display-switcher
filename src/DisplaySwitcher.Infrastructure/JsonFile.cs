using System.Text.Json;
using System.Text.Json.Serialization;

namespace DisplaySwitcher.Infrastructure;

/// <summary>Atomic JSON read/write helpers shared by all stores.</summary>
public static class JsonFile
{
    public static JsonSerializerOptions Options { get; } = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() },
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public static T? Read<T>(string path)
    {
        if (!File.Exists(path))
        {
            return default;
        }

        using var stream = File.OpenRead(path);
        return JsonSerializer.Deserialize<T>(stream, Options);
    }

    /// <summary>Writes to a temporary file first and then replaces the target, so a crash never leaves a half-written file.</summary>
    public static void Write<T>(string path, T value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temp = path + ".tmp";
        using (var stream = File.Create(temp))
        {
            JsonSerializer.Serialize(stream, value, Options);
        }

        File.Move(temp, path, overwrite: true);
    }

    /// <summary>Reads a file; if it is corrupt, keeps a copy as *.corrupt and returns the fallback.</summary>
    public static T ReadOrDefault<T>(string path, Func<T> fallback, Action<string>? log = null)
    {
        try
        {
            return Read<T>(path) ?? fallback();
        }
        catch (Exception ex) when (ex is JsonException or IOException or NotSupportedException)
        {
            log?.Invoke($"Could not read {Path.GetFileName(path)}: {ex.Message}. A backup copy was kept.");
            try
            {
                File.Copy(path, path + ".corrupt", overwrite: true);
            }
            catch (IOException)
            {
            }

            return fallback();
        }
    }
}
