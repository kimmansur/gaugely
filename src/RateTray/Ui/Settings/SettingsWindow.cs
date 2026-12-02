using System.ComponentModel;
using System.Diagnostics;
using RateTray.Configuration;
using RateTray.Localization;
using RateTray.Model;

namespace RateTray.Ui.Settings;

/// <summary>
/// Fork: janela de ajustes. Barra lateral com as páginas, cartões por fornecedor com os trilhos de
/// assinatura e de API, e o <c>settings.json</c> como fonte de verdade.
///
/// A janela edita uma <b>cópia</b> da configuração (<see cref="_draft"/>). "Salvar" copia os
/// valores para dentro dos objetos que estão valendo (<see cref="ConfigStore.CopyInto"/>) e grava o
/// arquivo; "Cancelar" só descarta a cópia. A exceção são as chaves de API: salvar e remover agem
/// na hora, direto no Cofre de Credenciais do Windows, porque nunca passam pelo arquivo.
/// </summary>
public sealed partial class SettingsWindow : Form
{
    private readonly AppConfig _config;
    private readonly AppConfig _draft;
    private readonly IReadOnlyList<LimitReading> _known;
    private readonly IReadOnlyList<ProviderResult> _results;
    private readonly SettingsTheme _theme;
    private readonly Action<UpdateCheck.Result>? _onUpdateChecked;

    private readonly Panel _sidebar = new();
    private readonly FlowLayoutPanel _navList = new();
    private readonly Panel _content = new();
    private readonly Panel _pageHost = new();
    private readonly Panel _topBar = new();
    private readonly SidebarState _sidebarState = new();
    private readonly ToolTip _tips = new();
    private Font? _tipFont;
    private IconButton? _toggleSidebar;
    private BrandMark? _brand;
    private Label? _footer;
    private Control? _advancedPage;
    private readonly List<SettingsPage> _navPages = [];
    private readonly List<(NavItem Item, Func<Control> Build)> _nav = [];
    private readonly Dictionary<NavItem, Control> _built = [];
    private NavItem? _current;
    private Button? _save;

    /// <summary>Ações que copiam o estado dos controles para a cópia antes de salvar.</summary>
    private readonly List<Action> _commit = [];

    /// <summary>
    /// Efeitos fora do settings.json (a entrada de inicialização no registro): só rodam depois que
    /// o arquivo foi gravado, para uma gravação recusada não deixar metade aplicada.
    /// </summary>
    private readonly List<Action> _afterSave = [];

