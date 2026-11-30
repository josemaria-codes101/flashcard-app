using System.Text.Json;
using FlashcardApp.Models;

namespace FlashcardApp.Data;

/// <summary>Abstraction of the data layer so the business layer never touches files directly.</summary>
public interface IDataStorage
{
    DataStore Load();
    void Save(DataStore data);
}

/// <summary>Stores the whole DataStore as a human-readable JSON file.</summary>
public class JsonDataStorage : IDataStorage
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };
    private readonly string _path;

    public JsonDataStorage(string path) => _path = path;

    public DataStore Load()
    {
        if (!File.Exists(_path)) return new DataStore();
        try
        {
            var json = File.ReadAllText(_path);
            return JsonSerializer.Deserialize<DataStore>(json, Options) ?? new DataStore();
        }
        catch (JsonException)
        {
            // Corrupted file: keep a backup copy and start fresh instead of crashing.
            File.Move(_path, _path + ".corrupt", overwrite: true);
            return new DataStore();
        }
    }

    public void Save(DataStore data)
    {
        // Write to a temp file first, then replace: a crash mid-save cannot destroy existing data.
        var temp = _path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(data, Options));
        File.Move(temp, _path, overwrite: true);
    }
}
