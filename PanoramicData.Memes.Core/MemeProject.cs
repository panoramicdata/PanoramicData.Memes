namespace PanoramicData.Memes.Core;

/// <summary>Portable editing state. Media bytes and credentials are never included.</summary>
public sealed class MemeProject
{
	/// <summary>Gets or sets whether download filenames include the saved export timestamp.</summary>
	public bool IncludeVersionInFileName { get; set; }
	/// <summary>Gets or sets whether native captions are visible on the YouTube source player.</summary>
	public bool ShowSourceCaptions { get; set; }
	/// <summary>Gets or sets whether MP4 exports retain available source audio.</summary>
	public bool IncludeAudio { get; set; }
	/// <summary>Gets or sets black padding and fades in output frames.</summary>
	public ClipEffects Effects { get; set; } = new();
	private static readonly HashSet<string> WorkspaceModes = ["source", "output", "clip", "captions", "style", "export", "transcript", "help", "projects"];
	/// <summary>Gets or sets the selected inclusive clip boundary.</summary>
	public string SelectedClipHandle { get; set; } = "in";
	/// <summary>Gets or sets the editor mode, or null for legacy projects.</summary>
	public string? WorkspaceMode { get; set; }

	/// <summary>Gets or sets the supported JSON schema version.</summary>
	public int SchemaVersion { get; set; } = 1;
	/// <summary>Gets or sets the canonical YouTube source, or empty for a local file.</summary>
	public string SourceUrl { get; set; } = string.Empty;
	/// <summary>Gets or sets the URL input, including an unfinished source selection.</summary>
	public string SourceInput { get; set; } = string.Empty;
	/// <summary>Gets or sets the source metadata.</summary>
	public VideoInfo? Video { get; set; }
	/// <summary>Gets or sets clip start in source seconds.</summary>
	public double Start { get; set; }
	/// <summary>Gets or sets clip end in source seconds.</summary>
	public double End { get; set; } = 5;
	/// <summary>Gets or sets the editable captions.</summary>
	public List<Caption> Captions { get; set; } = [];
	/// <summary>Gets or sets defaults used for future captions in this session.</summary>
	public CaptionAppearance Defaults { get; set; } = new();
	/// <summary>Gets or sets the default duration in seconds for newly added captions.</summary>
	public double CaptionDurationSeconds { get; set; } = 4;
	/// <summary>Gets or sets the current appearance controls, including unapplied edits.</summary>
	public CaptionAppearance Appearance { get; set; } = new();
	/// <summary>Gets or sets captions selected for bulk styling.</summary>
	public List<Guid> SelectedCaptionIds { get; set; } = [];
	/// <summary>Gets or sets the caption currently being edited.</summary>
	public Guid? EditingCaptionId { get; set; }
	/// <summary>Gets or sets whether preview position guides are shown.</summary>
	public bool ShowGuides { get; set; } = true;
	/// <summary>Gets or sets the requested output width.</summary>
	public int Width { get; set; } = 480;
	/// <summary>Gets or sets requested frames per second.</summary>
	public double FramesPerSecond { get; set; } = 15;
	/// <summary>Gets or sets interpolation for generated frames.</summary>
	public FrameInterpolation Interpolation { get; set; }
	/// <summary>Gets or sets export repeat behavior.</summary>
	public bool Loop { get; set; } = true;
	/// <summary>Gets or sets preview repeat behavior.</summary>
	public bool PreviewLoop { get; set; }
	/// <summary>Gets or sets a user-defined session name.</summary>
	public string Name { get; set; } = string.Empty;
	/// <summary>Gets or sets the chosen output format.</summary>
	public MemeOutputFormat Format { get; set; }
	/// <summary>Gets or sets the optional size target in decimal megabytes.</summary>
	public double MaxSizeMegabytes { get; set; }
	/// <summary>Gets or sets image codec quality, from 1 to 100.</summary>
	public int Quality { get; set; } = 85;

	/// <summary>Checks portable state before restoring it, while allowing unfinished caption text and timing edits.</summary>
	public void Validate()
	{
		ArgumentNullException.ThrowIfNull(Effects);
		Effects.Validate();
		if (SchemaVersion != 1)
		{
			throw new ArgumentException("This project uses an unsupported schema version.");
		}
		ArgumentNullException.ThrowIfNull(Captions);
		ArgumentNullException.ThrowIfNull(SourceUrl);
		ArgumentNullException.ThrowIfNull(Defaults);
		ArgumentNullException.ThrowIfNull(Appearance);
		ArgumentNullException.ThrowIfNull(SelectedCaptionIds);
		Defaults.Validate();
		ValidateCaptionDuration();
		if (!Enum.IsDefined(Format) || !Enum.IsDefined(Interpolation) || !double.IsFinite(MaxSizeMegabytes))
		{
			throw new ArgumentException("The project has invalid output settings.");
		}
		ValidateWorkspace();
		ValidateSource();
		ValidateVideo();
		ValidateCaptions();
	}

	private void ValidateCaptionDuration()
	{
		if (!double.IsFinite(CaptionDurationSeconds) || CaptionDurationSeconds <= 0)
		{
			throw new ArgumentException("Choose a new-caption duration greater than zero.");
		}
	}

	private void ValidateWorkspace()
	{
		if (SelectedClipHandle != "in" && SelectedClipHandle != "out")
		{
			throw new ArgumentException("Choose the In or Out boundary.");
		}
		if (WorkspaceMode is not null && !WorkspaceModes.Contains(WorkspaceMode))
		{
			throw new ArgumentException("The project has an unknown editor mode.");
		}
	}

	private void ValidateSource()
	{
		if (!string.IsNullOrEmpty(SourceUrl))
		{
			var id = YouTubeUrl.GetVideoId(SourceUrl);
			if (Video is null || id != Video.Id)
			{
				throw new ArgumentException("The project source and video identifier do not match.");
			}
		}
	}

	private void ValidateCaptions()
	{
		foreach (var caption in Captions)
		{
			ArgumentNullException.ThrowIfNull(caption);
			ArgumentNullException.ThrowIfNull(caption.Text);
			caption.Validate();
			if (!double.IsFinite(caption.Start) || !double.IsFinite(caption.End))
			{
				throw new ArgumentException("Caption times must be finite.");
			}
		}
		if (Captions.Select(caption => caption.Id).Distinct().Count() != Captions.Count)
		{
			throw new ArgumentException("Caption identifiers must be unique.");
		}
	}

	private void ValidateVideo()
	{
		if (!ValidClipRange())
		{
			throw new ArgumentException("Choose a valid positive project clip range.");
		}
		if (Video is null)
		{
			if (Captions.Count > 0)
			{
				throw new ArgumentException("Captioned projects must include video metadata.");
			}
			return;
		}
		ArgumentNullException.ThrowIfNull(Video.Tracks);
		ArgumentNullException.ThrowIfNull(Video.Id);
		ArgumentNullException.ThrowIfNull(Video.Title);
		if (!ValidVideoInfo(Video) || End > Video.Duration)
		{
			throw new ArgumentException("The project has invalid video metadata.");
		}
		foreach (var track in Video.Tracks)
		{
			ArgumentNullException.ThrowIfNull(track);
		}
	}

	private bool ValidClipRange() => double.IsFinite(Start) && double.IsFinite(End) && Start >= 0 && End > Start;
	private static bool ValidVideoInfo(VideoInfo video) => double.IsFinite(video.Duration) && video.Duration > 0 && video.Width is >= 1 and <= 8192 && video.Height is >= 1 and <= 8192;
}
