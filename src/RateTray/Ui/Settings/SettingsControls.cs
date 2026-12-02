using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace RateTray.Ui.Settings;

/// <summary>
/// Fork: peças desenhadas à mão da janela de ajustes. Cada uma herda de um controle do Windows
/// quando existe um equivalente — a chave liga/desliga é um <see cref="CheckBox"/> — para manter
/// teclado, foco e leitor de tela de graça; só a pintura é nossa. Todas espelham o próprio
/// desenho quando o idioma se lê da direita para a esquerda.
/// </summary>
internal static class Shapes
{
    public static GraphicsPath Rounded(RectangleF r, float radius)
    {
        var path = new GraphicsPath();
        var d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        if (d <= 0)
        {
            path.AddRectangle(r);
            return path;
        }

        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static int Scale(Control c, int value) => (int)Math.Round(value * c.DeviceDpi / 96.0);
}

/// <summary>Chave liga/desliga no estilo do Windows 11, sobre um <see cref="CheckBox"/>.</summary>
internal sealed class ToggleSwitch : CheckBox
{
    private readonly SettingsTheme _theme;

    public ToggleSwitch(SettingsTheme theme, string accessibleName)
    {
        _theme = theme;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        AutoSize = false;
        Size = new Size(44, 22);
        Cursor = Cursors.Hand;
        if (accessibleName.Length > 0) AccessibleName = accessibleName;
        Text = "";
        Margin = new Padding(3, 3, 3, 3);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? _theme.Surface);

        var h = Math.Min(Height - 2, Shapes.Scale(this, 20));
        var w = Math.Min(Width - 2, h * 2);
        var track = new RectangleF((Width - w) / 2f, (Height - h) / 2f, w, h);

        using (var path = Shapes.Rounded(track, h / 2f))
        {
            if (Checked)
            {
                using var fill = new SolidBrush(Enabled ? _theme.Accent : _theme.Muted);
                g.FillPath(fill, path);
            }
            else
            {
                using var pen = new Pen(_theme.Muted, 1.2f);
                g.DrawPath(pen, path);
            }
        }

        var knob = h - Shapes.Scale(this, Checked ? 8 : 10);
        var onRight = Checked ^ (RightToLeft == RightToLeft.Yes);
        var x = onRight ? track.Right - knob - (h - knob) / 2f : track.X + (h - knob) / 2f;
        using (var knobBrush = new SolidBrush(Checked ? _theme.AccentText : _theme.SubText))
            g.FillEllipse(knobBrush, x, track.Y + (h - knob) / 2f, knob, knob);

        if (Focused && ShowFocusCues)
        {
            using var focus = new Pen(_theme.Text, 1f) { DashStyle = DashStyle.Dot };
            using var outline = Shapes.Rounded(RectangleF.Inflate(track, 2, 2), h / 2f + 2);
            g.DrawPath(focus, outline);
        }
    }
}

/// <summary>
/// Item da barra lateral: glifo branco num quadradinho colorido e o texto, com fundo arredondado
/// quando selecionado. Recolhido, mostra só o quadradinho.
/// </summary>
internal sealed class NavItem : Control
{
    private readonly SettingsTheme _theme;
    private readonly string _glyph;
    private readonly Color _accent;
    private bool _hover;
    private bool _selected;
    private bool _collapsed;

