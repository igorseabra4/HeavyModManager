using HeavyModManager;
using HeavyModManager.Classes;
using HeavyModManager.Enum;
using HeavyModManager.Functions;
using HeavyModManager.Mods;
using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows.Forms;
using Xunit;

namespace HeavyModManagerTest;

[Collection("ModManager serial")]
public class MainFormBehaviorTests : IDisposable
{
    private readonly Game originalGame = ModManager.CurrentGame;
    private readonly GamePlatform originalPlatform = ModManager.CurrentPlatform;
    private readonly GameSettings originalSettings = ModManager.CurrentGameSettings;

    public void Dispose()
    {
        ModManager.CurrentGame = originalGame;
        ModManager.CurrentPlatform = originalPlatform;
        SetCurrentGameSettings(originalSettings);
    }

    [Fact]
    public void ProgrammaticCheckOfActiveModDoesNotInvalidate()
    {
        var settings = new GameSettings();
        settings.Sync(["mod_a"]);
        settings.ActivateMod("mod_a");
        settings.Invalidated = false;
        SetCurrentGameSettings(settings);

        var form = CreateMainFormWithoutConstructor();
        SetListViewWithTaggedMod(form, new Mod { ModId = "mod_a", ModName = "Test" });

        var args = new ItemCheckEventArgs(0, CheckState.Checked, CheckState.Unchecked);
        InvokeItemCheck(form, args);

        Assert.Contains("mod_a", settings.ActiveMods);
        Assert.False(settings.Invalidated);
    }

    [Fact]
    public void ProgrammaticUncheckOfInactiveModDoesNotInvalidate()
    {
        var settings = new GameSettings();
        settings.Sync(["mod_a"]);
        settings.Invalidated = false;
        SetCurrentGameSettings(settings);

        var form = CreateMainFormWithoutConstructor();
        SetListViewWithTaggedMod(form, new Mod { ModId = "mod_a", ModName = "Test" });

        var args = new ItemCheckEventArgs(0, CheckState.Unchecked, CheckState.Checked);
        InvokeItemCheck(form, args);

        Assert.DoesNotContain("mod_a", settings.ActiveMods);
        Assert.False(settings.Invalidated);
    }

    [Fact]
    public void AddingCheckedItemThenUserUnchecksUpdatesSettings()
    {
        var settings = new GameSettings();
        settings.Sync(["mod_a"]);
        settings.ActivateMod("mod_a");
        settings.Invalidated = false;
        SetCurrentGameSettings(settings);
        ModManager.CurrentGame = Game.Null;
        ModManager.CurrentPlatform = GamePlatform.Unknown;

        var form = CreateMainFormWithoutConstructor();
        SetStatusLabel(form);
        using var listView = new ListView { CheckBoxes = true };
        typeof(MainForm).GetField("listViewMods", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(form, listView);
        listView.ItemCheck += (_, args) => InvokeItemCheck(form, args);
        _ = listView.Handle;
        var item = new ListViewItem("Test") { Tag = new Mod { ModId = "mod_a" }, Checked = true };
        listView.Items.Add(item);

        Assert.Contains("mod_a", settings.ActiveMods);
        Assert.False(settings.Invalidated);

        listView.BeginUpdate();
        listView.Items.Clear();
        item = new ListViewItem("Test") { Tag = new Mod { ModId = "mod_a" }, Checked = true };
        listView.Items.Add(item);
        listView.EndUpdate();
        Assert.Contains("mod_a", settings.ActiveMods);
        Assert.False(settings.Invalidated);

        item.Checked = false;

        Assert.DoesNotContain("mod_a", settings.ActiveMods);
        Assert.True(settings.Invalidated);
    }

    [Fact]
    public void UserCheckActivatesModAndInvalidatesSettings()
    {
        string modId = "user_activate_" + Guid.NewGuid().ToString("N");
        var settings = new GameSettings();
        settings.Sync([modId]);
        settings.Invalidated = false;
        SetCurrentGameSettings(settings);

        ModManager.CurrentGame = Game.Null;
        ModManager.CurrentPlatform = GamePlatform.Unknown;

        var mod = new Mod { ModId = modId, ModName = "Test", Platform = GamePlatform.Unknown };
        var form = CreateMainFormWithoutConstructor();
        SetListViewWithTaggedMod(form, mod);
        SetStatusLabel(form);

        var args = new ItemCheckEventArgs(0, CheckState.Checked, CheckState.Unchecked);
        InvokeItemCheck(form, args);

        Assert.Contains(modId, settings.ActiveMods);
        Assert.True(settings.Invalidated);
    }

    [Fact]
    public void UserUncheckDeactivatesModAndInvalidatesSettings()
    {
        string modId = "user_deactivate_" + Guid.NewGuid().ToString("N");

        var settings = new GameSettings();
        settings.Sync([modId]);
        settings.ActivateMod(modId);
        settings.Invalidated = false;
        SetCurrentGameSettings(settings);

        ModManager.CurrentGame = Game.Null;
        ModManager.CurrentPlatform = GamePlatform.Unknown;

        var mod = new Mod { ModId = modId, ModName = "Test", Platform = GamePlatform.Unknown };

        var form = CreateMainFormWithoutConstructor();
        SetListViewWithTaggedMod(form, mod);
        SetStatusLabel(form);

        var args = new ItemCheckEventArgs(0, CheckState.Unchecked, CheckState.Checked);
        InvokeItemCheck(form, args);

        Assert.DoesNotContain(modId, settings.ActiveMods);
        Assert.True(settings.Invalidated);
    }

    private static MainForm CreateMainFormWithoutConstructor() =>
        (MainForm)RuntimeHelpers.GetUninitializedObject(typeof(MainForm));

    private static void SetCurrentGameSettings(GameSettings settings)
    {
        var prop = typeof(ModManager).GetProperty("CurrentGameSettings", BindingFlags.Static | BindingFlags.Public)
            ?? throw new MissingMemberException("Could not find CurrentGameSettings property.");
        prop.SetValue(null, settings);
    }

    private static void SetListViewWithTaggedMod(MainForm form, Mod mod)
    {
        var listViewField = typeof(MainForm).GetField("listViewMods", BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new MissingFieldException("Could not find listViewMods field.");

        var listView = new ListView();
        var item = new ListViewItem(mod.ModName) { Tag = mod };
        listView.Items.Add(item);

        listViewField.SetValue(form, listView);
    }

    private static void SetStatusLabel(MainForm form)
    {
        var statusField = typeof(MainForm).GetField("labelStatus", BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new MissingFieldException("Could not find labelStatus field.");
        statusField.SetValue(form, new ToolStripStatusLabel());
    }

    private static void InvokeItemCheck(MainForm form, ItemCheckEventArgs args)
    {
        var method = typeof(MainForm).GetMethod("listViewMods_ItemCheck", BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new MissingMethodException("Could not find listViewMods_ItemCheck method.");

        method.Invoke(form, [null!, args]);
    }
}
