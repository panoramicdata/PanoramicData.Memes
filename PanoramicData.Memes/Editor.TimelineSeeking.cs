using Microsoft.JSInterop;

namespace PanoramicData.Memes;

public partial class Editor
{
	/// <summary>Seeks from a timeline-track click without changing either boundary.</summary>
	[JSInvokable]
	public async Task SeekTimeline(string scope, double value)
	{
		if (_busy || _video is null || !double.IsFinite(value) || scope is not ("video" or "caption")) { return; }
		await SeekSourceAsync(TimelineSeekTime(scope, value)).ConfigureAwait(true);
	}
	private double TimelineSeekTime(string scope, double value)
	{
		if (_timeline is not null)
		{
			var frame = Math.Clamp((int)Math.Round(value), 1, scope == "caption" ? ClipFrameCount : _timeline.Count);
			return _timeline[scope == "caption" ? InFrame + frame - 1 : frame].Start;
		}
		var start = scope == "caption" ? _range.Start : 0;
		var end = scope == "caption" ? _range.End : _video!.Duration;
		return Math.Clamp(start + value, start, Math.BitDecrement(end));
	}
}
