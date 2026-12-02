using System.Drawing;
using RateTray.Configuration;
using RateTray.Ui;
using Xunit;

namespace RateTray.Tests;

/// <summary>Modo compacto do Notch: máquina de estados com relógio injetado e geometria da pílula.</summary>
public class ForkNotchCompactoTests
{
    private static readonly Point P = new(500, 3);
    private static readonly Point Longe = new(900, 400);

    private static CompactoMaquina Nova(int atraso = 700) => new() { AtrasoAbrirMs = atraso };

    // ------------------------------------------------------------ abrir

    [Fact]
    public void Comeca_Recolhida()
    {
        var m = Nova();
        Assert.Equal(EstadoCompacto.Recolhido, m.Estado);
        Assert.True(m.EmPilula);
        Assert.False(m.Atualizar(AlvoCursor.Fora, Longe, false, 0));
    }

    [Fact]
    public void Entrar_na_pilula_comeca_a_espera_e_so_abre_depois_do_atraso()
    {
        var m = Nova(700);
        Assert.True(m.Atualizar(AlvoCursor.Dentro, P, false, 1000));
        Assert.Equal(EstadoCompacto.Abrindo, m.Estado);
        Assert.False(m.Atualizar(AlvoCursor.Dentro, P, false, 1699));
        Assert.Equal(EstadoCompacto.Abrindo, m.Estado);
        Assert.True(m.EmPilula);
        Assert.True(m.Atualizar(AlvoCursor.Dentro, P, false, 1700));
        Assert.Equal(EstadoCompacto.Aberto, m.Estado);
        Assert.False(m.EmPilula);
    }

    [Fact]
    public void Passar_rapido_nao_abre()
    {
        var m = Nova(700);
        m.Atualizar(AlvoCursor.Dentro, P, false, 0);
        m.Atualizar(AlvoCursor.Dentro, new Point(P.X + 5, P.Y), false, 100);   // ainda andando
        m.Atualizar(AlvoCursor.Fora, Longe, false, 200);                      // saiu
        Assert.Equal(EstadoCompacto.Recolhido, m.Estado);
        m.Atualizar(AlvoCursor.Fora, Longe, false, 5000);
        Assert.Equal(EstadoCompacto.Recolhido, m.Estado);
    }

    [Fact]
    public void Mexer_na_pilula_reinicia_a_espera()
    {
        var m = Nova(700);
        m.Atualizar(AlvoCursor.Dentro, P, false, 0);
        m.Atualizar(AlvoCursor.Dentro, new Point(P.X + 10, P.Y), false, 600);   // mexeu: recomeça em 600
        m.Atualizar(AlvoCursor.Dentro, new Point(P.X + 10, P.Y), false, 1200);
        Assert.Equal(EstadoCompacto.Abrindo, m.Estado);                         // só 600 ms parado
        m.Atualizar(AlvoCursor.Dentro, new Point(P.X + 10, P.Y), false, 1300);
        Assert.Equal(EstadoCompacto.Aberto, m.Estado);
    }

    [Fact]
    public void Tremida_dentro_da_tolerancia_nao_reinicia()
    {
        var m = Nova(700).with0();
        m.Atualizar(AlvoCursor.Dentro, P, false, 0);
        m.Atualizar(AlvoCursor.Dentro, new Point(P.X + 2, P.Y + 1), false, 400);
        m.Atualizar(AlvoCursor.Dentro, new Point(P.X - 1, P.Y), false, 700);
        Assert.Equal(EstadoCompacto.Aberto, m.Estado);
    }

    [Theory]
    [InlineData(100, 500)]    // abaixo do mínimo: vale 500
    [InlineData(5000, 1000)]  // acima do máximo: vale 1000
    [InlineData(800, 800)]
    public void Atraso_fica_na_faixa_de_500_a_1000(int configurado, int efetivo)
    {
        var m = Nova(configurado);
        m.Atualizar(AlvoCursor.Dentro, P, false, 0);
        m.Atualizar(AlvoCursor.Dentro, P, false, efetivo - 1);
        Assert.Equal(EstadoCompacto.Abrindo, m.Estado);
        m.Atualizar(AlvoCursor.Dentro, P, false, efetivo);
        Assert.Equal(EstadoCompacto.Aberto, m.Estado);
    }

