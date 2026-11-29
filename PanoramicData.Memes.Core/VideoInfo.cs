namespace PanoramicData.Memes.Core;

/// <summary>An available creator or automatic caption track.</summary>
public sealed record CaptionTrack(string Language, string Name, bool Automatic);

/// <summary>Source dimensions, duration and available caption tracks.</summary>
public sealed record VideoInfo(string Id, string Title, double Duration, int Width, int Height, List<CaptionTrack> Tracks)
{
	/// <summary>Gets the source frame rate, refined from media metadata when available.</summary>
	public double FrameRate { get; init; } = 30;
}

/// <summary>A track and clip interval to import from a YouTube video.</summary>
public sealed record CaptionImportRequest(string VideoUrl, string Language, bool Automatic, double Start, double End);
