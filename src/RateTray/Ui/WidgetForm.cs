using System.Drawing.Drawing2D;
using RateTray.Configuration;
using RateTray.Model;

namespace RateTray.Ui;

/// <summary>Um serviço como a faixa o desenha: as janelas dele e o erro do último poll, se houve.</summary>
public sealed record WidgetGroup(string Group, IReadOnlyList<LimitReading> Rows, string? Error);

/// <summary>
/// Fork: dados do hover na faixa — o grupo sob o mouse (ou null ao sair) e o retângulo do anel
/// em coordenadas de TELA, para o cartão ser posicionado ao lado correto da faixa.
/// </summary>
public sealed class WidgetHoverEventArgs : EventArgs
{
    /// <summary>Grupo sob o mouse, ou null quando saiu do anel / da faixa.</summary>
    public string? Group { get; init; }

    /// <summary>Retângulo do anel em coordenadas de tela. Só válido quando <see cref="Group"/> ≠ null.</summary>
    public Rectangle AnchorScreenRect { get; init; }
}

/// <summary>
/// Fork: faixa flutuante, no estilo do CodexBar do macOS — um anel por serviço, com o
/// ícone no centro e, embaixo, o percentual do limite que trava primeiro. O anel é o número em
/// forma de relance: dá para ler a situação dos cinco serviços sem focar em nenhum dígito. O
/// detalhe (5 h, semana, saldo, reset) fica na dica do mouse e no cartão que abre no clique.
///
/// Serviço que só informa valor (OpenRouter sem teto na chave) não tem percentual: o anel fica só
/// com o trilho e o texto mostra o saldo, em vez de um 0 % que enganaria.
///
/// Desenhada à mão, como o resto da interface. Fora do Alt+Tab e sem roubar o foco
/// (WS_EX_TOOLWINDOW + WS_EX_NOACTIVATE). A janela é recortada no próprio contorno arredondado
/// (Region): sem isso o Windows pinta os cantos do retângulo e a faixa aparece com quinas brancas.
///
/// Posição: canto de um monitor, guardado por nome no settings.json. Arrastar reposiciona e grava
/// o canto mais próximo, sobre a área útil (que já desconta a barra de tarefas).
///
/// Fork: modo Notch — a faixa encaixa rente a uma borda da tela, com quinas
/// côncavas onde encontra a borda, parecendo escavada no monitor.
/// </summary>
public sealed class WidgetForm : Form
{
    private const int BaseWidth = 66;
    private const int RowHeight = 74;           // anel + texto
    private const int RingSize = 42;
    private const int RingStroke = 4;
    private const int BadgeSize = 22;           // logo sem placa ocupa melhor o miolo do anel
    private const int PadTop = 6;
    private const int Corner = 14;
    private const int EdgeMargin = 12;
    private const int HandleThickness = 5;      // espessura da alça de arrasto

    private readonly AppConfig _config;
    private readonly Palette _palette;

    private IReadOnlyList<WidgetGroup> _groups = [];
    private string? _dictationStatus;

    public void SetDictationStatus(string? status)
    {
        _dictationStatus = status;
        if (status is not null && CompactoAtivo && _compacto.AbrirJa()) AplicarGeometria(transicao: false);
        Invalidate();
    }
    // Fork: Item 8 - cache do grupo para evitar recálculo (LINQ) no paint
    private IReadOnlyList<(WidgetGroup Group, LimitReading? Summary, LimitReading? Binding)> _cachedGroups = [];
    private int _dpi = 96;
    private Font _valueFont = null!;
    private Point _dragScreenOrigin;
    private Point _dragFormOrigin;
    private bool _dragging;
    private bool _arrastou;   // passou do limiar de arrasto do sistema desde o MouseDown
    private int _hovered = -1;

    // Fork: overlay de preview durante o arrasto (bordas candidatas)
    private DragOverlayForm? _dragOverlay;

    // Fork: no modo Notch, a faixa pode reservar a borda como AppBar (ReservarEspaco).
    private readonly AppBar _appBar = new();

    // Fork: modo compacto. A janela é uma só; abrir e fechar trocam só o retângulo e o recorte entre a
    // pílula e a faixa aberta — a reserva da borda (AppBar) nunca é tocada por essa troca.
    private readonly CompactoMaquina _compacto = new();
    private readonly GestoPilula _gesto = new();
    private readonly System.Windows.Forms.Timer _compactoTimer = new() { Interval = 50 };
    private Rectangle _faixaAberta;
    private Rectangle _pilula;
    private bool _trocandoCompacto;

    // Fork: transição animada Recolhido↔Aberto. O recorte (Region) desliza entre o tamanho da pílula
    // e o da faixa; a janela em si só muda de tamanho uma vez (no início de abrir, no fim de fechar),
    // nunca a cada quadro — a reserva da borda não precisa saber da animação correndo.
    private readonly System.Windows.Forms.Timer _transicaoTimer = new() { Interval = 15 };
    private bool _formaAtualPilula = true;
    private bool _transicaoAtiva;
    private bool _transicaoFechando;
    private long _transicaoInicioMs;
    private Rectangle _transicaoDeLocal;
    private Rectangle _transicaoParaLocal;
    private int _transicaoRaioDe;
    private int _transicaoRaioPara;
    internal static readonly Color PilulaCor = Color.FromArgb(24, 24, 27);
    internal static readonly Color PilulaContorno = Color.FromArgb(78, 78, 84);
    internal static readonly Color PilulaContornoAbrindo = Color.FromArgb(150, 150, 158);
    private Bitmap? _pilulaLogo;   // o ícone do app no tamanho da pílula; refeito quando o tamanho muda

    public WidgetForm(AppConfig config, Palette palette)
    {
        _config = config;
        _palette = palette;

        Text = "Gaugely Widget";                  // título usado pela captura de tela
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        DoubleBuffered = true;
        BackColor = Background;                    // qualquer franja fora do recorte sai escura

        BuildFonts();

        MouseDown += OnMouseDown;
        MouseMove += OnMouseMove;
        MouseUp += OnMouseUp;
        // Fork: ao sair da faixa, esconde o cartão rico e apaga o realce.
        MouseLeave += (_, _) =>
        {
            if (_hovered < 0) return;
            _hovered = -1;
            Invalidate();
            HoverChanged?.Invoke(this, new WidgetHoverEventArgs { Group = null });
        };
        _compactoTimer.Tick += (_, _) => TickCompacto();
        _transicaoTimer.Tick += (_, _) => TickTransicao();
        // Fork: fim do resfriamento da reserva com pedido adiado — uma reconciliação com o shell.
        _appBar.Reconciliar += () =>
        {
            if (!IsHandleCreated || IsDisposed) return;
            _appBar.Invalidate();
            RefazerReserva();
        };
    }

    /// <summary>Clique simples na faixa — o app abre o cartão completo.</summary>
    public event EventHandler? Clicked;

    /// <summary>Fork: o anel sob o mouse mudou — o app decide se mostra ou esconde o cartão rico.</summary>
    public event EventHandler<WidgetHoverEventArgs>? HoverChanged;

