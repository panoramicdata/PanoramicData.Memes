namespace PanoramicData.Memes.Core;

/// <summary>One source frame, represented by its start and exclusive end timestamps.</summary>
public sealed record SourceFrame(double Start, double End);

/// <summary>Frame timing information read from the source media.</summary>
public sealed record SourceFrameMetadata(string VideoId, double Duration, double FrameRate, double MinimumFrameDuration)
{
	/// <summary>Gets the ordered frame timestamps of the downloaded source.</summary>
	public SourceFrame[] Frames { get; init; } = [];
}

/// <summary>A clip interval with an exclusive end time.</summary>
public sealed record ClipInterval(double Start, double End);

/// <summary>Places inclusive frame marks while preserving the 30-second clip maximum.</summary>
public static class ClipMarks
{
	/// <summary>Sets the in mark to the first instant of the selected frame.</summary>
	public static ClipInterval SetIn(ClipInterval current, SourceFrame frame, double duration)
	{
		ValidateFrame(frame, duration);
		var span = Math.Clamp(current.End - current.Start, Math.Min(30, frame.End - frame.Start), 30);
		var end = current.End > frame.Start ? current.End : Math.Min(duration, frame.Start + span);
		end = Math.Min(end, frame.Start + 30);
		return new ClipInterval(frame.Start, Math.Max(end, frame.End));
	}

	/// <summary>Sets the out mark after the selected frame so that frame is included.</summary>
	public static ClipInterval SetOut(ClipInterval current, SourceFrame frame, double duration)
	{
		ValidateFrame(frame, duration);
		var span = Math.Clamp(current.End - current.Start, Math.Min(30, frame.End - frame.Start), 30);
		var start = current.Start < frame.End ? current.Start : Math.Max(0, frame.End - span);
		start = Math.Min(start, frame.Start);
		return new ClipInterval(Math.Max(start, frame.End - 30), frame.End);
	}

	private static void ValidateFrame(SourceFrame frame, double duration)
	{
		ArgumentNullException.ThrowIfNull(frame);
		if (!ValidFrameTiming(frame))
		{
			throw new ArgumentException("The current source frame has invalid timing.");
		}
		if (!double.IsFinite(duration) || frame.End > duration || frame.End - frame.Start > 30 + 1e-9)
		{
			throw new ArgumentException("The current frame must fit within the video and the 30-second clip limit.");
		}
	}

	private static bool ValidFrameTiming(SourceFrame frame) => double.IsFinite(frame.Start) && double.IsFinite(frame.End) && frame.Start >= 0 && frame.End > frame.Start;
}
