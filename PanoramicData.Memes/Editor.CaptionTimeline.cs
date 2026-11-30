using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using PanoramicData.Blazor.Models;
using PanoramicData.Memes.Core;

namespace PanoramicData.Memes;

public partial class Editor
{
	private double _captionOrigin;
	private int CaptionFrameCount => _timeline?.Count ?? 1;
	private int CaptionPlayheadFrame => _timeline?.Find(_sourceTime + 1e-7) ?? 1;
	private string _selectedCaptionHandle = "in";
	private int ClipFrameCount => _timeline is null ? 0 : OutFrame - InFrame + 1;
	private int OutputFrame => _timeline is null || !_inClip ? 0 : Math.Clamp(_timeline.Find(_sourceTime + 1e-7) - InFrame + 1, 1, ClipFrameCount);
	private double CaptionStartVideoTime { get => _range.Start + (_selected?.Start ?? 0); set { if (_selected is not null) { _selected.Start = value - _range.Start; } } }
	private double CaptionEndVideoTime { get => _range.Start + (_selected?.End ?? Duration); set { if (_selected is not null) { _selected.End = value - _range.Start; } } }
	private int CaptionInFrame => CaptionFrame(_selected?.Start ?? 0, false);
	private int CaptionOutFrame => CaptionFrame(_selected?.End ?? Duration, true);
	private NumericRange CaptionFrames => new(CaptionInFrame, CaptionOutFrame);
	private double CaptionFrameTime(int frame) => _timeline is null ? 0 : _timeline[frame].Start;

	private int CaptionFrame(double seconds, bool end)
	{
		if (_timeline is null) { return 1; }
		var source = _range.Start + seconds;
		return Math.Clamp(_timeline.Find(end ? Math.BitDecrement(source) : source + 1e-7), 1, CaptionFrameCount);
	}

	private void PreserveCaptionVideoTimes()
	{
		var delta = _captionOrigin - _range.Start;
		foreach (var caption in _captions)
		{
			caption.Start += delta;
			caption.End += delta;
		}
		_captionOrigin = _range.Start;
	}

	private async Task ScrubOutputAsync(ChangeEventArgs args)
	{
		if (_busy || !int.TryParse(args.Value?.ToString(), CultureInfo.InvariantCulture, out var frame)) { return; }
		var relativeFrame = Math.Clamp(frame, 1, PaddedFrameCount) - _effects.StartBlackFrames;
		var contentFrames = _timeline is null ? RenderFrameCount : ClipFrameCount;
		if (relativeFrame >= 1 && relativeFrame <= contentFrames)
		{
			await SeekSourceAsync(ContentFrameTime(relativeFrame)).ConfigureAwait(true);
			return;
		}
		await SeekPaddingFrameAsync(relativeFrame, contentFrames).ConfigureAwait(true);
	}
	private double ContentFrameTime(int frame) => _timeline is null ? _range.Start + (frame - 1) / FramesPerSecond : _timeline[InFrame + frame - 1].Start;
	private async Task SeekPaddingFrameAsync(int relativeFrame, int contentFrames)
	{
		var position = relativeFrame < 1 ? (relativeFrame - 1) / FramesPerSecond : Duration + (relativeFrame - contentFrames - 1) / FramesPerSecond;
		_sourceTime = ContentFrameTime(relativeFrame < 1 ? 1 : contentFrames);
		await InvokeBrowserAsync("seek", _sourceTime).ConfigureAwait(true);
		await InvokeBrowserAsync("seekClipOutput", position).ConfigureAwait(true);
		await ClipPaddingChanged(position, false).ConfigureAwait(true);
	}

	/// <summary>Selects the active inclusive caption boundary.</summary>
	[JSInvokable]
	public Task SelectCaptionHandle(string handle)
	{
		if (handle is "in" or "out") { _selectedCaptionHandle = handle; }
		return InvokeAsync(StateHasChanged);
	}

	private Task CaptionFramesChangedAsync(NumericRange value) => ApplyCaptionFramesAsync((int)value.Start, (int)value.End, Math.Abs(value.Start - CaptionInFrame) > 0.1);
	private Task CaptionInChangedAsync(ChangeEventArgs args) => ChangeCaptionFrameAsync(args, true);
	private Task CaptionOutChangedAsync(ChangeEventArgs args) => ChangeCaptionFrameAsync(args, false);
	private Task ChangeCaptionFrameAsync(ChangeEventArgs args, bool moveIn)
	{
		if (!int.TryParse(args.Value?.ToString(), CultureInfo.InvariantCulture, out var frame)) { return Task.CompletedTask; }
		return ApplyCaptionFramesAsync(moveIn ? frame : CaptionInFrame, moveIn ? CaptionOutFrame : frame, moveIn);
	}

	private async Task ApplyCaptionFramesAsync(int first, int last, bool moveIn, bool seek = true)
	{
		if (_selected is null || _timeline is null || _busy) { return; }
		(first, last) = ClampCaptionFrames(first, last, moveIn);
		_selectedCaptionHandle = moveIn ? "in" : "out";
		_selected.Start = _timeline[first].Start - _range.Start;
		_selected.End = _timeline[last].End - _range.Start;
		if (seek)
		{
			var source = _timeline[moveIn ? first : last].Start;
			await InvokeBrowserAsync("seek", source).ConfigureAwait(true);
			await PlaybackChanged(source).ConfigureAwait(true);
		}
	}

	private (int First, int Last) ClampCaptionFrames(int first, int last, bool moveIn)
	{
		first = Math.Clamp(first, 1, CaptionFrameCount);
		last = Math.Clamp(last, 1, CaptionFrameCount);
		if (first > last)
		{
			if (moveIn) { last = first; }
			else { first = last; }
		}
		return (first, last);
	}

	/// <summary>Moves the selected caption boundary by one or more actual source frames.</summary>
	[JSInvokable]
	public async Task NudgeCaptionHandle(int delta)
	{
		var moveIn = _selectedCaptionHandle == "in";
		await ApplyCaptionFramesAsync(CaptionInFrame + (moveIn ? delta : 0), CaptionOutFrame + (moveIn ? 0 : delta), moveIn).ConfigureAwait(true);
		await InvokeAsync(StateHasChanged);
	}

	/// <summary>Sets the selected caption's inclusive In frame at the source playhead.</summary>
	[JSInvokable]
	public Task MarkCaptionIn() => MarkCaptionFrameAsync(true);
	/// <summary>Sets the selected caption's inclusive Out frame at the source playhead.</summary>
	[JSInvokable]
	public Task MarkCaptionOut() => MarkCaptionFrameAsync(false);
	private async Task MarkCaptionFrameAsync(bool moveIn)
	{
		if (_module is null || _timeline is null || _selected is null || _busy) { return; }
		try
		{
			var current = await _module.InvokeAsync<SourceFrame>("currentFrame").ConfigureAwait(true);
			var frame = Math.Clamp(_timeline.Find(current.Start + 1e-7), 1, CaptionFrameCount);
			await ApplyCaptionFramesAsync(moveIn ? frame : CaptionInFrame, moveIn ? CaptionOutFrame : frame, moveIn, false).ConfigureAwait(true);
			await InvokeAsync(StateHasChanged);
		}
		catch (JSException exception) { await BrowserError(exception.Message).ConfigureAwait(true); }
	}
}
