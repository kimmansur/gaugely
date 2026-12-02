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

/// <summary>Fork: a geometria do modo compacto, pura, para toda borda ser testável.</summary>
internal static class CompactoMath
{
    public const double EspessuraPilula = 7;    // px a 96 dpi, antes da escala da faixa
    public const double ComprimentoPilula = 44;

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
