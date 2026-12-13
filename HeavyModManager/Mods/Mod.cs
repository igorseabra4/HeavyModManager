using HeavyModManager.Classes;
using HeavyModManager.Classes.IPS;
using HeavyModManager.Enum;
using HeavyModManager.Functions;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace HeavyModManager.Mods;

/// <summary>
/// Represents a mod for a Heavy Iron game.
/// </summary>
public class Mod
{
    /// <summary>
    /// The Heavy Iron game.
    /// </summary>
    [JsonInclude]
    public Game Game { get; set; } = Game.Null;

    /// <summary>
    /// The name of the mod.
    /// </summary>
    [JsonInclude]
    public string ModName { get; set; } = "";

    /// <summary>
    /// The mod author.
    /// </summary>
    [JsonInclude]
    public string Author { get; set; } = "";

    /// <summary>
    /// The mod description.
    /// </summary>
    [JsonInclude]
    public string Description { get; set; } = "";

    /// <summary>
    /// The mod ID.
    /// <para>
    /// By default, this is generated from the game, mod name and author.
    /// </para>
    /// </summary>
    [JsonInclude]
    public string ModId { get; set; } = "";

    [JsonInclude]
    public string GameId { get; set; } = "";

    [JsonInclude]
    public string INIReplacements { get; set; } = "";

    [JsonInclude]
    public string MergeFiles { get; set; } = "";

    /// <summary>
    /// Game files to remove when the mod is installed, if any.
    /// </summary>
    [JsonInclude]
    public string RemoveFiles { get; set; } = "";

    [JsonInclude]
    public string DOLPatches { get; set; } = "";

    /// <summary>
    /// The Action Replay codes the mod uses, if any.
    /// </summary>
    [JsonInclude]
    public string ArCodes { get; set; } = "";

    /// <summary>
    /// The Gecko codes the mod uses, if any.
    /// </summary>
    [JsonInclude]
    public string GeckoCodes { get; set; } = "";

    /// <summary>
    /// The date and time the mod was created.
    /// </summary>
    [JsonInclude]
    public DateTime CreatedAt { get; set; }

    /// <summary>
    /// The date and time the mod was last updated.
    /// </summary>
    [JsonInclude]
    public DateTime UpdatedAt { get; set; }

    [JsonInclude]
    public string IpsPatchBase64 { get; set; }
    
    [JsonInclude]
    public GamePlatform Platform { get; set; } = GamePlatform.Unknown;

    [JsonInclude]
    public string Version { get; set; }

    /// <summary>
    /// Initializes a new instance of the <see cref="Mod"/> class.
    /// </summary>
    [JsonConstructor]
    public Mod()
    {
        CreatedAt = DateTime.Now.ToUniversalTime().Date;
        UpdatedAt = DateTime.Now.ToUniversalTime().Date;
        Version = "";
    }

    /// <summary>
    /// Returns a string that represents the mod.
    /// </summary>
    /// <returns>The mod name</returns>
    public override string ToString()
    {
        return ModName;
    }

    /// <summary>
    /// Determines whether the mod can be used with a platform.
    /// </summary>
    /// <param name="platform">The platform to check.</param>
    /// <returns>
    /// <see langword="true"/> if the mod targets <paramref name="platform"/>, or targets no specific platform
    /// (<see cref="GamePlatform.Unknown"/>); otherwise, <see langword="false"/>.
    /// </returns>
    public bool IsCompatibleWith(GamePlatform platform) => Platform == platform || Platform is GamePlatform.Unknown;

    /// <summary>
    /// Writes the mod to a JSON file.
    /// </summary>
    /// <param name="isEditing"></param>
    /// <param name="modPath">The directory in which to save the mod.</param>
    public string SaveModJson(bool isEditing, string modPath)
    {
        if (!Directory.Exists(modPath))
            Directory.CreateDirectory(modPath);

        if (File.Exists(IpsPatchBase64))
            IpsPatchBase64 = Convert.ToBase64String(File.ReadAllBytes(IpsPatchBase64));

        var modJsonPath = Path.Combine(modPath, "mod.json");
        File.WriteAllText(modJsonPath, JsonSerializer.Serialize(this));

        if (!isEditing)
        {
            var files = Path.Combine(modPath, "files");
            if (!Directory.Exists(files))
                Directory.CreateDirectory(files);
        }
        return modPath;
    }

