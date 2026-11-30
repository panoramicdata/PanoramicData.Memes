using System.Text.Json;
using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using PanoramicData.Blazor.Models;
using PanoramicData.Memes.Core;

namespace PanoramicData.Memes;

/// <summary>The WebAssembly meme editor.</summary>
public partial class Editor
{
	private string Url { get; set; } = string.Empty;
	private string _loadedUrl = string.Empty;
	private VideoInfo? _video;
	private NumericRange _range = new(0, 5);
	private double _previousStart;
	private double _rangeWidth = 400;
	private double _captionWidth = 400;
	private readonly List<Caption> _captions = [];
	private readonly HashSet<Guid> _selectedIds = [];
	private readonly CaptionAppearance _defaults = new();
	private readonly CaptionAppearance _appearance = new();
	private Caption? _selected;
	private double _playhead;
	private double _sourceTime;
	private bool _inClip = true;
	private bool _outputReady;
	private string? _previewFailure;
	private bool _choosingSource;
	private bool _downloadPreviewError;
	private int _trackIndex;
	private int OutputWidth { get; set; } = 480;
	private int FramesPerSecond { get; set; } = 15;
	private bool LoopExport { get; set; } = true;
	private bool _sourceIsPlaying;
	private int OutputQuality { get; set; } = 85;
	private MemeOutputFormat _outputFormat;
	private MemeOutputFormat OutputFormat { get => _outputFormat; set => _outputFormat = value; }
	private MemeOutputFormat _downloadFormat;
	private double _maxSize;
	private double MaxSizeMegabytes { get => _maxSize; set => _maxSize = value; }
	private bool ShowGuides { get; set; } = true;
	private bool _busy;
	private bool _checkingCompanion;
	private bool? _companionInstalled;
	private bool _error;
	private string _message = string.Empty;
	private string _activity = string.Empty;
	private string? _download;
	private string _downloadSize = string.Empty;
	private DateTimeOffset? _downloadCreatedAt;
	private double? _renderPercent;
	private string _renderStage = string.Empty;
	private bool _linkSyncReady;
	private IJSObjectReference? _module;
	private DotNetObjectReference<Editor>? _reference;
	private CancellationTokenSource? _cancellation;
	private double Duration => _range.End - _range.Start;
	private string DurationLabel => Duration.ToString(Duration < 1 ? "0.###" : "0.0", CultureInfo.InvariantCulture);
	private bool IsEditing => _video is not null && !_choosingSource;
	private string StageStyle => FormattableString.Invariant($"aspect-ratio:{_video?.Width ?? 16}/{_video?.Height ?? 9}");
	private IEnumerable<Caption> ActiveCaptions => _captions.OrderBy(x => x.Start).Where(x => _playhead >= x.Start && _playhead < x.End);

	/// <inheritdoc />
	protected override async Task OnAfterRenderAsync(bool firstRender)
	{
		if (firstRender)
		{
			try
			{
				_module = await JS.InvokeAsync<IJSObjectReference>("import", "./js/editor.js").ConfigureAwait(true);
				_reference = DotNetObjectReference.Create(this);
				await InvokeBrowserAsync("initialise", _reference).ConfigureAwait(true);
				await LoadCaptionDefaultsAsync().ConfigureAwait(true);
				await LoadProjectDefaultsAsync().ConfigureAwait(true);
				await CheckCompanionAsync().ConfigureAwait(true);
				await InitialiseSessionsAsync().ConfigureAwait(true);
				await ImportSharedProjectAsync().ConfigureAwait(true);
				_linkSyncReady = true;
				await QueueCurrentProjectLinkAsync().ConfigureAwait(true);
				StateHasChanged();
			}
			catch (JSException exception)
			{
				_message = DisplayMessage(exception.Message);
				_error = true;
				StateHasChanged();
			}
		}
		else
		{
			await LoadPendingPlayerAsync().ConfigureAwait(true);
			await InvokeBrowserAsync("setClipEffects", _effects, FramesPerSecond).ConfigureAwait(true);
			await SaveCurrentSessionAsync().ConfigureAwait(true);
		}
	}

