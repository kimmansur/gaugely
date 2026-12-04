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
    public void Pedido_de_reserva_compacto_e_o_mesmo_em_todo_ciclo(BordaTela borda, ReservaModo modo, bool noCanto)
    {
        // Prova só a CONTA: o pedido ao shell sai da espessura da pílula, sem entrada de estado da
        // máquina, então é o mesmo retângulo em todo ciclo e o SetPosGuarda manda um único SETPOS.
        // Que o caminho real de abrir/fechar nem chega à AppBar é o teste estrutural abaixo
        // (Abrir_e_fechar_nao_passam_pela_reserva).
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

    // ------------------------------------------------------------ troca de modo (rodada 1 do Hermes)

    [Fact]
    public void Sair_do_compacto_com_a_faixa_aberta_volta_a_pilula()
    {
        // Notch compacto aberto → Flutuante (ou opção desligada) → Notch compacto: começa na pílula.
        var m = Nova(700);
        m.AbrirJa();
        Assert.Equal(EstadoCompacto.Aberto, m.Estado);
        Assert.False(m.Sincronizar(compactoAtivo: false));
        Assert.Equal(EstadoCompacto.Recolhido, m.Estado);
        Assert.False(m.Sincronizar(compactoAtivo: true));   // de volta: recolhida, timer pode parar
        Assert.True(m.EmPilula);
    }

    [Theory]
    [InlineData((int)EstadoCompacto.Abrindo)]
    [InlineData((int)EstadoCompacto.Aberto)]
    [InlineData((int)EstadoCompacto.Fechando)]
    public void Relayout_no_compacto_mantem_o_estado_e_o_timer(int estadoInt)   // int: EstadoCompacto é internal e o teste é public
    {
        var estado = (EstadoCompacto)estadoInt;
        var m = Nova(700);
        Levar(m, estado);
        Assert.True(m.Sincronizar(compactoAtivo: true));
        Assert.Equal(estado, m.Estado);
    }

    [Theory]
    [InlineData((int)EstadoCompacto.Abrindo)]
    [InlineData((int)EstadoCompacto.Aberto)]
    [InlineData((int)EstadoCompacto.Fechando)]
    public void Qualquer_estado_fora_do_compacto_reinicia(int estadoInt)   // int: EstadoCompacto é internal e o teste é public
    {
        var estado = (EstadoCompacto)estadoInt;
        var m = Nova(700);
        Levar(m, estado);
        Assert.False(m.Sincronizar(compactoAtivo: false));
        Assert.Equal(EstadoCompacto.Recolhido, m.Estado);
    }

    private static void Levar(CompactoMaquina m, EstadoCompacto estado)
    {
        m.Atualizar(AlvoCursor.Dentro, P, false, 0);                       // Abrindo
        if (estado == EstadoCompacto.Abrindo) { Assert.Equal(estado, m.Estado); return; }
        m.Atualizar(AlvoCursor.Dentro, P, false, 700);                     // Aberto
        if (estado == EstadoCompacto.Aberto) { Assert.Equal(estado, m.Estado); return; }
        m.Atualizar(AlvoCursor.Fora, Longe, false, 800);                   // Fechando
        Assert.Equal(estado, m.Estado);
    }

    // ------------------------------------------------------------ gesto na pílula

    [Fact]
    public void Clique_na_pilula_abre()
    {
        var g = new GestoPilula();
        g.Pressionar(emPilula: true);
        Assert.Equal(SolturaCompacto.AbrirPilula, g.Soltar(emPilulaAgora: true));
    }

    [Fact]
    public void Pressao_que_comeca_na_pilula_e_atravessa_a_abertura_nao_vira_clique_na_faixa()
    {
        // Pressiona na pílula, segura até o atraso abrir a faixa, solta: sem painel de detalhes.
        var g = new GestoPilula();
        g.Pressionar(emPilula: true);
        Assert.Equal(SolturaCompacto.Consumir, g.Soltar(emPilulaAgora: false));
        // o gesto foi consumido: o próximo clique na faixa aberta é clique normal
        g.Pressionar(emPilula: false);
        Assert.Equal(SolturaCompacto.Normal, g.Soltar(emPilulaAgora: false));
    }

    [Fact]
    public void Clique_na_faixa_aberta_continua_clique()
    {
        var g = new GestoPilula();
        g.Pressionar(emPilula: false);
        Assert.Equal(SolturaCompacto.Normal, g.Soltar(emPilulaAgora: false));
    }

    [Fact]
    public void Cancelar_esquece_a_pressao_na_pilula()
    {
        var g = new GestoPilula();
        g.Pressionar(emPilula: true);
        g.Cancelar();   // opção desligada no meio da pressão
        Assert.Equal(SolturaCompacto.Normal, g.Soltar(emPilulaAgora: false));
    }

    // ------------------------------------------------------------ cartão do hover

    [Fact]
    public void Fora_do_compacto_o_cartao_sai_como_antes()
    {
        Assert.True(VigiaCartao.EsconderAoSairDoAnel(compacto: false, cursorNaFaixa: false));
        Assert.True(VigiaCartao.EsconderAoSairDoAnel(compacto: false, cursorNaFaixa: true));
        var v = new VigiaCartao();
        Assert.False(v.Esconder(false, dentro: true, 0));
        Assert.True(v.Esconder(false, dentro: false, 1));   // sem graça: idêntico ao de antes
    }

    [Fact]
    public void No_compacto_sair_da_faixa_para_o_cartao_nao_esconde()
    {
        Assert.False(VigiaCartao.EsconderAoSairDoAnel(compacto: true, cursorNaFaixa: false));
        var v = new VigiaCartao();
        // atravessa o vão (fora dos dois) por menos que a graça e chega ao cartão
        Assert.False(v.Esconder(true, dentro: false, 1000));
        Assert.False(v.Esconder(true, dentro: false, 1000 + VigiaCartao.GracaMs - 1));
        Assert.False(v.Esconder(true, dentro: true, 1000 + VigiaCartao.GracaMs + 50));
        // fica no cartão o quanto quiser
        Assert.False(v.Esconder(true, dentro: true, 60_000));
        // sai do cartão e da faixa: esconde só depois da graça, contada de novo
        Assert.False(v.Esconder(true, dentro: false, 60_100));
        Assert.True(v.Esconder(true, dentro: false, 60_100 + VigiaCartao.GracaMs));
    }

    [Fact]
    public void No_compacto_anel_para_vao_dentro_da_faixa_esconde_ja()
    {
        // Rodada 2 do Hermes: do anel para uma área vazia da faixa, o cartão do anel anterior não
        // pode ficar preso — o vigia conta a faixa toda como "dentro" e nunca o esconderia.
        Assert.True(VigiaCartao.EsconderAoSairDoAnel(compacto: true, cursorNaFaixa: true));
    }

    // ------------------------------------------------------------ guarda estrutural

    [Fact]
    public void Abrir_e_fechar_nao_passam_pela_reserva()
    {
        // O caminho de abrir/fechar (TickCompacto → AplicarGeometria, e o clique na pílula) não pode
        // chamar a AppBar nem o relayout: qualquer _appBar, Relayout ou RefazerReserva nesses métodos
        // voltaria a mexer na reserva a cada hover. Lê o fonte real do WidgetForm.
        var fonte = File.ReadAllText(Fonte("src/RateTray/Ui/WidgetForm.cs"));
        foreach (var metodo in new[] { "void AplicarGeometria(", "void TickCompacto(", "void SincronizarCompacto(" })
        {
            var corpo = Corpo(fonte, metodo);
            Assert.DoesNotContain("_appBar", corpo);
            Assert.DoesNotContain("Relayout", corpo);
            Assert.DoesNotContain("RefazerReserva", corpo);
        }
        // e o aviso ao shell de que a janela mexeu fica calado durante a troca
        Assert.Contains("if (!_trocandoCompacto) _appBar.Notify(AppBar.AbmWindowPosChanged);", fonte);
    }

    // ------------------------------------------------------------ pílula visível (0.9.7)

    [Fact]
    public void Pilula_cabe_o_logo_e_e_mais_comprida_que_grossa()
    {
        // A 0.9.6 tinha 7 × 44 px, preta e sem contorno: sumia na barra de tarefas escura.
        Assert.True(CompactoMath.LadoLogo((int)CompactoMath.EspessuraPilula, (int)CompactoMath.LogoPilulaFolga) >= CompactoMath.LogoPilulaMinimo);
        Assert.True(CompactoMath.ComprimentoPilula >= 3 * CompactoMath.EspessuraPilula);
        Assert.True(CompactoMath.EspessuraPilula <= 20, "a reserva da pílula continua discreta");
    }

    [Theory]
    [InlineData(0.6, 96)]
    [InlineData(0.6, 120)]
    [InlineData(1.0, 120)]
    [InlineData(1.4, 120)]
    [InlineData(0.6, 168)]
    [InlineData(0.8, 144)]
    [InlineData(1.0, 96)]
    [InlineData(1.0, 192)]
    [InlineData(1.8, 96)]
    [InlineData(1.8, 192)]
    public void Pilula_em_qualquer_escala_e_dpi_tem_logo_legivel(double escala, int dpi)
    {
        // Hermes r1: na escala 0,6 a 96 dpi a pílula ficava com 11 px e o logo com 7 × 7.
        var espessura = CompactoMath.PxPilula(CompactoMath.EspessuraPilula, escala, dpi);
        var folga = CompactoMath.FolgaLogo(espessura, escala, dpi);
        var lado = CompactoMath.LadoLogo(espessura, folga);
        Assert.True(folga >= 1, $"folga {folga}");
        Assert.True(espessura >= Math.Round(CompactoMath.EspessuraPilula * dpi / 96.0), $"espessura {espessura}");
        Assert.True(lado >= CompactoMath.LogoMinimoPx(dpi), $"logo {lado}");
        Assert.True(lado < espessura);
        // e cresce com a escala da faixa acima da nominal
        Assert.True(espessura >= Math.Round(CompactoMath.EspessuraPilula * escala * dpi / 96.0));
    }

    // Renderiza a pílula num bitmap, do jeito que o OnPaint faz, com um logo magenta de teste.
    private static Bitmap Renderizar(BordaTela borda, bool abrindo, double escala = 1.0, int dpi = 96, int? comprimento = null)
    {
        var e = CompactoMath.PxPilula(CompactoMath.EspessuraPilula, escala, dpi);
        var c = comprimento ?? CompactoMath.PxPilula(CompactoMath.ComprimentoPilula, escala, dpi);
        var horizontal = borda is BordaTela.Topo or BordaTela.Base;
        var tamanho = horizontal ? new Size(c, e) : new Size(e, c);
        var bmp = new Bitmap(tamanho.Width, tamanho.Height);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using var logo = new Bitmap(64, 64);
        using (var gl = Graphics.FromImage(logo)) gl.Clear(Color.Magenta);
        var pedidos = new List<int>();
        WidgetForm.DesenharPilula(g, tamanho, borda, abrindo, CompactoMath.FolgaLogo(e, escala, dpi),
            lado => { pedidos.Add(lado); return logo; });
        Assert.Single(pedidos);
        return bmp;
    }

    // O pixel mais claro (canal R) numa faixa de 2 px colada à borda indicada, no meio dela.
    private static int ClaroNaBorda(Bitmap b, BordaTela lado)
    {
        var max = 0;
        for (var k = 0; k < 2; k++)
        {
            var p = lado switch
            {
                BordaTela.Topo => new Point(b.Width / 2, k),
                BordaTela.Base => new Point(b.Width / 2, b.Height - 1 - k),
                BordaTela.Esquerda => new Point(k, b.Height / 2),
                _ => new Point(b.Width - 1 - k, b.Height / 2),
            };
            max = Math.Max(max, b.GetPixel(p.X, p.Y).R);
        }
        return max;
    }

    private static BordaTela Oposta(BordaTela b) => b switch
    {
        BordaTela.Topo => BordaTela.Base,
        BordaTela.Base => BordaTela.Topo,
        BordaTela.Esquerda => BordaTela.Direita,
        _ => BordaTela.Esquerda,
    };

    [Theory]
    [InlineData(BordaTela.Topo)]
    [InlineData(BordaTela.Base)]
    [InlineData(BordaTela.Esquerda)]
    [InlineData(BordaTela.Direita)]
    public void Pilula_tem_contorno_so_nos_lados_de_fora(BordaTela borda)
    {
        using var b = Renderizar(borda, abrindo: false);
        var fundo = WidgetForm.PilulaCor.R;
        // lado colado na borda da tela: sem contorno
        Assert.True(ClaroNaBorda(b, borda) <= fundo + 4, $"lado colado {ClaroNaBorda(b, borda)}");
        // lado oposto: contorno inteiro, não cortado
        Assert.True(ClaroNaBorda(b, Oposta(borda)) >= fundo + 15, $"lado de fora {ClaroNaBorda(b, Oposta(borda))}");
        // as duas pontas ao longo da borda também têm contorno
        var pontas = borda is BordaTela.Topo or BordaTela.Base
            ? new[] { BordaTela.Esquerda, BordaTela.Direita }
            : new[] { BordaTela.Topo, BordaTela.Base };
        foreach (var p in pontas)
            Assert.True(ClaroNaBorda(b, p) >= fundo + 15, $"ponta {p} {ClaroNaBorda(b, p)}");
    }

    [Theory]
    [InlineData(BordaTela.Topo, 0.6, 96)]
    [InlineData(BordaTela.Base, 1.0, 144)]
    [InlineData(BordaTela.Esquerda, 1.8, 96)]
    [InlineData(BordaTela.Direita, 0.6, 192)]
    public void Pilula_desenha_o_logo_centrado_e_inteiro(BordaTela borda, double escala, int dpi)
    {
        using var b = Renderizar(borda, abrindo: false, escala, dpi);
        var e = Math.Min(b.Width, b.Height);
        var lado = CompactoMath.LadoLogo(e, CompactoMath.FolgaLogo(e, escala, dpi));
        var x0 = (b.Width - lado) / 2;
        var y0 = (b.Height - lado) / 2;
        static bool Magenta(Color c) => c.R > 200 && c.B > 200 && c.G < 60;
        // os quatro cantos internos do quadrado do logo e o centro são do logo: nada cortado
        foreach (var (x, y) in new[] { (x0 + 1, y0 + 1), (x0 + lado - 2, y0 + 1), (x0 + 1, y0 + lado - 2), (x0 + lado - 2, y0 + lado - 2), (b.Width / 2, b.Height / 2) })
            Assert.True(Magenta(b.GetPixel(x, y)), $"({x},{y}) = {b.GetPixel(x, y)}");
        // e fora do quadrado, no eixo comprido, é fundo
        var fora = b.Width > b.Height ? new Point(Math.Max(1, x0 - 3), b.Height / 2) : new Point(b.Width / 2, Math.Max(1, y0 - 3));
        Assert.False(Magenta(b.GetPixel(fora.X, fora.Y)));
    }

    [Theory]
    [InlineData(BordaTela.Topo)]
    [InlineData(BordaTela.Base)]
    [InlineData(BordaTela.Esquerda)]
    [InlineData(BordaTela.Direita)]
    public void Pilula_limitada_a_faixa_curta_ainda_tem_contorno_e_logo(BordaTela borda)
    {
        // Hermes r2: na escala 0,6 a faixa aberta tem ~68 px ao longo da borda e Pilula() corta os
        // 72 nominais. O desenho no tamanho efetivo continua com contorno nas pontas e logo inteiro.
        var horizontal = borda is BordaTela.Topo or BordaTela.Base;
        var faixa = horizontal ? new Rectangle(100, 0, 68, 50) : new Rectangle(0, 100, 50, 68);
        var e = CompactoMath.PxPilula(CompactoMath.EspessuraPilula, 0.6, 96);
        var pil = CompactoMath.Pilula(faixa, borda, e, CompactoMath.PxPilula(CompactoMath.ComprimentoPilula, 0.6, 96));
        var c = horizontal ? pil.Width : pil.Height;
        Assert.Equal(68, c);
        Assert.True(faixa.Contains(pil));

        using var b = Renderizar(borda, abrindo: false, 0.6, 96, comprimento: c);
        var fundo = WidgetForm.PilulaCor.R;
        Assert.True(ClaroNaBorda(b, borda) <= fundo + 4);
        Assert.True(ClaroNaBorda(b, Oposta(borda)) >= fundo + 15);
        var magenta = b.GetPixel(b.Width / 2, b.Height / 2);
        Assert.True(magenta.R > 200 && magenta.B > 200 && magenta.G < 60);
    }

    [Theory]
    [InlineData(BordaTela.Topo)]
    [InlineData(BordaTela.Direita)]
    public void Contorno_clareia_ao_abrir_e_volta_ao_recolher(BordaTela borda)
    {
        using var recolhida = Renderizar(borda, abrindo: false);
        using var abrindo = Renderizar(borda, abrindo: true);
        using var deVolta = Renderizar(borda, abrindo: false);
        var fora = Oposta(borda);
        Assert.True(ClaroNaBorda(abrindo, fora) > ClaroNaBorda(recolhida, fora) + 20);
        Assert.Equal(ClaroNaBorda(recolhida, fora), ClaroNaBorda(deVolta, fora));
    }

    [Fact]
    public void Entrar_e_sair_de_Abrindo_avisa_mudanca_para_repintar_o_contorno()
    {
        // TickCompacto só chama AplicarGeometria (que invalida) quando Atualizar devolve true.
        var m = Nova();
        Assert.True(m.Atualizar(AlvoCursor.Dentro, P, false, 0));
        Assert.Equal(EstadoCompacto.Abrindo, m.Estado);
        Assert.True(m.Atualizar(AlvoCursor.Fora, Longe, false, 100));
        Assert.Equal(EstadoCompacto.Recolhido, m.Estado);
    }

    [Fact]
    public void Troca_de_estado_e_de_dpi_repintam_a_pilula()
    {
        var fonte = File.ReadAllText(Fonte("src/RateTray/Ui/WidgetForm.cs"));
        // OnPaint desenha a pílula pelo mesmo método que os testes acima renderizam
        Assert.Contains("DesenharPilula(g);", Corpo(fonte, "void OnPaint("));
        // AplicarGeometria (chamada a cada troca Recolhido/Abrindo/Aberta) invalida a janela
        Assert.Contains("Invalidate();", Corpo(fonte, "void AplicarGeometria("));
        // o desenho não mexe na reserva da borda
        var corpo = Corpo(fonte, "static void DesenharPilula(");
        Assert.DoesNotContain("_appBar", corpo);
        Assert.DoesNotContain("Relayout", corpo);
        // o cache do logo é por tamanho: DPI/escala novos refazem o bitmap
        Assert.Contains("atual.Width == lado", Corpo(fonte, "Bitmap? LogoPilula("));
    }

    // ------------------------------------------------------------ transição animada (abrir/fechar)

    [Theory]
    [InlineData(1000, 1000, 0.0)]          // começo
    [InlineData(1000, 1090, 0.5)]          // meio
    [InlineData(1000, 1180, 1.0)]          // fim exato
    [InlineData(1000, 2000, 1.0)]          // depois do fim: presa em 1
    [InlineData(1000, 900, 0.0)]           // antes do começo (relógio não decorrido): presa em 0
    public void Fracao_fica_entre_0_e_1_e_e_proporcional_ao_tempo(long inicio, long agora, double esperado) =>
        Assert.Equal(esperado, CompactoMath.Fracao(inicio, agora, CompactoMath.TransicaoMs), 3);

    [Fact]
    public void EaseOutCubic_comeca_em_0_termina_em_1_e_desacelera()
    {
        Assert.Equal(0.0, CompactoMath.EaseOutCubic(0.0), 6);
        Assert.Equal(1.0, CompactoMath.EaseOutCubic(1.0), 6);
        // ease-out: no meio do tempo já andou mais da metade do caminho (parte rápido, desacelera)
        Assert.True(CompactoMath.EaseOutCubic(0.5) > 0.5);
        Assert.Equal(0.875, CompactoMath.EaseOutCubic(0.5), 3);
        // monotônica: nunca anda para trás
        var anterior = 0.0;
        for (var t = 0.0; t <= 1.0; t += 0.1)
        {
            var atual = CompactoMath.EaseOutCubic(t);
            Assert.True(atual >= anterior);
            anterior = atual;
        }
    }

    [Fact]
    public void EaseOutCubic_fora_de_0_a_1_fica_preso_nas_pontas()
    {
        Assert.Equal(0.0, CompactoMath.EaseOutCubic(-5.0), 6);
        Assert.Equal(1.0, CompactoMath.EaseOutCubic(5.0), 6);
    }

    [Fact]
    public void Interpolar_nas_pontas_e_exatamente_de_e_para_no_meio_e_a_media()
    {
        var de = new Rectangle(0, 0, 10, 20);
        var para = new Rectangle(100, 50, 110, 220);
        Assert.Equal(de, CompactoMath.Interpolar(de, para, 0.0));
        Assert.Equal(para, CompactoMath.Interpolar(de, para, 1.0));
        Assert.Equal(new Rectangle(50, 25, 60, 120), CompactoMath.Interpolar(de, para, 0.5));
    }

    [Fact]
    public void Duracao_da_transicao_e_curta_dentro_do_pedido_pelo_Kim()
    {
        // ~150–220 ms, para não atrasar o gesto mas também não piscar.
        Assert.InRange(CompactoMath.TransicaoMs, 150, 220);
    }

    [Fact]
    public void Transicao_respeita_reduzir_movimento_e_para_o_timer_ao_fim()
    {
        var fonte = File.ReadAllText(Fonte("src/RateTray/Ui/WidgetForm.cs"));
        // Abrir/fechar com a opção do Windows de reduzir movimento desligada pula a animação.
        Assert.Contains("SystemInformation.UIEffectsEnabled", Corpo(fonte, "void AplicarGeometria("));
        // O quadro final para o timer da transição antes de aplicar a forma exata — sem vazar rodando.
        var tick = Corpo(fonte, "void TickTransicao(");
        Assert.Contains("_transicaoTimer.Stop();", tick);
        Assert.Contains("_transicaoAtiva = false;", tick);
        // Trocar de modo (ou desligar o compacto) no meio de uma transição também para o timer.
        Assert.Contains("PararTransicaoForma();", Corpo(fonte, "void SincronizarCompacto("));
        // Dispose não deixa o timer da transição rodando depois da janela fechar.
        Assert.Contains("_transicaoTimer.Dispose();", Corpo(fonte, "void Dispose("));
    }

    [Theory]
    [InlineData("void AplicarGeometria(")]
    [InlineData("void AplicarFormaExata(")]
    [InlineData("void IniciarTransicaoForma(")]
    [InlineData("void AplicarQuadroAnimado(")]
    [InlineData("void TickTransicao(")]
    [InlineData("void PararTransicaoForma(")]
    public void Transicao_animada_tambem_nao_passa_pela_reserva(string metodo)
    {
        // Mesma garantia estrutural de Abrir_e_fechar_nao_passam_pela_reserva, estendida aos métodos
        // novos da transição: nenhum deles pode chamar a AppBar ou forçar um relayout a cada quadro.
        var fonte = File.ReadAllText(Fonte("src/RateTray/Ui/WidgetForm.cs"));
        var corpo = Corpo(fonte, metodo);
        Assert.DoesNotContain("_appBar", corpo);
        Assert.DoesNotContain("Relayout", corpo);
        Assert.DoesNotContain("RefazerReserva", corpo);
    }

    [Fact]
    public void Fechando_continua_desenhando_a_faixa_ate_a_transicao_acabar()
    {
        // OnPaint não pode trocar para a pílula enquanto a transição de fechar ainda encolhe o
        // recorte — senão a pílula apareceria esticada do tamanho da faixa por um instante.
        var fonte = File.ReadAllText(Fonte("src/RateTray/Ui/WidgetForm.cs"));
        Assert.Contains("if (PilulaVisivel)", Corpo(fonte, "void OnPaint("));
        Assert.Contains("private bool PilulaVisivel => EmPilula && !_transicaoAtiva;", fonte);
    }

    private static string Fonte(string relativo)
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, relativo);
            if (File.Exists(p)) return p;
        }
        throw new FileNotFoundException(relativo);
    }

    private static string Corpo(string fonte, string assinatura)
    {
        var i = fonte.IndexOf(assinatura, StringComparison.Ordinal);
        Assert.True(i >= 0, assinatura);
        var abre = fonte.IndexOf('{', i);
        var nivel = 0;
        for (var j = abre; j < fonte.Length; j++)
        {
            if (fonte[j] == '{') nivel++;
            else if (fonte[j] == '}' && --nivel == 0) return fonte[abre..(j + 1)];
        }
        throw new InvalidOperationException(assinatura);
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
