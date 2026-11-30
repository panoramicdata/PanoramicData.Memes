using Microsoft.JSInterop;

namespace PanoramicData.Memes;

public partial class Editor
{
	/// <summary>Seeks from a timeline-track click without changing either boundary.</summary>
	[JSInvokable]
	public async Task SeekTimeline(string scope, double value)
	{
		if (_busy || _video is null || !double.IsFinite(value) || scope is not ("video" or "caption")) { return; }
		await SeekSourceAsync(TimelineSeekTime(value)).ConfigureAwait(true);
	}
	private double TimelineSeekTime(double value)
	{
		if (_timeline is not null)
		{
			var frame = Math.Clamp((int)Math.Round(value), 1, _timeline.Count);
			return _timeline[frame].Start;
		}
		return Math.Clamp(value, 0, Math.BitDecrement(_video!.Duration));
	}
}