	private async Task CheckCompanionAsync()
	{
		_checkingCompanion = true;
		try
		{
			_companionInstalled = _module is not null && await _module.InvokeAsync<bool>("checkCompanion").ConfigureAwait(true);
		}
		catch (JSException)
		{
			_companionInstalled = false;
		}
		finally
		{
			_checkingCompanion = false;
		}
	}

	private async Task LoadAsync()
	{
		await WorkAsync("Loading your video…", async token =>
		{
			var canonical = YouTubeUrl.Canonical(Url);
			var video = await InvokeCompanionAsync<VideoInfo>("getVideoInfo", canonical, token).ConfigureAwait(true)
				?? throw new InvalidOperationException("The video details were empty.");
			if (_video is not null)
			{
				await SaveCurrentSessionAsync(true).ConfigureAwait(true);
				_sessionId = Guid.NewGuid();
				ApplyNewProjectDefaults();
			}
			_awaitingLocalFile = false;
			_video = video;
			_sessionName = video.Title;
			_choosingSource = false;
			_outputReady = false;
			_timeline = null;
			_frameMarkersReady = false;
			_frameMarkerStatus = "Reading source frame times…";
			_previewFailure = null;
			_inClip = true;
			_download = null;
			_loadedUrl = canonical;
			_range = new NumericRange(0, Math.Min(5, video.Duration));
			_previousStart = 0;
			ResetSourceCaptions();
		_captions.Clear();
			_selectedIds.Clear();
			_selected = null;
			_trackIndex = 0;
			_playhead = 0;
			QueuePlayerLoad(video);
			if (_error)
			{
				return;
			}
			_message = video.Tracks.Count > 0 ? "Video loaded. Search the source captions on the left, or add your own on the right." : "Video loaded. No existing captions were found; add your own.";
		}).ConfigureAwait(true);
	}

	private bool CanAddCaptionAt(double sourceTime) => double.IsFinite(sourceTime) && sourceTime >= _range.Start && sourceTime < _range.End;

	private async Task AddCaptionAsync()
	{
		if (_busy || _video is null) { return; }
		try
		{
			var sourceTime = _sourceTime;
			if (_timeline is not null && _module is not null) { sourceTime = (await _module.InvokeAsync<SourceFrame>("currentFrame").ConfigureAwait(true)).Start; }
			if (!CanAddCaptionAt(sourceTime)) { throw new ArgumentException("Move the playhead inside the selected clip to add a caption."); }
			ValidateCaptionDuration();
			var start = sourceTime - _range.Start;
			_selected = new Caption { Text = "Your caption here", Start = start, End = Math.Min(Duration, start + CaptionDurationSeconds) };
			_defaults.CopyTo(_selected);
			_captions.Add(_selected);
			_workspaceMode = "captions";
			await SelectAsync(_selected).ConfigureAwait(true);
		}
		catch (Exception exception) when (exception is JSException or ArgumentException) { await BrowserError(exception.Message).ConfigureAwait(true); }
	}

	/// <summary>Loads a local video selected through the browser file picker.</summary>
	[JSInvokable]
	public async Task<bool> LocalVideoLoaded(VideoInfo video)
	{
		if (_awaitingLocalFile)
		{
			if (video.Duration < _range.End)
			{
				await BrowserError("Select the original local video. This file is shorter than the saved clip range.").ConfigureAwait(true);
				return false;
			}
			_video = video;
			_awaitingLocalFile = false;
			_choosingSource = false;
			_message = "Local video reconnected. Your captions and clip range are preserved.";
			await InvokeBrowserAsync("range", _range.Start, _range.End).ConfigureAwait(true);
			await InvokeAsync(StateHasChanged);
			return true;
		}
		if (_video is not null)
		{
			await SaveCurrentSessionAsync(true).ConfigureAwait(true);
			_sessionId = Guid.NewGuid();
			ApplyNewProjectDefaults();
		}
		_video = video;
		_sessionName = video.Title;
		_choosingSource = false;
		_outputReady = false;
		_timeline = null;
		_frameMarkersReady = false;
		_frameMarkerStatus = "Reading source frame times…";
		_previewFailure = null;
		_inClip = true;
		_download = null;
		_loadedUrl = string.Empty;
		_range = new NumericRange(0, Math.Min(5, video.Duration));
		_previousStart = 0;
		ResetSourceCaptions();
			_captions.Clear();
		_selectedIds.Clear();
		_selected = null;
		_playhead = 0;
		_message = "Local video loaded. Add captions and generate a GIF on your device.";
		_error = false;
		await InvokeAsync(StateHasChanged);
		return true;
	}

