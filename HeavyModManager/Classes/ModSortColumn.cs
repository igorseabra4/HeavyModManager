namespace HeavyModManager.Classes;

/// <summary>
/// A mod property the mod list can be sorted by.
/// </summary>
public enum ModSortColumn
{
    /// <summary>
    /// <see cref="Mod.ModName"/>.
    /// </summary>
    Name,

    /// <summary>
    /// <see cref="Mod.Author"/>.
    /// </summary>
    Author,

    /// <summary>
    /// <see cref="Mod.Platform"/>.
    /// </summary>
    Platform,

    /// <summary>
    /// <see cref="Mod.Version"/>.
    /// </summary>
    Version,

    /// <summary>
    /// <see cref="Mod.CreatedAt"/>.
    /// </summary>
    CreatedAt,

    /// <summary>
    /// <see cref="Mod.UpdatedAt"/>.
    /// </summary>
    UpdatedAt,
}
