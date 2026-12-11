namespace RateTray.Ui.Settings;

/// <summary>Páginas da janela de ajustes. <see cref="Advanced"/> não tem item na barra lateral.</summary>
internal enum SettingsPage { Home, Services, Tray, Widget, Dictation, Appearance, Alerts, Updates, Advanced }

/// <summary>
/// Fork: modelo da navegação, sem WinForms para poder ser testado: quais páginas aparecem na barra
/// lateral, o glifo e a cor de cada uma, e a largura da barra aberta ou recolhida.
/// </summary>
internal static class SettingsNavModel
{
    /// <summary>Ordem dos itens na barra lateral. "Avançado" fica de fora: abre por uma linha em Atualizações.</summary>
    public static IReadOnlyList<SettingsPage> Sidebar { get; } =
        [SettingsPage.Home, SettingsPage.Services, SettingsPage.Tray, SettingsPage.Widget, SettingsPage.Dictation,
         SettingsPage.Appearance, SettingsPage.Alerts, SettingsPage.Updates];

    /// <summary>A página de onde se chega a esta: o item da barra que fica marcado enquanto ela está aberta.</summary>
    public static SettingsPage Parent(SettingsPage page) => page == SettingsPage.Advanced ? SettingsPage.Updates : page;

    /// <summary>Glifo da fonte de ícones do Windows (Segoe Fluent Icons / MDL2).</summary>
    public static string Glyph(SettingsPage page) => page switch
    {
        SettingsPage.Home => "",
        SettingsPage.Services => "",
        SettingsPage.Tray => "",
        SettingsPage.Widget => "",
        SettingsPage.Dictation => "",
        SettingsPage.Appearance => "",
        SettingsPage.Alerts => "",
        SettingsPage.Updates => "",
        _ => "",
    };

    /// <summary>
    /// Cor do quadradinho do ícone. O glifo é sempre branco, então cada cor tem contraste mínimo de
    /// 3:1 com o branco (testado), valendo igual nos dois temas.
    /// </summary>
    public static Color Accent(SettingsPage page) => page switch
    {
        SettingsPage.Home => Color.FromArgb(15, 108, 189),
        SettingsPage.Services => Color.FromArgb(107, 79, 187),
        SettingsPage.Tray => Color.FromArgb(15, 123, 108),
        SettingsPage.Widget => Color.FromArgb(181, 101, 29),
        SettingsPage.Dictation => Color.FromArgb(83, 93, 158),
        SettingsPage.Appearance => Color.FromArgb(194, 57, 179),
        SettingsPage.Alerts => Color.FromArgb(196, 43, 28),
        SettingsPage.Updates => Color.FromArgb(58, 125, 34),
        _ => Color.FromArgb(96, 96, 104),
    };

    /// <summary>Itens da barra lateral mais a página "Avançado" (sem item), que abre por uma linha em Atualizações.</summary>
    public static int PageCount => Sidebar.Count + 1;

    /// <summary>Índice de uma página em <c>ShowPage</c>: a ordem da barra lateral, com "Avançado" depois do último item.</summary>
    public static int IndexOf(SettingsPage page)
    {
        for (var i = 0; i < Sidebar.Count; i++)
            if (Sidebar[i] == page) return i;
        return Sidebar.Count;
    }

    public static SettingsPage PageAt(int index) => index >= Sidebar.Count ? SettingsPage.Advanced : Sidebar[Math.Max(0, index)];

    /// <summary>Nome estável de arquivo de uma página (as capturas não dependem da ordem da barra).</summary>
    public static string FileKey(SettingsPage page) => page.ToString().ToLowerInvariant();

    public const int ExpandedWidth = 228;
    public const int CollapsedWidth = 64;

    /// <summary>Largura lógica (antes da escala de DPI) da barra lateral.</summary>
    public static int SidebarWidth(bool collapsed) => collapsed ? CollapsedWidth : ExpandedWidth;

    /// <summary>Razão de contraste da WCAG entre duas cores (1 a 21).</summary>
    public static double Contrast(Color a, Color b)
    {
        var (hi, lo) = (Luminance(a), Luminance(b));
        if (hi < lo) (hi, lo) = (lo, hi);
        return (hi + 0.05) / (lo + 0.05);
    }

    private static double Luminance(Color c)
    {
        static double Channel(int v)
        {
            var s = v / 255.0;
            return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
        }

        return 0.2126 * Channel(c.R) + 0.7152 * Channel(c.G) + 0.0722 * Channel(c.B);
    }
}

/// <summary>Estado de recolhimento da barra lateral. Vale só enquanto a janela está aberta (nada vai para o settings.json).</summary>
internal sealed class SidebarState
{
    public bool Collapsed { get; private set; }

    /// <summary>Inverte o estado e devolve o novo valor de <see cref="Collapsed"/>.</summary>
    public bool Toggle()
    {
        Collapsed = !Collapsed;
        return Collapsed;
    }
}
