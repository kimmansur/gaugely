using RateTray.Configuration;

namespace RateTray.Ui;

/// <summary>Estado do modo compacto do Notch: a pílula, a espera para abrir, a faixa e a espera para recolher.</summary>
internal enum EstadoCompacto
{
    Recolhido,
    Abrindo,
    Aberto,
    Fechando,
}

/// <summary>Onde o cursor está em relação à janela da faixa (pílula ou faixa aberta).</summary>
internal enum AlvoCursor
{
    Fora,
    Dentro,
}

/// <summary>
/// Fork: a máquina de estados do modo compacto, sem Win32 e com o relógio de fora (milissegundos
/// passados por quem chama), para o tempo ser testável sem esperar. Só decide; quem aplica
/// (WidgetForm) troca o retângulo e o recorte da janela, e nunca mexe na reserva da borda.
///
/// Abrir exige o cursor PARADO sobre a pílula: se ele andar mais que a tolerância desde o ponto em
/// que a espera começou, a espera recomeça — passar rápido não abre. Fechar espera o cursor sair e
/// ficar fora por <see cref="FechaMs"/>, para atravessar uma quina ou um vão sem piscar; enquanto
/// algo seguro a faixa aberta (menu, cartão, arrasto), ela não recolhe.
/// </summary>
internal sealed class CompactoMaquina
{
    public const int FechaMs = 400;

    private Point _ancora;
    private long _desde;

    public EstadoCompacto Estado { get; private set; } = EstadoCompacto.Recolhido;

    /// <summary>Quanto o cursor tem de ficar parado para abrir; sempre dentro de <see cref="WidgetOptions.CompactoAtrasoMin"/>–<see cref="WidgetOptions.CompactoAtrasoMax"/>.</summary>
    public int AtrasoAbrirMs { get; set; } = WidgetOptions.CompactoAtrasoDefault;

    /// <summary>Quanto o cursor se mexe (em px, nos dois eixos) sem contar como "mexeu".</summary>
    public int ToleranciaPx { get; set; } = 3;

    /// <summary>Devolve true se o estado mudou.</summary>
    public bool Atualizar(AlvoCursor alvo, Point cursor, bool manterAberta, long agoraMs)
    {
        var antes = Estado;
        var dentro = alvo == AlvoCursor.Dentro;
        switch (Estado)
        {
            case EstadoCompacto.Recolhido:
                if (dentro) Iniciar(EstadoCompacto.Abrindo, cursor, agoraMs);
                break;

            case EstadoCompacto.Abrindo:
                if (!dentro) Estado = EstadoCompacto.Recolhido;
                else if (Mexeu(cursor)) Iniciar(EstadoCompacto.Abrindo, cursor, agoraMs);
                else if (agoraMs - _desde >= Math.Clamp(AtrasoAbrirMs, WidgetOptions.CompactoAtrasoMin, WidgetOptions.CompactoAtrasoMax))
                    Estado = EstadoCompacto.Aberto;
                break;

            case EstadoCompacto.Aberto:
                if (!dentro && !manterAberta) Iniciar(EstadoCompacto.Fechando, cursor, agoraMs);
                break;

            case EstadoCompacto.Fechando:
                if (dentro || manterAberta) Estado = EstadoCompacto.Aberto;
                else if (agoraMs - _desde >= FechaMs) Estado = EstadoCompacto.Recolhido;
                break;
        }
        return Estado != antes;
    }

    /// <summary>Clique na pílula: abre já, sem esperar.</summary>
    public bool AbrirJa()
    {
        if (Estado is EstadoCompacto.Aberto or EstadoCompacto.Fechando) return false;
        Estado = EstadoCompacto.Aberto;
        return true;
    }

    /// <summary>Opção desligada ou recém-ligada: volta a recolhido, sem espera pendente.</summary>
    public void Reiniciar() => Estado = EstadoCompacto.Recolhido;

    /// <summary>
    /// Relayout com o modo de agora. Fora do compacto (opção desligada ou modo Flutuante) a máquina
    /// volta a recolhido, para a volta ao compacto começar sempre na pílula e nunca numa faixa aberta
    /// com o timer parado. Devolve se o timer pode continuar rodando.
    /// </summary>
    public bool Sincronizar(bool compactoAtivo)
    {
        if (!compactoAtivo) Reiniciar();
        return compactoAtivo && Estado != EstadoCompacto.Recolhido;
    }

    /// <summary>A janela está na forma de pílula (recolhida ou ainda esperando para abrir)?</summary>
    public bool EmPilula => Estado is EstadoCompacto.Recolhido or EstadoCompacto.Abrindo;

    private void Iniciar(EstadoCompacto estado, Point cursor, long agoraMs)
    {
        Estado = estado;
        _ancora = cursor;
        _desde = agoraMs;
    }

