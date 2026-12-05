namespace HeavyModManager.Classes;

/// <summary>
/// Why a mod folder's <c>mod.json</c> could not be loaded into a <see cref="ModCatalog"/>.
/// </summary>
public enum UnreadableModReason
{
    /// <summary>
    /// The <c>mod.json</c> holds the JSON value <c>null</c> instead of a mod.
    /// </summary>
    NoMod,

    /// <summary>
    /// The mod's <see cref="Mod.ModId"/> differs from its folder name. <see cref="UnreadableMod.Detail"/> holds the mod ID found.
    /// </summary>
    ModIdMismatch,

    /// <summary>
    /// Several files are named <c>mod.json</c> in different cases, none of them exactly <c>mod.json</c>.
    /// </summary>
    AmbiguousModJson,

    /// <summary>
    /// The <c>mod.json</c> could not be read or parsed. <see cref="UnreadableMod.Detail"/> holds the error message.
    /// </summary>
    ReadFailed,
}