    public NavItem(SettingsTheme theme, string glyph, string text, Color accent)
    {
        _theme = theme;
        _glyph = glyph;
        _accent = accent;
        Text = text;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable | ControlStyles.ResizeRedraw, true);
        TabStop = true;
        Cursor = Cursors.Hand;
        AccessibleRole = AccessibleRole.PageTab;
        AccessibleName = text;
        Height = 38;
        Dock = DockStyle.Top;
        Margin = Padding.Empty;
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Selected
    {
        get => _selected;
        set
        {
            if (_selected == value) return;
            _selected = value;
            Invalidate();
            if (IsHandleCreated)
            {
                AccessibilityNotifyClients(AccessibleEvents.StateChange, -1);
                if (value) AccessibilityNotifyClients(AccessibleEvents.Selection, -1);
            }
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Collapsed
    {
        get => _collapsed;
        set
        {
            if (_collapsed == value) return;
            _collapsed = value;
            Invalidate();
        }
    }

    /// <summary>O leitor de tela anuncia a página atual pelo estado, sem texto fixo em algum idioma.</summary>
    protected override AccessibleObject CreateAccessibilityInstance() => new NavAccessible(this);

    private sealed class NavAccessible(NavItem owner) : ControlAccessibleObject(owner)
    {
        public override AccessibleStates State =>
            base.State | AccessibleStates.Selectable | (owner.Selected ? AccessibleStates.Selected : AccessibleStates.None);
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode is Keys.Enter or Keys.Space)
        {
            OnClick(EventArgs.Empty);
            e.Handled = true;
        }

        base.OnKeyDown(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(_theme.Sidebar);

        var rtl = RightToLeft == RightToLeft.Yes;
        var box = new RectangleF(Shapes.Scale(this, 6), 2, Width - Shapes.Scale(this, 12), Height - 4);
        if (_selected || _hover)
        {
            using var fill = new SolidBrush(_selected ? _theme.Selected : Color.FromArgb(_theme.Dark ? 36 : 228, _theme.Selected));
            using var path = Shapes.Rounded(box, Shapes.Scale(this, 5));
            g.FillPath(fill, path);
        }

        // Quadradinho colorido com o glifo branco.
        var square = Shapes.Scale(this, 26);
        var pad = _collapsed ? (int)((box.Width - square) / 2) : Shapes.Scale(this, 10);
        var squareX = rtl ? box.Right - pad - square : box.X + pad;
        var squareRect = new RectangleF(squareX, (Height - square) / 2f, square, square);
        using (var accent = new SolidBrush(_accent))
        using (var path = Shapes.Rounded(squareRect, Shapes.Scale(this, 6)))
            g.FillPath(accent, path);

        using (var glyphFont = SettingsTheme.IconFont(Font.Size * 0.95f))
            TextRenderer.DrawText(g, _glyph, glyphFont, Rectangle.Round(squareRect), Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

        if (!_collapsed)
        {
            var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
            if (rtl) flags |= TextFormatFlags.RightToLeft | TextFormatFlags.Right;
            var gap = Shapes.Scale(this, 10);
            var textRect = rtl
                ? new Rectangle((int)box.X + 4, 0, (int)squareRect.X - (int)box.X - gap - 4, Height)
                : new Rectangle((int)squareRect.Right + gap, 0, (int)box.Right - (int)squareRect.Right - gap - 4, Height);
            TextRenderer.DrawText(g, Text, Font, textRect, _selected ? _theme.Text : _theme.SubText, flags);
        }

        if (Focused && ShowFocusCues)
        {
            using var pen = new Pen(_theme.Text) { DashStyle = DashStyle.Dot };
            g.DrawRectangle(pen, Rectangle.Round(RectangleF.Inflate(box, -1, -1)));
        }
    }
}

/// <summary>Painel com fundo e borda arredondados; o conteúdo vai dentro, com o Padding.</summary>
internal class CardPanel : Panel
{
    private readonly SettingsTheme _theme;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color Fill { get; set; }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Dashed { get; set; }

    public CardPanel(SettingsTheme theme)
    {
        _theme = theme;
        Fill = theme.Surface;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Padding = new Padding(14, 12, 14, 12);
        BackColor = theme.Surface;
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? _theme.Window);

        var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using var path = Shapes.Rounded(r, Shapes.Scale(this, 9));
        using (var fill = new SolidBrush(Fill)) g.FillPath(fill, path);
        using var pen = new Pen(_theme.Border, 1f) { DashStyle = Dashed ? DashStyle.Dash : DashStyle.Solid };
        g.DrawPath(pen, path);
    }

    protected override void OnPaint(PaintEventArgs e) { }
}

/// <summary>Etiqueta pequena em pílula ("Chave no cofre", "Login da CLI").</summary>
internal sealed class Chip : Control
{
    private readonly SettingsTheme _theme;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Ghost { get; set; }

    public Chip(SettingsTheme theme, string text)
    {
        _theme = theme;
        Text = text;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
        AccessibleRole = AccessibleRole.StaticText;
        Margin = new Padding(6, 3, 0, 0);
    }

    public override Size GetPreferredSize(Size proposedSize)
    {
        var text = TextRenderer.MeasureText(Text, Font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        return new Size(text.Width + Shapes.Scale(this, 12), text.Height + Shapes.Scale(this, 4));
    }

    protected override void OnTextChanged(EventArgs e) { Size = GetPreferredSize(Size.Empty); base.OnTextChanged(e); }
    protected override void OnFontChanged(EventArgs e) { Size = GetPreferredSize(Size.Empty); base.OnFontChanged(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? _theme.Surface);
        using var path = Shapes.Rounded(new RectangleF(0, 0, Width - 1, Height - 1), Shapes.Scale(this, 4));
        using (var fill = new SolidBrush(Ghost ? _theme.Selected : _theme.ChipBack)) g.FillPath(fill, path);
        var flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
        if (RightToLeft == RightToLeft.Yes) flags |= TextFormatFlags.RightToLeft;
        TextRenderer.DrawText(g, Text, Font, ClientRectangle, Ghost ? _theme.SubText : _theme.ChipText, flags);
    }
}

/// <summary>Barra de progresso fina, na cor do nível (normal, alerta, crítico).</summary>
internal sealed class ThinBar : Control
{
    private readonly SettingsTheme _theme;
    private double _value;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color BarColor { get; set; }

    public ThinBar(SettingsTheme theme)
    {
        _theme = theme;
        BarColor = theme.Accent;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Height = 5;
        AccessibleRole = AccessibleRole.ProgressBar;
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public double Value
    {
        get => _value;
        set { _value = Math.Clamp(value, 0, 100); AccessibleDescription = $"{_value:0}%"; Invalidate(); }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? _theme.Surface);
        var r = new RectangleF(0, 0, Width, Height);
        using (var track = Shapes.Rounded(r, Height / 2f))
        using (var back = new SolidBrush(_theme.Border))
            g.FillPath(back, track);

        var w = (float)(Width * _value / 100.0);
        if (w < 1) return;
        var x = RightToLeft == RightToLeft.Yes ? Width - w : 0;
        using var fill = Shapes.Rounded(new RectangleF(x, 0, w, Height), Height / 2f);
        using var brush = new SolidBrush(BarColor);
        g.FillPath(brush, fill);
    }
}

/// <summary>Ajustes de aparência dos controles comuns do Windows para combinar com o tema.</summary>
internal static class Styled
{
    public static T Input<T>(T control, SettingsTheme theme) where T : Control
    {
        control.BackColor = theme.Input;
        control.ForeColor = theme.Text;
        if (control is TextBox box) box.BorderStyle = BorderStyle.FixedSingle;
        if (control is NumericUpDown number) number.BorderStyle = BorderStyle.FixedSingle;
        if (control is ComboBox combo) combo.FlatStyle = FlatStyle.Flat;
        return control;
    }

    public static Button Primary(Button button, SettingsTheme theme)
    {
        Base(button);
        button.BackColor = theme.Accent;
        button.ForeColor = theme.AccentText;
        button.FlatAppearance.BorderColor = theme.Accent;
        button.FlatAppearance.MouseOverBackColor = ControlPaint.Light(theme.Accent, 0.15f);
        return button;
    }

    public static Button Secondary(Button button, SettingsTheme theme)
    {
        Base(button);
        button.BackColor = theme.Dark ? Color.FromArgb(58, 58, 58) : Color.FromArgb(251, 251, 251);
        button.ForeColor = theme.Text;
        button.FlatAppearance.BorderColor = theme.Dark ? Color.FromArgb(74, 74, 74) : Color.FromArgb(208, 208, 208);
        button.FlatAppearance.MouseOverBackColor = theme.Dark ? Color.FromArgb(68, 68, 68) : Color.FromArgb(240, 240, 240);
        return button;
    }

    private static void Base(Button button)
    {
        button.FlatStyle = FlatStyle.Flat;
        button.FlatAppearance.BorderSize = 1;
        button.AutoSize = true;
        button.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        button.Padding = new Padding(8, 2, 8, 2);
        button.Cursor = Cursors.Hand;
        button.UseVisualStyleBackColor = false;
    }
}

/// <summary>
/// Lista de escolha desenhada pelo app. O ComboBox do Windows em estilo plano ignora o tema escuro
/// na lista aberta e não se desenha em <see cref="Control.DrawToBitmap"/>; este abre um menu com
/// as mesmas cores da janela. Teclado: setas, Home e End trocam; Espaço, Enter, F4 e Alt+↓ abrem.
/// </summary>
internal sealed class ChoiceBox : Control
{
    private readonly SettingsTheme _theme;
    private readonly List<string> _items = [];
    private int _selected = -1;
    private bool _hover;

    public event EventHandler? SelectedIndexChanged;

    public ChoiceBox(SettingsTheme theme)
    {
        _theme = theme;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.Selectable | ControlStyles.ResizeRedraw | ControlStyles.StandardClick, true);
        TabStop = true;
        Cursor = Cursors.Hand;
        AccessibleRole = AccessibleRole.ComboBox;
        Height = 30;
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public IList<string> Items => _items;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int SelectedIndex
    {
        get => _selected;
        set
        {
            var clamped = _items.Count == 0 ? -1 : Math.Clamp(value, 0, _items.Count - 1);
            if (clamped == _selected) return;
            _selected = clamped;
            AccessibilityObject.Value = SelectedText;
            Invalidate();
            SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public string SelectedText => _selected >= 0 && _selected < _items.Count ? _items[_selected] : "";

    protected override AccessibleObject CreateAccessibilityInstance() => new ChoiceAccessible(this);

    private sealed class ChoiceAccessible(ChoiceBox owner) : ControlAccessibleObject(owner)
    {
        public override string? Value { get => owner.SelectedText; set { } }
    }

    protected override void OnEnabledChanged(EventArgs e) { Cursor = Enabled ? Cursors.Hand : Cursors.Default; Invalidate(); base.OnEnabledChanged(e); }
    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

    protected override bool IsInputKey(Keys keyData) =>
        (keyData & Keys.KeyCode) is Keys.Up or Keys.Down or Keys.Home or Keys.End || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        switch (e.KeyCode)
        {
            case Keys.Down when e.Alt:
            case Keys.F4:
            case Keys.Space:
            case Keys.Enter:
                Open();
                e.Handled = true;
                break;
            case Keys.Up: SelectedIndex = Math.Max(0, _selected - 1); e.Handled = true; break;
            case Keys.Down: SelectedIndex = _selected + 1; e.Handled = true; break;
            case Keys.Home: SelectedIndex = 0; e.Handled = true; break;
            case Keys.End: SelectedIndex = _items.Count - 1; e.Handled = true; break;
        }

        base.OnKeyDown(e);
    }

    protected override void OnClick(EventArgs e)
    {
        Focus();
        Open();
        base.OnClick(e);
    }

    private void Open()
    {
        if (!Enabled || _items.Count == 0) return;

        var menu = new ContextMenuStrip
        {
            Renderer = new ToolStripProfessionalRenderer(new MenuColors(_theme)),
            ShowImageMargin = false,
            ShowCheckMargin = true,
            RightToLeft = RightToLeft,
            Font = Font,
            MinimumSize = new Size(Width, 0),
            BackColor = _theme.Surface,
            ForeColor = _theme.Text,
        };
        for (var i = 0; i < _items.Count; i++)
        {
            var index = i;
            var item = new ToolStripMenuItem(_items[i]) { Checked = i == _selected, ForeColor = _theme.Text, Padding = new Padding(0, 3, 0, 3) };
            item.Click += (_, _) => SelectedIndex = index;
            menu.Items.Add(item);
        }

        menu.Closed += (_, _) => BeginInvoke(menu.Dispose);
        var rtl = RightToLeft == RightToLeft.Yes;
        menu.Show(this, new Point(rtl ? Width : 0, Height), rtl ? ToolStripDropDownDirection.BelowLeft : ToolStripDropDownDirection.BelowRight);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? _theme.Surface);

        var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using (var path = Shapes.Rounded(r, Shapes.Scale(this, 5)))
        {
            var fill = _hover && Enabled ? ControlPaint.Light(_theme.Input, 0.08f) : _theme.Input;
            using (var brush = new SolidBrush(fill)) g.FillPath(brush, path);
            using var pen = new Pen(Focused ? _theme.Accent : _theme.Border, Focused ? 1.5f : 1f);
            g.DrawPath(pen, path);
        }

        var rtl = RightToLeft == RightToLeft.Yes;
        var chevronW = Shapes.Scale(this, 26);
        var pad = Shapes.Scale(this, 10);
        var textRect = rtl
            ? new Rectangle(chevronW, 0, Width - chevronW - pad, Height)
            : new Rectangle(pad, 0, Width - chevronW - pad, Height);
        var chevronRect = rtl ? new Rectangle(0, 0, chevronW, Height) : new Rectangle(Width - chevronW, 0, chevronW, Height);

        var color = Enabled ? _theme.Text : _theme.Muted;
        var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
        if (rtl) flags |= TextFormatFlags.Right | TextFormatFlags.RightToLeft;
        TextRenderer.DrawText(g, SelectedText, Font, textRect, color, flags);

        using var glyph = SettingsTheme.IconFont(Font.Size * 0.8f);
        TextRenderer.DrawText(g, "", glyph, chevronRect, _theme.Muted,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
    }

    /// <summary>Cores do menu aberto, tiradas do tema da janela.</summary>
    private sealed class MenuColors(SettingsTheme theme) : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground => theme.Surface;
        public override Color MenuBorder => theme.Border;
        public override Color MenuItemBorder => theme.Selected;
        public override Color MenuItemSelected => theme.Selected;
        public override Color MenuItemSelectedGradientBegin => theme.Selected;
        public override Color MenuItemSelectedGradientEnd => theme.Selected;
        public override Color CheckBackground => theme.Surface;
        public override Color CheckSelectedBackground => theme.Selected;
        public override Color CheckPressedBackground => theme.Selected;
        public override Color ImageMarginGradientBegin => theme.Surface;
        public override Color ImageMarginGradientMiddle => theme.Surface;
        public override Color ImageMarginGradientEnd => theme.Surface;
    }
}

/// <summary>A marca da barra lateral: o G medidor e o nome, lado a lado.</summary>
internal sealed class BrandMark : Control
{
    private readonly SettingsTheme _theme;

    public BrandMark(SettingsTheme theme)
    {
        _theme = theme;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Text = "Gaugely";
        AccessibleRole = AccessibleRole.StaticText;
    }

    /// <summary>Recolhida, a marca mostra só o G medidor, centralizado.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Collapsed
    {
        get => _collapsed;
        set
        {
            if (_collapsed == value) return;
            _collapsed = value;
            Invalidate();
        }
    }

    private bool _collapsed;

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(_theme.Sidebar);

        var rtl = RightToLeft == RightToLeft.Yes;
        var size = Shapes.Scale(this, 28);
        var pad = Shapes.Scale(this, 14);
        var x = _collapsed ? (Width - size) / 2 : rtl ? Width - pad - size : pad;
        GaugelyMark.Draw(g, new RectangleF(x, (Height - size) / 2f, size, size), GaugelyMark.Blue);
        if (_collapsed) return;

        var gap = Shapes.Scale(this, 10);
        var textRect = rtl
            ? new Rectangle(0, 0, x - gap, Height)
            : new Rectangle(x + size + gap, 0, Width - x - size - gap, Height);
        var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
        if (rtl) flags |= TextFormatFlags.Right;
        TextRenderer.DrawText(g, Text, Font, textRect, _theme.Text, flags);
    }
}


/// <summary>
/// Fork: o "?" de ajuda. Um círculo pequeno que recebe foco pelo teclado; o texto aparece no
/// ToolTip da janela ao passar o mouse ou ao focar. O nome acessível é o próprio texto de ajuda.
/// </summary>
internal sealed class HelpGlyph : Control
{
    private readonly SettingsTheme _theme;
    private bool _hover;

    public HelpGlyph(SettingsTheme theme, string text)
    {
        _theme = theme;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.Selectable | ControlStyles.ResizeRedraw, true);
        TabStop = true;
        Cursor = Cursors.Help;
        AccessibleRole = AccessibleRole.HelpBalloon;
        AccessibleName = text;
        AccessibleDescription = text;
        Size = new Size(18, 18);
        Margin = new Padding(6, 1, 0, 0);
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? _theme.Surface);

        var active = _hover || (Focused && ShowFocusCues);
        var color = active ? _theme.Accent : _theme.Muted;
        var d = Math.Min(Width, Height) - 2;
        var circle = new RectangleF((Width - d) / 2f, (Height - d) / 2f, d, d);
        using (var pen = new Pen(color, active ? 1.6f : 1.2f)) g.DrawEllipse(pen, circle);

        using var font = SettingsTheme.UiFont(8f, FontStyle.Bold);
        TextRenderer.DrawText(g, "?", font, Rectangle.Round(circle), color,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
    }
}

/// <summary>Botão só com um glifo (o recolher da barra lateral), com teclado e foco.</summary>
internal sealed class IconButton : Control
{
    private readonly SettingsTheme _theme;
    private string _glyph;
    private bool _hover;

