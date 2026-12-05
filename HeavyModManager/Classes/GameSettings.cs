using System.Text.Json.Serialization;

namespace HeavyModManager.Classes;

/// <summary>
/// The settings for a Heavy Iron game on one platform.
/// </summary>
public class GameSettings
{
    [JsonInclude, JsonPropertyName(nameof(Mods))]
    private List<string> mods = [];

    [JsonInclude, JsonPropertyName(nameof(ActiveMods)), JsonObjectCreationHandling(JsonObjectCreationHandling.Populate)]
    private readonly HashSet<string> activeMods = [];

    /// <summary>
    /// The IDs of the game's mods, in load order.
    /// </summary>
    [JsonIgnore]
    public IReadOnlyList<string> Mods => mods;

    /// <summary>
    /// The IDs of the mods that are applied to the game.
    /// </summary>
    [JsonIgnore]
    public IReadOnlySet<string> ActiveMods => activeMods;

    /// <summary>
    /// Whether the game must be rebuilt from its backup before it runs, because the applied mods changed.
    /// </summary>
    [JsonInclude]
    public bool Invalidated { get; set; } = true;

    /// <summary>
    /// Adds a mod to the game.
    /// </summary>
    /// <param name="mod">The mod to add</param>
    public void AddMod(Mod mod)
    {
        if (!mods.Contains(mod.ModId))
        {
            mods.Add(mod.ModId);
            Invalidated = true;
        }
    }

    /// <summary>
    /// Removes a mod from the game.
    /// </summary>
    /// <param name="modId">The ID of the mod to remove</param>
    public void RemoveMod(string modId)
    {
        if (mods.Remove(modId))
        {
            activeMods.Remove(modId);
            Invalidated = true;
        }
    }

    /// <summary>
    /// Activates a mod for the game.
    /// </summary>
    /// <param name="modId">The ID of the mod to activate</param>
    public void ActivateMod(string modId)
    {
        activeMods.Add(modId);
        Invalidated = true;
    }

    /// <summary>
    /// Deactivates a mod for the game.
    /// </summary>
    /// <param name="modId">The ID of the mod to deactivate</param>
    public void DeactivateMod(string modId)
    {
        activeMods.Remove(modId);
        Invalidated = true;
    }

    /// <summary>
    /// Brings <see cref="Mods"/> and <see cref="ActiveMods"/> in line with the mods that are available.
    /// </summary>
    /// <remarks>
    /// Mods that are still available keep their load order, new mods are added after them in the given order, and
    /// mods that are no longer available are removed from both lists. <see cref="Invalidated"/> is set only if the
    /// load order of the active mods changes.
    /// </remarks>
    /// <param name="availableModIds">The IDs of every mod that can be used with this game and platform.</param>
    /// <returns><see langword="true"/> if either list changed; otherwise, <see langword="false"/>.</returns>
    public bool Sync(IEnumerable<string> availableModIds)
    {
        var available = availableModIds.Distinct().ToList();
        var availableSet = available.ToHashSet();
        var known = mods.ToHashSet();
        var activeLoadOrder = ActiveLoadOrder();

        List<string> synced = [.. mods.Where(availableSet.Contains).Distinct(), .. available.Where(id => !known.Contains(id))];
        var removedActive = activeMods.RemoveWhere(id => !availableSet.Contains(id));
        var modsChanged = !synced.SequenceEqual(mods);

        mods = synced;
        InvalidateIfChanged(activeLoadOrder);

        return modsChanged || removedActive > 0;
    }

    /// <summary>
    /// Moves a mod in the load order.
    /// </summary>
    /// <remarks>
    /// <see cref="Invalidated"/> is set only if the load order of the active mods changes.
    /// </remarks>
    /// <param name="modId">The ID of the mod to move.</param>
    /// <param name="offset">How many places to move the mod: negative moves it earlier, positive later. The move stops at either end of the list.</param>
    /// <returns><see langword="true"/> if the mod moved; otherwise, <see langword="false"/>.</returns>
    public bool Move(string modId, int offset)
    {
        var index = mods.IndexOf(modId);
        if (index < 0)
            return false;

        var target = Math.Clamp(index + offset, 0, mods.Count - 1);
        if (target == index)
            return false;

        var activeLoadOrder = ActiveLoadOrder();
        mods.RemoveAt(index);
        mods.Insert(target, modId);
        InvalidateIfChanged(activeLoadOrder);

        return true;
    }

    private string[] ActiveLoadOrder() => [.. mods.Where(activeMods.Contains)];

    private void InvalidateIfChanged(string[] previousActiveLoadOrder)
    {
        if (!previousActiveLoadOrder.SequenceEqual(ActiveLoadOrder()))
            Invalidated = true;
    }
}
