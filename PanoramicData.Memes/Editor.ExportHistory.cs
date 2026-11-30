using Microsoft.JSInterop;
using PanoramicData.Memes.Core;

namespace PanoramicData.Memes;

public partial class Editor
{
	private ExportVersion[] _exportVersions = [];
	private Guid? _selectedExportVersion;
	private int _versionPage;
	private async Task LoadExportVersionsAsync()
	{
		if (_module is null) { return; }
		try
		{
			_exportVersions = await _module.InvokeAsync<ExportVersion[]>("listExports", _sessionId).ConfigureAwait(true) ?? [];
			_versionPage = Math.Min(_versionPage, Math.Max(0, (_exportVersions.Length - 1) / _captionPageSize));
		}
		catch (JSException exception) { await BrowserError(exception.Message).ConfigureAwait(true); }
	}
	private async Task OpenExportVersionAsync(ExportVersion version)
	{
		if (_busy || _module is null) { return; }
		await WorkAsync("Opening export version…", async _ =>
		{
			await SaveCurrentSessionAsync().ConfigureAwait(true);
			await RestoreSessionAsync(_sessionId, version.ProjectJson).ConfigureAwait(true);
			_workspaceMode = "export";
			await DisplayExportVersionAsync(version).ConfigureAwait(true);
			await LoadExportVersionsAsync().ConfigureAwait(true);
		}).ConfigureAwait(true);
	}
	private async Task DisplayExportVersionAsync(ExportVersion version)
	{
		try
		{
			_download = await _module!.InvokeAsync<string>("openExportVersion", version.Id).ConfigureAwait(true);
			_downloadFormat = version.File.Format;
			_downloadCreatedAt = version.CreatedAt;
			_downloadSize = FormattableString.Invariant($"{version.File.Size / 1_000_000.0:0.00} MB · {version.File.Width}px · {version.File.FramesPerSecond}fps · {version.CreatedAt.ToLocalTime():g}");
			_downloadPreviewError = false;
			_selectedExportVersion = version.Id;
			_exportView = "result";
		}
		catch (JSException exception) { throw new InvalidOperationException(exception.Message, exception); }
	}
	private async Task RegenerateExportVersionAsync(ExportVersion version)
	{
		await OpenExportVersionAsync(version).ConfigureAwait(true);
		if (_error || _awaitingLocalFile) { return; }
		await ExportAsync().ConfigureAwait(true);
	}
}
