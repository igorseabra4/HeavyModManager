using HeavyModManager.Classes;
using HeavyModManager.Enum;
using System.Text.Json;

namespace HeavyModManager.Mods;

/// <summary>
/// Every mod in the mods folder, read from disk once by <see cref="Load"/>.
/// </summary>
/// <remarks>
/// A catalog never changes after it is loaded; load a new one to pick up changes on disk.
/// Each mod lives in a folder named after its <see cref="Mod.ModId"/>, holding its <c>mod.json</c>.
/// </remarks>
public sealed class ModCatalog
{
    private const string ModJsonFileName = "mod.json";

    private readonly List<Mod> mods;
    private readonly Dictionary<string, Mod> modsById;

    private ModCatalog(List<Mod> mods, List<UnreadableMod> unreadable)
    {
        this.mods = mods;
        modsById = mods.ToDictionary(mod => mod.ModId);
        Unreadable = unreadable;
    }

    /// <summary>
    /// The mod folders whose <c>mod.json</c> could not be loaded, in the order <see cref="Load"/> reads folders.
    /// </summary>
    public IReadOnlyList<UnreadableMod> Unreadable { get; }

    /// <summary>
    /// Reads every mod in a mods folder.
    /// </summary>
    /// <remarks>
    /// Invalid <c>mod.json</c> entries, including those where the folder name differs from
    /// <see cref="Mod.ModId"/>, are reported in <see cref="Unreadable"/>.
    /// The <c>mod.json</c> file name is matched ignoring case; folders without one are skipped.
    /// </remarks>
    /// <param name="modsFolderPath">The folder holding one folder per mod.</param>
    /// <returns>The loaded catalog; empty if <paramref name="modsFolderPath"/> doesn't exist.</returns>
    public static ModCatalog Load(string modsFolderPath)
    {
        List<Mod> mods = [];
        List<UnreadableMod> unreadable = [];

        if (!Directory.Exists(modsFolderPath))
            return new(mods, unreadable);

        var folderNames = Directory.GetDirectories(modsFolderPath)
            .Select(folder => Path.GetFileName(folder))
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(name => name, StringComparer.Ordinal);

        foreach (var folderName in folderNames)
        {
            var (mod, failure) = ReadMod(Path.Combine(modsFolderPath, folderName), folderName);
            if (mod is not null)
                mods.Add(mod);
            else if (failure is not null)
                unreadable.Add(failure);
        }

        return new(mods, unreadable);
    }

    /// <summary>
    /// Reads the mod in one mod folder.
    /// </summary>
    /// <remarks>
    /// The <c>mod.json</c> name is matched ignoring case. A file named exactly <c>mod.json</c> wins over files whose
    /// names differ only in case; several of those without an exact <c>mod.json</c> can't be told apart.
    /// </remarks>
    /// <param name="folderPath">The mod's folder.</param>
    /// <param name="folderName">The name of <paramref name="folderPath"/>, which the mod's ID must match.</param>
    /// <returns>
    /// The mod, or why it couldn't be loaded. Both are <see langword="null"/> when the folder has no <c>mod.json</c>.
    /// </returns>
    private static (Mod? Mod, UnreadableMod? Failure) ReadMod(string folderPath, string folderName)
    {
        try
        {
            var candidates = Directory.GetFiles(folderPath)
                .Where(path => Path.GetFileName(path).Equals(ModJsonFileName, StringComparison.OrdinalIgnoreCase))
                .ToList();
            if (candidates.Count == 0)
                return default;

            var modJsonPath = candidates.Find(path => Path.GetFileName(path) == ModJsonFileName)
                ?? (candidates.Count == 1 ? candidates[0] : null);
            if (modJsonPath is null)
                return (null, new(folderName, UnreadableModReason.AmbiguousModJson));

            var mod = JsonSerializer.Deserialize<Mod>(File.ReadAllText(modJsonPath));
            if (mod is null)
                return (null, new(folderName, UnreadableModReason.NoMod));
            if (mod.ModId != folderName) // case-sensitive enforcement
                return (null, new(folderName, UnreadableModReason.ModIdMismatch, mod.ModId));

            return (mod, null);
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            return (null, new(folderName, UnreadableModReason.ReadFailed, ex.Message));
        }
    }

    /// <summary>
    /// Finds a mod by its ID.
    /// </summary>
    /// <param name="modId">The <see cref="Mod.ModId"/> to look for, matched exactly.</param>
    /// <returns>The mod, or <see langword="null"/> if the catalog has no mod with that ID.</returns>
    public Mod? Find(string modId) => modsById.GetValueOrDefault(modId);

    /// <summary>
    /// Lists the mods for a game that can be used with a platform.
    /// </summary>
    /// <param name="game">The game the mods are made for.</param>
    /// <param name="platform">The platform the mods must be compatible with, as decided by <see cref="Mod.IsCompatibleWith"/>.</param>
    /// <returns>The matching mods, in the order <see cref="Load"/> reads folders.</returns>
    public IEnumerable<Mod> CompatibleWith(Game game, GamePlatform platform) =>
        mods.Where(mod => mod.Game == game && mod.IsCompatibleWith(platform));
}
