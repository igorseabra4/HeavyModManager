using HeavyModManager.Classes;
using HeavyModManager.Forms;
using HeavyModManager.Mods;
using System.IO.Compression;
using System.Text;
using System.Text.Json;

namespace HeavyModManager.Functions;

/// <summary>
/// Class for managing ZIP files containing mods.
/// </summary>
public static class ZipManager
{
    /// <summary>
    /// The outcome of <see cref="ExtractMod"/>.
    /// </summary>
    public enum InstallResult
    {
        /// <summary>The mod was extracted into its folder.</summary>
        Success,
        /// <summary>The archive has no <c>mod.json</c> at its root.</summary>
        MissingModJson,
        /// <summary>The archive's <c>mod.json</c> could not be read as a mod.</summary>
        UnreadableModJson,
        /// <summary>The mod's ID is not a single folder name inside the mods folder.</summary>
        InvalidModId,
        /// <summary>An archive entry would be extracted outside the mod's folder.</summary>
        UnsafeArchive,
    }

    /// <summary>
    /// Installs the mod in a ZIP archive, showing an error dialog if it cannot be installed.
    /// </summary>
    /// <param name="fileName">The path of the mod's ZIP archive.</param>
    /// <param name="modsFolderPath">The folder that holds one folder per installed mod.</param>
    public static void InstallMod(string fileName, string modsFolderPath)
    {
        var result = ExtractMod(fileName, modsFolderPath);
        if (result is InstallResult.Success)
            return;

        var name = Path.GetFileName(fileName);
        var message = result switch
        {
            InstallResult.MissingModJson => string.Format(GlobalResources.installModMissingModJson, name),
            InstallResult.UnreadableModJson => string.Format(GlobalResources.installModUnreadableModJson, name),
            InstallResult.InvalidModId => string.Format(GlobalResources.installModInvalidModId, name),
            _ => string.Format(GlobalResources.installModUnsafeArchive, name),
        };
        MessageBox.Show(message, GlobalResources.installModErrorTitle, MessageBoxButtons.OK, MessageBoxIcon.Error);
    }

    /// <summary>
    /// Extracts the mod in a ZIP archive into its own folder in <paramref name="modsFolderPath"/>,
    /// replacing any installed copy of the same mod.
    /// </summary>
    /// <remarks>
    /// The archive is validated before anything on disk changes: the mod's ID must name a single folder directly
    /// inside <paramref name="modsFolderPath"/>, and every entry must extract inside that folder.
    /// A mod without a platform is migrated to <see cref="GamePlatform.GameCube"/>.
    /// </remarks>
    /// <param name="fileName">The path of the mod's ZIP archive.</param>
    /// <param name="modsFolderPath">The folder that holds one folder per installed mod.</param>
    /// <returns><see cref="InstallResult.Success"/> if the mod was installed; otherwise, why it was rejected.</returns>
    public static InstallResult ExtractMod(string fileName, string modsFolderPath)
    {
        using var file = File.OpenRead(fileName);
        using var zip = new ZipArchive(file, ZipArchiveMode.Read);
        var zMod = zip.GetEntry("mod.json");
        if (zMod is null)
            return InstallResult.MissingModJson;

        Mod? mod;
        using (var reader = new StreamReader(zMod.Open(), Encoding.UTF8))
            mod = JsonSerializer.Deserialize<Mod>(reader.ReadToEnd());
        if (mod is null)
            return InstallResult.UnreadableModJson;

        var modPath = ResolveModPath(modsFolderPath, mod.ModId);
        if (modPath is null)
            return InstallResult.InvalidModId;

        var modRoot = modPath + Path.DirectorySeparatorChar;
        if (!zip.Entries.All(entry => Path.GetFullPath(entry.FullName, modRoot).StartsWith(modRoot, StringComparison.OrdinalIgnoreCase)))
            return InstallResult.UnsafeArchive;

        // Older versions of HMM only supported GameCube, so their mods have no platform set.
        bool needToUpdateModJson = mod.Platform is GamePlatform.Unknown;
        if (needToUpdateModJson)
            mod.Platform = GamePlatform.GameCube;

        if (Directory.Exists(modPath))
            Directory.Delete(modPath, true);
        zip.ExtractToDirectory(modPath, overwriteFiles: true);

        if (needToUpdateModJson)
            mod.SaveModJson(true, modPath);
        return InstallResult.Success;
    }

    private static string? ResolveModPath(string modsFolderPath, string? modId)
    {
        if (string.IsNullOrEmpty(modId) || modId.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            return null;

        var modsRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(modsFolderPath));
        var modPath = Path.GetFullPath(modId, modsRoot);
        return Path.GetDirectoryName(modPath) == modsRoot && Path.GetFileName(modPath) == modId ? modPath : null;
    }

    public static void ZipMod(string modPath, string fileName)
    {
        if (!Directory.Exists(modPath))
        {
            // TODO: Localize!
            MessageBox.Show("Unable to zip mod: mod not found.", "Error zipping mod",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        // TODO: Localize!
        var saveFile = new SaveFileDialog()
        {
            Filter = "ZIP Archives|*.zip",
            Title = "Save a mod ZIP",
            FileName = fileName + ".zip",
        };

        if (saveFile.ShowDialog() == DialogResult.OK)
        {
            using var zip = new ZipArchive(new FileStream(saveFile.FileName, FileMode.Create), ZipArchiveMode.Create);

            string[] entries = Directory.GetFiles(modPath, "*", SearchOption.AllDirectories);

            foreach (var e in entries)
                zip.CreateEntryFromFile(e, Path.GetRelativePath(modPath, e));
        }
    }

    public static string CreateModZipName(Mod mod)
    {
        string name = $"{ModManager.GameToStringAbbreviated(mod.Game)}-{mod.ModName}-{mod.Author}";
        if (mod.Platform != GamePlatform.Unknown)
            name += $" ({ModManager.PlatformToShortString(mod.Platform).ToUpper()})";
        if (!string.IsNullOrWhiteSpace(mod.Version))
            name += $" v{mod.Version}";
        foreach (var c in "*\"/\\<>:|?")
            name = name.Replace($"{c}", "");
        return name;
    }
}