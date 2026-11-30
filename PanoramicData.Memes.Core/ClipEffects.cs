namespace PanoramicData.Memes.Core;

/// <summary>Black padding and fades, measured in output frames at the selected export frame rate.</summary>
public sealed class ClipEffects
{
	/// <summary>Gets or sets black frames before the selected video.</summary>
	public int StartBlackFrames { get; set; }
	/// <summary>Gets or sets fade-in frames within the selected video.</summary>
	public int FadeInFrames { get; set; }
	/// <summary>Gets or sets fade-out frames within the selected video.</summary>
	public int FadeOutFrames { get; set; }
	/// <summary>Gets or sets black frames after the selected video.</summary>
	public int EndBlackFrames { get; set; }
	/// <summary>Creates independent factory defaults for new projects.</summary>
	public static ClipEffects CreateDefault() => new() { StartBlackFrames = 2, FadeInFrames = 2, FadeOutFrames = 2, EndBlackFrames = 2 };
	/// <summary>Copies all frame counts into an existing settings instance.</summary>
	public void CopyTo(ClipEffects target)
	{
		ArgumentNullException.ThrowIfNull(target);
		target.StartBlackFrames = StartBlackFrames;
		target.FadeInFrames = FadeInFrames;
		target.FadeOutFrames = FadeOutFrames;
		target.EndBlackFrames = EndBlackFrames;
	}
	/// <summary>Copies settings without sharing mutable state.</summary>
	public ClipEffects Clone() => new() { StartBlackFrames = StartBlackFrames, FadeInFrames = FadeInFrames, FadeOutFrames = FadeOutFrames, EndBlackFrames = EndBlackFrames };
	/// <summary>Rejects negative or excessive counts.</summary>
	public void Validate()
	{
		var counts = new[] { StartBlackFrames, FadeInFrames, FadeOutFrames, EndBlackFrames };
		if (counts.Any(count => count is < 0 or > 1800)) { throw new ArgumentException("Black and fade frame counts must be from 0 to 1800."); }
	}
}
