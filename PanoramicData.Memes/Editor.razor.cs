using System.Globalization;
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
	private Caption? _selected;
	private double _playhead;
	private int _trackIndex;
	private int OutputWidth { get; set; } = 480;
	private int FramesPerSecond { get; set; } = 15;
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
	private IJSObjectReference? _module;
	private DotNetObjectReference<Editor>? _reference;
	private CancellationTokenSource? _cancellation;
	private double Duration => _range.End - _range.Start;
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
				await CheckCompanionAsync().ConfigureAwait(true);
				StateHasChanged();
			}
			catch (JSException exception)
			{
				_message = DisplayMessage(exception.Message);
				_error = true;
				StateHasChanged();
			}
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
			_video = video;
			_loadedUrl = canonical;
			_range = new NumericRange(0, Math.Min(5, video.Duration));
			_previousStart = 0;
			_captions.Clear();
			_selected = null;
			_trackIndex = 0;
			_playhead = 0;
			if (_module is not null)
			{
				await InvokeBrowserAsync("load", video.Id, _reference, _range.Start, _range.End).ConfigureAwait(true);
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
		_captions.Add(_selected);
		return SelectAsync(_selected);
	}

	/// <summary>Loads a local video selected through the browser file picker.</summary>
	[JSInvokable]
	public Task LocalVideoLoaded(VideoInfo video)
	{
		_video = video;
		_loadedUrl = string.Empty;
		_range = new NumericRange(0, Math.Min(5, video.Duration));
		_previousStart = 0;
		_captions.Clear();
		_selected = null;
		_playhead = 0;
		_message = "Local video loaded. Add captions and generate a GIF on your device.";
		_error = false;
		return InvokeAsync(StateHasChanged);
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
			_captions.AddRange(imported);
			_selected = imported.FirstOrDefault() ?? _selected;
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
		_range.Start = double.IsFinite(_range.Start) ? Math.Clamp(_range.Start, 0, Math.Max(0, maximum - 0.1)) : 0;
		_range.End = double.IsFinite(_range.End) ? Math.Clamp(_range.End, _range.Start + 0.1, maximum) : maximum;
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
		_playhead = Math.Clamp(seconds - _range.Start, 0, Duration);
		return InvokeAsync(StateHasChanged);
	}

	private async Task ExportAsync()
	{
		if (_video is null || _module is null)
		{
			return;
		}
		await WorkAsync("Rendering your GIF. Larger clips can take a few minutes…", async token =>
		{
			var request = new MemeRequest { VideoUrl = _loadedUrl, Start = _range.Start, End = _range.End, Width = OutputWidth, FramesPerSecond = FramesPerSecond, MaxSizeMegabytes = MaxSizeMegabytes, Captions = _captions };
			request.Validate();
			var result = await InvokeExportAsync(request, token).ConfigureAwait(true);
			_download = result.Url;
			_downloadSize = (result.Size / 1_000_000.0).ToString("0.00", CultureInfo.InvariantCulture) + " MB";
			_message = "Your GIF is ready. Save it below.";
		}).ConfigureAwait(true);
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

	private async Task<DownloadResult> InvokeExportAsync(MemeRequest request, CancellationToken token)
	{
		try
		{
			return await _module!.InvokeAsync<DownloadResult>("exportGif", token, request, _video, AssSubtitles.Create(request.Captions, request.Width, Math.Max(1, (int)Math.Round((double)request.Width * _video!.Height / _video.Width)))).ConfigureAwait(true);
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
		var shadow = caption.DropShadow ? "2px 2px 3px #000" : "none";
		var outline = caption.Outline ? "2px #000" : "0 transparent";
		var guide = ShowGuides ? "1px dashed #c4f366" : "none";
		return FormattableString.Invariant($"font-size:{caption.FontSize / 4.8:0.##}cqw;text-shadow:{shadow};-webkit-text-stroke:{outline};outline:{guide}");
	}

	private static string Time(double seconds) => seconds.ToString("0.00", CultureInfo.InvariantCulture);

	private static string DisplayMessage(string message) => message.Split('\n', 2)[0].Trim();

	/// <summary>Releases the player, observers and browser download URL.</summary>
	public async ValueTask DisposeAsync()
	{
		_cancellation?.Cancel();
		if (_module is not null)
		{
			await InvokeBrowserAsync("dispose").ConfigureAwait(true);
			await _module.DisposeAsync().ConfigureAwait(true);
		}
		_reference?.Dispose();
	}

	private sealed record DownloadResult(string Url, long Size);
}
