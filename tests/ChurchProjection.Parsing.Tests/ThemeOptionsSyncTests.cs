using System.Collections.ObjectModel;
using System.Collections.Specialized;
using ChurchProjection.Core.Services;
using ChurchProjection.UI.ViewModels;
using Xunit;

namespace ChurchProjection.Parsing.Tests;

public class ThemeOptionsSyncTests
{
    [Fact]
    public void Same_names_change_nothing_so_pickers_keep_their_selection()
    {
        var options = new ObservableCollection<string> { "Follow content", "Default", "Lower Third" };
        var changes = 0;
        options.CollectionChanged += (_, _) => changes++;

        ThemeOptionsSync.Apply(options, ["Follow content", "Default", "Lower Third"]);

        Assert.Equal(0, changes);
    }

    [Fact]
    public void A_new_theme_is_inserted_in_place_without_a_reset()
    {
        var options = new ObservableCollection<string> { "Default", "Lower Third" };
        var actions = new List<NotifyCollectionChangedAction>();
        options.CollectionChanged += (_, e) => actions.Add(e.Action);

        ThemeOptionsSync.Apply(options, ["Default", "Sunday", "Lower Third"]);

        Assert.Equal(["Default", "Sunday", "Lower Third"], options);
        Assert.DoesNotContain(NotifyCollectionChangedAction.Reset, actions);
        Assert.DoesNotContain(NotifyCollectionChangedAction.Remove, actions);
    }

    [Fact]
    public void A_deleted_theme_is_removed_and_the_rest_stay()
    {
        var options = new ObservableCollection<string> { "Default", "Old", "Lower Third" };

        ThemeOptionsSync.Apply(options, ["Default", "Lower Third"]);

        Assert.Equal(["Default", "Lower Third"], options);
    }

    [Fact]
    public void A_reorder_ends_in_the_library_order()
    {
        var options = new ObservableCollection<string> { "A", "B", "C" };

        ThemeOptionsSync.Apply(options, ["C", "A", "B"]);

        Assert.Equal(["C", "A", "B"], options);
    }

    [Fact]
    public void A_picker_emptied_while_its_list_changes_keeps_the_screen_view()
    {
        var row = new OutputRow("ndi", OutputKind.Ndi, "NDI (OBS)", null, []) { SelectedThemeOption = "Lower Third" };

        row.SelectedThemeOption = null!;

        Assert.Equal("Lower Third", row.SelectedThemeOption);
        Assert.Equal("Lower Third", row.ThemeOverride);
    }
}