	/// <summary>Shows an error from a browser file or media operation.</summary>
	[JSInvokable]
	public Task BrowserError(string message)
	{
		_error = true;
		_message = DisplayMessage(message);
		return InvokeAsync(StateHasChanged);
	}

	private async Task SelectAsync(Caption caption)
	{
		if (_busy)
		{
			return;
		}
		_selected = caption;
		_selectedIds.Clear();
		_selectedIds.Add(caption.Id);
		caption.CopyTo(_appearance);
		_playhead = caption.Start;
		_sourceTime = _range.Start + caption.Start;
		_inClip = true;
		if (_module is not null)
		{
			await InvokeBrowserAsync("seek", _range.Start + caption.Start).ConfigureAwait(true);
		}
	}

	private void RemoveCaption(Caption caption)
	{
		if (_busy)
		{
			return;
		}
		_captions.Remove(caption);
		_selectedIds.Remove(caption.Id);
		if (_selected?.Id == caption.Id)
		{
			_selected = _captions.FirstOrDefault();
		}
	}

	private async Task ChangeRangeAsync(NumericRange value)
	{
		var startMoved = Math.Abs(value.Start - _previousStart) > 0.001;
		_range = value;
		await NormaliseRangeAsync(startMoved).ConfigureAwait(true);
	}

	private Task StartChangedAsync() => NormaliseRangeAsync(true);
	private Task EndChangedAsync() => NormaliseRangeAsync(false);

	private async Task NormaliseRangeAsync(bool startMoved)
	{
		var maximum = _video?.Duration ?? 30;
		var minimum = Math.Min(_minimumClipDuration, maximum);
		_range.Start = double.IsFinite(_range.Start) ? Math.Clamp(_range.Start, 0, Math.Max(0, maximum - minimum)) : 0;
		_range.End = double.IsFinite(_range.End) ? Math.Clamp(_range.End, Math.Min(maximum, _range.Start + minimum), maximum) : maximum;
		if (Duration > 30)
		{
			if (startMoved)
			{
				_range.End = _range.Start + 30;
			}
			else
			{
				_range.Start = _range.End - 30;
			}
		}
		SelectMovedHandle(startMoved);
		SnapMarkedRange(startMoved);
		_previousStart = _range.Start;
		_playhead = 0;
		if (_module is not null)
		{
			await InvokeBrowserAsync("range", _range.Start, _range.End).ConfigureAwait(true);
		}
	}

	private void CaptionRangeChanged(NumericRange value)
	{
		if (_selected is not null && !_busy)
		{
			_selected.Start = value.Start;
			_selected.End = value.End;
		}
	}

	private async Task SeekSourceAsync(double time)
	{
		if (_busy || _video is null) { return; }
		await InvokeBrowserAsync("seek", time).ConfigureAwait(true);
		await PlaybackChanged(time).ConfigureAwait(true);
	}
	private Task PreviewLoopChangedAsync() => InvokeBrowserAsync("setPreviewLoop", LoopPreview).AsTask();

	/// <summary>Updates the clip-relative preview playhead from the player.</summary>
	[JSInvokable]
	public Task PlaybackChanged(double seconds) => UpdatePlaybackAsync(seconds, false);

