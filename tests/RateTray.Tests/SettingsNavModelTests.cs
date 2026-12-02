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

/// <summary>Fork: mapeamento índice/página usado por ShowPage, pelo renderizador e pelo script de capturas.</summary>
public class SettingsPageIndexTests
{
    [Fact]
    public void Page_count_is_sidebar_plus_advanced()
    {
        Assert.Equal(SettingsNavModel.Sidebar.Count + 1, SettingsNavModel.PageCount);
    }

    [Fact]
    public void Index_and_page_round_trip_for_every_page()
    {
        for (var i = 0; i < SettingsNavModel.PageCount; i++)
            Assert.Equal(i, SettingsNavModel.IndexOf(SettingsNavModel.PageAt(i)));
    }

    [Fact]
    public void Home_is_first_services_second_and_advanced_last()
    {
        Assert.Equal(0, SettingsNavModel.IndexOf(SettingsPage.Home));
        Assert.Equal(1, SettingsNavModel.IndexOf(SettingsPage.Services));
        Assert.Equal(SettingsNavModel.PageCount - 1, SettingsNavModel.IndexOf(SettingsPage.Advanced));
    }

    [Fact]
    public void Render_names_pages_by_name_not_by_position()
    {
        Assert.Equal("en-services-janela.png", SettingsRender.FileName("en", SettingsNavModel.IndexOf(SettingsPage.Services), "janela"));
        Assert.Equal("de-advanced-pagina.png", SettingsRender.FileName("de", SettingsNavModel.PageCount - 1, "pagina"));
    }

    [Fact]
    public void Screenshot_script_asks_for_the_services_page_by_name()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "RateTray.sln"))) dir = dir.Parent;
        Assert.NotNull(dir);

        var script = File.ReadAllText(Path.Combine(dir!.FullName, "tools", "New-Screenshots.ps1"));
        Assert.Contains("$language-services-janela.png", script);
        Assert.DoesNotContain("-0-janela.png", script);
    }

    [Fact]
    public void Tile_width_shrinks_to_fit_but_never_below_the_minimum()
    {
        Assert.Equal(92, TilePicker.TileWidthFor(1000, 8, 3, 52, 92));
        Assert.Equal(60, TilePicker.TileWidthFor(3 * 60 + 2 * 8 + 2, 8, 3, 52, 92));
        Assert.Equal(52, TilePicker.TileWidthFor(100, 8, 3, 52, 92));
    }
}
