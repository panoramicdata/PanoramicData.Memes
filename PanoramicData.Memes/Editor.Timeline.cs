using Microsoft.JSInterop;
using PanoramicData.Blazor.Models;

namespace PanoramicData.Memes;

public partial class Editor
{
	private NumericRange _frameRange = new(1, 1);
	private double _previousFrameStart = 1;
	private string _selectedClipHandle = "in";
	private int InFrame => _timeline?.Find(_range.Start) ?? 1;
	private int OutFrame => _timeline?.Find(Math.BitDecrement(_range.End)) ?? 1;
	private static string SourceClock(double seconds)
	{
		var time = TimeSpan.FromMilliseconds(Math.Round(Math.Max(0, seconds) * 1000));
		return FormattableString.Invariant($"{(int)time.TotalHours:00}:{time.Minutes:00}:{time.Seconds:00}.{time.Milliseconds:000}");
	}

	private void SelectMovedHandle(bool moveIn) => _selectedClipHandle = moveIn ? "in" : "out";

	private void SyncFrameRange()
	{
		if (_timeline is null)
		{
			return;
		}
		_frameRange = new NumericRange(InFrame, OutFrame);
		_previousFrameStart = _frameRange.Start;
	}

	/// <summary>Selects a clip boundary from pointer, focus or keyboard input.</summary>
	[JSInvokable]
	public Task SelectClipHandle(string handle)
	{
		if (handle is "in" or "out")
		{
			_selectedClipHandle = handle;
		}
		return InvokeAsync(StateHasChanged);
	}

	/// <summary>Selects a clip boundary the user clicked and moves the playhead to the clip start.</summary>
	[JSInvokable]
	public async Task PickClipHandle(string handle)
	{
		await SelectClipHandle(handle).ConfigureAwait(true);
		await SeekSourceAsync(_range.Start).ConfigureAwait(true);
	}

	private bool AtClipStart => _timeline is null ? Math.Abs(_sourceTime - _range.Start) < 1e-6 : _timeline.Find(_sourceTime + 1e-7) == InFrame;

	private async Task FrameRangeChangedAsync(NumericRange value)
	{
		var moveIn = Math.Abs(value.Start - _previousFrameStart) > 0.1;
		_selectedClipHandle = moveIn ? "in" : "out";
		await ApplyFrameRangeAsync((int)value.Start, (int)value.End, moveIn).ConfigureAwait(true);
	}

	private Task InFrameChangedAsync() => ApplyFrameRangeAsync((int)_frameRange.Start, (int)_frameRange.End, true);
	private Task OutFrameChangedAsync() => ApplyFrameRangeAsync((int)_frameRange.Start, (int)_frameRange.End, false);

	private async Task ApplyFrameRangeAsync(int first, int last, bool moveIn)
	{
		if (_timeline is null || _busy)
		{
			return;
		}
		_selectedClipHandle = moveIn ? "in" : "out";
		var bounds = _timeline.Constrain(first, last, moveIn);
		_range = new NumericRange(_timeline[bounds.In].Start, _timeline[bounds.Out].End);
		_previousStart = _range.Start;
		PreserveCaptionVideoTimes();
		SyncFrameRange();
		await InvokeBrowserAsync("markRange", _range.Start, _range.End).ConfigureAwait(true);
		await InvokeBrowserAsync("seek", moveIn ? _range.Start : _timeline[bounds.Out].Start).ConfigureAwait(true);
	}

	/// <summary>Moves the selected boundary by an exact number of source frames.</summary>
	[JSInvokable]
	public async Task NudgeClipHandle(int delta)
	{
		if (_timeline is null || _busy)
		{
			return;
		}
		var moveIn = _selectedClipHandle == "in";
		await ApplyFrameRangeAsync(InFrame + (moveIn ? delta : 0), OutFrame + (moveIn ? 0 : delta), moveIn).ConfigureAwait(true);
		await InvokeAsync(StateHasChanged);
	}
}