    [Fact]
    public void Clique_abre_na_hora_e_e_no_op_se_ja_aberta()
    {
        var m = Nova();
        Assert.True(m.AbrirJa());
        Assert.Equal(EstadoCompacto.Aberto, m.Estado);
        Assert.False(m.AbrirJa());
    }

    // ------------------------------------------------------------ fechar

    private static CompactoMaquina Aberta()
    {
        var m = Nova(700);
        m.Atualizar(AlvoCursor.Dentro, P, false, 0);
        m.Atualizar(AlvoCursor.Dentro, P, false, 700);
        Assert.Equal(EstadoCompacto.Aberto, m.Estado);
        return m;
    }

    [Fact]
    public void Sair_da_faixa_fecha_so_depois_da_tolerancia()
    {
        var m = Aberta();
        m.Atualizar(AlvoCursor.Fora, Longe, false, 1000);
        Assert.Equal(EstadoCompacto.Fechando, m.Estado);
        Assert.False(m.EmPilula);   // ainda aberta durante a tolerância
        m.Atualizar(AlvoCursor.Fora, Longe, false, 1000 + CompactoMaquina.FechaMs - 1);
        Assert.Equal(EstadoCompacto.Fechando, m.Estado);
        m.Atualizar(AlvoCursor.Fora, Longe, false, 1000 + CompactoMaquina.FechaMs);
        Assert.Equal(EstadoCompacto.Recolhido, m.Estado);
        Assert.True(m.EmPilula);
    }

    [Fact]
    public void Voltar_durante_a_tolerancia_nao_pisca()
    {
        var m = Aberta();
        m.Atualizar(AlvoCursor.Fora, Longe, false, 1000);
        m.Atualizar(AlvoCursor.Dentro, P, false, 1200);
        Assert.Equal(EstadoCompacto.Aberto, m.Estado);
        m.Atualizar(AlvoCursor.Dentro, P, false, 5000);
        Assert.Equal(EstadoCompacto.Aberto, m.Estado);
    }

    [Fact]
    public void Voltar_comeca_a_tolerancia_do_zero_na_proxima_saida()
    {
        var m = Aberta();
        m.Atualizar(AlvoCursor.Fora, Longe, false, 1000);
        m.Atualizar(AlvoCursor.Dentro, P, false, 1300);
        m.Atualizar(AlvoCursor.Fora, Longe, false, 1350);
        m.Atualizar(AlvoCursor.Fora, Longe, false, 1350 + CompactoMaquina.FechaMs - 1);
        Assert.Equal(EstadoCompacto.Fechando, m.Estado);   // conta de 1350, não de 1000
    }

    [Fact]
    public void Menu_ou_detalhes_abertos_seguram_a_faixa()
    {
        var m = Aberta();
        m.Atualizar(AlvoCursor.Fora, Longe, true, 1000);
        m.Atualizar(AlvoCursor.Fora, Longe, true, 60_000);
        Assert.Equal(EstadoCompacto.Aberto, m.Estado);
        // soltou: a tolerância começa agora, não de quando o cursor saiu
        m.Atualizar(AlvoCursor.Fora, Longe, false, 60_100);
        Assert.Equal(EstadoCompacto.Fechando, m.Estado);
        m.Atualizar(AlvoCursor.Fora, Longe, false, 60_100 + CompactoMaquina.FechaMs);
        Assert.Equal(EstadoCompacto.Recolhido, m.Estado);
    }

    [Fact]
    public void Segurar_durante_o_fechamento_volta_a_aberto()
    {
        var m = Aberta();
        m.Atualizar(AlvoCursor.Fora, Longe, false, 1000);
        m.Atualizar(AlvoCursor.Fora, Longe, true, 1100);
        Assert.Equal(EstadoCompacto.Aberto, m.Estado);
    }

