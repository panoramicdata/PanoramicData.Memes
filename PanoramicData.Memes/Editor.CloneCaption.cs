using PanoramicData.Blazor.Models;
using PanoramicData.Memes.Core;

namespace PanoramicData.Memes;

public partial class Editor
{
	private async Task CloneCaptionAsync(Caption original)
	{
		if (_busy || _video is null || !_captions.Contains(original)) { return; }
		try
		{
			var duration = original.End - original.Start;
			var start = _captions.Max(caption => caption.End);
			var end = start + duration;
			ValidateCloneTiming(duration, start, end);
			await ExtendClipForCloneAsync(end).ConfigureAwait(true);
			var clone = new Caption { Text = original.Text, Start = start, End = end };
			original.CopyTo(clone);
			_captions.Add(clone);
			_workspaceMode = "captions";
			await SelectAsync(clone).ConfigureAwait(true);
		}
		catch (ArgumentException exception) { await BrowserError(exception.Message).ConfigureAwait(true); }
	}
	private static void ValidateCloneTiming(double duration, double start, double end)
	{
		if (!double.IsFinite(duration) || duration <= 0 || !double.IsFinite(end) || start < 0) { throw new ArgumentException("Choose a caption with valid timing before cloning it."); }
	}
	private async Task ExtendClipForCloneAsync(double captionEnd)
	{
		if (captionEnd <= Duration) { return; }
		var end = _range.Start + captionEnd;
		if (_timeline is not null) { end = _timeline[_timeline.Find(Math.BitDecrement(end))].End; }
		if (end - _range.Start > 30 + 1e-9 || end > _video!.Duration || end < _range.Start + captionEnd) { throw new ArgumentException("The full cloned caption would exceed the available video or the 30-second clip limit."); }
		_range = new NumericRange(_range.Start, end);
		_selectedClipHandle = "out";
		SyncFrameRange();
		await InvokeBrowserAsync("markRange", _range.Start, _range.End).ConfigureAwait(true);
	}
}
