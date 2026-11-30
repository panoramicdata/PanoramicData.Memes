using Microsoft.JSInterop;
using PanoramicData.Memes.Core;

namespace PanoramicData.Memes;

public partial class Editor
{
	private string _workspaceMode = "source";
	private int _historyPage;
	private bool _workspaceSized;
	private int _captionPageSize = 4;
	private async Task SetWorkspaceModeAsync(string mode)
	{
		_workspaceMode = mode;
		_workspaceSized = true;
		if (mode == "export") { await LoadExportVersionsAsync().ConfigureAwait(true); }
		if (mode == "projects" && _sessionsReady) { await ShowSessionsAsync().ConfigureAwait(true); }
	}

	/// <summary>Fits session and export-history pagination to the available viewport height.</summary>
	[JSInvokable]
	public Task WorkspaceSizeChanged(double height, double width)
	{
		if (!_workspaceSized)
		{
			_workspaceMode = width > 780 && height > 800 ? "captions" : "source";
			_workspaceSized = true;
		}
		_captionPageSize = Math.Clamp((int)((width > 780 ? height / 2 - 400 : height - 520) / 44), 1, 24);
		return InvokeAsync(StateHasChanged);
	}
}
