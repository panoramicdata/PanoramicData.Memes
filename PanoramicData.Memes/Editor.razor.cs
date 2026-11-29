using System.Globalization;
using System.Text.Json;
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
	private bool _frameMarkersReady;
	private double _minimumClipDuration = 1 / 30.0;
	private string _frameMarkerStatus = "Reading source frame times…";
	private int _trackIndex;
	private int OutputWidth { get; set; } = 480;
	private int FramesPerSecond { get; set; } = 15;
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
	private double? _renderPercent;
	private string _renderStage = string.Empty;
	private IJSObjectReference? _module;
	private DotNetObjectReference<Editor>? _reference;
	private CancellationTokenSource? _cancellation;
	private double Duration => _range.End - _range.Start;
	private string DurationLabel => Duration.ToString(Duration < 1 ? "0.###" : "0.0", CultureInfo.InvariantCulture);
	private bool IsEditing => _video is not null && !_choosingSource;
	private string StageStyle => FormattableString.Invariant($"aspect-ratio:{_video?.Width ?? 16}/{_video?.Height ?? 9}");
	private IEnumerable<Caption> ActiveCaptions => _captions.Where(x => _playhead >= x.Start && _playhead < x.End);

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
				await CheckCompanionAsync().ConfigureAwait(true);
				await InitialiseSessionsAsync().ConfigureAwait(true);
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
			await SaveCurrentSessionAsync().ConfigureAwait(true);
		}
	}

	private async Task LoadCaptionDefaultsAsync()
	{
		try
		{
			var json = await _module!.InvokeAsync<string?>("getCaptionDefaults").ConfigureAwait(true);
			if (!string.IsNullOrEmpty(json))
			{
				var saved = JsonSerializer.Deserialize<CaptionAppearance>(json);
				saved?.Validate();
				saved?.CopyTo(_defaults);
			}
		}
		catch (Exception exception) when (exception is JSException or JsonException or ArgumentException)
		{
			_message = "Saved caption defaults could not be loaded. Factory defaults are in use.";
		}
		_defaults.CopyTo(_appearance);
	}

	private Task SaveCaptionDefaultsAsync() => WorkAsync("Saving caption defaults…", async _ =>
	{
		_appearance.Validate();
		try
		{
			await _module!.InvokeVoidAsync("saveCaptionDefaults", JsonSerializer.Serialize(_appearance)).ConfigureAwait(true);
		}
		catch (JSException exception)
		{
			throw new InvalidOperationException("Caption defaults could not be saved. Check that browser storage is enabled.", exception);
		}
		_appearance.CopyTo(_defaults);
		_message = "Defaults saved in this browser for new and imported captions.";
	});

	private void ToggleCaption(Caption caption, ChangeEventArgs args)
	{
		if (args.Value is true)
		{
			_selectedIds.Add(caption.Id);
			_selected = caption;
			caption.CopyTo(_appearance);
		}
		else
		{
			_selectedIds.Remove(caption.Id);
		}
	}

	private void ApplySelectedAppearance() => ApplyAppearance(_captions.Where(caption => _selectedIds.Contains(caption.Id)));
	private void ApplyAllAppearance() => ApplyAppearance(_captions);
	private void SelectAllCaptions() => _selectedIds.UnionWith(_captions.Select(caption => caption.Id));
	private void ClearCaptionSelection() => _selectedIds.Clear();
	private void UseCaptionDefaults() => _defaults.CopyTo(_appearance);

	private void ApplyAppearance(IEnumerable<Caption> captions)
	{
		try
		{
			_appearance.Validate();
			var count = 0;
			foreach (var caption in captions)
			{
				_appearance.CopyTo(caption);
				count++;
			}
			_error = false;
			_message = $"Appearance applied to {count} captions. Text and timing are unchanged.";
		}
		catch (ArgumentException exception)
		{
			_error = true;
			_message = exception.Message;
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
			}
			_awaitingLocalFile = false;
			_video = video;
			_choosingSource = false;
			_outputReady = false;
			_frameMarkersReady = false;
			_frameMarkerStatus = "Reading source frame times…";
			_previewFailure = null;
			_inClip = true;
			_download = null;
			_loadedUrl = canonical;
			_range = new NumericRange(0, Math.Min(5, video.Duration));
			_previousStart = 0;
			_captions.Clear();
			_selectedIds.Clear();
			_selected = null;
			_trackIndex = 0;
			_playhead = 0;
			if (_module is not null)
			{
				await InvokeBrowserAsync("load", video, _reference, _range.Start, _range.End).ConfigureAwait(true);
			}
			if (_error)
			{
				return;
			}
			_message = video.Tracks.Count > 0 ? "Video loaded. Start fresh or import a caption track." : "Video loaded. No existing captions were found; add your own.";
		}).ConfigureAwait(true);
	}

	private Task AddCaptionAsync()
	{
		if (_busy || _video is null)
		{
			return Task.CompletedTask;
		}
		_selected = new Caption { Text = "Your caption here", Start = 0, End = Duration };
		_defaults.CopyTo(_selected);
		_captions.Add(_selected);
		return SelectAsync(_selected);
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
		}
		_video = video;
		_choosingSource = false;
		_outputReady = false;
		_frameMarkersReady = false;
		_frameMarkerStatus = "Reading source frame times…";
		_previewFailure = null;
		_inClip = true;
		_download = null;
		_loadedUrl = string.Empty;
		_range = new NumericRange(0, Math.Min(5, video.Duration));
		_previousStart = 0;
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

	private async Task ImportAsync()
	{
		if (_video is null || _trackIndex < 0 || _trackIndex >= _video.Tracks.Count)
		{
			return;
		}
		var track = _video.Tracks[_trackIndex];
		await WorkAsync("Importing captions…", async token =>
		{
			var json = await InvokeCompanionAsync<string>("getCaptions", new CaptionImportRequest(_loadedUrl, track.Language, track.Automatic, _range.Start, _range.End), token).ConfigureAwait(true);
			var imported = CaptionParser.Parse(json, _range.Start, _range.End);
			foreach (var caption in imported)
			{
				_defaults.CopyTo(caption);
			}
			_captions.AddRange(imported);
			_selected = imported.FirstOrDefault() ?? _selected;
			if (_selected is not null)
			{
				_selected.CopyTo(_appearance);
				_selectedIds.Add(_selected.Id);
			}
			_message = $"Imported {imported.Count} captions from the selected clip. They are ready to edit.";
		}).ConfigureAwait(true);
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

	private async Task PreviewAsync()
	{
		if (_module is not null && !_busy && _video is not null)
		{
			await InvokeBrowserAsync("preview", _range.Start, _range.End).ConfigureAwait(true);
		}
	}

	/// <summary>Updates the clip-relative preview playhead from the player.</summary>
	[JSInvokable]
	public Task PlaybackChanged(double seconds)
	{
		_sourceTime = seconds;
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

	/// <summary>Enables inclusive frame marks after source timestamps have been read.</summary>
	[JSInvokable]
	public Task SourceFramesReady(SourceFrameMetadata metadata)
	{
		if (_video is null || _video.Id != metadata.VideoId || !ValidFrameMetadata(metadata))
		{
			return Task.CompletedTask;
		}
		_video = _video with { Duration = Math.Max(_video.Duration, metadata.Duration), FrameRate = metadata.FrameRate };
		_minimumClipDuration = Math.Min(metadata.MinimumFrameDuration, _video.Duration);
		_frameMarkersReady = true;
		_frameMarkerStatus = "In and out marks include the selected frame. Shortcuts: I / O when the editor has focus.";
		return InvokeAsync(StateHasChanged);
	}

	private static bool ValidFrameMetadata(SourceFrameMetadata metadata) => double.IsFinite(metadata.Duration) && metadata.Duration > 0 && double.IsFinite(metadata.FrameRate) && metadata.FrameRate > 0 && double.IsFinite(metadata.MinimumFrameDuration) && metadata.MinimumFrameDuration > 0;

	/// <summary>Reports source-frame discovery errors without disabling range editing.</summary>
	[JSInvokable]
	public Task SourceFramesFailed(string message)
	{
		_frameMarkerStatus = DisplayMessage(message);
		return InvokeAsync(StateHasChanged);
	}

	/// <summary>Places the in mark at the displayed source frame without pausing playback.</summary>
	[JSInvokable]
	public Task MarkClipIn() => SetFrameMarkAsync(true);

	/// <summary>Places the out mark after the displayed source frame so that frame is included.</summary>
	[JSInvokable]
	public Task MarkClipOut() => SetFrameMarkAsync(false);

	private async Task SetFrameMarkAsync(bool markIn)
	{
		if (_busy || !_frameMarkersReady || _module is null || _video is null)
		{
			return;
		}
		try
		{
			var frame = await _module.InvokeAsync<SourceFrame>("currentFrame").ConfigureAwait(true);
			var current = new ClipInterval(_range.Start, _range.End);
			var interval = markIn ? ClipMarks.SetIn(current, frame, _video.Duration) : ClipMarks.SetOut(current, frame, _video.Duration);
			_range = new NumericRange(interval.Start, interval.End);
			_previousStart = interval.Start;
			await InvokeBrowserAsync("markRange", interval.Start, interval.End).ConfigureAwait(true);
			_error = false;
			_message = $"{(markIn ? "In" : "Out")} set to frame at {frame.Start.ToString("0.###", CultureInfo.InvariantCulture)}s, inclusive.";
		}
		catch (Exception exception) when (exception is JSException or ArgumentException)
		{
			await BrowserError(exception.Message).ConfigureAwait(true);
		}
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
			var request = new MemeRequest { VideoUrl = _loadedUrl, Start = _range.Start, End = _range.End, Width = OutputWidth, FramesPerSecond = FramesPerSecond, Format = OutputFormat, Quality = OutputQuality, MaxSizeMegabytes = MaxSizeMegabytes, Captions = _captions };
			request.Validate();
			var result = await InvokeExportAsync(request, token).ConfigureAwait(true);
			_download = result.Url;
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
			return await _module!.InvokeAsync<MediaDownload>("exportMedia", token, request, _video, AssSubtitles.Create(request.Captions, request.Width, Math.Max(1, (int)Math.Round((double)request.Width * _video!.Height / _video.Width)))).ConfigureAwait(true);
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
		return FormattableString.Invariant($"font-size:{caption.FontSize / 4.8:0.##}cqw;text-shadow:{shadow};-webkit-text-stroke:{outline};outline:{guide}");
	}

	private static string Time(double seconds) => seconds.ToString("0.00", CultureInfo.InvariantCulture);
	private static string FormatName(MemeOutputFormat format) => format switch { MemeOutputFormat.Jxl => "JPEG XL", MemeOutputFormat.WebP => "WebP", _ => format.ToString().ToUpperInvariant() };

	private static string DisplayMessage(string message) => message.Split('\n', 2)[0].Trim();

	/// <summary>Releases the player, observers and browser download URL.</summary>
	public async ValueTask DisposeAsync()
	{
		_disposed = true;
		await _saveQueue.ConfigureAwait(true);
		_cancellation?.Cancel();
		if (_module is not null)
		{
			await InvokeBrowserAsync("dispose").ConfigureAwait(true);
			await _module.DisposeAsync().ConfigureAwait(true);
		}
		_reference?.Dispose();
	}

}
