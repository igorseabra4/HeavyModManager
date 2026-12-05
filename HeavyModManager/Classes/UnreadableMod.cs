namespace HeavyModManager.Classes;

/// <summary>
/// A mod folder whose <c>mod.json</c> could not be loaded into a <see cref="ModCatalog"/>.
/// </summary>
/// <param name="FolderName">The name of the mod's folder inside the mods folder.</param>
/// <param name="Reason">Why the mod could not be loaded.</param>
/// <param name="Detail">
/// Information that depends on <paramref name="Reason"/>, as described by each <see cref="UnreadableModReason"/> value;
/// otherwise <see langword="null"/>.
/// </param>
public sealed record UnreadableMod(string FolderName, UnreadableModReason Reason, string? Detail = null);