    public IconButton(SettingsTheme theme, string glyph, string accessibleName)
    {
        _theme = theme;
        _glyph = glyph;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.Selectable | ControlStyles.ResizeRedraw | ControlStyles.StandardClick, true);
        TabStop = true;
        Cursor = Cursors.Hand;
        AccessibleRole = AccessibleRole.PushButton;
        AccessibleName = accessibleName;
        Size = new Size(36, 32);
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Glyph
    {
        get => _glyph;
        set { _glyph = value; Invalidate(); }
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode is Keys.Enter or Keys.Space)
        {
            OnClick(EventArgs.Empty);
            e.Handled = true;
        }

        base.OnKeyDown(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? _theme.Window);

        var box = new RectangleF(1, 1, Width - 3, Height - 3);
        if (_hover)
        {
            using var fill = new SolidBrush(_theme.Selected);
            using var path = Shapes.Rounded(box, Shapes.Scale(this, 6));
            g.FillPath(fill, path);
        }

        using (var font = SettingsTheme.IconFont(11f))
            TextRenderer.DrawText(g, _glyph, font, ClientRectangle, _theme.SubText,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

        if (Focused && ShowFocusCues)
        {
            using var pen = new Pen(_theme.Text) { DashStyle = DashStyle.Dot };
            g.DrawRectangle(pen, Rectangle.Round(RectangleF.Inflate(box, -1, -1)));
        }
    }
}

/// <summary>Como cada miniatura de um <see cref="TilePicker"/> é desenhada.</summary>
internal enum TileArt { ThemeAuto, ThemeLight, ThemeDark, ModeFloating, ModeNotch }

/// <summary>
/// Fork: escolha por miniaturas clicáveis, no lugar de uma lista. Tem a mesma interface do
/// <see cref="ChoiceBox"/> (Items, SelectedIndex, SelectedIndexChanged) e o mesmo teclado: setas
/// esquerda e direita, Home e End trocam a escolha.
/// </summary>
internal sealed class TilePicker : Control
{
    private readonly SettingsTheme _theme;
    private readonly List<(string Label, TileArt Art)> _tiles = [];
    private int _selected = -1;
    private int _hover = -1;
    private int _tileWidth;
    private List<TileOption>? _options;

