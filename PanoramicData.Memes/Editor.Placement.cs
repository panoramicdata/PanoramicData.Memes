using Microsoft.JSInterop;
using PanoramicData.Memes.Core;

namespace PanoramicData.Memes;

public partial class Editor
{
	private void CaptionPositionChanged(Caption caption) { _selected = caption; caption.CopyTo(_appearance); }
	private void SelectSourceClipCaptions()
	{
		_sourceSelection.Clear();
		_sourceSelection.UnionWith(_sourceCaptions.Where(SourceOverlapsClip).Select(cue => cue.Id));
	}
	private async Task TogglePreviewLoopAsync() { LoopPreview = !LoopPreview; await PreviewLoopChangedAsync().ConfigureAwait(true); }
	/// <summary>Moves or resizes a custom caption using video-relative percentages.</summary>
	[JSInvokable]
	public async Task UpdateCaptionPlacement(Guid id, double x, double y, double width)
	{
		var caption = _captions.FirstOrDefault(item => item.Id == id);
		if (_busy || caption?.Position != CaptionPosition.Custom || !double.IsFinite(x) || !double.IsFinite(y) || !double.IsFinite(width)) { return; }
		caption.XPercent = Math.Clamp(x, 0, 100);
		caption.YPercent = Math.Clamp(y, 0, 100);
		caption.MaxWidthPercent = Math.Clamp(width, 1, 100);
		if (caption == _selected) { caption.CopyTo(_appearance); }
		await InvokeAsync(StateHasChanged);
	}
	/// <summary>Runs transport shortcuts with the output as the default scope.</summary>
	[JSInvokable]
	public async Task TransportShortcut(string scope, string action)
	{
		if (scope is not ("source" or "output")) { return; }
		await TransportActionAsync(scope, action).ConfigureAwait(true);
		await InvokeAsync(StateHasChanged);
	}
}