    /// <summary>Fork: o app diz se há algo que prende a faixa aberta (cartão do hover, painel de detalhes).</summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Func<bool>? ManterAberta { get; set; }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var p = base.CreateParams;
            p.ExStyle |= 0x00000080;               // WS_EX_TOOLWINDOW: fora do Alt+Tab
            p.ExStyle |= 0x08000000;               // WS_EX_NOACTIVATE: não rouba o foco
            return p;
        }
    }

    private bool Dark => TrayIconRenderer.UsesDarkTaskbar(_config.Theme);

    private Color Background => Dark ? Color.FromArgb(26, 28, 33) : Color.FromArgb(248, 249, 251);
    private Color Foreground => Dark ? Color.FromArgb(236, 238, 242) : Color.FromArgb(26, 28, 32);
    private Color Muted => Dark ? Color.FromArgb(150, 156, 168) : Color.FromArgb(107, 114, 128);
    private Color BorderColor => Dark ? Color.FromArgb(54, 58, 67) : Color.FromArgb(214, 219, 228);

    private int Px(double value) => (int)Math.Round(value * _config.Widget.Scale * (_dpi / 96.0));
    private int PxPilula(double value) => CompactoMath.PxPilula(value, _config.Widget.Scale, _dpi);

    private bool IsNotch => _config.Widget.Modo == ModoApresentacao.Notch;

    private bool CompactoAtivo => IsNotch && _config.Widget.Compacto;

    /// <summary>Fork: o modo compacto está valendo (Notch + opção ligada) — o app usa para o cartão do hover.</summary>
    public bool Compacto => CompactoAtivo;

    /// <summary>A janela está hoje na forma de pílula preta.</summary>
    private bool EmPilula => CompactoAtivo && _compacto.EmPilula;

    /// <summary>Troca os serviços exibidos e recalcula a altura.</summary>
    public void Apply(IReadOnlyList<WidgetGroup> groups)
    {
        _groups = groups;
        // Fork: Item 8 - cache LINQ para desenho
        _cachedGroups = groups.Select(g => (g, ServiceGroup.Summary(g.Group, g.Rows), ServiceGroup.Binding(g.Rows))).ToList();
        Relayout();
        Invalidate();
    }

    public event EventHandler? LayoutChanged; // Fork: evento para salvar a escala no app

    private string _layoutSignature = "";

    // Fork: o primeiro handle nasce de dentro do Relayout (Handle no Reserve); OnHandleCreated não refaz.
    private bool _emRelayout;

    /// <summary>Recoloca a faixa no canto guardado, ajusta a altura e refaz o recorte arredondado.</summary>
    public void Relayout()
    {
        var antes = _emRelayout;
        _emRelayout = true;
        try { RelayoutCore(); }
        finally { _emRelayout = antes; }
    }

    private void RelayoutCore()
    {
        var screen = ScreenOfChoice();
        var area = screen.WorkingArea;

        var dpi = Native.DpiForPoint(new Point(area.Left + area.Width / 2, area.Top + area.Height / 2));

        // Fork: fração gravada antes de o canto ser a fração exata (0.9.1 e anteriores) — uma vez só,
        // no monitor de agora, a que estava a até a tolerância de um canto vira 0 ou 1. Repetir a
        // cada início traria de volta a decisão que depende do monitor. Espera os grupos (MigrarAgora).
        if (MigrarAgora(IsNotch, _config.Widget.FracaoExata, _groups.Count))
        {
            _config.Widget.FracaoBorda = FracaoMigrada(_config.Widget.FracaoBorda, _config.Widget.Borda, _config.Widget.Scale, _groups.Count, area, dpi);
            _config.Widget.FracaoExata = true;
            LayoutChanged?.Invoke(this, EventArgs.Empty);   // o app grava; a prévia do --render-widget não
        }

        // Fork: Item 7 - pula relayout se a assinatura (orientação, escala, canto, monitor, dpi e número de grupos) não mudou
        // Área útil e tema também entram: resolução, barra de tarefas ou tema claro/escuro mudam
        // posição e cor sem mexer em nenhuma configuração da faixa.
        var sig = $"{_config.Widget.OrientacaoEfetiva}|{_config.Widget.Scale}|{_config.Widget.Corner}|{_config.Widget.Monitor}|{dpi}|{_groups.Count}|{area}|{Dark}|{_config.Widget.Modo}|{_config.Widget.Borda}|{_config.Widget.FracaoBorda:F4}|{_config.Widget.MostrarAlca}|{_config.Widget.Dial}|{_config.Widget.ReservarEspaco}|{_config.Widget.ReservaModo}|{_config.Widget.Compacto}";
        if (sig == _layoutSignature) return;
        _layoutSignature = sig;

        // Fork: registro que não vale mais (opção desligada, outro modo, outra borda ou monitor) sai
        // antes do layout, e a área útil é relida do Windows na hora (o cache de Screen ainda tem a
        // reserva). Nada sintetizado: outra AppBar na mesma borda continua descontada. A assinatura
        // fica com a área do cache: quando ele atualizar, um relayout a mais dá o mesmo resultado.
        // Com a opção ligada a faixa fica registrada no canto e no meio da borda; só no modo SoNoCanto a
        // posição muda a espessura pedida (AppBarMath.EspessuraReserva: a da faixa no canto, zero no
        // meio; no modo Sempre é a da faixa em qualquer posição), e o shell
        // continua avisando a tela cheia. A posição ao longo da borda não depende da própria reserva,
        // então a decisão canto/meio não muda por pô-la ou tirá-la.
        var opcaoReserva = IsNotch && _config.Widget.ReservarEspaco;
        switch (AppBarMath.AcaoAoRelayout(_appBar.Registered, _appBar.Atual, opcaoReserva, _config.Widget.Borda, screen.Bounds))
        {
            case AcaoRegistro.Refazer:
                _appBar.Remove(manterTelaCheia: true);   // o Reserve logo abaixo registra de novo e reaplica o fundo
                area = AppBarMath.AreaAposRemover(AppBar.AreaUtilAgora(screen.Bounds), area, screen.Bounds);
                break;
            case AcaoRegistro.Desligar:
                _appBar.Remove();
                area = AppBarMath.AreaAposRemover(AppBar.AreaUtilAgora(screen.Bounds), area, screen.Bounds);
                break;
        }

        _dpi = dpi;
        BuildFonts();
        BackColor = Background;

        if (IsNotch)
        {
            var layout = CalculateNotchLayout(_config.Widget.Borda, _config.Widget.Scale, _config.Widget.FracaoBorda, _groups.Count, area, _dpi);

            // Fork: com a opção, a borda vira AppBar e a faixa fica dentro do espaço reservado — não na
            // área útil, que já o desconta. Fora do canto, no modo SoNoCanto, a reserva tem espessura zero e não entra no
            // layout: a faixa vai para a área útil relida do Windows (o cache ainda pode descontar a
            // reserva antiga), cujo limite já exclui a barra de tarefas na mesma borda.
            var noCanto = AppBarMath.NoCanto(_config.Widget.FracaoBorda);
            // Compacto: a reserva é a da pílula, não a da faixa aberta (que flutua por cima).
            var espessuraFaixa = CompactoMath.EspessuraReservada(CompactoAtivo, AppBarMath.Thickness(layout.WidgetBounds, _config.Widget.Borda), PxPilula(CompactoMath.EspessuraPilula));
            var espessura = AppBarMath.EspessuraReserva(_config.Widget.ReservaModo, noCanto, espessuraFaixa);
            if (opcaoReserva && _appBar.Reserve(Handle, _config.Widget.Borda, screen.Bounds, espessura) is { } reservado)
            {
                var fresca = AppBarMath.Degenerada(reservado) ? AppBar.AreaUtilAgora(screen.Bounds) : null;
                var areaFaixa = AppBarMath.AreaDaFaixa(area, fresca, screen.Bounds, _config.Widget.Borda, reservado);
                layout = CalculateNotchLayout(_config.Widget.Borda, _config.Widget.Scale, _config.Widget.FracaoBorda, _groups.Count, areaFaixa, _dpi);
            }
            else
            {
                _appBar.Remove();   // opção desligada ou shell recusou o registro: sem tela cheia, topmost
            }

            _faixaAberta = layout.WidgetBounds;
            _pilula = CompactoMath.Pilula(_faixaAberta, _config.Widget.Borda, PxPilula(CompactoMath.EspessuraPilula), PxPilula(CompactoMath.ComprimentoPilula));
            SincronizarCompacto();
            AplicarGeometria();
        }
        else
        {
            SincronizarCompacto();   // Flutuante: sem compacto; a volta ao Notch começa na pílula
            var layout = CalculateLayout(_config.Widget.OrientacaoEfetiva, _config.Widget.Scale, _config.Widget.Corner, _groups.Count, area, _dpi);
            Bounds = layout.WidgetBounds;

            using var contorno = Rounded(new Rectangle(0, 0, layout.WidgetBounds.Width, layout.WidgetBounds.Height), Px(Corner));
            var antigo = Region;
            Region = new Region(contorno);
            antigo?.Dispose();
        }
    }

    /// <summary>Fork: o compacto só vive no Notch com a opção ligada; fora dele, máquina recolhida e timer parado.</summary>
    private void SincronizarCompacto()
    {
        if (_compacto.Sincronizar(CompactoAtivo)) return;
        _compactoTimer.Stop();
        PararTransicaoForma();
        _formaAtualPilula = true;
        if (!CompactoAtivo) _gesto.Cancelar();
    }

    /// <summary>
    /// Fork: põe a janela na forma de agora — pílula ou faixa aberta. Não passa pela AppBar: a reserva
    /// já foi decidida no relayout, e o shell não precisa saber de cada abrir e fechar.
    ///
    /// Quando a forma muda (<paramref name="transicao"/> == true) e o Windows não tem "reduzir
    /// movimento" ligado, a troca desliza (<see cref="IniciarTransicaoForma"/>); senão troca na hora,
    /// como sempre.
    /// </summary>
    private void AplicarGeometria(bool transicao = false)
    {
        var pilula = EmPilula;
        var trocouForma = pilula != _formaAtualPilula;
        _formaAtualPilula = pilula;

        if (transicao && trocouForma && SystemInformation.UIEffectsEnabled)
            IniciarTransicaoForma(pilula);
        else
        {
            PararTransicaoForma();
            AplicarFormaExata(pilula, suprimirAviso: transicao);
        }

        if (pilula && _hovered >= 0)
        {
            _hovered = -1;
            HoverChanged?.Invoke(this, new WidgetHoverEventArgs { Group = null });
        }
        Invalidate();
    }

    /// <summary>Troca a janela para a forma exata (pílula ou faixa aberta), sem passos intermediários.</summary>
    private void AplicarFormaExata(bool pilula, bool suprimirAviso)
    {
        var alvo = pilula ? _pilula : _faixaAberta;
        var raio = Math.Max(1, Math.Min(alvo.Width, alvo.Height) / 2);
        _trocandoCompacto = suprimirAviso;
        try
        {
            using var contorno = pilula
                ? Rounded(CompactoMath.ContornoLocal(alvo.Size, _config.Widget.Borda, raio), raio)
                : NotchShape(new Rectangle(0, 0, alvo.Width, alvo.Height), Px(Corner), _config.Widget.Borda);
            if (Bounds != alvo) Bounds = alvo;
            var antigo = Region;
            Region = new Region(contorno);
            antigo?.Dispose();
        }
        finally { _trocandoCompacto = false; }
    }

    /// <summary>
    /// Começa a transição deslizante entre a pílula e a faixa aberta. Ao abrir, a janela já vai de uma
    /// vez para o tamanho da faixa (um só SETPOS) e só o recorte cresce depois, quadro a quadro; ao
    /// fechar, a janela fica do tamanho da faixa até o fim e só encolhe no último quadro — a reserva da
    /// borda nunca vê o meio do caminho.
    /// </summary>
    private void IniciarTransicaoForma(bool paraPilula)
    {
        var janela = _faixaAberta;
        var pilulaLocal = new Rectangle(_pilula.X - janela.X, _pilula.Y - janela.Y, _pilula.Width, _pilula.Height);
        var cheiaLocal = new Rectangle(0, 0, janela.Width, janela.Height);
        var raioPilula = Math.Max(1, Math.Min(_pilula.Width, _pilula.Height) / 2);
        var raioFaixa = Px(Corner);

        _transicaoFechando = paraPilula;
        _transicaoDeLocal = paraPilula ? cheiaLocal : pilulaLocal;
        _transicaoParaLocal = paraPilula ? pilulaLocal : cheiaLocal;
        _transicaoRaioDe = paraPilula ? raioFaixa : raioPilula;
        _transicaoRaioPara = paraPilula ? raioPilula : raioFaixa;
        _transicaoInicioMs = Environment.TickCount64;
        _transicaoAtiva = true;

        if (!paraPilula)   // abrindo: expande a janela já, o recorte é que começa do tamanho da pílula
        {
            _trocandoCompacto = true;
            try { if (Bounds != janela) Bounds = janela; }
            finally { _trocandoCompacto = false; }
        }

        AplicarQuadroAnimado(0.0);
        _transicaoTimer.Start();
    }

    /// <summary>Recorte do quadro intermediário na fração (já com o ease-out aplicado) dada.</summary>
    private void AplicarQuadroAnimado(double fracaoEasing)
    {
        var quadro = CompactoMath.Interpolar(_transicaoDeLocal, _transicaoParaLocal, fracaoEasing);
        var raio = Math.Max(1, (int)Math.Round(_transicaoRaioDe + (_transicaoRaioPara - _transicaoRaioDe) * fracaoEasing));
        using var contorno = NotchShape(new Rectangle(0, 0, Math.Max(1, quadro.Width), Math.Max(1, quadro.Height)), raio, _config.Widget.Borda);
        using var m = new Matrix();
        m.Translate(quadro.X, quadro.Y);
        contorno.Transform(m);
        var antigo = Region;
        Region = new Region(contorno);
        antigo?.Dispose();
    }

    /// <summary>Um quadro da transição: avança o recorte ou, no fim, para o timer e encaixa a forma exata.</summary>
    private void TickTransicao()
    {
        if (!IsHandleCreated || IsDisposed) { _transicaoTimer.Stop(); _transicaoAtiva = false; return; }

        var t = CompactoMath.Fracao(_transicaoInicioMs, Environment.TickCount64, CompactoMath.TransicaoMs);
        if (t >= 1.0)
        {
            _transicaoTimer.Stop();
            _transicaoAtiva = false;
            AplicarFormaExata(_transicaoFechando, suprimirAviso: true);
            Invalidate();
            return;
        }

        AplicarQuadroAnimado(CompactoMath.EaseOutCubic(t));
        Invalidate();
    }

    /// <summary>Para a transição em andamento, se houver, sem terminar o quadro nela.</summary>
    private void PararTransicaoForma()
    {
        if (!_transicaoAtiva) return;
        _transicaoAtiva = false;
        _transicaoTimer.Stop();
    }

    /// <summary>
    /// A janela deve desenhar a pílula preta agora? Fechando, o estado já virou Recolhido mas a
    /// transição ainda está encolhendo o recorte da faixa — os anéis continuam no desenho até ela
    /// acabar, senão a pílula apareceria esticada do tamanho da faixa por um instante.
    /// </summary>
    private bool PilulaVisivel => EmPilula && !_transicaoAtiva;

    /// <summary>
    /// Fork: lê o cursor, passa à máquina e aplica a troca. O timer só roda fora do estado recolhido;
    /// quem o liga é o mouse entrando na pílula.
    /// </summary>
    private void TickCompacto()
    {
        if (!CompactoAtivo || !IsHandleCreated || IsDisposed) { _compactoTimer.Stop(); return; }

        var cursor = MousePosition;
        var alvo = Bounds.Contains(cursor) ? AlvoCursor.Dentro : AlvoCursor.Fora;
        var segura = _dictationStatus is not null || _dragging || ContextMenuStrip is { Visible: true } || ManterAberta?.Invoke() == true;
        _compacto.AtrasoAbrirMs = _config.Widget.CompactoAtrasoMs;
        _compacto.ToleranciaPx = Math.Max(2, Px(3));
        if (_compacto.Atualizar(alvo, cursor, segura, Environment.TickCount64)) AplicarGeometria(transicao: true);

        if (_compacto.Estado == EstadoCompacto.Recolhido) _compactoTimer.Stop();
        else if (!_compactoTimer.Enabled) _compactoTimer.Start();
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        if (CompactoAtivo) TickCompacto();
    }

    internal static (Rectangle WidgetBounds, Rectangle[] RowBounds) CalculateLayout(
        string orientation, double scale, string corner, int groupsCount, Rectangle area, int dpi)
    {
        int Px(double value) => (int)Math.Round(value * scale * (dpi / 96.0));

        var rows = Math.Max(1, groupsCount);
        var isHorizontal = orientation.Equals("horizontal", StringComparison.OrdinalIgnoreCase);

        var width = isHorizontal ? Px(PadTop) * 2 + rows * Px(RowHeight) : Px(BaseWidth);
        var height = isHorizontal ? Px(BaseWidth) : Px(PadTop) * 2 + rows * Px(RowHeight);

        var size = new Size(width, height);
        var margin = Px(EdgeMargin);

        int x, y;
        if (corner.Contains("Center", StringComparison.OrdinalIgnoreCase))
            x = area.Left + (area.Width - size.Width) / 2;
        else if (corner.Contains("left", StringComparison.OrdinalIgnoreCase))
            x = area.Left + margin;
        else
            x = area.Right - size.Width - margin;

        if (corner.StartsWith("top", StringComparison.OrdinalIgnoreCase))
            y = area.Top + margin;
        else
            y = area.Bottom - size.Height - margin;

        var widgetBounds = new Rectangle(new Point(x, y), size);
        var rowBounds = new Rectangle[Math.Max(1, groupsCount)];
        
        var renderRows = groupsCount == 0 ? 1 : groupsCount;
        for (var i = 0; i < renderRows; i++)
        {
            if (isHorizontal)
                rowBounds[i] = new Rectangle(Px(PadTop) + i * Px(RowHeight), 0, Px(RowHeight), size.Height);
            else
                rowBounds[i] = new Rectangle(0, Px(PadTop) + i * Px(RowHeight), size.Width, Px(RowHeight));
        }

        return (widgetBounds, rowBounds);
    }

    /// <summary>
    /// Calcula o layout no modo Notch: colado na borda, sem margem do lado encostado,
    /// posição ao longo da borda como fração 0–1.
    /// </summary>
    internal static (Rectangle WidgetBounds, Rectangle[] RowBounds) CalculateNotchLayout(
        BordaTela borda, double scale, double fracaoBorda, int groupsCount, Rectangle area, int dpi)
    {
        int Px(double value) => (int)Math.Round(value * scale * (dpi / 96.0));

        var rows = Math.Max(1, groupsCount);
        var isHorizontal = borda is BordaTela.Topo or BordaTela.Base;

        var pillWidth = isHorizontal ? Px(PadTop) * 2 + rows * Px(RowHeight) : Px(BaseWidth);
        var pillHeight = isHorizontal ? Px(BaseWidth) : Px(PadTop) * 2 + rows * Px(RowHeight);

        var radius = Px(Corner);
        var width = isHorizontal ? pillWidth + 2 * radius : pillWidth;
        var height = isHorizontal ? pillHeight : pillHeight + 2 * radius;

        var size = new Size(width, height);

        int x, y;
        switch (borda)
        {
            case BordaTela.Esquerda:
                x = area.Left;  // rente à borda esquerda
                y = area.Top + (int)((area.Height - size.Height) * fracaoBorda);
                y = Math.Clamp(y, area.Top, Math.Max(area.Top, area.Bottom - size.Height));
                break;
            case BordaTela.Direita:
                x = area.Right - size.Width;  // rente à borda direita
                y = area.Top + (int)((area.Height - size.Height) * fracaoBorda);
                y = Math.Clamp(y, area.Top, Math.Max(area.Top, area.Bottom - size.Height));
                break;
            case BordaTela.Topo:
                y = area.Top;  // rente ao topo
                x = area.Left + (int)((area.Width - size.Width) * fracaoBorda);
                x = Math.Clamp(x, area.Left, Math.Max(area.Left, area.Right - size.Width));
                break;
            default: // Base
                y = area.Bottom - size.Height;  // rente à base
                x = area.Left + (int)((area.Width - size.Width) * fracaoBorda);
                x = Math.Clamp(x, area.Left, Math.Max(area.Left, area.Right - size.Width));
                break;
        }

        var widgetBounds = new Rectangle(new Point(x, y), size);
        var rowBounds = new Rectangle[Math.Max(1, groupsCount)];

        var renderRows = groupsCount == 0 ? 1 : groupsCount;
        for (var i = 0; i < renderRows; i++)
        {
            if (isHorizontal)
                rowBounds[i] = new Rectangle(radius + Px(PadTop) + i * Px(RowHeight), 0, Px(RowHeight), size.Height);
            else
                rowBounds[i] = new Rectangle(0, radius + Px(PadTop) + i * Px(RowHeight), size.Width, Px(RowHeight));
        }

        return (widgetBounds, rowBounds);
    }

    /// <summary>
    /// Determina a borda mais próxima do ponto dado, dentro da área de trabalho.
    /// Método puro para viabilizar testes unitários.
    /// </summary>
    public static BordaTela NearestEdge(Point point, Rectangle workArea)
    {
        var distLeft = Math.Abs(point.X - workArea.Left);
        var distRight = Math.Abs(point.X - workArea.Right);
        var distTop = Math.Abs(point.Y - workArea.Top);
        var distBottom = Math.Abs(point.Y - workArea.Bottom);

        var min = Math.Min(Math.Min(distLeft, distRight), Math.Min(distTop, distBottom));

        if (min == distLeft) return BordaTela.Esquerda;
        if (min == distRight) return BordaTela.Direita;
        if (min == distTop) return BordaTela.Topo;
        return BordaTela.Base;
    }

    /// <summary>
    /// Converte uma posição absoluta ao longo de uma borda em fração 0–1.
    /// Método puro para testes. Fork: a até <paramref name="tolerancia"/> px do início ou do fim da
    /// área útil, devolve exatamente 0 ou 1 — o canto (<see cref="AppBarMath.NoCanto"/>).
    /// </summary>
    public static double PositionToFraction(Point point, BordaTela borda, Rectangle workArea, int widgetLength, int tolerancia = 0)
    {
        double range;
        double pos;
        switch (borda)
        {
            case BordaTela.Esquerda:
            case BordaTela.Direita:
                range = workArea.Height - widgetLength;
                pos = point.Y - workArea.Top;
                break;
            default: // Topo, Base
                range = workArea.Width - widgetLength;
                pos = point.X - workArea.Left;
                break;
        }

        if (range <= 0) return 0.5;
        if (pos <= tolerancia) return 0.0;
        if (range - pos <= tolerancia) return 1.0;
        return Math.Clamp(pos / range, 0.0, 1.0);
    }

    /// <summary>
    /// Fork: a migração do canto exato roda neste relayout? Só no modo Notch, uma vez, e só com
    /// grupos: o primeiro relayout acontece antes do primeiro poll, e sem grupos a faixa é medida
    /// com o comprimento de um — a mesma fração fica a outra distância do canto (até 1 px a mais a
    /// 96 dpi com 3 grupos) e a decisão sairia diferente da que valia em 0.9.1.
    /// </summary>
    internal static bool MigrarAgora(bool isNotch, bool fracaoExata, int grupos) => isNotch && !fracaoExata && grupos > 0;

    /// <summary>
    /// Fork: a fração antiga, de quando o canto era medido em px, depois da migração — 0 ou 1 se a
    /// faixa estava a até a tolerância do início ou do fim da área útil, senão a mesma.
    /// </summary>
    internal static double FracaoMigrada(double fracao, BordaTela borda, double scale, int groupsCount, Rectangle area, int dpi)
    {
        var faixa = CalculateNotchLayout(borda, scale, fracao, groupsCount, area, dpi).WidgetBounds;
        var comprimento = borda is BordaTela.Topo or BordaTela.Base ? faixa.Width : faixa.Height;
        var exata = PositionToFraction(faixa.Location, borda, area, comprimento, AppBarMath.ToleranciaCanto(dpi));
        return exata is 0.0 or 1.0 ? exata : fracao;
    }

    /// <summary>
    /// Resolve o monitor guardado, caindo para o principal quando o salvo não existe.
    /// Método puro (testável) que recebe as listas de monitores.
    /// </summary>
    public static string ResolveMonitor(string? savedMonitor, IReadOnlyList<string> availableDeviceNames, string primaryDeviceName)
    {
        if (string.IsNullOrEmpty(savedMonitor))
            return primaryDeviceName;

        foreach (var name in availableDeviceNames)
        {
            if (name.Equals(savedMonitor, StringComparison.OrdinalIgnoreCase))
                return name;
        }

        // Monitor guardado não existe mais — cai para o principal
        return primaryDeviceName;
    }

    private Screen ScreenOfChoice() =>
        Screen.AllScreens.FirstOrDefault(s =>
            s.DeviceName.Equals(_config.Widget.Monitor, StringComparison.OrdinalIgnoreCase))
        ?? Screen.PrimaryScreen!;

    private void BuildFonts()
    {
        var family = SystemFonts.MessageBoxFont?.FontFamily ?? FontFamily.GenericSansSerif;
        _valueFont?.Dispose();
        _valueFont = new Font(family, Math.Max(1, Px(12)), FontStyle.Bold, GraphicsUnit.Pixel);
    }

    private Rectangle RowBounds(int i)
    {
        var isHorizontal = _config.Widget.IsHorizontal;
        var offset = IsNotch ? Px(Corner) : 0;
        
        if (isHorizontal)
            return new Rectangle(offset + Px(PadTop) + i * Px(RowHeight), 0, Px(RowHeight), Height);
        return new Rectangle(0, offset + Px(PadTop) + i * Px(RowHeight), Width, Px(RowHeight));
    }

    /// <summary>
    /// Fork: a pílula do compacto — fundo quase preto, contorno cinza só nos lados de fora (o lado
    /// encostado na borda sai da janela) e o logo do app no meio, para se achar onde parar o mouse.
    /// O contorno clareia enquanto a espera para abrir corre.
    /// </summary>
    private void DesenharPilula(Graphics g) =>
        DesenharPilula(g, ClientSize, _config.Widget.Borda, _compacto.Estado == EstadoCompacto.Abrindo,
            CompactoMath.FolgaLogo(Math.Min(ClientSize.Width, ClientSize.Height), _config.Widget.Scale, _dpi), LogoPilula);

    /// <summary>
    /// O desenho da pílula, sem estado da janela, para os testes renderizarem em bitmap cada borda,
    /// escala e estado.
    /// </summary>
    internal static void DesenharPilula(Graphics g, Size tamanho, BordaTela borda, bool abrindo, int folga, Func<int, Bitmap?> logo)
    {
        using (var fundo = new SolidBrush(PilulaCor))
            g.FillRectangle(fundo, new Rectangle(Point.Empty, tamanho));   // o Region já deu a forma de pílula

        var raio = Math.Max(1, Math.Min(tamanho.Width, tamanho.Height) / 2);
        var dentro = new Size(Math.Max(1, tamanho.Width - 1), Math.Max(1, tamanho.Height - 1));
        using (var forma = Rounded(CompactoMath.ContornoLocal(dentro, borda, raio), raio))
        using (var caneta = new Pen(abrindo ? PilulaContornoAbrindo : PilulaContorno))
            g.DrawPath(caneta, forma);

        var lado = CompactoMath.LadoLogo(Math.Min(tamanho.Width, tamanho.Height), folga);
        if (lado < 6 || logo(lado) is not { } img) return;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.DrawImage(img, new Rectangle((tamanho.Width - lado) / 2, (tamanho.Height - lado) / 2, lado, lado));
    }

    private Bitmap? LogoPilula(int lado)
    {
        if (_pilulaLogo is { } atual && atual.Width == lado) return atual;
        if (AppIcon.Value is not { } icone) return null;
        using var tamanho = new Icon(icone, Math.Max(lado, 16), Math.Max(lado, 16));
        using var origem = tamanho.ToBitmap();
        var novo = new Bitmap(lado, lado);
        using (var gr = Graphics.FromImage(novo))
        {
            gr.InterpolationMode = InterpolationMode.HighQualityBicubic;
            gr.DrawImage(origem, new Rectangle(0, 0, lado, lado));
        }
        _pilulaLogo?.Dispose();
        _pilulaLogo = novo;
        return novo;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        if (PilulaVisivel)
        {
            DesenharPilula(g);
            return;
        }

        using (var fundo = new SolidBrush(Background))
            g.FillRectangle(fundo, ClientRectangle);

        if (IsNotch)
        {
            // No modo Notch, a borda só é desenhada nos lados que não estão colados.
            using var borda = new Pen(BorderColor);
            using var forma = NotchShape(new Rectangle(0, 0, Width - 1, Height - 1), Px(Corner), _config.Widget.Borda);
            g.DrawPath(borda, forma);
        }
        else
        {
            using var borda = new Pen(BorderColor);
            using var forma = Rounded(new Rectangle(0, 0, Width - 1, Height - 1), Px(Corner));
            g.DrawPath(borda, forma);
        }

        // Alça de arrasto (grip handle) na face externa — um arco discreto
        if (_config.Widget.MostrarAlca && IsNotch)
            PaintHandle(g);

        if (_dictationStatus is not null)
        {
            TextRenderer.DrawText(g, _dictationStatus, _valueFont, ClientRectangle, Foreground,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
            return;
        }

        if (_groups.Count == 0)
        {
            TextRenderer.DrawText(g, "…", _valueFont, ClientRectangle, Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            return;
        }

        for (var i = 0; i < _cachedGroups.Count; i++)
            PaintGroup(g, _cachedGroups[i], RowBounds(i), i == _hovered);
    }

    /// <summary>Desenha a alça de arrasto na face externa da faixa (modo Notch).</summary>
    private void PaintHandle(Graphics g)
    {
        var handleLen = Px(24);
        var thick = Px(HandleThickness);
        var handleColor = Color.FromArgb(Dark ? 80 : 120, Foreground);

        using var pen = new Pen(handleColor, Math.Max(1, Px(2))) { StartCap = LineCap.Round, EndCap = LineCap.Round };

        int cx, cy;
        switch (_config.Widget.Borda)
        {
            case BordaTela.Esquerda:
                cx = Width - thick;
                cy = Height / 2;
                g.DrawLine(pen, cx, cy - handleLen / 2, cx, cy + handleLen / 2);
                break;
            case BordaTela.Direita:
                cx = thick;
                cy = Height / 2;
                g.DrawLine(pen, cx, cy - handleLen / 2, cx, cy + handleLen / 2);
                break;
            case BordaTela.Topo:
                cx = Width / 2;
                cy = Height - thick;
                g.DrawLine(pen, cx - handleLen / 2, cy, cx + handleLen / 2, cy);
                break;
            default: // Base
                cx = Width / 2;
                cy = thick;
                g.DrawLine(pen, cx - handleLen / 2, cy, cx + handleLen / 2, cy);
                break;
        }
    }

    private void PaintGroup(Graphics g, (WidgetGroup Group, LimitReading? Summary, LimitReading? Binding) cached, Rectangle linha, bool realcado)
    {
        if (realcado)
        {
            using var brilho = new SolidBrush(Color.FromArgb(Dark ? 22 : 16, Foreground));
            using var forma = Rounded(Rectangle.Inflate(linha, -Px(4), -Px(2)), Px(10));
            g.FillPath(brilho, forma);
        }

        var grupo = cached.Group;
        var resumo = cached.Summary;
        var trava = cached.Binding;                 // null quando só há saldo
        var servico = Harmony.Legible(_palette.Service(grupo.Group), Dark);
        var cor = trava is null
            ? servico
            : _palette.ForReading(grupo.Group, trava.Percent, 0, 1, Dark);

        // Fork: o mostrador na forma escolhida (arco em G, meia-lua ou segmentos). Erro sem nenhuma
        // leitura guardada: trilho em cinza e sem progresso, para não parecer "0 %".
        var d = Px(RingSize);
        var anel = new Rectangle(linha.Left + (linha.Width - d) / 2, linha.Top + Px(6), d, d);
        var estilo = Dial.Parse(_config.Widget.Dial);
        var trilho = resumo is null ? Harmony.Legible(_palette.Unknown, Dark) : Palette.Track(cor, Dark);
        Dial.Draw(g, anel, estilo, Px(RingStroke), cor, trilho, resumo is null ? null : trava?.Percent);

        ServiceBadge.Draw(g, Dial.BadgeBox(anel, estilo, Px(BadgeSize)), grupo.Group, servico, Dark);

        var texto = resumo switch
        {
            null => "?",
            { IsInformational: true } => "$" + resumo.IconText,
            _ => resumo.IconText + "%",
        };
        var areaTexto = new Rectangle(linha.Left, anel.Bottom + Px(3), linha.Width, Px(16));
        TextRenderer.DrawText(g, texto, _valueFont, areaTexto, resumo is null ? Muted : cor,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }

    /// <summary>Contorno arredondado (todos os 4 cantos convexos) para modo Flutuante.</summary>
    internal static GraphicsPath Rounded(Rectangle bounds, int radius)
    {
        var path = new GraphicsPath();
        var d = Math.Max(1, radius * 2);
        path.AddArc(bounds.Left, bounds.Top, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Top, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.Left, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    /// <summary>
    /// Contorno do modo Notch: as quinas do lado encostado na borda da tela são côncavas
    /// (quarto de círculo para dentro), e as do lado de fora são convexas como sempre.
    /// </summary>
    internal static GraphicsPath NotchShape(Rectangle bounds, int radius, BordaTela borda)
    {
        var r = radius;
        var d = Math.Max(1, r * 2);
        var w = bounds.Width;
        var h = bounds.Height;

        var isHorizontal = borda is BordaTela.Topo or BordaTela.Base;
        var edgeLength = isHorizontal ? w : h;
        var popOut = isHorizontal ? h : w;

        var path = new GraphicsPath();

        // Constrói sempre como se fosse Topo (aresta plana no y=0, comprimento edgeLength, altura popOut)
        // Percorremos no sentido anti-horário (côncavas nos cantos colados na tela, convexas do lado solto)
        
        // Top-Left côncavo: de (0,0) até (r,r)
        path.AddArc(-r, 0, d, d, 270, 90);
        // Bottom-Left convexo: de (r, popOut - r) até (2r, popOut)
        path.AddArc(r, popOut - d, d, d, 180, -90);
        // Bottom-Right convexo: de (edgeLength - 2r, popOut) até (edgeLength - r, popOut - r)
        path.AddArc(edgeLength - 3 * r, popOut - d, d, d, 90, -90);
        // Top-Right côncavo: de (edgeLength - r, r) até (edgeLength, 0)
        path.AddArc(edgeLength - r, 0, d, d, 180, 90);
        
        path.CloseFigure();

        using var m = new Matrix();

        switch (borda)
        {
            case BordaTela.Topo:
                break;
            case BordaTela.Base:
                m.RotateAt(180, new PointF(w / 2f, h / 2f));
                break;
            case BordaTela.Esquerda:
                m.Translate(0, h);
                m.Rotate(-90);
                break;
            case BordaTela.Direita:
                m.Translate(w, 0);
                m.Rotate(90);
                break;
        }

        path.Transform(m);
        return path;
    }

    private int RowAt(Point p)
    {
        if (EmPilula) return -1;
        for (var i = 0; i < _groups.Count; i++)
            if (RowBounds(i).Contains(p)) return i;
        return -1;
    }

    /// <summary>Fork: texto simples de um serviço — fallback quando RichTooltips está desligado.</summary>
    internal static string TipFor(WidgetGroup grupo)
    {
        if (grupo.Rows.Count == 0) return $"{grupo.Group}\n{grupo.Error ?? "?"}";

        var linhas = grupo.Rows.Select(r => r.IsInformational
            ? $"{r.Label}: {r.AmountUnit} {r.Amount:N2}"
            : $"{r.Label}: {Math.Round(r.Percent)} %");
        var trava = ServiceGroup.Binding(grupo.Rows);
        var rodape = grupo.Error ?? trava?.ResetText();
        return $"{grupo.Group}\n{string.Join("\n", linhas)}" + (string.IsNullOrEmpty(rodape) ? "" : $"\n{rodape}");
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if ((ModifierKeys & Keys.Control) == Keys.Control)
        {
            var delta = e.Delta > 0 ? 0.1 : -0.1;
            _config.Widget.Scale = Math.Clamp(_config.Widget.Scale + delta, WidgetOptions.ScaleMin, WidgetOptions.ScaleMax);
            Relayout();
            Invalidate();
            LayoutChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private void OnMouseDown(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        _gesto.Pressionar(EmPilula);
        if (EmPilula) { _dragging = false; return; }   // a pílula não arrasta; o clique abre (OnMouseUp)
        _dragging = true;
        _arrastou = false;
        _dragScreenOrigin = PointToScreen(e.Location);
        _dragFormOrigin = Location;
    }

    /// <summary>
    /// Fork: clique ou arrasto? Medido em coordenadas de TELA: a faixa acompanha o cursor, então em
    /// coordenadas locais ele volta ao mesmo ponto da faixa e todo arrasto pareceria um clique. Mesmo
    /// critério do DragDetect do Windows: sair do retângulo <paramref name="limiar"/>
    /// (SystemInformation.DragSize) centrado no ponto do MouseDown.
    /// </summary>
    internal static bool PassouDoLimiar(Point origemTela, Point atualTela, Size limiar) =>
        Math.Abs(atualTela.X - origemTela.X) > limiar.Width / 2 ||
        Math.Abs(atualTela.Y - origemTela.Y) > limiar.Height / 2;

    private void OnMouseMove(object? sender, MouseEventArgs e)
    {
        if (EmPilula) { TickCompacto(); return; }
        if (_dragging && e.Button == MouseButtons.Left)
        {
            var tela = PointToScreen(e.Location);
            if (!_arrastou && PassouDoLimiar(_dragScreenOrigin, tela, SystemInformation.DragSize)) _arrastou = true;
            if (_arrastou)
            {
                Location = new Point(_dragFormOrigin.X + tela.X - _dragScreenOrigin.X, _dragFormOrigin.Y + tela.Y - _dragScreenOrigin.Y);

                // Fork: preview das bordas candidatas durante arrasto no modo Notch
                if (IsNotch)
                    UpdateDragOverlay();
            }
            return;
        }

        var linha = RowAt(e.Location);
        if (linha == _hovered) return;

        _hovered = linha;
        Invalidate();

        // Fork: dispara o evento com o grupo e o retângulo em coordenadas de TELA,
        // para que o TrayApp posicione o cartão rico ao lado correto da faixa.
        if (linha >= 0)
        {
            var bounds = RowBounds(linha);
            var screenRect = RectangleToScreen(bounds);
            HoverChanged?.Invoke(this, new WidgetHoverEventArgs
            {
                Group = _groups[linha].Group,
                AnchorScreenRect = screenRect,
            });
        }
        else
        {
            HoverChanged?.Invoke(this, new WidgetHoverEventArgs { Group = null });
        }
    }

    private void OnMouseUp(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        if (CompactoAtivo)
        {
            switch (_gesto.Soltar(EmPilula))
            {
                case SolturaCompacto.AbrirPilula:
                    if (_compacto.AbrirJa()) AplicarGeometria(transicao: true);
                    TickCompacto();
                    return;
                case SolturaCompacto.Consumir:   // a pressão começou na pílula: não é clique na faixa
                    _dragging = false;
                    TickCompacto();
                    return;
            }
        }
        // Houve arrasto se algum MouseMove passou do limiar, ou se o ponto de soltura, em tela, está
        // fora dele: soltar no mesmo ponto relativo da faixa depois de movê-la continua sendo arrasto,
        // e o snap (com a reavaliação do canto e da reserva no Relayout) sempre roda.
        var arrastou = _dragging &&
            (_arrastou || PassouDoLimiar(_dragScreenOrigin, PointToScreen(e.Location), SystemInformation.DragSize));
        _dragging = false;
        _arrastou = false;

        // Esconde o overlay de preview
        HideDragOverlay();

        if (!arrastou)
        {
            Clicked?.Invoke(this, EventArgs.Empty);
            return;
        }

        if (IsNotch)
            SnapToNearestEdge();
        else
            SnapToNearestCorner();
    }

    /// <summary>
    /// Fork: no modo Notch, encaixa na borda mais próxima do monitor sob o cursor,
    /// salvando borda, nome do monitor e fração ao longo da borda.
    /// </summary>
    private void SnapToNearestEdge()
    {
        var centro = new Point(Bounds.Left + Width / 2, Bounds.Top + Height / 2);
        var screen = Screen.FromPoint(centro);
        var area = screen.WorkingArea;

        var borda = NearestEdge(centro, area);

        // Calcula a fração ao longo da borda
        var isHorizontal = borda is BordaTela.Topo or BordaTela.Base;
        var widgetLength = isHorizontal ? Width : Height;
        var dpi = Native.DpiForPoint(new Point(area.Left + area.Width / 2, area.Top + area.Height / 2));
        var fracao = PositionToFraction(new Point(Bounds.Left, Bounds.Top), borda, area, widgetLength, AppBarMath.ToleranciaCanto(dpi));

        _config.Widget.Borda = borda;
        _config.Widget.Monitor = screen.DeviceName;
        _config.Widget.FracaoBorda = fracao;
        ConfigStore.Save(_config);

        _layoutSignature = ""; // Força recálculo
        Relayout();
    }

    /// <summary>
    /// Guarda o monitor e o canto mais próximos de onde a faixa foi solta, e encosta nele. Sem isso
    /// a posição arrastada se perderia no próximo início — e com dois monitores a faixa reapareceria
    /// no lugar errado.
    /// </summary>
    private void SnapToNearestCorner()
    {
        var centro = new Point(Bounds.Left + Width / 2, Bounds.Top + Height / 2);
        var screen = Screen.FromPoint(centro);
        var area = screen.WorkingArea;

        var yThreshold = area.Top + area.Height / 2;
        var topo = centro.Y < yThreshold;

        // Fork: Se o arraste para a posição central for intuitivo, podemos dividir a largura em 3.
        var third = area.Width / 3;
        var esquerda = centro.X < area.Left + third;
        var direita = centro.X > area.Right - third;

        string c = topo ? "top" : "bottom";
        if (esquerda) c += "Left";
        else if (direita) c += "Right";
        else c += "Center";

        _config.Widget.Monitor = screen.DeviceName;
        _config.Widget.Corner = c;
        ConfigStore.Save(_config);

        _layoutSignature = ""; // Fork: Força o recálculo dos bounds para encaixar (snap) mesmo se o canto final for igual
        Relayout();
    }

    /// <summary>Recentraliza na borda atual (item de menu).</summary>
    public void Recentralizar()
    {
        _config.Widget.FracaoBorda = 0.5;
        ConfigStore.Save(_config);
        _layoutSignature = "";
        Relayout();
    }

    // ------------------------------------------------------ drag overlay (preview das bordas)

    private void UpdateDragOverlay()
    {
        var centro = new Point(Bounds.Left + Width / 2, Bounds.Top + Height / 2);
        var screen = Screen.FromPoint(centro);
        var area = screen.WorkingArea;
        var candidata = NearestEdge(centro, area);

        if (_dragOverlay is null)
        {
            _dragOverlay = new DragOverlayForm();
            _dragOverlay.Show();
        }

        _dragOverlay.UpdatePreview(screen.Bounds, area, candidata);
    }

    private void HideDragOverlay()
    {
        _dragOverlay?.Close();
        _dragOverlay?.Dispose();
        _dragOverlay = null;
    }

    // ------------------------------------------------------ AppBar (reserva da borda)

    private const int WmActivate = 0x0006;
    private const int WmWindowPosChanged = 0x0047;
    private const int WmDisplayChange = 0x007E;

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == AppBar.CallbackMessage && AppBar.CallbackMessage != 0)
        {
            switch ((int)m.WParam)
            {
                case AppBar.AbnPosChanged:
                    // Barra de tarefas ou outra AppBar mudou: pede o espaço de novo e reposiciona.
                    // O aviso provocado pelo próprio ABM_SETPOS é ignorado; e o Reserve não repete
                    // pedido já feito e, passado de SetPosGuarda.Maximo SETPOS por janela, segura
                    // novos SETPOS por um resfriamento e reconcilia uma vez no fim (SetPosGuarda),
                    // então os avisos não viram ciclo e a reserva não fica presa na posição velha.
                    if (_appBar.Ajustando) break;
                    _appBar.Invalidate();
                    RefazerReserva();
                    break;
                case AppBar.AbnFullScreenApp:
                    _appBar.FullScreen(m.LParam != IntPtr.Zero);
                    break;
            }
        }
        else if (m.Msg == AppBar.TaskbarCreated && AppBar.TaskbarCreated != 0)
        {
            // Explorer reiniciou e esqueceu a AppBar.
            if (_appBar.Registered)
            {
                _appBar.Lost();
                RefazerReserva();
            }
        }
        else if (m.Msg == WmDisplayChange)
        {
            // Resolução ou monitores mudaram: evento real, o limite de SETPOS recomeça.
            _appBar.Liberar();
        }
        else if (m.Msg == WmWindowPosChanged)
        {
            // Abrir e fechar o modo compacto só mexe na janela, não na reserva: o shell não é avisado.
            if (!_trocandoCompacto) _appBar.Notify(AppBar.AbmWindowPosChanged);
        }
        else if (m.Msg == WmActivate)
        {
            _appBar.Notify(AppBar.AbmActivate);
        }

        base.WndProc(ref m);
    }

    private void RefazerReserva()
    {
        if (!IsNotch || !_config.Widget.ReservarEspaco) return;
        _layoutSignature = "";
        Relayout();
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        // Sem isto a borda ficaria reservada depois de a faixa sumir. A assinatura cai junto: depois
        // de um RecreateHandle o próximo relayout tem de registrar a janela nova. O estado de tela
        // cheia fica no AppBar e volta a valer no novo registro (o shell não repete o aviso).
        _appBar.Remove(manterTelaCheia: true);
        _layoutSignature = "";
        base.OnHandleDestroyed(e);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        // Janela recriada (RecreateHandle) com a reserva ligada: registra de novo já, sem esperar
        // outro motivo de relayout. No primeiro handle, criado de dentro do Relayout, ele mesmo cuida.
        if (!_emRelayout) RefazerReserva();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _compactoTimer.Dispose();
            _transicaoTimer.Dispose();
            _pilulaLogo?.Dispose();
            _valueFont?.Dispose();
            Region?.Dispose();
            HideDragOverlay();
            _appBar.Dispose();
        }

        base.Dispose(disposing);
    }
}

/// <summary>
/// Fork: overlay semitransparente que mostra as 4 bordas candidatas durante o arrasto
/// no modo Notch, destacando a que seria escolhida. Sem foco, sem Alt+Tab.
/// </summary>
internal sealed class DragOverlayForm : Form
{
    private const int EdgeThickness = 4;
    private static readonly Color NormalEdgeColor = Color.FromArgb(50, 100, 160, 255);
    private static readonly Color ActiveEdgeColor = Color.FromArgb(160, 60, 130, 255);

    private Rectangle _screenBounds;
    private Rectangle _workArea;
    private BordaTela _active;

    public DragOverlayForm()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        BackColor = Color.Magenta;
        TransparencyKey = Color.Magenta;
        DoubleBuffered = true;
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var p = base.CreateParams;
            p.ExStyle |= 0x00000080 | 0x08000000 | 0x00000020; // TOOLWINDOW | NOACTIVATE | TRANSPARENT
            return p;
        }
    }

    public void UpdatePreview(Rectangle screenBounds, Rectangle workArea, BordaTela active)
    {
        _screenBounds = screenBounds;
        _workArea = workArea;
        _active = active;
        Bounds = screenBounds;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(TransparencyKey);

        var local = new Rectangle(
            _workArea.Left - _screenBounds.Left,
            _workArea.Top - _screenBounds.Top,
            _workArea.Width,
            _workArea.Height);

        DrawEdge(g, BordaTela.Esquerda, local);
        DrawEdge(g, BordaTela.Direita, local);
        DrawEdge(g, BordaTela.Topo, local);
        DrawEdge(g, BordaTela.Base, local);
    }

    private void DrawEdge(Graphics g, BordaTela borda, Rectangle area)
    {
        var color = borda == _active ? ActiveEdgeColor : NormalEdgeColor;
        using var pen = new Pen(color, EdgeThickness);

        switch (borda)
        {
            case BordaTela.Esquerda:
                g.DrawLine(pen, area.Left, area.Top, area.Left, area.Bottom);
                break;
            case BordaTela.Direita:
                g.DrawLine(pen, area.Right - 1, area.Top, area.Right - 1, area.Bottom);
                break;
            case BordaTela.Topo:
                g.DrawLine(pen, area.Left, area.Top, area.Right, area.Top);
                break;
            default: // Base
                g.DrawLine(pen, area.Left, area.Bottom - 1, area.Right, area.Bottom - 1);
                break;
        }
    }
}