    public event EventHandler? SelectedIndexChanged;

    /// <summary>Dica da janela: o nome completo da miniatura sob o mouse (o texto pode estar cortado).</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public ToolTip? Tips { get; set; }

    public TilePicker(SettingsTheme theme)
    {
        _theme = theme;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.Selectable | ControlStyles.ResizeRedraw, true);
        TabStop = true;
        Cursor = Cursors.Hand;
        AccessibleRole = AccessibleRole.Grouping;
    }

    public void Add(string label, TileArt art)
    {
        _tiles.Add((label, art));
        _options = null;
        UpdateSize();
    }

    private void UpdateSize()
    {
        Size = new Size(TileWidth * _tiles.Count + Gap * (_tiles.Count - 1) + 2, TileHeight + 2);
        Invalidate();
    }

    /// <summary>
    /// Largura de cada miniatura para caber em <paramref name="available"/>: a preferida quando
    /// cabe; senão diminui até o mínimo (abaixo disso a linha é que deve ceder).
    /// </summary>
    internal static int TileWidthFor(int available, int gap, int count, int minimum, int preferred)
    {
        if (count <= 0) return preferred;
        return Math.Clamp((available - 2 - gap * (count - 1)) / count, minimum, preferred);
    }

    /// <summary>Ajusta a largura das miniaturas ao espaço que a linha oferece.</summary>
    public void FitTo(int available)
    {
        var width = TileWidthFor(available, Gap, _tiles.Count, Shapes.Scale(this, 52), Shapes.Scale(this, 92));
        if (width == _tileWidth) return;
        _tileWidth = width;
        UpdateSize();
    }