    [Fact]
    public void Reiniciar_volta_a_recolhida()
    {
        var m = Aberta();
        m.Reiniciar();
        Assert.Equal(EstadoCompacto.Recolhido, m.Estado);
    }

    // ------------------------------------------------------------ geometria

    private static readonly Rectangle Monitor = new(0, 0, 1920, 1080);

    // Faixa aberta como o CalculateNotchLayout a entrega: rente à borda, centrada em 500 px.
    private static Rectangle FaixaAberta(BordaTela b) => b switch
    {
        BordaTela.Topo => new Rectangle(500, 0, 250, 66),
        BordaTela.Base => new Rectangle(500, 1080 - 66, 250, 66),
        BordaTela.Esquerda => new Rectangle(0, 400, 66, 250),
        _ => new Rectangle(1920 - 66, 400, 66, 250),
    };

    [Theory]
    [InlineData(BordaTela.Topo)]
    [InlineData(BordaTela.Base)]
    [InlineData(BordaTela.Esquerda)]
    [InlineData(BordaTela.Direita)]
    public void Pilula_fica_dentro_da_faixa_colada_na_borda_e_centrada(BordaTela borda)
    {
        var faixa = FaixaAberta(borda);
        var p = CompactoMath.Pilula(faixa, borda, 7, 44);
        Assert.True(faixa.Contains(p));
        var horizontal = borda is BordaTela.Topo or BordaTela.Base;
        Assert.Equal(7, horizontal ? p.Height : p.Width);
        Assert.Equal(44, horizontal ? p.Width : p.Height);
        switch (borda)
        {
            case BordaTela.Topo: Assert.Equal(Monitor.Top, p.Top); break;
            case BordaTela.Base: Assert.Equal(Monitor.Bottom, p.Bottom); break;
            case BordaTela.Esquerda: Assert.Equal(Monitor.Left, p.Left); break;
            default: Assert.Equal(Monitor.Right, p.Right); break;
        }
        var cf = new Point(faixa.Left + faixa.Width / 2, faixa.Top + faixa.Height / 2);
        var cp = new Point(p.Left + p.Width / 2, p.Top + p.Height / 2);
        if (horizontal) Assert.True(Math.Abs(cf.X - cp.X) <= 1); else Assert.True(Math.Abs(cf.Y - cp.Y) <= 1);
    }

    [Fact]
    public void Pilula_nunca_passa_da_faixa()
    {
        var faixa = new Rectangle(0, 0, 30, 4);
        var p = CompactoMath.Pilula(faixa, BordaTela.Topo, 7, 44);
        Assert.True(faixa.Contains(p));
    }

    [Theory]
    [InlineData(BordaTela.Topo)]
    [InlineData(BordaTela.Base)]
    [InlineData(BordaTela.Esquerda)]
    [InlineData(BordaTela.Direita)]
    public void Cursor_na_pilula_continua_dentro_da_faixa_quando_ela_abre(BordaTela borda)
    {
        var faixa = FaixaAberta(borda);
        var p = CompactoMath.Pilula(faixa, borda, 7, 44);
        var cursor = new Point(p.Left + p.Width / 2, p.Top + p.Height / 2);
        Assert.True(faixa.Contains(cursor));
    }

    // ------------------------------------------------------------ reserva

    [Theory]
    [InlineData(true, 66, 7, 7)]      // compacto: a da pílula, nunca a da faixa
    [InlineData(true, 4, 7, 4)]       // faixa mais fina que a pílula: não reserva mais que a faixa
    [InlineData(true, 66, 0, 0)]
    [InlineData(true, -3, 7, 0)]
    [InlineData(false, 66, 7, 66)]    // desligado: idêntico ao de antes
    public void EspessuraReservada(bool compacto, int faixa, int pilula, int esperado) =>
        Assert.Equal(esperado, CompactoMath.EspessuraReservada(compacto, faixa, pilula));

