using Microsoft.JSInterop;
using PanoramicData.Blazor.Models;
using PanoramicData.Memes.Core;

namespace PanoramicData.Memes;

public partial class Editor
{
	private List<Caption> _sourceCaptions = [];
	private readonly HashSet<Guid> _sourceSelection = [];
	private string _sourceSearch = string.Empty;
	private string? _transcriptKey;
	private bool _sourceCaptionsLoading;
	private int _sourceCaptionGeneration;
	private string? _transcriptError;
	private int _sourcePage;
	private string _sourceView = "follow";
	private string SourceSearch { get => _sourceSearch; set { _sourceSearch = value; _sourcePage = 0; FollowSourcePage(); } }
	private IEnumerable<Caption> MatchingSourceCaptions => string.IsNullOrWhiteSpace(_sourceSearch) ? SourceScope : _sourceCaptions.Where(caption => caption.Text.Contains(_sourceSearch, StringComparison.OrdinalIgnoreCase));
	private IEnumerable<Caption> SourceScope => _sourceView == "clip" ? _sourceCaptions.Where(SourceOverlapsClip) : _sourceCaptions;
	private bool CurrentSourceCaption(Caption caption) => _sourceTime >= caption.Start && _sourceTime < caption.End;
	private void SourceViewChanged() { _sourcePage = 0; FollowSourcePage(); }
	private void PreviousSourcePage() { StopFollowingSource(); _sourcePage = Math.Max(0, CurrentSourcePage - 1); }
	private void NextSourcePage() { StopFollowingSource(); _sourcePage = Math.Min(SourcePageCount - 1, CurrentSourcePage + 1); }
	private void StopFollowingSource()
	{
		if (_sourceView == "follow" && string.IsNullOrWhiteSpace(_sourceSearch)) { _sourceView = "all"; }
	}

	private void FollowSourcePage()
	{
		if (_sourceView != "follow" || !string.IsNullOrWhiteSpace(_sourceSearch) || _sourceCaptions.Count == 0) { return; }
		var low = 0;
		var high = _sourceCaptions.Count - 1;
		while (low < high)
		{
			var middle = (low + high + 1) / 2;
			if (_sourceCaptions[middle].Start <= _sourceTime) { low = middle; }
			else { high = middle - 1; }
		}
		_sourcePage = low / _sourcePageSize;
	}
	private int SourcePageCount => Math.Max(1, (MatchingSourceCaptions.Count() + _sourcePageSize - 1) / _sourcePageSize);
	private int CurrentSourcePage => Math.Min(_sourcePage, SourcePageCount - 1);
	private IEnumerable<Caption> VisibleSourceCaptions => MatchingSourceCaptions.Skip(CurrentSourcePage * _sourcePageSize).Take(_sourcePageSize);
	private List<Caption> SelectedSourceCaptions => [.. _sourceCaptions.Where(caption => _sourceSelection.Contains(caption.Id)).OrderBy(caption => caption.Start)];
	private void ResetSourceCaptions()
	{
		ResetPresetSamples();
		_sourceCaptions.Clear();
		_sourceSelection.Clear();
		_sourceSearch = string.Empty;
		_sourceView = "follow";
		_sourcePage = 0;
		_trackIndex = 0;
		_transcriptKey = null;
		_sourceCaptionGeneration++;
		_transcriptError = null;
		_sourceCaptionsLoading = false;
	}

	private async Task SourceTrackChangedAsync()
	{
		_transcriptKey = null;
		await LoadSourceCaptionsAsync().ConfigureAwait(true);
	}

	private async Task LoadSourceCaptionsAsync()
	{
		if (_video is null || _trackIndex < 0 || _trackIndex >= _video.Tracks.Count) { return; }
		var key = _loadedUrl + "|" + _trackIndex;
		if (_transcriptKey == key) { return; }
		_transcriptKey = key;
		var generation = ++_sourceCaptionGeneration;
		_sourceCaptionsLoading = true;
		_transcriptError = null;
		_sourceCaptions.Clear();
		_sourceSelection.Clear();
		_sourcePage = 0;
		var video = _video;
		var track = video.Tracks[_trackIndex];
		try
		{
			var json = await InvokeCompanionAsync<string>("getCaptions", new CaptionImportRequest(_loadedUrl, track.Language, track.Automatic, 0, video.Duration), CancellationToken.None).ConfigureAwait(true);
			ApplySourceTranscript(generation, json, video.Duration);
		}
		catch (Exception exception) when (exception is JSException or InvalidOperationException or System.Text.Json.JsonException)
		{
			if (_sourceCaptionGeneration == generation) { _transcriptError = DisplayMessage(exception.Message); }
		}
		finally
		{
			if (_sourceCaptionGeneration == generation) { _sourceCaptionsLoading = false; }
			await InvokeAsync(StateHasChanged);
		}
	}

