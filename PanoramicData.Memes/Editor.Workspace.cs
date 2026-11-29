using Microsoft.JSInterop;
using PanoramicData.Memes.Core;

namespace PanoramicData.Memes;

public partial class Editor
{
	private string _workspaceMode = "source";
	private int _captionPage;
	private int _sourcePageSize = 4;
	private int _historyPage;
	private bool _workspaceSized;
	private int _captionPageSize = 4;
	private int CaptionPageCount => Math.Max(1, (_captions.Count + _captionPageSize - 1) / _captionPageSize);
	private int CurrentCaptionPage => Math.Min(_captionPage, CaptionPageCount - 1);
	private IEnumerable<Caption> VisibleCaptions => _captions.Skip(CurrentCaptionPage * _captionPageSize).Take(_captionPageSize);
	private async Task SetWorkspaceModeAsync(string mode)
	{
		_workspaceMode = mode;
		_workspaceSized = true;
		if (mode == "projects" && _sessionsReady) { await ShowSessionsAsync().ConfigureAwait(true); }
	}
	private void PreviousCaptionPage() => _captionPage = Math.Max(0, CurrentCaptionPage - 1);
	private void NextCaptionPage() => _captionPage = Math.Min(CaptionPageCount - 1, CurrentCaptionPage + 1);

	/// <summary>Fits caption pagination to the available viewport height.</summary>
	[JSInvokable]
	public Task WorkspaceSizeChanged(double height, double width)
	{
		if (!_workspaceSized)
		{
			_workspaceMode = width > 780 && height > 800 ? "captions" : "source";
			_workspaceSized = true;
		}
		_captionPageSize = Math.Clamp((int)((width > 780 ? height / 2 - 400 : height - 520) / 44), 1, 24);
		_sourcePageSize = Math.Clamp((int)(((width > 780 ? height / 2 : height) - 330) / 44), 1, 24);
		FollowSourcePage();
		var selectedIndex = _selected is null ? -1 : _captions.IndexOf(_selected);
		if (selectedIndex >= 0)
		{
			_captionPage = selectedIndex / _captionPageSize;
		}
		return InvokeAsync(StateHasChanged);
	}
}
