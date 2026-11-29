using System.Globalization;
using Microsoft.JSInterop;
using PanoramicData.Blazor.Models;
using PanoramicData.Memes.Core;

namespace PanoramicData.Memes;

public partial class Editor
{
	private bool _frameMarkersReady;
	private double _minimumClipDuration = 1 / 30.0;
	private string _frameMarkerStatus = "Reading source frame times…";

	/// <summary>Enables inclusive frame marks after source timestamps have been read.</summary>
	[JSInvokable]
	public Task SourceFramesReady(SourceFrameMetadata metadata)
	{
		if (_video is null || _video.Id != metadata.VideoId || !ValidFrameMetadata(metadata))
		{
			return Task.CompletedTask;
		}
		_video = _video with { Duration = Math.Max(_video.Duration, metadata.Duration), FrameRate = metadata.FrameRate };
		_minimumClipDuration = Math.Min(metadata.MinimumFrameDuration, _video.Duration);
		_frameMarkersReady = true;
		_frameMarkerStatus = "In and out marks include the selected frame. Shortcuts: I / O when the editor has focus.";
		return InvokeAsync(StateHasChanged);
	}

	private static bool ValidFrameMetadata(SourceFrameMetadata metadata) => double.IsFinite(metadata.Duration) && metadata.Duration > 0 && double.IsFinite(metadata.FrameRate) && metadata.FrameRate > 0 && double.IsFinite(metadata.MinimumFrameDuration) && metadata.MinimumFrameDuration > 0;

	/// <summary>Reports source-frame discovery errors without disabling range editing.</summary>
	[JSInvokable]
	public Task SourceFramesFailed(string message)
	{
		_frameMarkerStatus = DisplayMessage(message);
		return InvokeAsync(StateHasChanged);
	}

	/// <summary>Places the in mark at the displayed source frame without pausing playback.</summary>
	[JSInvokable]
	public Task MarkClipIn() => SetFrameMarkAsync(true);

	/// <summary>Places the out mark after the displayed source frame so that frame is included.</summary>
	[JSInvokable]
	public Task MarkClipOut() => SetFrameMarkAsync(false);

	private async Task SetFrameMarkAsync(bool markIn)
	{
		if (_busy || !_frameMarkersReady || _module is null || _video is null)
		{
			return;
		}
		try
		{
			var frame = await _module.InvokeAsync<SourceFrame>("currentFrame").ConfigureAwait(true);
			var current = new ClipInterval(_range.Start, _range.End);
			var interval = markIn ? ClipMarks.SetIn(current, frame, _video.Duration) : ClipMarks.SetOut(current, frame, _video.Duration);
			_range = new NumericRange(interval.Start, interval.End);
			_previousStart = interval.Start;
			await InvokeBrowserAsync("markRange", interval.Start, interval.End).ConfigureAwait(true);
			_error = false;
			_message = $"{(markIn ? "In" : "Out")} set to frame at {frame.Start.ToString("0.###", CultureInfo.InvariantCulture)}s, inclusive.";
		}
		catch (Exception exception) when (exception is JSException or ArgumentException)
		{
			await BrowserError(exception.Message).ConfigureAwait(true);
		}
	}

}
