using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace PanoramicData.Memes;

public partial class Editor
{
	private string _activePlaybackMode = "video";
	private string _sourcePlaybackMode = "video";
	private string _outputPlaybackMode = "clip";
	private bool ClipPlayback(string scope) => (scope == "output" ? _outputPlaybackMode : _sourcePlaybackMode) == "clip";
	private async Task SetPlaybackModeAsync(string scope, string mode)
	{
		if (mode is not ("video" or "clip")) { return; }
		if (scope == "output") { _outputPlaybackMode = mode; } else { _sourcePlaybackMode = mode; }
		await InvokeBrowserAsync("pauseSource").ConfigureAwait(true);
		_sourceIsPlaying = false;
	}
	/// <summary>Toggles playback for the focused transport, preserving text-field space entry.</summary>
	[JSInvokable]
	public Task TogglePlayback(string scope)
	{
		if (_busy || _video is null) { return Task.CompletedTask; }
		return _sourceIsPlaying ? InvokeBrowserAsync("pauseSource").AsTask() : PlayTransportAsync(scope);
	}
	private Task PlayTransportAsync(string scope)
	{
		_activePlaybackMode = ClipPlayback(scope) ? "clip" : "video";
		return ClipPlayback(scope) ? InvokeBrowserAsync("playPreview", _range.Start, _range.End, LoopPreview).AsTask() : InvokeBrowserAsync("playSource").AsTask();
	}
	private Task TransportActionAsync(string scope, string action)
	{
		if (_busy || _video is null) { return Task.CompletedTask; }
		_activePlaybackMode = ClipPlayback(scope) ? "clip" : "video";
		return action switch {
			"play" => TogglePlayback(scope),
			"start" => ClipPlayback(scope) && _effects.StartBlackFrames > 0 ? SeekPaddedFrameAsync(1) : SeekSourceAsync(ClipPlayback(scope) ? _range.Start : 0),
			"end" => SeekTransportEndAsync(scope),
			_ => StepPlaybackAsync(scope, action)
		};
	}
	private Task SeekPaddedFrameAsync(int frame) => ScrubOutputAsync(new ChangeEventArgs { Value = frame.ToString(System.Globalization.CultureInfo.InvariantCulture) });
	private Task SeekTransportEndAsync(string scope) => ClipPlayback(scope) && _effects.EndBlackFrames > 0 ? SeekPaddedFrameAsync(PaddedFrameCount) : _timeline is null ? Task.CompletedTask : SeekSourceAsync(_timeline[ClipPlayback(scope) ? OutFrame : _timeline.Count].Start);
	private Task StepPlaybackAsync(string scope, string action)
	{
		if (_timeline is null) { return Task.CompletedTask; }
		var steps = new Dictionary<string, int>(StringComparer.Ordinal) { ["back-ten"] = -10, ["back"] = -1, ["forward"] = 1, ["forward-ten"] = 10 };
		if (!steps.TryGetValue(action, out var step)) { return Task.CompletedTask; }
		if (ClipPlayback(scope) && (_effects.StartBlackFrames > 0 || _effects.EndBlackFrames > 0)) { return SeekPaddedFrameAsync(Math.Clamp(PaddedOutputFrame + step, 1, PaddedFrameCount)); }
		var first = ClipPlayback(scope) ? InFrame : 1;
		var last = ClipPlayback(scope) ? OutFrame : _timeline.Count;
		var frame = Math.Clamp(_timeline.Find(_sourceTime + 1e-7) + step, first, last);
		return SeekSourceAsync(_timeline[frame].Start);
	}
}