    [Theory]
    [InlineData(BordaTela.Topo, ReservaModo.Sempre, true)]
    [InlineData(BordaTela.Topo, ReservaModo.SoNoCanto, true)]
    [InlineData(BordaTela.Topo, ReservaModo.SoNoCanto, false)]
    [InlineData(BordaTela.Direita, ReservaModo.Sempre, false)]
    public void Reserva_compacta_independe_de_abrir_e_fechar(BordaTela borda, ReservaModo modo, bool noCanto)
    {
        // O pedido ao shell sai só da espessura da pílula; abrir e fechar não entra na conta, então
        // o retângulo é o mesmo em todos os estados da máquina e o SetPosGuarda nunca vê pedido novo.
        var pedidos = new HashSet<Rectangle>();
        var guarda = new SetPosGuarda();
        var m = Nova(700);
        var t = 0L;
        for (var ciclo = 0; ciclo < 20; ciclo++)
        {
            foreach (var (alvo, dt) in new[] { (AlvoCursor.Dentro, 0), (AlvoCursor.Dentro, 700), (AlvoCursor.Fora, 0), (AlvoCursor.Fora, 400) })
            {
                t += dt + 1;
                m.Atualizar(alvo, alvo == AlvoCursor.Dentro ? P : Longe, false, t);
                var espessura = AppBarMath.EspessuraReserva(modo, noCanto, CompactoMath.EspessuraReservada(true, 66, 7));
                var pedido = AppBarMath.Fit(AppBarMath.Request(Monitor, borda, espessura), borda, espessura);
                pedidos.Add(pedido);
                if (guarda.Decidir(pedido, t) == SetPosDecisao.Enviar) guarda.Registrar(pedido, pedido, t);
            }
        }
        Assert.Single(pedidos);
        Assert.True(guarda.UltimoConcedido is not null);
        // um único SETPOS para todos os abrir/fechar
        var contador = new SetPosGuarda();
        var envios = 0;
        foreach (var p in pedidos.Concat(Enumerable.Repeat(pedidos.First(), 50)))
            if (contador.Decidir(p, envios * 10L) == SetPosDecisao.Enviar) { contador.Registrar(p, p, envios * 10L); envios++; }
        Assert.Equal(1, envios);
    }

    [Fact]
    public void Faixa_aberta_dentro_da_reserva_compacta_encosta_na_borda()
    {
        // A área da faixa com reserva fina tem a face externa na borda do monitor: a faixa aberta, mais
        // grossa que a reserva, flutua por cima e continua rente à borda.
        var areaUtil = new Rectangle(0, 7, 1920, 1033);
        var reservado = AppBarMath.Fit(AppBarMath.Request(Monitor, BordaTela.Topo, 7), BordaTela.Topo, 7);
        var area = AppBarMath.LayoutArea(areaUtil, BordaTela.Topo, reservado);
        var layout = WidgetForm.CalculateNotchLayout(BordaTela.Topo, 1.0, 0.5, 3, area, 96);
        Assert.Equal(0, layout.WidgetBounds.Top);
        Assert.True(layout.WidgetBounds.Height > 7);
    }

    // ------------------------------------------------------------ configuração

    [Fact]
    public void Padroes_desligado_e_700ms()
    {
        var w = new WidgetOptions();
        Assert.False(w.Compacto);
        Assert.Equal(700, w.CompactoAtrasoMs);
    }

    [Theory]
    [InlineData(0, 500)]
    [InlineData(499, 500)]
    [InlineData(750, 750)]
    [InlineData(1001, 1000)]
    [InlineData(int.MaxValue, 1000)]
    public void Normalize_prende_o_atraso(int lido, int esperado)
    {
        var w = new WidgetOptions { CompactoAtrasoMs = lido };
        Assert.Equal(esperado, w.Normalize().CompactoAtrasoMs);
    }
}

internal static class CompactoMaquinaTestExt
{
    // tolerância explícita nos testes que dependem dela
    public static CompactoMaquina with0(this CompactoMaquina m)
    {
        m.ToleranciaPx = 3;
        return m;
    }
}