	/// <summary>Updates the source playhead and transport state.</summary>
	[JSInvokable]
	public Task PlaybackStateChanged(double seconds, bool playing) => UpdatePlaybackAsync(seconds, playing);

	private Task UpdatePlaybackAsync(double seconds, bool playing)
	{
		_paddingPosition = null;
		_sourceTime = seconds;
		_sourceIsPlaying = playing;
		_inClip = double.IsFinite(seconds) && seconds >= _range.Start && seconds < _range.End;
		_playhead = _inClip ? seconds - _range.Start : 0;
		return InvokeAsync(StateHasChanged);
	}

	/// <summary>Marks the source media for the synchronised output preview as available.</summary>
	[JSInvokable]
	public Task OutputPreviewReady()
	{
		_outputReady = true;
		return InvokeAsync(StateHasChanged);
	}

	/// <summary>Reports a preview failure without disabling clip editing.</summary>
	[JSInvokable]
	public Task OutputPreviewFailed(string message)
	{
		_previewFailure = DisplayMessage(message);
		return InvokeAsync(StateHasChanged);
	}

	private async Task ChangeVideoAsync()
	{
		_choosingSource = true;
		await InvokeBrowserAsync("pauseSource").ConfigureAwait(true);
	}

	private void ResumeEditing() => _choosingSource = false;

	private async Task ExportAsync()
	{
		if (_video is null || _module is null)
		{
			return;
		}
		await WorkAsync("Rendering your clip. Larger clips can take a few minutes…", async token =>
		{
			_download = null;
			_renderPercent = null;
			_renderStage = "Preparing export";
			var request = new MemeRequest { Effects = _effects.Clone(), VideoUrl = _loadedUrl, Start = _range.Start, End = _range.End, Width = OutputWidth, FramesPerSecond = FramesPerSecond, Interpolation = Interpolation, Loop = LoopExport, Format = OutputFormat, Quality = OutputQuality, MaxSizeMegabytes = MaxSizeMegabytes, Captions = _captions };
			request.Validate();
			var result = await InvokeExportAsync(request, token).ConfigureAwait(true);
			_download = result.Url;
			_downloadCreatedAt = DateTimeOffset.UtcNow;
			_exportView = "result";
			_selectedExportVersion = result.VersionId;
			await LoadExportVersionsAsync().ConfigureAwait(true);
			_downloadFormat = OutputFormat;
			_downloadPreviewError = false;
			var target = request.MaxSizeMegabytes > 0 ? $" · target ≤ {request.MaxSizeMegabytes.ToString("0.##", CultureInfo.InvariantCulture)} MB" : " · unlimited size";
			_downloadSize = FormattableString.Invariant($"{result.Size / 1_000_000.0:0.00} MB · {result.Width}px · {result.FramesPerSecond}fps{target}");
			_message = $"Your {OutputFormat.ToString().ToUpperInvariant()} is ready. Save it below.";
		}).ConfigureAwait(true);
	}

	/// <summary>Receives measured encoding progress from the media worker.</summary>
	[JSInvokable]
	public Task RenderProgress(double? percent, string stage)
	{
		_renderPercent = percent.HasValue && double.IsFinite(percent.Value) ? Math.Clamp(percent.Value, 0, 100) : null;
		_renderStage = stage;
		return InvokeAsync(StateHasChanged);
	}

	private async Task WorkAsync(string activity, Func<CancellationToken, Task> action)
	{
		if (_busy)
		{
			return;
		}
		_busy = true;
		_error = false;
		_message = string.Empty;
		_renderStage = string.Empty;
		_renderPercent = null;
		_activity = activity;
		using var cancellation = new CancellationTokenSource();
		_cancellation = cancellation;
		try { await action(cancellation.Token).ConfigureAwait(true); }
		catch (OperationCanceledException) { _message = "Processing cancelled."; }
		catch (Exception exception) when (exception is HttpRequestException or ArgumentException or InvalidOperationException or JSException)
		{
			_error = true;
			_message = DisplayMessage(exception.Message);
		}
		finally { _busy = false; _cancellation = null; }
	}

