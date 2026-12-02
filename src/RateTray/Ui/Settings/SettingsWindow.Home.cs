using RateTray.Localization;
using RateTray.Model;

namespace RateTray.Ui.Settings;

public sealed partial class SettingsWindow
{
    // ------------------------------------------------------------------ início

    /// <summary>
    /// Fork: resumo somente de leitura. Por serviço, a última leitura que o app já tem (a mesma que
    /// o cartão do serviço mostra, de quando a janela abriu: não se atualiza com consultas
    /// posteriores), sem nenhuma consulta de rede feita por esta janela; e atalhos
    /// para as outras páginas.
    /// </summary>
    private Control HomePage()
    {
        var (page, stack) = NewPage(Loc.T("settings.nav.home"), Loc.T("settings.home.subtitle"));

        var services = Section(stack, Loc.T("settings.nav.services"));
        foreach (var info in Tracks)
        {
            var name = info.Group;
            Row(services, name, HomeStatus(info, name, _results.FirstOrDefault(r => r.Group == info.Group)));
        }

        var go = Section(stack, Loc.T("settings.home.shortcuts"));
        foreach (var target in SettingsNavModel.Sidebar.Skip(1))
        {
            var destination = target;
            var open = Styled.Secondary(new Button { Text = Loc.T("settings.home.open") }, _theme);
            open.Click += (_, _) => ShowNav(NavFor(destination));
            Row(go, PageTitle(destination), open);
        }

        return page;
    }

    /// <summary>Uma linha de estado: desligado, aguardando, erro ou a leitura mais cheia com a hora de zerar.</summary>
    private Label HomeStatus(TrackInfo info, string name, ProviderResult? result)
    {
        var color = _theme.Muted;
        string text;
        if (!info.GetEnabled(_draft))
        {
            text = Loc.T("settings.status.off");
        }
        else if (result is null || result.Readings.Count == 0)
        {
            var needsKey = info.VaultService is { } vault && !HasKey(vault);
            text = result?.Error ?? Loc.T(needsKey ? "settings.status.noKey" : "settings.status.waiting");
            if (result?.Error is not null) color = _theme.Bad;
        }
        else
        {
            var main = result.Readings.OrderByDescending(r => r.IsInformational ? -1 : r.Percent).First();
            text = Describe(main);
            var reset = main.ResetText();
            if (reset.Length > 0) text += "  ·  " + reset;
            // A consulta falhou e o valor é o último que deu certo: dizer isso, como o cartão de Serviços.
            if (result.Error is { Length: > 0 } error) text += "\n" + Loc.T("settings.home.cachedError", error);
            color = result.Error is { Length: > 0 } ? _theme.Bad
                : main.IsInformational ? _theme.Text
                : main.Percent >= _draft.Thresholds.Critical ? _theme.Bad
                : main.Percent >= _draft.Thresholds.Warn ? Color.FromArgb(240, 169, 59) : _theme.Text;
        }

        return new Label
        {
            Text = text,
            AutoSize = true,
            ForeColor = color,
            MaximumSize = new Size(Shapes.Scale(this, 460), 0),
            AccessibleName = $"{name}: {text}",
        };
    }
}