    public void RemoveRemoveFiles(string gameFilesPath)
    {
        if (!string.IsNullOrWhiteSpace(RemoveFiles))
            foreach (var path in RemoveFiles.Split('\n'))
            {
                if (string.IsNullOrWhiteSpace(path))
                    continue;

                var file = Path.Combine(gameFilesPath, path);
                if (Directory.Exists(file))
                    Directory.Delete(file, true);
                else if (File.Exists(file))
                    File.Delete(file);
            }
    }

    public void CopyFiles(string modFilesPath, string gameFilesPath)
    {
        var mergeFiles = MergeFiles.Replace('/', '\\').ToLower().Split('\n');
        var root = modFilesPath;

        void CopyDirectory(string path)
        {
            if (Directory.Exists(path))
            {
                foreach (var directory in Directory.GetDirectories(path))
                    CopyDirectory(directory);

                foreach (var file in Directory.GetFiles(path))
                {
                    var relativePath = Path.GetRelativePath(root, file);
                    var destinationFilePath = Path.Combine(gameFilesPath, relativePath);
                    var destinationFolder = Path.GetDirectoryName(destinationFilePath);

                    if (!Directory.Exists(destinationFolder))
                        Directory.CreateDirectory(destinationFolder);

                    if (mergeFiles.Contains(relativePath.ToLower()) && File.Exists(destinationFilePath))
                    {
                        HipManager.MergeInto(file, destinationFilePath);
                    }
                    else
                    {
                        File.Copy(file, destinationFilePath, true);
                    }
                }
            }
        }

        CopyDirectory(root);
    }

    public void ApplyIniPatches(string gameIniPath)
    {
        if (string.IsNullOrWhiteSpace(INIReplacements))
            return;

        var ini = INIFile.FromPath(gameIniPath);
        ini.ReplaceWith(INIFile.FromContents(INIReplacements));
        ini.SaveTo(gameIniPath);
    }

    public bool ApplyIPSPatch(ref byte[] dol)
    {
        if (string.IsNullOrEmpty(IpsPatchBase64))
            return false;
        IPSFile ips = new IPSFile(Convert.FromBase64String(IpsPatchBase64));
        if (ips.MaxSize > dol.Length)
            Array.Resize(ref dol, ips.MaxSize);

        foreach (var patch in ips.Patches)
            for (int i = 0; i < patch.Data.Length; i++)
                dol[patch.Offset + i] = patch.Data[i];

        if (ips.ResizeValue != 0)
            Array.Resize(ref dol, ips.ResizeValue);
        return true;
    }

    public bool ApplyDolPatches(ref byte[] dol)
    {
        if (string.IsNullOrWhiteSpace(DOLPatches))
            return false;

        var patches = DOLPatches
            .Split('\n')
            .Select(l => l.Split('#')[0].Trim())
            .Where(l => !string.IsNullOrWhiteSpace(l))
            .Select(l => l.Split(' '))
            .Select(vals => (Convert.ToUInt32(vals[0], 16), BitConverter.GetBytes(Convert.ToUInt32(vals[1], 16))))
            .ToArray();

        foreach (var p in patches)
            for (int i = 0; i < 4; i++)
                if (p.Item1 + i < dol.Length)
                    dol[p.Item1 + i] = p.Item2[3 - i];

        return true;
    }

    public List<DolphinCode> GetArCodes() => DolphinGameSettings.FromContents(ArCodes, DolphinSettingsReaderMode.ActionReplay).ActionReplay;

    public List<DolphinCode> GetGeckoCodes() => DolphinGameSettings.FromContents(GeckoCodes, DolphinSettingsReaderMode.Gecko).Gecko;
}