    public SettingsWindow(AppConfig config, IReadOnlyList<LimitReading> known, IReadOnlyList<ProviderResult> results,
                          Action<UpdateCheck.Result>? onUpdateChecked = null)
    {
        _config = config;
        _onUpdateChecked = onUpdateChecked;
        _draft = ConfigStore.Clone(config);
        _known = known;
        _results = results;
        _theme = SettingsTheme.For(config.Theme);

        Text = Loc.T("settings.title");
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.Sizable;
        MinimizeBox = false;
        MaximizeBox = true;
        ShowInTaskbar = true;
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(1080, 740);
        MinimumSize = new Size(860, 560);
        Font = SettingsTheme.UiFont(9.5f);
        KeyPreview = true;
        AppIcon.ApplyTo(this);

        if (SettingsTheme.RightToLeft) RightToLeft = RightToLeft.Yes;

        _theme.ApplyTo(this);
        HandleCreated += (_, _) => _theme.ApplyTo(this);

        BuildShell();
        AddPage(SettingsPage.Home, HomePage);
        AddPage(SettingsPage.Services, ServicesPage);
        AddPage(SettingsPage.Tray, TrayPage);
        AddPage(SettingsPage.Widget, WidgetPage);
        AddPage(SettingsPage.Appearance, AppearancePage);
        AddPage(SettingsPage.Alerts, AlertsPage);
        AddPage(SettingsPage.Updates, UpdatesPage);
        ShowNav(_nav[0].Item);
        // O foco inicial no item da barra: no primeiro controle da página, um botão perto da borda
        // de baixo rolava a página para mostrá-lo e cortava o título.
        ActiveControl = _nav[0].Item;

        KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); } };
    }

    /// <summary>
    /// O tamanho pedido é lógico; com a escala do Windows em 125–150 % ele passa da tela de um
    /// notebook. Depois da escala aplicada, a janela é encolhida para caber na área útil do
    /// monitor onde abre, e recentralizada nele.
    /// </summary>
    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);

        var area = Screen.FromPoint(Cursor.Position).WorkingArea;
        var margin = Shapes.Scale(this, 16);
        MinimumSize = new Size(Math.Min(MinimumSize.Width, area.Width - margin), Math.Min(MinimumSize.Height, area.Height - margin));
        Size = new Size(Math.Min(Width, area.Width - margin), Math.Min(Height, area.Height - margin));
        if (StartPosition == FormStartPosition.CenterScreen)
            Location = new Point(area.X + (area.Width - Width) / 2, area.Y + (area.Height - Height) / 2);
    }

    /// <summary>Abre direto numa página (pelo índice da barra lateral) — usado na renderização de prova.</summary>
    /// <remarks>O índice depois do último item da barra lateral abre a página "Avançado", que não tem item próprio.</remarks>
    internal void ShowPage(int index)
    {
        if (index >= _nav.Count) OpenAdvanced();
        else ShowNav(_nav[Math.Max(0, index)].Item);
    }

    /// <summary>Itens da barra lateral mais a página "Avançado", aberta por uma linha em Atualizações.</summary>
    internal int PageCount => SettingsNavModel.PageCount;

    /// <summary>A barra lateral está recolhida (só ícones)?</summary>
    internal bool SidebarCollapsed => _sidebarState.Collapsed;

    /// <summary>Recolhe ou expande a barra lateral — o mesmo que o botão no alto da área de conteúdo.</summary>
    internal void ToggleSidebar() => ApplySidebar(_sidebarState.Toggle());

    /// <summary>O conteúdo inteiro da página aberta, além do que cabe na janela — para a prova visual.</summary>
    internal Control? CurrentContent => _advancedPage is { Visible: true } advanced
        ? (advanced.Controls.Count > 0 ? advanced.Controls[0] : null)
        : _current is not null && _built.TryGetValue(_current, out var page) && page.Controls.Count > 0
            ? page.Controls[0]
            : null;

    // ------------------------------------------------------------------ moldura

    private void BuildShell()
    {
        var rtl = SettingsTheme.RightToLeft;

        _sidebar.Dock = rtl ? DockStyle.Right : DockStyle.Left;
        _sidebar.Width = Shapes.Scale(this, 228);
        _sidebar.BackColor = _theme.Sidebar;
        _sidebar.Padding = new Padding(8, 10, 8, 10);

        // Ordem de encaixe do WinForms: quem entra primeiro na coleção é encaixado por último. A
        // lista (Fill) entra primeiro para ocupar o que sobrar entre a marca e o rodapé.
        _navList.Dock = DockStyle.Fill;
        _navList.FlowDirection = FlowDirection.TopDown;
        _navList.WrapContents = false;
        _navList.BackColor = _theme.Sidebar;
        _navList.Margin = Padding.Empty;
        _navList.Padding = new Padding(0, 6, 0, 0);
        _navList.AutoScroll = true;                // letra grande numa tela baixa: os 7 itens não cabem
        _navList.HandleCreated += (_, _) => SettingsTheme.ThemeScrollBars(_navList, _theme.Dark);
        // Os itens acompanham a largura útil: quando a barra vertical aparece, eles encolhem em vez
        // de criar uma barra horizontal.
        _navList.ClientSizeChanged += (_, _) =>
        {
            foreach (Control item in _navList.Controls) item.Width = Math.Max(1, _navList.ClientSize.Width - item.Margin.Horizontal);
        };
        _sidebar.Controls.Add(_navList);

        _footer = new Label
        {
            Dock = DockStyle.Bottom,
            AutoSize = false,
            Height = Shapes.Scale(this, 56),
            ForeColor = _theme.Muted,
            Font = SettingsTheme.UiFont(8.5f),
            Text = Loc.T("settings.footer", AppInfo.Version),
            TextAlign = rtl ? ContentAlignment.BottomRight : ContentAlignment.BottomLeft,
            Padding = new Padding(10, 0, 10, 4),
        };
        _sidebar.Controls.Add(_footer);

        _brand = new BrandMark(_theme)
        {
            Dock = DockStyle.Top,
            Height = Shapes.Scale(this, 56),
            Font = SettingsTheme.UiFont(15f, FontStyle.Bold),
        };
        _sidebar.Controls.Add(_brand);

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            BackColor = _theme.Window,
            Padding = new Padding(16, 10, 16, 12),
        };
        _save = Styled.Primary(new Button { Text = Loc.T("settings.save") }, _theme);
        var cancel = Styled.Secondary(new Button { Text = Loc.T("settings.cancel"), DialogResult = DialogResult.Cancel }, _theme);
        var openJson = Styled.Secondary(new Button { Text = Loc.T("settings.openJson") }, _theme);
        _save.Click += (_, _) => SaveAndClose();
        openJson.Click += (_, _) => OpenJson();
        buttons.Controls.Add(_save);
        buttons.Controls.Add(cancel);
        buttons.Controls.Add(openJson);
        AcceptButton = _save;
        CancelButton = cancel;

        _content.Dock = DockStyle.Fill;
        _content.BackColor = _theme.Window;
        _content.Padding = new Padding(28, 10, 28, 8);

        // Dica das páginas e do "?": desenhada com as cores da janela e quebrando linha, porque o
        // balão padrão do Windows não quebra textos longos nem segue o tema escuro.
        var tipFont = SettingsTheme.UiFont(9f);
        _tipFont = tipFont;
        _tips.OwnerDraw = true;
        _tips.InitialDelay = 250;
        _tips.AutoPopDelay = 20000;
        _tips.Popup += (_, e) =>
        {
            var text = e.AssociatedControl is null ? "" : _tips.GetToolTip(e.AssociatedControl);
            var pad = Shapes.Scale(this, 8);
            var size = TextRenderer.MeasureText(text, tipFont, new Size(Shapes.Scale(this, 340), 0), TipFlags());
            e.ToolTipSize = new Size(size.Width + pad * 2, size.Height + pad * 2);
        };
        _tips.Draw += (_, e) =>
        {
            using (var back = new SolidBrush(_theme.Surface)) e.Graphics.FillRectangle(back, e.Bounds);
            using (var pen = new Pen(_theme.Border)) e.Graphics.DrawRectangle(pen, 0, 0, e.Bounds.Width - 1, e.Bounds.Height - 1);
            var pad = Shapes.Scale(this, 8);
            TextRenderer.DrawText(e.Graphics, e.ToolTipText, tipFont, Rectangle.Inflate(e.Bounds, -pad, -pad), _theme.Text, TipFlags());
        };

        // Botão que recolhe a barra lateral, no alto da área de conteúdo (do lado da barra).
        _toggleSidebar = new IconButton(_theme, "\uE700", Loc.T("settings.sidebar.collapse"))
        {
            Dock = rtl ? DockStyle.Right : DockStyle.Left,
            Width = Shapes.Scale(this, 40),
        };
        _toggleSidebar.Click += (_, _) => ToggleSidebar();
        _tips.SetToolTip(_toggleSidebar, Loc.T("settings.sidebar.collapse"));
        _topBar.Dock = DockStyle.Top;
        _topBar.Height = Shapes.Scale(this, 34);
        _topBar.BackColor = _theme.Window;
        _topBar.Controls.Add(_toggleSidebar);

        _pageHost.Dock = DockStyle.Fill;
        _pageHost.BackColor = _theme.Window;
        _content.Controls.Add(_pageHost);
        _content.Controls.Add(_topBar);

        Controls.Add(_content);
        Controls.Add(buttons);
        Controls.Add(_sidebar);
    }

    private TextFormatFlags TipFlags()
    {
        var flags = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix;
        if (SettingsTheme.RightToLeft) flags |= TextFormatFlags.RightToLeft | TextFormatFlags.Right;
        return flags;
    }

    private static string PageTitle(SettingsPage page) => page switch
    {
        SettingsPage.Home => Loc.T("settings.nav.home"),
        SettingsPage.Services => Loc.T("settings.nav.services"),
        SettingsPage.Tray => Loc.T("settings.nav.tray"),
        SettingsPage.Widget => Loc.T("settings.nav.widget"),
        SettingsPage.Appearance => Loc.T("settings.nav.appearance"),
        SettingsPage.Alerts => Loc.T("settings.nav.alerts"),
        SettingsPage.Updates => Loc.T("settings.nav.updates"),
        _ => Loc.T("settings.nav.advanced"),
    };

    private void AddPage(SettingsPage page, Func<Control> build)
    {
        var title = PageTitle(page);
        var item = new NavItem(_theme, SettingsNavModel.Glyph(page), title, SettingsNavModel.Accent(page))
        {
            Font = SettingsTheme.UiFont(9.75f),
            Dock = DockStyle.None,
            Width = _sidebar.Width - _sidebar.Padding.Horizontal,
            Height = Shapes.Scale(this, 40),
        };
        item.Click += (_, _) => ShowNav(item);
        _nav.Add((item, build));
        _navPages.Add(page);
        _navList.Controls.Add(item);
    }

    /// <summary>O item da barra lateral de uma página.</summary>
    private NavItem NavFor(SettingsPage page) => _nav[Math.Max(0, _navPages.IndexOf(SettingsNavModel.Parent(page)))].Item;

    private void ApplySidebar(bool collapsed)
    {
        _sidebar.Width = Shapes.Scale(this, SettingsNavModel.SidebarWidth(collapsed));
        _sidebar.Padding = collapsed ? new Padding(6, 10, 6, 10) : new Padding(8, 10, 8, 10);
        if (_brand is not null) _brand.Collapsed = collapsed;
        if (_footer is not null) _footer.Visible = !collapsed;
        foreach (var (item, _) in _nav)
        {
            item.Collapsed = collapsed;
            // Recolhida, o nome da página só aparece na dica.
            _tips.SetToolTip(item, collapsed ? item.Text : "");
        }

        _navList.PerformLayout();
        foreach (Control item in _navList.Controls) item.Width = Math.Max(1, _navList.ClientSize.Width - item.Margin.Horizontal);

        if (_toggleSidebar is not null)
        {
            var name = Loc.T(collapsed ? "settings.sidebar.expand" : "settings.sidebar.collapse");
            _toggleSidebar.AccessibleName = name;
            _tips.SetToolTip(_toggleSidebar, name);
        }
    }

    private void ShowNav(NavItem item)
    {
        if (_current == item && _advancedPage is not { Visible: true }) return;
        foreach (var (nav, _) in _nav) nav.Selected = nav == item;
        _current = item;
        if (_advancedPage is not null) _advancedPage.Visible = false;

        if (!_built.TryGetValue(item, out var page))
        {
            page = _nav.First(n => n.Item == item).Build();
            page.Dock = DockStyle.Fill;
            page.Visible = false;
            _built[item] = page;
            _pageHost.Controls.Add(page);
        }

        foreach (var other in _built.Values) other.Visible = other == page;
    }

    /// <summary>
    /// Abre a página "Avançado". Ela não tem item na barra lateral: o item de Atualizações segue
    /// marcado, e a própria página traz um "Voltar".
    /// </summary>
    private void OpenAdvanced()
    {
        if (_advancedPage is null)
        {
            _advancedPage = AdvancedPage();
            _advancedPage.Dock = DockStyle.Fill;
            _pageHost.Controls.Add(_advancedPage);
        }

        var parent = NavFor(SettingsPage.Advanced);
        foreach (var (nav, _) in _nav) nav.Selected = nav == parent;
        _current = parent;
        foreach (var other in _built.Values) other.Visible = false;
        _advancedPage.Visible = true;
    }

    /// <summary>Volta da página "Avançado" para a página de onde veio (Atualizações).</summary>
    private void CloseAdvanced() => ShowNav(NavFor(SettingsPage.Advanced));

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _tips.Dispose();
            _tipFont?.Dispose();
        }

        base.Dispose(disposing);
    }

    // ------------------------------------------------------------------ salvar

    private void SaveAndClose()
    {
        // O settings.json mudou por fora com a janela aberta: perguntar antes de gravar por cima.
        if (ConfigStore.HasExternalEdit(countDeletion: true))
        {
            switch (MessageBox.Show(this, Loc.T("settings.conflict"), "Gaugely", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Warning))
            {
                case DialogResult.No:                   // fica o arquivo; a recarga pendente o aplica
                    DialogResult = DialogResult.Cancel;
                    Close();
                    return;
                case DialogResult.Cancel:
                    return;
            }
        }

        // O app continua consultando com a janela aberta e grava estado que não é ajuste do
        // usuário: limites descobertos, a última verificação de atualização, a posição da faixa
        // arrastada. A cópia é de quando a janela abriu; sem isto, salvar desfaria tudo isso.
        _draft.KnownReadingIds = [.. _config.KnownReadingIds];
        _draft.KnownGroups = [.. _config.KnownGroups];
        _draft.LastUpdateCheck = _config.LastUpdateCheck;
        _draft.IconsInitialized = _config.IconsInitialized;
        _draft.Icons = [.. _config.Icons];
        _draft.WidgetIcons = _config.WidgetIcons is null ? null : [.. _config.WidgetIcons];
        _draft.Widget.FracaoBorda = _config.Widget.FracaoBorda;

        // Só então as páginas abertas aplicam o que o usuário mudou (listas de ícones incluídas).
        foreach (var commit in _commit) commit();
        _draft.Normalize();
        // Grava antes de mexer no que está valendo: se o disco recusar, nada muda e a janela fica
        // aberta com as alterações, em vez de fechar como se tivesse salvo.
        var saved = ConfigStore.Clone(_config);
        ConfigStore.CopyInto(_draft, saved);
        if (!ConfigStore.Save(saved, overwriteExternalEdit: true))
        {
            MessageBox.Show(this, Loc.T("dialog.saveFailed", ConfigStore.Path_), "Gaugely", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        ConfigStore.CopyInto(_draft, _config);
        foreach (var effect in _afterSave) effect();
        DialogResult = DialogResult.OK;
        Close();
    }

    private void OpenJson()
    {
        try
        {
            // Nada é gravado por este botão; o app cria o arquivo ao iniciar.
            if (!File.Exists(ConfigStore.Path_)) throw new FileNotFoundException(ConfigStore.Path_);
            Process.Start(new ProcessStartInfo(ConfigStore.Path_) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is Win32Exception or IOException
                                      or UnauthorizedAccessException or InvalidOperationException)
        {
            MessageBox.Show(this, Loc.T("dialog.settingsFailed", ex is FileNotFoundException ? ConfigStore.Path_ : ex.Message), "Gaugely",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    // ------------------------------------------------------------------ peças de página

    /// <summary>Página rolável: título, subtítulo e a pilha de seções.</summary>
    private (Panel Page, FlowLayoutPanel Stack) NewPage(string title, string? subtitle)
    {
        var page = new Panel { BackColor = _theme.Window, AutoScroll = true };
        var stack = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = _theme.Window,
            Margin = Padding.Empty,
            Padding = new Padding(0, 0, 8, 16),
            Location = new Point(0, 0),
        };

        stack.Controls.Add(new Label
        {
            Text = title,
            AutoSize = true,
            Font = SettingsTheme.UiFont(20f, FontStyle.Bold),
            ForeColor = _theme.Text,
            Margin = new Padding(0, 0, 0, 2),
        });

        if (subtitle is not null)
            stack.Controls.Add(HintLabel(subtitle, 10));

        page.Controls.Add(stack);
        page.Resize += (_, _) => FitWidth(page, stack);
        page.HandleCreated += (_, _) =>
        {
            SettingsTheme.ThemeScrollBars(page, _theme.Dark);
            FitWidth(page, stack);
        };
        return (page, stack);
    }

    /// <summary>Largura útil de uma página para as seções ocuparem a coluna toda.</summary>
    private void FitWidth(Panel page, FlowLayoutPanel stack)
    {
        // Sem largura mínima: numa tela estreita ou com escala alta, um mínimo fixo virava rolagem
        // horizontal e cortava os cartões. O conteúdo quebra linha e os cartões viram uma coluna.
        var width = Math.Max(1, page.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 4);
        stack.MaximumSize = new Size(width, 0);
        foreach (Control child in stack.Controls)
        {
            if (child is CardPanel or FlowLayoutPanel || child.Tag as string == "full")
                child.Width = width - stack.Padding.Horizontal;
            if (child is Label { AutoSize: true } label)
                label.MaximumSize = new Size(width - stack.Padding.Horizontal, 0);
            // Título de seção com "?": o título fica com o que sobra e quebra em vez de ser cortado.
            if (child is FlowLayoutPanel { Tag: "header" } header)
            {
                var others = header.Controls.Cast<Control>().Where(c => c is not System.Windows.Forms.Label).Sum(c => c.Width + c.Margin.Horizontal);
                foreach (var title in header.Controls.OfType<Label>())
                    title.MaximumSize = new Size(Math.Max(Shapes.Scale(this, 40), width - stack.Padding.Horizontal - header.Margin.Horizontal - others - title.Margin.Horizontal), 0);
            }

            // Aqui a grade já tem a largura final da página: a partir daqui ela mede os rótulos em
            // qualquer largura, mesmo abaixo do limiar que protege a largura provisória.
            if (child is CardPanel card)
                foreach (var grid in card.Controls.OfType<TableLayoutPanel>())
                {
                    _textsReady.Add(grid);
                    if (_rowTexts.TryGetValue(grid, out var rows)) FitTexts(grid, rows);
                }
        }

        stack.PerformLayout();
    }

    /// <summary>
    /// Seção em cartão, com o título pequeno em negrito acima dele. A dica da seção vira um "?" ao
    /// lado do título; <paramref name="keepHint"/> a mantém visível (avisos). Sem título, a dica
    /// não teria onde ficar e aparece dentro do cartão.
    /// </summary>
    private TableLayoutPanel Section(FlowLayoutPanel stack, string? title, string? hint = null, bool keepHint = false)
    {
        var hintInCard = hint is not null && (keepHint || title is null);
        if (title is not null)
        {
            var header = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = _theme.Window,
                Margin = new Padding(0, 14, 0, 6),
                Tag = "header",
            };
            header.Controls.Add(new Label
            {
                Text = title,
                AutoSize = true,
                Font = SettingsTheme.UiFont(10f, FontStyle.Bold),
                ForeColor = _theme.SubText,
                Margin = Padding.Empty,
            });
            if (hint is not null && !hintInCard) header.Controls.Add(Help(hint));
            stack.Controls.Add(header);
        }

        var card = new CardPanel(_theme) { Margin = new Padding(0, title is null ? 10 : 0, 0, 4) };
        var grid = new TableLayoutPanel
        {
            ColumnCount = 2,
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = _theme.Surface,
            Margin = Padding.Empty,
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        card.Controls.Add(grid);
        FitHeight(card, grid);

        if (hintInCard)
        {
            var label = HintLabel(hint!, 4);
            grid.Controls.Add(label);
            grid.SetColumnSpan(label, 2);
        }

        stack.Controls.Add(card);
        return grid;
    }

    /// <summary>O "?" de ajuda: o texto aparece na dica ao passar o mouse ou ao focar com o teclado.</summary>
    private HelpGlyph Help(string text)
    {
        var size = Shapes.Scale(this, 18);
        var glyph = new HelpGlyph(_theme, text) { Size = new Size(size, size) };
        _tips.SetToolTip(glyph, text);
        glyph.GotFocus += (_, _) => _tips.Show(text, glyph, 0, glyph.Height + 2, 15000);
        glyph.LostFocus += (_, _) => _tips.Hide(glyph);
        return glyph;
    }

    /// <summary>Linha fina entre duas linhas de um cartão.</summary>
    private void Separator(TableLayoutPanel grid)
    {
        var line = new Panel { Height = 1, Dock = DockStyle.Fill, BackColor = _theme.Border, Margin = Padding.Empty };
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        grid.Controls.Add(line);
        grid.SetColumnSpan(line, 2);
    }

    /// <summary>
    /// O cartão tem largura imposta pela página e altura tirada do conteúdo: AutoSize do WinForms
    /// não sabe fazer as duas coisas ao mesmo tempo.
    /// </summary>
    private static void FitHeight(CardPanel card, Control content)
    {
        void Fit() => card.Height = content.Height + card.Padding.Vertical;
        content.SizeChanged += (_, _) => Fit();
        Fit();
    }

    /// <summary>
    /// Linha "rótulo à esquerda, controle à direita", com uma linha fina separando da anterior. A
    /// descrição vira um "?" ao lado do rótulo; <paramref name="visibleDescription"/> a deixa
    /// escrita embaixo (avisos).
    /// </summary>
    private void Row(TableLayoutPanel grid, string label, Control control, string? description = null, bool visibleDescription = false)
    {
        if (grid.Tag as string == "row") Separator(grid);
        grid.Tag = "row";

        var text = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = _theme.Surface,
            Margin = new Padding(0, 8, 12, 8),
        };
        // Sem Dock: ancorado só de um lado, o rótulo fica centralizado na vertical contra o controle.
        text.Dock = DockStyle.None;
        text.Anchor = SettingsTheme.RightToLeft ? AnchorStyles.Right : AnchorStyles.Left;
        var line = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = _theme.Surface,
            Margin = Padding.Empty,
        };
        var caption = new Label { Text = label, AutoSize = true, ForeColor = _theme.Text, Margin = Padding.Empty };
        line.Controls.Add(caption);
        if (description is not null && !visibleDescription) line.Controls.Add(Help(description));
        text.Controls.Add(line);
        Label? desc = null;
        if (description is not null && visibleDescription)
        {
            desc = new Label
            {
                Text = description,
                AutoSize = true,
                ForeColor = _theme.Muted,
                Font = SettingsTheme.UiFont(8.75f),
                Margin = new Padding(0, 2, 0, 0),
                MaximumSize = new Size(Shapes.Scale(this, 520), 0),
            };
            text.Controls.Add(desc);
        }

        Label(control, label, description);
        control.Anchor = SettingsTheme.RightToLeft ? AnchorStyles.Left : AnchorStyles.Right;
        control.Margin = new Padding(6, 8, 0, 8);
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        grid.Controls.Add(text);
        grid.Controls.Add(control);
        FitControl(grid, control);
        FitText(grid, control, text, caption, desc);
    }

    private readonly Dictionary<TableLayoutPanel, List<(Control Text, Label Caption, Label? Description)>> _rowTexts = [];
    private readonly HashSet<TableLayoutPanel> _textsReady = [];

    /// <summary>
    /// Rótulo e descrição ficam com a largura real da coluna de texto, que é a linha menos a coluna
    /// de controles — e essa coluna tem a largura do controle mais largo da seção, não do da linha.
    /// Medido quando a grade ou um controle muda de largura, quebrando em vez de
    /// crescer além da coluna (idioma longo, DPI alto, RTL). Sem Dock, segue centralizado na vertical.
    /// </summary>
    private void FitText(TableLayoutPanel grid, Control control, Control text, Label caption, Label? description)
    {
        if (!_rowTexts.TryGetValue(grid, out var rows))
        {
            rows = [];
            _rowTexts[grid] = rows;
            grid.SizeChanged += (_, _) => FitTexts(grid, rows);
        }

        // Fora do evento Layout: mudar MaximumSize dentro dele não refaz a altura das linhas, que
        // ficavam com a altura da primeira medida (rótulos espremidos). Cada controle que muda de
        // largura muda a coluna, então também dispara a medida.
        control.SizeChanged += (_, _) => FitTexts(grid, rows);
        rows.Add((text, caption, description));
        FitTexts(grid, rows);
    }

    private void FitTexts(TableLayoutPanel grid, List<(Control Text, Label Caption, Label? Description)> rows)
    {
        // Antes de a grade ganhar a largura da página (ainda com o tamanho padrão), qualquer limite
        // espreme os rótulos e a linha fica com essa altura. A grade fica "pronta" quando FitWidth
        // lhe dá a largura final da página (qualquer que seja, mesmo estreita) ou, fora de uma
        // página, quando passa do limiar; dali em diante, toda mudança mede de novo.
        if (grid.ClientSize.Width <= 0) return;
        if (!_textsReady.Contains(grid))
        {
            if (grid.ClientSize.Width < Shapes.Scale(this, 320)) return;
            _textsReady.Add(grid);
        }
        // Controles entram sem posição explícita: GetColumn devolve −1; a posição efetiva vem do
        // GetPositionFromControl.
        var controls = grid.Controls.Cast<Control>()
            .Where(c => grid.GetColumnSpan(c) == 1 && grid.GetPositionFromControl(c).Column == 1)
            .Select(c => c.Width + c.Margin.Horizontal)
            .DefaultIfEmpty(0)
            .Max();
        var column = grid.ClientSize.Width - grid.Padding.Horizontal - controls;
        var minimum = Shapes.Scale(this, 60);
        foreach (var (text, caption, description) in rows)
        {
            var room = column - text.Margin.Horizontal;
            var help = caption.Parent?.Controls.Cast<Control>().Where(c => c != caption).Sum(c => c.Width + c.Margin.Horizontal) ?? 0;
            // Só limita quando o rótulo não cabe; cabendo, fica como era (sem limite).
            var captionRoom = Math.Max(minimum, room - help);
            var natural = TextRenderer.MeasureText(caption.Text, caption.Font).Width + caption.Padding.Horizontal;
            var captionMax = natural > captionRoom ? new Size(captionRoom, 0) : Size.Empty;
            var changed = Limit(caption, captionMax);
            if (description is not null)
                changed |= Limit(description, new Size(Math.Max(minimum, Math.Min(Shapes.Scale(this, 520), room - description.Margin.Horizontal)), 0));
            if (!changed) continue;
            // Afrouxar MaximumSize não faz o rótulo AutoSize voltar a uma linha sozinho: a linha e a
            // grade ficavam com a altura da medida mais estreita. Refaz de dentro para fora.
            caption.Parent?.PerformLayout();
            text.PerformLayout();
            grid.PerformLayout();
        }
    }

    /// <summary>Aplica o limite e recalcula o tamanho do rótulo já com ele (vale para encolher e crescer).</summary>
    private static bool Limit(Label label, Size max)
    {
        if (label.MaximumSize == max) return false;
        label.MaximumSize = max;
        label.Size = label.GetPreferredSize(new Size(max.Width > 0 ? max.Width : int.MaxValue, 0));
        return true;
    }

    /// <summary>
    /// A coluna dos controles assume a largura do controle mais largo da seção. Numa tela estreita
    /// ou com escala alta, uma lista de escolha larga deixava a coluna dos rótulos com zero e os
    /// rótulos sumiam. Aqui cada controle fica com no máximo metade da linha; painéis compostos
    /// (caminho + Procurar, tempo + intervalo) quebram linha, e a caixa de texto encolhe.
    /// </summary>
    private void FitControl(TableLayoutPanel grid, Control control)
    {
        var preferred = control.Width;
        var box = (control as FlowLayoutPanel)?.Controls.OfType<TextBoxBase>().FirstOrDefault();
        var boxPreferred = box?.Width ?? 0;

        void Fit()
        {
            if (grid.ClientSize.Width <= 0) return;
            var allowed = Math.Max(Shapes.Scale(this, 90), grid.ClientSize.Width / 2);
            switch (control)
            {
                case TilePicker tiles:
                    tiles.FitTo(Math.Max(allowed, grid.ClientSize.Width * 3 / 5));
                    break;
                case ChoiceBox or TextBoxBase or NumericUpDown:
                    control.Width = Math.Min(preferred, allowed);
                    break;
                case Label { AutoSize: true } status:
                    // Estado do serviço no Início: até dois terços da linha, sem passar do teto original.
                    status.MaximumSize = new Size(Math.Min(Shapes.Scale(this, 460), Math.Max(allowed, grid.ClientSize.Width * 2 / 3)), 0);
                    break;
                case FlowLayoutPanel flow when box is not null:
                    // Caixa + botão: numa linha só, na metade da linha; quem cede espaço é a caixa.
                    var others = flow.Controls.Cast<Control>().Where(c => c != box).Sum(c => c.Width + c.Margin.Horizontal);
                    flow.WrapContents = false;
                    box.Width = Math.Max(Shapes.Scale(this, 24), Math.Min(boxPreferred, allowed - others - box.Margin.Horizontal));
                    break;
                case FlowLayoutPanel flow:
                    // Painel que quebra linha dentro de coluna de largura automática colapsa para um
                    // item por linha. Então: numa linha quando cabe; senão, largura fixa e quebra.
                    var room = Math.Max(allowed, grid.ClientSize.Width * 2 / 3);
                    var natural = flow.Controls.Cast<Control>().Sum(c => c.PreferredSize.Width + c.Margin.Horizontal) + flow.Padding.Horizontal;
                    var wraps = natural > room;
                    flow.WrapContents = wraps;
                    flow.MinimumSize = wraps ? new Size(room, 0) : Size.Empty;
                    flow.MaximumSize = wraps ? new Size(room, 0) : Size.Empty;
                    break;
            }
        }

        grid.SizeChanged += (_, _) => Fit();
        Fit();
    }

    /// <summary>
    /// O rótulo visível fica noutro painel; o leitor de tela precisa dele no próprio controle. Num
    /// painel com vários controles, o nome vai no primeiro que recebe foco (a caixa de texto do
    /// arquivo, os campos numéricos de tempo). Um controle que já tem nome próprio o mantém.
    /// </summary>
    internal static void Label(Control control, string label, string? description = null)
    {
        var target = control is ToggleSwitch or ChoiceBox or NumericUpDown or TextBoxBase or ButtonBase or LinkLabel
            ? control
            : control.Controls.Cast<Control>().FirstOrDefault(c => c.TabStop) ?? control;
        if (string.IsNullOrEmpty(target.AccessibleName)) target.AccessibleName = label;
        if (description is not null && string.IsNullOrEmpty(target.AccessibleDescription)) target.AccessibleDescription = description;
    }

    /// <summary>Anuncia ao leitor de tela o resultado de uma ação que só mudou um texto na tela.</summary>
    internal static void Announce(Control control, string text)
    {
        try
        {
            control.AccessibilityObject.RaiseAutomationNotification(
                System.Windows.Forms.Automation.AutomationNotificationKind.ActionCompleted,
                System.Windows.Forms.Automation.AutomationNotificationProcessing.MostRecent,
                text);
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.Runtime.InteropServices.COMException) { }
    }

    /// <summary>Controle ocupando a linha inteira da seção (listas, prévia).</summary>
    private static void Wide(TableLayoutPanel grid, Control control)
    {
        grid.Tag = null;
        control.Dock = DockStyle.Fill;
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        grid.Controls.Add(control);
        grid.SetColumnSpan(control, 2);
    }

    private Label HintLabel(string text, int bottom) => new()
    {
        Text = text,
        AutoSize = true,
        ForeColor = _theme.Muted,
        MaximumSize = new Size(Shapes.Scale(this, 760), 0),
        Margin = new Padding(0, 4, 0, bottom),
    };

    /// <param name="name">Nome acessível para quando o controle não entra por <see cref="Row"/>.</param>
    private ToggleSwitch Toggle(string? name, bool value, Action<bool> commit)
    {
        var toggle = new ToggleSwitch(_theme, name ?? "") { Checked = value };
        _commit.Add(() => commit(toggle.Checked));
        return toggle;
    }

    private NumericUpDown Number(decimal min, decimal max, decimal value, Action<decimal> commit, decimal increment = 1)
    {
        var number = Styled.Input(new NumericUpDown
        {
            Minimum = min,
            Maximum = max,
            Increment = increment,
            Value = Math.Clamp(value, min, max),
            Width = Shapes.Scale(this, 96),
            TextAlign = HorizontalAlignment.Right,
        }, _theme);
        _commit.Add(() => commit(number.Value));
        return number;
    }

    private ChoiceBox Choice(IReadOnlyList<(string Value, string Label)> options, string current, Action<string> commit, int width = 200)
    {
        var combo = new ChoiceBox(_theme) { Width = Shapes.Scale(this, width), Height = Shapes.Scale(this, 30) };
        foreach (var (_, label) in options) combo.Items.Add(label);
        var index = options.ToList().FindIndex(o => o.Value.Equals(current, StringComparison.OrdinalIgnoreCase));
        combo.SelectedIndex = Math.Max(0, index);
        _commit.Add(() => commit(options[Math.Max(0, combo.SelectedIndex)].Value));
        return combo;
    }

    /// <summary>Escolha por miniaturas: faz o papel de <see cref="Choice"/>, com a mesma interface.</summary>
    private TilePicker Tiles(IReadOnlyList<(string Value, string Label, TileArt Art)> options, string current, Action<string> commit)
    {
        var picker = new TilePicker(_theme) { Font = Font, Tips = _tips };
        foreach (var (_, label, art) in options) picker.Add(label, art);
        var index = options.ToList().FindIndex(o => o.Value.Equals(current, StringComparison.OrdinalIgnoreCase));
        picker.SelectedIndex = Math.Max(0, index);
        _commit.Add(() => commit(options[Math.Max(0, picker.SelectedIndex)].Value));
        return picker;
    }

    private TextBox TextInput(string value, Action<string> commit, int width = 260)
    {
        var box = Styled.Input(new TextBox { Text = value, Width = Shapes.Scale(this, width) }, _theme);
        _commit.Add(() => commit(box.Text));
        return box;
    }
}