	private void ApplySourceTranscript(int generation, string json, double duration)
	{
		if (_sourceCaptionGeneration == generation)
		{
			_sourceCaptions = [.. CaptionParser.Parse(json, 0, duration).OrderBy(caption => caption.Start)];
			FollowSourcePage();
		}
	}

	private void ToggleSourceCaption(Caption caption)
	{
		if (!_sourceSelection.Add(caption.Id)) { _sourceSelection.Remove(caption.Id); }
	}

	private async Task SeekSourceCaptionAsync(Caption caption)
	{
		await InvokeBrowserAsync("seek", caption.Start).ConfigureAwait(true);
		await PlaybackChanged(caption.Start).ConfigureAwait(true);
	}

	private Task SourceSelectionInAsync() => MarkSourceSelectionAsync(true);
	private Task SourceSelectionOutAsync() => MarkSourceSelectionAsync(false);
	private async Task MarkSourceSelectionAsync(bool moveIn)
	{
		var selection = SelectedSourceCaptions;
		if (selection.Count == 0 || _video is null || _busy) { return; }
		var source = moveIn ? selection[0] : selection.MaxBy(caption => caption.End)!;
		var frame = SourceCaptionFrame(source, moveIn);
		var current = new ClipInterval(_range.Start, _range.End);
		var interval = moveIn ? ClipMarks.SetIn(current, frame, _video.Duration) : ClipMarks.SetOut(current, frame, _video.Duration);
		_range = new NumericRange(interval.Start, interval.End);
		_selectedClipHandle = moveIn ? "in" : "out";
		SnapMarkedRange(moveIn);
		_previousStart = _range.Start;
		await InvokeBrowserAsync("markRange", _range.Start, _range.End).ConfigureAwait(true);
		await InvokeBrowserAsync("seek", frame.Start).ConfigureAwait(true);
		await PlaybackChanged(frame.Start).ConfigureAwait(true);
	}

	private SourceFrame SourceCaptionFrame(Caption caption, bool moveIn)
	{
		if (_timeline is not null) { return _timeline[_timeline.Find(moveIn ? caption.Start : Math.BitDecrement(caption.End))]; }
		var first = moveIn ? caption.Start : Math.Max(0, caption.End - _minimumClipDuration);
		return new SourceFrame(first, Math.Min(_video!.Duration, first + _minimumClipDuration));
	}

	private bool SourceOverlapsClip(Caption caption) => caption.End > _range.Start && caption.Start < _range.End;

	private Task CopySourceSelectionAsync() => CopySourceCaptionsAsync(SelectedSourceCaptions);
	private Task CopySourceCaptionAsync(Caption caption) => CopySourceCaptionsAsync([caption]);
	private async Task CopySourceCaptionsAsync(List<Caption> sources)
	{
		if (_video is null || _busy || sources.Count == 0) { return; }
		var first = sources.Min(caption => caption.Start);
		var last = sources.Max(caption => caption.End);
		if (first < _range.Start || last > _range.End)
		{
			_range = new NumericRange(first, Math.Min(last, first + 30));
			await NormaliseRangeAsync(true).ConfigureAwait(true);
		}
		foreach (var source in sources.Where(SourceOverlapsClip))
		{
			var caption = new Caption { Text = source.Text, Start = Math.Max(source.Start, _range.Start) - _range.Start, End = Math.Min(source.End, _range.End) - _range.Start };
			_defaults.CopyTo(caption);
			_captions.Add(caption);
			_selected = caption;
		}
		_captionPage = CaptionPageCount - 1;
		_workspaceMode = "captions";
		if (_selected is not null) { await SelectAsync(_selected).ConfigureAwait(true); }
	}
}