    private bool Mexeu(Point cursor) =>
        Math.Abs(cursor.X - _ancora.X) > ToleranciaPx || Math.Abs(cursor.Y - _ancora.Y) > ToleranciaPx;
}

/// <summary>O que fazer ao soltar o botão esquerdo no modo compacto.</summary>
internal enum SolturaCompacto
{
    /// <summary>Gesto comum da faixa aberta: clique (painel) ou fim de arrasto.</summary>
    Normal,
    /// <summary>Soltou na pílula: abre já.</summary>
    AbrirPilula,
    /// <summary>O gesto começou na pílula e a faixa abriu durante a pressão: a soltura é desse gesto, não um clique na faixa.</summary>
    Consumir,
}

/// <summary>
/// Fork: lembra onde a pressão do botão esquerdo começou. Se começou na pílula, a soltura pertence à
/// pílula mesmo que a faixa tenha aberto sozinha (atraso do hover) no meio da pressão — senão a
/// soltura viraria clique na faixa e abriria também o painel de detalhes.
/// </summary>
internal sealed class GestoPilula
{
    private bool _naPilula;

    public void Pressionar(bool emPilula) => _naPilula = emPilula;

    public void Cancelar() => _naPilula = false;

    public SolturaCompacto Soltar(bool emPilulaAgora)
    {
        var comecouNaPilula = _naPilula;
        _naPilula = false;
        if (emPilulaAgora) return SolturaCompacto.AbrirPilula;
        return comecouNaPilula ? SolturaCompacto.Consumir : SolturaCompacto.Normal;
    }
}

/// <summary>
/// Fork: quando esconder o cartão rico aberto pela faixa. Fora do compacto, igual ao de antes: sai da
/// faixa e do cartão, esconde. No compacto, o cartão segura a faixa aberta; para o cursor poder ir da
/// faixa ao cartão (atravessando o vão entre eles) sem a faixa recolher, sair da faixa não esconde o
/// cartão na hora — só depois de <see cref="GracaMs"/> fora dos dois.
/// </summary>
internal sealed class VigiaCartao
{
    public const int GracaMs = 300;

    private long? _foraDesde;

    /// <summary>
    /// O anel sob o cursor sumiu (Group = null): esconder o cartão já? Sim fora do compacto (como
    /// antes) e, no compacto, se o cursor ainda está na faixa (foi para um vão entre anéis — senão o
    /// vigia, que conta a faixa toda como "dentro", deixaria o cartão do anel anterior preso). A graça
    /// fica só para a travessia de fora da faixa rumo ao cartão.
    /// </summary>
    public static bool EsconderAoSairDoAnel(bool compacto, bool cursorNaFaixa) => !compacto || cursorNaFaixa;

    /// <summary>Tique do vigia: <paramref name="dentro"/> = cursor na faixa ou no cartão.</summary>
    public bool Esconder(bool compacto, bool dentro, long agoraMs)
    {
        if (dentro) { _foraDesde = null; return false; }
        if (!compacto) { _foraDesde = null; return true; }
        _foraDesde ??= agoraMs;
        if (agoraMs - _foraDesde.Value < GracaMs) return false;
        _foraDesde = null;
        return true;
    }

    public void Reiniciar() => _foraDesde = null;
}

/// <summary>Fork: a geometria do modo compacto, pura, para toda borda ser testável.</summary>
internal static class CompactoMath
{
    // px a 96 dpi, antes da escala da faixa. Grossa o bastante para o logo caber e a pílula ser vista
    // sobre fundo escuro (a 0.9.6 tinha 7 × 44, preta e sem contorno: sumia na barra de tarefas).
    public const double EspessuraPilula = 18;
    public const double ComprimentoPilula = 72;
    public const double LogoPilulaFolga = 3;    // de cada lado do logo, na espessura
    public const double LogoPilulaMinimo = 12;  // px a 96 dpi: abaixo disso o logo não se reconhece

    /// <summary>
    /// Escala da pílula: a da faixa, mas nunca abaixo da nominal. Na escala mínima (0,6) a pílula
    /// teria 11 px e o logo 7 px — ilegível, e a pílula deixa de servir para ser achada.
    /// </summary>
    public static double EscalaPilula(double escalaFaixa) => Math.Max(1.0, escalaFaixa);

    /// <summary>Medida da pílula em px de tela: valor a 96 dpi × <see cref="EscalaPilula"/> × dpi.</summary>
    public static int PxPilula(double valor, double escalaFaixa, int dpi) =>
        (int)Math.Round(valor * EscalaPilula(escalaFaixa) * (dpi / 96.0));

    /// <summary>Lado do logo dentro da pílula de <paramref name="espessura"/> px, com a folga dos dois lados.</summary>
    public static int LadoLogo(int espessura, int folga) => Math.Max(0, espessura - 2 * folga);

