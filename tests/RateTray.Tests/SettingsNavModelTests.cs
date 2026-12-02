using System.Drawing;
using RateTray.Ui.Settings;

namespace RateTray.Tests;

/// <summary>Fork: modelo da navegação da janela de ajustes (barra lateral, cores, recolhimento).</summary>
public class SettingsNavModelTests
{
    [Fact]
    public void Sidebar_lists_seven_pages_starting_at_home_and_without_advanced()
    {
        Assert.Equal(7, SettingsNavModel.Sidebar.Count);
        Assert.Equal(SettingsPage.Home, SettingsNavModel.Sidebar[0]);
        Assert.DoesNotContain(SettingsPage.Advanced, SettingsNavModel.Sidebar);
        Assert.Equal(SettingsNavModel.Sidebar.Distinct().Count(), SettingsNavModel.Sidebar.Count);
    }

    [Fact]
    public void Advanced_keeps_the_updates_item_highlighted()
    {
        Assert.Equal(SettingsPage.Updates, SettingsNavModel.Parent(SettingsPage.Advanced));
        Assert.Equal(SettingsPage.Tray, SettingsNavModel.Parent(SettingsPage.Tray));
        Assert.Contains(SettingsNavModel.Parent(SettingsPage.Advanced), SettingsNavModel.Sidebar);
    }

    [Fact]
    public void Every_sidebar_page_has_its_own_glyph_and_accent()
    {
        var pages = SettingsNavModel.Sidebar;

        Assert.Equal(pages.Count, pages.Select(SettingsNavModel.Glyph).Distinct().Count());
        Assert.Equal(pages.Count, pages.Select(p => SettingsNavModel.Accent(p).ToArgb()).Distinct().Count());
    }

    [Fact]
    public void White_glyph_is_legible_on_every_accent()
    {
        foreach (var page in SettingsNavModel.Sidebar)
            Assert.True(SettingsNavModel.Contrast(Color.White, SettingsNavModel.Accent(page)) >= 3.0, page.ToString());
    }

    [Fact]
    public void Contrast_matches_the_wcag_extremes()
    {
        Assert.Equal(21.0, SettingsNavModel.Contrast(Color.White, Color.Black), 3);
        Assert.Equal(1.0, SettingsNavModel.Contrast(Color.Gray, Color.Gray), 3);
    }

    [Fact]
    public void Collapsed_sidebar_is_narrower_and_toggle_round_trips()
    {
        Assert.True(SettingsNavModel.SidebarWidth(true) < SettingsNavModel.SidebarWidth(false));

        var state = new SidebarState();
        Assert.False(state.Collapsed);
        Assert.True(state.Toggle());
        Assert.True(state.Collapsed);
        Assert.False(state.Toggle());
        Assert.False(state.Collapsed);
    }
}
