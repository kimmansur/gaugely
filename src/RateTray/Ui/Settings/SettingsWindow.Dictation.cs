using RateTray.Dictation;
using RateTray.Localization;

namespace RateTray.Ui.Settings;

public sealed partial class SettingsWindow
{
    private CancellationTokenSource? _modelDownload;

    private Control DictationPage()
    {
        var (page, stack) = NewPage(Loc.T("settings.nav.dictation"), Loc.T("dictation.subtitle"));
        var options = _draft.Dictation;
        var general = Section(stack, null);
        Row(general, Loc.T("dictation.enabled"), Toggle(null, options.Enabled, v => options.Enabled = v), Loc.T("dictation.enabledHint"));
        Row(general, Loc.T("dictation.shortcut"), Choice(
            [("Ctrl+Win", "Ctrl+Win"), ("Ctrl+Alt", "Ctrl+Alt")], options.Shortcut, v => options.Shortcut = v));
        Row(general, Loc.T("dictation.language"), Choice(
            [("pt", Loc.T("dictation.pt")), ("auto", Loc.T("dictation.auto"))], options.Language, v => options.Language = v));

        var models = Section(stack, Loc.T("dictation.models"), Loc.T("dictation.modelsHint"));
        foreach (var model in WhisperModels.All)
        {
            var card = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Dock = DockStyle.Top };
            var selected = new RadioButton
            {
                Text = $"{model.Name} · {model.Bytes / 1024 / 1024} MiB · {Loc.T("dictation.multilingual")}" +
                    (model.Recommended ? $" · {Loc.T("dictation.recommended")}" : ""),
                AutoSize = true,
                Checked = options.Model == model.Id,
            };
            selected.CheckedChanged += (_, _) => { if (selected.Checked) options.Model = model.Id; };
            card.Controls.Add(selected);
            var status = new Label { AutoSize = true, Text = File.Exists(WhisperModels.PathFor(model)) ? Loc.T("dictation.ready") : "" };
            var download = new Button { Text = Loc.T("dictation.download"), AutoSize = true };
            var cancel = new Button { Text = Loc.T("dictation.cancel"), AutoSize = true, Enabled = false };
            var delete = new Button { Text = Loc.T("dictation.delete"), AutoSize = true, Enabled = File.Exists(WhisperModels.PathFor(model)) };
            download.Click += async (_, _) =>
            {
                if (_modelDownload is not null) return;
                _modelDownload = new CancellationTokenSource();
                download.Enabled = false;
                cancel.Enabled = true;
                try
                {
                    var progress = new Progress<double>(p => { if (!status.IsDisposed) status.Text = $"{p:P0}"; });
                    await ModelDownloader.DownloadAsync(model, progress, _modelDownload.Token);
                    if (IsDisposed || status.IsDisposed) return;
                    status.Text = Loc.T("dictation.ready");
                    delete.Enabled = true;
                }
                catch (OperationCanceledException) { if (!status.IsDisposed) status.Text = Loc.T("dictation.cancelled"); }
                catch (Exception ex) { if (!status.IsDisposed) status.Text = Loc.T("dictation.error", ex.Message); }
                finally
                {
                    _modelDownload.Dispose();
                    _modelDownload = null;
                    if (!download.IsDisposed) download.Enabled = true;
                    if (!cancel.IsDisposed) cancel.Enabled = false;
                }
            };
            cancel.Click += (_, _) => _modelDownload?.Cancel();
            delete.Click += (_, _) =>
            {
                try { File.Delete(WhisperModels.PathFor(model)); status.Text = ""; delete.Enabled = false; }
                catch (Exception ex) { status.Text = Loc.T("dictation.error", ex.Message); }
            };
            card.Controls.Add(download);
            card.Controls.Add(cancel);
            card.Controls.Add(delete);
            card.Controls.Add(status);
            Wide(models, card);
        }
        Disposed += (_, _) => _modelDownload?.Cancel();
        return page;
    }
}
