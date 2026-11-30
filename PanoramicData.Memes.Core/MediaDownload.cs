namespace PanoramicData.Memes.Core;

/// <summary>Browser download and the settings actually used by the encoder.</summary>
public sealed record MediaDownload(string Url, long Size, int Width, double FramesPerSecond, int Attempts, string Extension = "gif")
{
	/// <summary>Gets the saved browser export version, when available.</summary>
	public Guid? VersionId { get; init; }
}