    private int TileWidth => _tileWidth > 0 ? _tileWidth : Shapes.Scale(this, 92);
    private int TileHeight => Shapes.Scale(this, 74);
    private int Gap => Shapes.Scale(this, 8);

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int SelectedIndex
    {
        get => _selected;
        set
        {
            var clamped = _tiles.Count == 0 ? -1 : Math.Clamp(value, 0, _tiles.Count - 1);
            if (clamped == _selected) return;
            var old = _selected;
            _selected = clamped;
            Invalidate();
            if (IsHandleCreated)
            {
                // Leitor de tela: a opção antiga perde o estado marcado, a nova o ganha. O índice vai
                // em base 0: Control.AccessibilityNotifyClients já soma 1 ao chamar NotifyWinEvent
                // (o filho 0 do MSAA é o próprio controle, por isso -1 aponta para o grupo).
                if (old >= 0) AccessibilityNotifyClients(AccessibleEvents.StateChange, old);
                AccessibilityNotifyClients(AccessibleEvents.StateChange, clamped);
                AccessibilityNotifyClients(AccessibleEvents.Selection, clamped);
                AccessibilityNotifyClients(AccessibleEvents.ValueChange, -1);
            }

            ShowFocusedTip();
            SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public string SelectedText => _selected >= 0 && _selected < _tiles.Count ? _tiles[_selected].Label : "";

    protected override AccessibleObject CreateAccessibilityInstance() => new TileAccessible(this);

    private TileOption Option(int index)
    {
        _options ??= [.. Enumerable.Range(0, _tiles.Count).Select(i => new TileOption(this, i))];
        return _options[index];
    }

    /// <summary>O grupo: cada miniatura é um filho acessível (botão de opção) com nome e estado marcado.</summary>
    private sealed class TileAccessible(TilePicker owner) : ControlAccessibleObject(owner)
    {
        public override string? Value { get => owner.SelectedText; set { } }
        public override int GetChildCount() => owner._tiles.Count;
        public override AccessibleObject? GetChild(int index) => index >= 0 && index < owner._tiles.Count ? owner.Option(index) : null;
    }

    private sealed class TileOption(TilePicker owner, int index) : AccessibleObject
    {
        public override string? Name { get => owner._tiles[index].Label; set { } }
        public override AccessibleRole Role => AccessibleRole.RadioButton;
        public override AccessibleObject? Parent => owner.AccessibilityObject;
        public override Rectangle Bounds => owner.RectangleToScreen(owner.TileRect(index));
        public override string? DefaultAction => "Select";
        public override void DoDefaultAction() => owner.SelectedIndex = index;
        public override void Select(AccessibleSelection flags) { owner.Focus(); owner.SelectedIndex = index; }

        public override AccessibleStates State
        {
            get
            {
                var state = AccessibleStates.Selectable | AccessibleStates.Focusable;
                if (!owner.Enabled) state |= AccessibleStates.Unavailable;
                if (owner._selected == index) state |= AccessibleStates.Checked | AccessibleStates.Selected;
                if (owner.Focused && owner._selected == index) state |= AccessibleStates.Focused;
                return state;
            }
        }
    }

    /// <summary>Retângulo da miniatura <paramref name="index"/>, já espelhado quando o idioma é da direita para a esquerda.</summary>
    private Rectangle TileRect(int index)
    {
        var slot = RightToLeft == RightToLeft.Yes ? _tiles.Count - 1 - index : index;
        return new Rectangle(1 + slot * (TileWidth + Gap), 1, TileWidth, TileHeight);
    }

    private int HitTest(Point p)
    {
        for (var i = 0; i < _tiles.Count; i++)
            if (TileRect(i).Contains(p)) return i;
        return -1;
    }

    protected override void OnEnabledChanged(EventArgs e) { Cursor = Enabled ? Cursors.Hand : Cursors.Default; Invalidate(); base.OnEnabledChanged(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = -1; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); ShowFocusedTip(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); Tips?.Hide(this); base.OnLostFocus(e); }

    /// <summary>
    /// Pelo teclado não há passagem do mouse: quando o nome da opção focada está cortado
    /// (reticências), a dica com o nome inteiro aparece logo abaixo da miniatura.
    /// </summary>
    private void ShowFocusedTip()
    {
        if (Tips is null || !Focused || _selected < 0 || _selected >= _tiles.Count) return;
        var rect = TileRect(_selected);
        var label = _tiles[_selected].Label;
        if (TextRenderer.MeasureText(label, Font).Width <= rect.Width - 4) { Tips.Hide(this); return; }
        Tips.Show(label, this, rect.X, rect.Bottom + Shapes.Scale(this, 2), 3000);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        var hit = HitTest(e.Location);
        if (hit != _hover)
        {
            _hover = hit;
            Invalidate();
            Tips?.SetToolTip(this, hit >= 0 ? _tiles[hit].Label : "");
        }
        base.OnMouseMove(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        Focus();
        if (Enabled && HitTest(e.Location) is var hit and >= 0) SelectedIndex = hit;
        base.OnMouseDown(e);
    }

    protected override bool IsInputKey(Keys keyData) =>
        (keyData & Keys.KeyCode) is Keys.Left or Keys.Right or Keys.Home or Keys.End || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        // Na leitura da direita para a esquerda a primeira miniatura fica à direita: a seta inverte.
        var step = RightToLeft == RightToLeft.Yes ? -1 : 1;
        switch (e.KeyCode)
        {
            case Keys.Right: SelectedIndex = _selected + step; e.Handled = true; break;
            case Keys.Left: SelectedIndex = _selected - step; e.Handled = true; break;
            case Keys.Home: SelectedIndex = 0; e.Handled = true; break;
            case Keys.End: SelectedIndex = _tiles.Count - 1; e.Handled = true; break;
        }

        base.OnKeyDown(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? _theme.Surface);

        var labelH = Shapes.Scale(this, 20);
        for (var i = 0; i < _tiles.Count; i++)
        {
            var rect = TileRect(i);
            var selected = i == _selected;
            var art = new Rectangle(rect.X + 4, rect.Y + 4, rect.Width - 8, rect.Height - labelH - 6);

            using (var path = Shapes.Rounded(rect, Shapes.Scale(this, 7)))
            {
                using (var fill = new SolidBrush(i == _hover && Enabled ? _theme.Selected : _theme.Input)) g.FillPath(fill, path);
                using var pen = new Pen(selected ? _theme.Accent : _theme.Border, selected ? 2f : 1f);
                g.DrawPath(pen, path);
            }

            Draw(g, art, _tiles[i].Art);

            var flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                        TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
            if (RightToLeft == RightToLeft.Yes) flags |= TextFormatFlags.RightToLeft;
            TextRenderer.DrawText(g, _tiles[i].Label, Font, new Rectangle(rect.X + 2, rect.Bottom - labelH - 2, rect.Width - 4, labelH),
                Enabled ? (selected ? _theme.Text : _theme.SubText) : _theme.Muted, flags);

            if (selected && Focused && ShowFocusCues)
            {
                using var focus = new Pen(_theme.Text) { DashStyle = DashStyle.Dot };
                g.DrawRectangle(focus, Rectangle.Inflate(rect, -3, -3));
            }
        }
    }

    /// <summary>Miniaturas esquemáticas: uma janela clara, uma escura, as duas divididas; a faixa no Notch e solta.</summary>
    private void Draw(Graphics g, Rectangle r, TileArt art)
    {
        var radius = Shapes.Scale(this, 4);
        var light = (Back: Color.FromArgb(243, 243, 243), Bar: Color.FromArgb(205, 205, 205), Accent: Color.FromArgb(0, 95, 184));
        var dark = (Back: Color.FromArgb(36, 36, 38), Bar: Color.FromArgb(78, 78, 82), Accent: Color.FromArgb(76, 194, 255));

        void Window(Rectangle area, (Color Back, Color Bar, Color Accent) c)
        {
            using var back = new SolidBrush(c.Back);
            using var bar = new SolidBrush(c.Bar);
            using var accent = new SolidBrush(c.Accent);
            var line = Math.Max(2, area.Height / 8);
            g.FillRectangle(back, area);
            g.FillRectangle(bar, area.X + 4, area.Y + 4, area.Width / 2, line);
            g.FillRectangle(bar, area.X + 4, area.Y + 4 + line * 2, area.Width * 2 / 3, line);
            g.FillRectangle(accent, area.X + 4, area.Y + 4 + line * 4, area.Width / 3, line);
        }

        var state = g.Save();
        using (var clip = Shapes.Rounded(r, radius))
        {
            g.SetClip(clip, CombineMode.Replace);
            switch (art)
            {
                case TileArt.ThemeLight:
                    Window(r, light);
                    break;
                case TileArt.ThemeDark:
                    Window(r, dark);
                    break;
                case TileArt.ThemeAuto:
                    Window(r, light);
                    g.SetClip(new Rectangle(r.X + r.Width / 2, r.Y, r.Width - r.Width / 2, r.Height), CombineMode.Intersect);
                    Window(r, dark);
                    break;
                default:
                    // Tela em miniatura, com a faixa colada na borda (Notch) ou solta num canto.
                    using (var screen = new SolidBrush(_theme.Dark ? Color.FromArgb(52, 56, 64) : Color.FromArgb(214, 222, 235)))
                        g.FillRectangle(screen, r);
                    var strip = art == TileArt.ModeNotch
                        ? new Rectangle(r.Right - Math.Max(6, r.Width / 7), r.Y, Math.Max(6, r.Width / 7), r.Height)
                        : new Rectangle(r.X + 6, r.Y + 6, Math.Max(8, r.Width / 7), r.Height / 2);
                    using (var body = new SolidBrush(Color.FromArgb(24, 25, 28)))
                    using (var edge = new Pen(_theme.Accent, 1.5f))
                    {
                        if (art == TileArt.ModeNotch)
                        {
                            g.FillRectangle(body, strip);
                            g.DrawRectangle(edge, strip.X, strip.Y, strip.Width - 1, strip.Height - 1);
                        }
                        else
                        {
                            using var path = Shapes.Rounded(strip, strip.Width / 2f);
                            g.FillPath(body, path);
                            g.DrawPath(edge, path);
                        }
                    }

                    break;
            }
        }

        g.Restore(state);
    }
}

/// <summary>
/// Fork: linha clicável de largura inteira, "Configurações avançadas ›". O chevron aponta para o
/// lado de leitura do idioma (espelhado na direita para a esquerda).
/// </summary>
internal sealed class LinkRow : Control
{
    private readonly SettingsTheme _theme;
    private bool _hover;

    public LinkRow(SettingsTheme theme, string text)
    {
        _theme = theme;
        Text = text;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.Selectable | ControlStyles.ResizeRedraw | ControlStyles.StandardClick, true);
        TabStop = true;
        Cursor = Cursors.Hand;
        AccessibleRole = AccessibleRole.Link;
        AccessibleName = text;
        Height = 44;
        Margin = Padding.Empty;
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

    protected override void OnClick(EventArgs e)
    {
        Focus();
        base.OnClick(e);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode is Keys.Enter or Keys.Space)
        {
            OnClick(EventArgs.Empty);
            e.Handled = true;
        }

        base.OnKeyDown(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? _theme.Surface);

        var box = new RectangleF(0, 1, Width - 1, Height - 2);
        if (_hover)
        {
            using var fill = new SolidBrush(_theme.Selected);
            using var path = Shapes.Rounded(box, Shapes.Scale(this, 6));
            g.FillPath(fill, path);
        }

        var rtl = RightToLeft == RightToLeft.Yes;
        var pad = Shapes.Scale(this, 10);
        var chevronW = Shapes.Scale(this, 28);
        var textRect = rtl
            ? new Rectangle(chevronW + pad, 0, Width - chevronW - pad * 2, Height)
            : new Rectangle(pad, 0, Width - chevronW - pad * 2, Height);
        var chevronRect = rtl ? new Rectangle(pad, 0, chevronW, Height) : new Rectangle(Width - chevronW - pad, 0, chevronW, Height);

        var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
        if (rtl) flags |= TextFormatFlags.Right | TextFormatFlags.RightToLeft;
        TextRenderer.DrawText(g, Text, Font, textRect, _theme.Text, flags);

        using (var glyph = SettingsTheme.IconFont(Font.Size * 0.85f))
            TextRenderer.DrawText(g, rtl ? "" : "", glyph, chevronRect, _theme.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

        if (Focused && ShowFocusCues)
        {
            using var pen = new Pen(_theme.Text) { DashStyle = DashStyle.Dot };
            g.DrawRectangle(pen, Rectangle.Round(RectangleF.Inflate(box, -1, -1)));
        }
    }
}