    /// <summary>Logo mínimo em px de tela, arredondado para cima: 12 px a 96 dpi, 15 a 120.</summary>
    public static int LogoMinimoPx(int dpi) => (int)Math.Ceiling(LogoPilulaMinimo * dpi / 96.0);

    /// <summary>
    /// Folga de cada lado do logo: a nominal escalada, mas encolhida quando o arredondamento da
    /// espessura e da folga roubaria o logo mínimo (120 dpi, escala 0,6: 22 px − 2 × 4 = 14 < 15).
    /// </summary>
    public static int FolgaLogo(int espessura, double escalaFaixa, int dpi) =>
        Math.Max(0, Math.Min(PxPilula(LogoPilulaFolga, escalaFaixa, dpi), (espessura - LogoMinimoPx(dpi)) / 2));

    /// <summary>
    /// A pílula: centrada ao longo da borda no mesmo lugar da faixa aberta, encostada na mesma borda,
    /// com <paramref name="espessura"/> de saída e no máximo <paramref name="comprimento"/> de
    /// extensão. Fica sempre dentro de <paramref name="faixa"/>, então abrir a faixa cobre a pílula e
    /// o cursor não sai de cima da janela.
    /// </summary>
    public static Rectangle Pilula(Rectangle faixa, BordaTela borda, int espessura, int comprimento)
    {
        var horizontal = borda is BordaTela.Topo or BordaTela.Base;
        var eixo = horizontal ? faixa.Width : faixa.Height;
        var saida = horizontal ? faixa.Height : faixa.Width;
        var e = Math.Clamp(espessura, 1, Math.Max(1, saida));
        var c = Math.Clamp(comprimento, 1, Math.Max(1, eixo));
        return borda switch
        {
            BordaTela.Topo => new Rectangle(faixa.Left + (faixa.Width - c) / 2, faixa.Top, c, e),
            BordaTela.Base => new Rectangle(faixa.Left + (faixa.Width - c) / 2, faixa.Bottom - e, c, e),
            BordaTela.Esquerda => new Rectangle(faixa.Left, faixa.Top + (faixa.Height - c) / 2, e, c),
            _ => new Rectangle(faixa.Right - e, faixa.Top + (faixa.Height - c) / 2, e, c),
        };
    }

    /// <summary>
    /// Espessura que a faixa declara à reserva da borda (antes do modo Sempre/SoNoCanto). Compacto:
    /// a da pílula, nunca a da faixa aberta — a faixa aberta flutua por cima das janelas, e abrir ou
    /// fechar não muda a reserva, então o shell não realoca nada.
    /// </summary>
    public static int EspessuraReservada(bool compacto, int espessuraFaixa, int espessuraPilula) =>
        compacto ? Math.Min(Math.Max(0, espessuraFaixa), Math.Max(0, espessuraPilula)) : espessuraFaixa;

    /// <summary>Duração da transição Recolhido↔Aberto, curta o bastante para não atrasar o gesto.</summary>
    public const int TransicaoMs = 180;

    /// <summary>Fração 0–1 já decorrida de uma transição que começou em <paramref name="inicioMs"/>.</summary>
    public static double Fracao(long inicioMs, long agoraMs, int duracaoMs) =>
        duracaoMs <= 0 ? 1.0 : Math.Clamp((agoraMs - inicioMs) / (double)duracaoMs, 0.0, 1.0);

    /// <summary>Ease-out cúbico: parte rápido e desacelera até o alvo, sem solavanco no fim.</summary>
    public static double EaseOutCubic(double t)
    {
        var u = 1.0 - Math.Clamp(t, 0.0, 1.0);
        return 1.0 - u * u * u;
    }

    private static int Lerp(int de, int para, double fracao) => (int)Math.Round(de + (para - de) * fracao);

    /// <summary>Retângulo intermediário entre <paramref name="de"/> e <paramref name="para"/> na fração dada.</summary>
    public static Rectangle Interpolar(Rectangle de, Rectangle para, double fracao) => new(
        Lerp(de.X, para.X, fracao), Lerp(de.Y, para.Y, fracao),
        Lerp(de.Width, para.Width, fracao), Lerp(de.Height, para.Height, fracao));

    /// <summary>
    /// Retângulo da janela da pílula, na área em coordenadas locais, para o recorte arredondado: o
    /// lado encostado na borda é estendido para fora da janela, para só os cantos de fora serem
    /// arredondados.
    /// </summary>
    public static Rectangle ContornoLocal(Size janela, BordaTela borda, int raio)
    {
        var e = Math.Max(1, raio) * 2;
        return borda switch
        {
            BordaTela.Topo => new Rectangle(0, -e, janela.Width, janela.Height + e),
            BordaTela.Base => new Rectangle(0, 0, janela.Width, janela.Height + e),
            BordaTela.Esquerda => new Rectangle(-e, 0, janela.Width + e, janela.Height),
            _ => new Rectangle(0, 0, janela.Width + e, janela.Height),
        };
    }
}
