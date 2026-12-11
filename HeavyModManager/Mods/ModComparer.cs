using HeavyModManager.Classes;

namespace HeavyModManager.Mods;

/// <summary>
/// Compares mods by one <see cref="ModSortColumn"/>.
/// </summary>
/// <remarks>
/// Text is compared in the current culture, ignoring case. Platforms are compared in <see cref="GamePlatform"/> order.
/// Versions that <see cref="System.Version"/> can parse come first, in version order (so 1.9 is before 1.10), followed
/// by the rest as text. Mods that are equal in the column compare as equal, so callers decide how to break ties.
/// </remarks>
/// <param name="column">The column to compare by.</param>
/// <param name="ascending"><see langword="true"/> to sort in ascending order; <see langword="false"/> for descending.</param>
public sealed class ModComparer(ModSortColumn column, bool ascending) : IComparer<Mod>
{
    /// <inheritdoc/>
    public int Compare(Mod? x, Mod? y)
    {
        if (x is null || y is null)
            return Comparer<object>.Default.Compare(x, y);

        var result = column switch
        {
            ModSortColumn.Name => CompareText(x.ModName, y.ModName),
            ModSortColumn.Author => CompareText(x.Author, y.Author),
            ModSortColumn.Platform => x.Platform.CompareTo(y.Platform),
            ModSortColumn.Version => CompareVersions(x.Version, y.Version),
            ModSortColumn.CreatedAt => x.CreatedAt.CompareTo(y.CreatedAt),
            ModSortColumn.UpdatedAt => x.UpdatedAt.CompareTo(y.UpdatedAt),
            _ => throw new InvalidOperationException($"Unknown {nameof(ModSortColumn)}: {column}"),
        };

        return ascending ? result : -result;
    }

    private static int CompareText(string? x, string? y) => string.Compare(x, y, StringComparison.CurrentCultureIgnoreCase);

    private static int CompareVersions(string? x, string? y) =>
        (Version.TryParse(x, out var versionX), Version.TryParse(y, out var versionY)) switch
        {
            (true, true) => versionX!.CompareTo(versionY),
            (true, false) => -1,
            (false, true) => 1,
            _ => CompareText(x, y),
        };
}
