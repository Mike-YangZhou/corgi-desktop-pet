using System.Text.Json;
using System.IO;

namespace CorgiDesktopPet;

public static class SettingsStore
{
    private static readonly string DirectoryPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CorgiDesktopPet");
    public static string FilePath => Path.Combine(DirectoryPath, "settings.json");

    public static PetSettings Load()
    {
        try
        {
            if (!File.Exists(FilePath)) return new PetSettings();
            return JsonSerializer.Deserialize<PetSettings>(File.ReadAllText(FilePath)) ?? new PetSettings();
        }
        catch { return new PetSettings(); }
    }

    public static void Save(PetSettings settings)
    {
        try
        {
            Directory.CreateDirectory(DirectoryPath);
            var temp = FilePath + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(temp, FilePath, true);
        }
        catch { }
    }
}