	private async Task Cancel()
	{
		_cancellation?.Cancel();
		if (_module is not null)
		{
			await InvokeBrowserAsync("cancel").ConfigureAwait(true);
		}
	}

	private async ValueTask InvokeBrowserAsync(string method, params object?[] arguments)
	{
		try
		{
			if (_module is not null)
			{
				await _module.InvokeVoidAsync(method, arguments).ConfigureAwait(true);
			}
		}
		catch (JSException exception)
		{
			_error = true;
			_message = DisplayMessage(exception.Message);
		}
	}

	private async Task<T> InvokeCompanionAsync<T>(string method, object request, CancellationToken token)
	{
		try
		{
			if (_module is null)
			{
				throw new InvalidOperationException("The editor is still loading. Try again shortly.");
			}
			return await _module.InvokeAsync<T>(method, token, request).ConfigureAwait(true);
		}
		catch (JSException exception)
		{
			throw new InvalidOperationException(exception.Message, exception);
		}
	}

	private async Task<MediaDownload> InvokeExportAsync(MemeRequest request, CancellationToken token)
	{
		try
		{
			return await _module!.InvokeAsync<MediaDownload>("exportMedia", token, request, _video, AssSubtitles.Create(request.Captions, request.Width, Math.Max(1, (int)Math.Round((double)request.Width * _video!.Height / _video.Width))), new ExportContext(_sessionId, JsonSerializer.Serialize(CaptureProject(), ProjectJson), ThisAssembly.AssemblyInformationalVersion)).ConfigureAwait(true);
		}
		catch (JSException exception)
		{
			throw new InvalidOperationException(exception.Message, exception);
		}
	}

	/// <summary>Updates a range control to fit its container width.</summary>
	[JSInvokable]
	public Task RangeWidthChanged(string kind, double width)
	{
		if (kind == "clip")
		{
			_rangeWidth = width;
		}
		else
		{
			_captionWidth = width;
		}
		return InvokeAsync(StateHasChanged);
	}

	private string CaptionStyle(Caption caption)
	{
		var shadow = caption.DropShadow ? FormattableString.Invariant($"{caption.ShadowDepth / 4.8:0.##}cqw {caption.ShadowDepth / 4.8:0.##}cqw {caption.ShadowBlur / 4.8:0.##}cqw rgb(0 0 0 / {caption.ShadowOpacity}%)") : "none";
		var outline = caption.Outline ? FormattableString.Invariant($"{caption.OutlineWidth / 4.8:0.##}cqw #000") : "0 transparent";
		var guide = ShowGuides ? "1px dashed #c4f366" : "none";
		var layout = CaptionGeometry.Measure(caption, 480, 480.0 * (_video?.Height ?? 270) / (_video?.Width ?? 480));
		var alignment = layout.HorizontalAnchor switch { 0 => "left", 1 => "right", _ => "center" };
		return FormattableString.Invariant($"font-size:{caption.FontSize / 4.8:0.##}cqw;text-shadow:{shadow};-webkit-text-stroke:{outline};outline:{guide};left:{layout.X / 4.8:0.####}cqw;top:{layout.Y / 4.8:0.####}cqw;bottom:auto;width:{layout.Width / 4.8:0.####}cqw;transform:translate(-{layout.HorizontalAnchor * 100:0.##}%,-{layout.VerticalAnchor * 100:0.##}%);text-align:{alignment}");
	}

	private static string Time(double seconds) => seconds.ToString("0.00", CultureInfo.InvariantCulture);
	private static string FormatName(MemeOutputFormat format) => format switch { MemeOutputFormat.Jxl => "JPEG XL", MemeOutputFormat.WebP => "WebP", _ => format.ToString().ToUpperInvariant() };

	private static string DisplayMessage(string message) => message.Split('\n', 2)[0].Trim();


}
