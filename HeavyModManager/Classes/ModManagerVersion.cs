using System.Text.Json.Serialization;

namespace HeavyModManager.Classes;

public class ModManagerVersion
{
    [JsonInclude]
    public string Version;

    [JsonInclude]
    public string Description;

    [JsonInclude]
    public string FileName;

    [JsonConstructor]
    public ModManagerVersion()
    {
        Version = "";
        Description = "";
        FileName = "";
    }

    public ModManagerVersion(string version, string description, string fileName)
    {
        Version = version;
        Description = description;
        FileName = fileName;
    }

    public static ModManagerVersion GetCurrent()
    {
        string version = System.Diagnostics.FileVersionInfo.GetVersionInfo(Application.ExecutablePath).ProductVersion
            ?? throw new InvalidOperationException("The application version is missing.");
        version = version.Split('+')[0];
        return new($"v{version}", "", $"HeavyModManager_v{version}.zip");
    }
}