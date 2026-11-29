namespace PanoramicData.Memes.Core;

/// <summary>Maps inclusive source frame numbers to exact presentation timestamps.</summary>
public sealed class FrameTimeline
{
	private readonly SourceFrame[] _frames;
	/// <summary>Builds a validated source timeline.</summary>
	public FrameTimeline(SourceFrame[] frames)
	{
		ArgumentNullException.ThrowIfNull(frames);
		if (frames.Length == 0)
		{
			throw new ArgumentException("The source has no frames.");
		}
		for (var index = 0; index < frames.Length; index++)
		{
			var frame = frames[index];
			ArgumentNullException.ThrowIfNull(frame);
			if (!ValidFrame(frame))
			{
				throw new ArgumentException("Invalid source frame timestamps.");
			}
			if (index > 0 && frame.Start < frames[index - 1].End - 1e-9)
			{
				throw new ArgumentException("Source frames must be ordered without overlap.");
			}
		}
		_frames = frames;
	}
	private static bool ValidFrame(SourceFrame frame) => double.IsFinite(frame.Start) && double.IsFinite(frame.End) && frame.Start >= 0 && frame.End > frame.Start && frame.End - frame.Start <= 30 + 1e-9;
	/// <summary>Gets the number of source frames.</summary>
	public int Count => _frames.Length;
	/// <summary>Gets a frame by its one-based number.</summary>
	public SourceFrame this[int number] => _frames[Math.Clamp(number, 1, Count) - 1];
	/// <summary>Finds the one-based frame containing the source time.</summary>
	public int Find(double seconds)
	{
		var low = 0;
		var high = Count - 1;
		while (low < high)
		{
			var middle = (low + high + 1) / 2;
			if (_frames[middle].Start <= seconds)
			{
				low = middle;
			}
			else
			{
				high = middle - 1;
			}
		}
		return low + 1;
	}
	/// <summary>Clamps inclusive frame marks and preserves the 30-second maximum.</summary>
	public (int In, int Out) Constrain(int first, int last, bool moveIn)
	{
		first = Math.Clamp(first, 1, Count);
		last = Math.Clamp(last, 1, Count);
		if (first > last)
		{
			if (moveIn) { last = first; }
			else { first = last; }
		}
		if (this[last].End - this[first].Start <= 30 + 1e-9)
		{
			return (first, last);
		}
		if (moveIn)
		{
			last = Find(this[first].Start + 30);
			if (this[last].End - this[first].Start > 30 + 1e-9)
			{
				last--;
			}
		}
		else
		{
			first = Find(this[last].End - 30);
			if (this[last].End - this[first].Start > 30 + 1e-9)
			{
				first++;
			}
		}
		return (first, last);
	}
}
