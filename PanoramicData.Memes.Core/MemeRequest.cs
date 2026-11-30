namespace PanoramicData.Memes.Core;

/// <summary>Clip, caption and output settings for GIF generation.</summary>
public sealed class MemeRequest
{
	/// <summary>Gets or sets whether MP4 exports retain available source audio.</summary>
	public bool IncludeAudio { get; set; }
	/// <summary>Gets or sets black padding and fades in output frames.</summary>
	public ClipEffects Effects { get; set; } = new();
	/// <summary>Gets or sets video url.</summary>
	public string VideoUrl { get; set; } = string.Empty;
	/// <summary>Gets or sets start.</summary>
	public double Start { get; set; }
	/// <summary>Gets or sets end.</summary>
	public double End { get; set; } = 5;
	/// <summary>Gets or sets width.</summary>
	public int Width { get; set; } = 480;
	/// <summary>Gets or sets frames per second.</summary>
	public double FramesPerSecond { get; set; } = 15;
	/// <summary>Gets or sets how new output frames are generated.</summary>
	public FrameInterpolation Interpolation { get; set; }
	/// <summary>Gets or sets whether animated exports repeat.</summary>
	public bool Loop { get; set; } = true;
	/// <summary>Gets or sets the output media format.</summary>
	public MemeOutputFormat Format { get; set; }
	/// <summary>Gets or sets quality for lossy codecs, from 1 to 100.</summary>
	public int Quality { get; set; } = 85;
	/// <summary>Gets or sets max size megabytes.</summary>
	public double MaxSizeMegabytes { get; set; }
	/// <summary>Gets or sets captions.</summary>
	public List<Caption> Captions { get; set; } = [];

	/// <summary>Validates the clip, output settings and caption intervals.</summary>
	public void Validate()
	{
		ArgumentNullException.ThrowIfNull(Effects);
		Effects.Validate();
		if (!string.IsNullOrEmpty(VideoUrl))
		{
			_ = YouTubeUrl.GetVideoId(VideoUrl);
		}
		if (!double.IsFinite(Start) || !double.IsFinite(End) || Start < 0 || End <= Start)
		{
			throw new ArgumentException("Choose a clip longer than zero.");
		}
		ValidateOutput();
		ArgumentNullException.ThrowIfNull(Captions);
		foreach (var caption in Captions)
		{
			ValidateCaption(caption);
		}
	}

	private bool SupportedOutput => Enum.IsDefined(Format) && Enum.IsDefined(Interpolation);

	private void ValidateOutput()
	{
		if (Format is not (MemeOutputFormat.Gif or MemeOutputFormat.Apng) && Quality is < 1 or > 100)
		{
			throw new ArgumentException("Choose an export quality from 1 to 100.");
		}
		if (!SupportedOutput)
		{
			throw new ArgumentException("Choose a supported export format.");
		}
		if (!ValidOutputGeometry())
		{
			throw new ArgumentException("Choose a width from 64 to 8192 and a positive frame rate.");
		}
		if (!double.IsFinite(MaxSizeMegabytes) || MaxSizeMegabytes < 0)
		{
			throw new ArgumentException("The size target must be zero (unlimited) or a positive number.");
		}
	}

	private bool ValidOutputGeometry()
	{
		return Width is >= 64 and <= 8192 && double.IsFinite(FramesPerSecond) && FramesPerSecond > 0;
	}

	private void ValidateCaption(Caption caption)
	{
		ArgumentNullException.ThrowIfNull(caption);
		if (!ValidCaptionTime(caption))
		{
			throw new ArgumentException("Caption times must fall within the selected clip.");
		}
		caption.Validate();
		if (string.IsNullOrWhiteSpace(caption.Text))
		{
			throw new ArgumentException("Each caption needs text.");
		}
	}

	private bool ValidCaptionTime(Caption caption)
	{
		return double.IsFinite(caption.Start) && double.IsFinite(caption.End)
			&& caption.Start >= 0 && caption.End > caption.Start && caption.End <= End - Start;
	}
}

/// <summary>Supported browser-encoded output formats.</summary>
public enum MemeOutputFormat
{
	/// <summary>An animated GIF image.</summary>
	Gif,
	/// <summary>An H.264 MP4 video with optional source audio.</summary>
	Mp4,
	/// <summary>An animated WebP image.</summary>
	WebP,
	/// <summary>A lossless animated PNG image.</summary>
	Apng,
	/// <summary>An animated JPEG XL image.</summary>
	Jxl
}

/// <summary>Output frame generation strategies.</summary>
public enum FrameInterpolation
{
	/// <summary>Repeat or drop existing frames.</summary>
	None,
	/// <summary>Blend adjacent source frames.</summary>
	Blend,
	/// <summary>Estimate motion to synthesise intermediate frames.</summary>
	Motion
}
