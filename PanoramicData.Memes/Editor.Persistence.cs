using System.Text.Json;
using Microsoft.JSInterop;
using PanoramicData.Blazor.Models;
using PanoramicData.Memes.Core;

namespace PanoramicData.Memes;

public partial class Editor
{
	private static readonly JsonSerializerOptions ProjectJson = new(JsonSerializerDefaults.Web) { WriteIndented = true };
	private bool LoopPreview { get; set; }
	private string _sessionName = string.Empty;
	private Guid _sessionId = Guid.NewGuid();
	private bool _sessionsReady;
	private bool _sessionExists;
	private bool _disposed;
	private Task _saveQueue = Task.CompletedTask;
	private bool _restoringSession;
	private bool _awaitingLocalFile;
	private bool _showSessions;
	private string? _lastAttemptJson;
	private string _storageStatus = "Preparing autosave…";
	private IReadOnlyList<MemeSessionSummary> _sessions = [];

	private MemeProject CaptureProject() => new()
	{
		ShowSourceCaptions = ShowSourceCaptions, IncludeAudio = IncludeAudio, IncludeVersionInFileName = IncludeVersionInFileName, Effects = _effects.Clone(), CaptionDurationSeconds = CaptionDurationSeconds, Name = _sessionName, Interpolation = Interpolation, Loop = LoopExport, PreviewLoop = LoopPreview,
		SelectedClipHandle = _selectedClipHandle, WorkspaceMode = _workspaceMode,
		SourceUrl = _loadedUrl, SourceInput = Url, Video = _video, Start = _range.Start, End = _range.End,
		Captions = _captions, Defaults = _defaults, Appearance = _appearance, SelectedCaptionIds = [.. _selectedIds], EditingCaptionId = _selected?.Id, ShowGuides = ShowGuides, Width = OutputWidth,
		FramesPerSecond = FramesPerSecond, Format = OutputFormat, Quality = OutputQuality, MaxSizeMegabytes = MaxSizeMegabytes
	};

	private async Task InitialiseSessionsAsync()
	{
		try
		{
			var saved = await _module!.InvokeAsync<SavedMemeSession?>("getActiveSession").ConfigureAwait(true);
			if (saved is not null)
			{
				await RestoreSessionAsync(saved.Id, saved.Json).ConfigureAwait(true);
			}
		}
		catch (Exception exception) when (exception is JSException or JsonException or ArgumentException)
		{
			_storageStatus = "Could not restore the last session. Open Projects or import a JSON project.";
		}
		_sessionsReady = true;
		if (_workspaceMode == "projects") { await ShowSessionsAsync().ConfigureAwait(true); }
	}

	private bool CanSaveSession => _sessionsReady && _module is not null && !_restoringSession && !_disposed;

	private Task SaveCurrentSessionAsync(bool force = false)
	{
		if (!CanSaveSession || (!force && !HasSessionContent))
		{
			return CanSaveSession ? QueueCurrentProjectLinkAsync() : Task.CompletedTask;
		}
		var json = JsonSerializer.Serialize(CaptureProject(), ProjectJson);
		if (!force && json == _lastAttemptJson)
		{
			return Task.CompletedTask;
		}
		_lastAttemptJson = json;
		var previous = _saveQueue.IsCompletedSuccessfully ? Task.CompletedTask : _saveQueue;
		_saveQueue = StoreSessionAfterAsync(previous, _sessionId, SessionDisplayName, json);
		return Task.WhenAll(_saveQueue, QueueProjectLinkAsync(_sessionId, json));
	}

	private async Task StoreSessionAfterAsync(Task previous, Guid id, string name, string json)
	{
		await previous.ConfigureAwait(true);
		try
		{
			await _module!.InvokeVoidAsync("saveSession", id, name, json).ConfigureAwait(true);
			if (_message == _storageStatus && _error)
			{
				_message = string.Empty;
				_error = false;
			}
			_sessionExists = true;
			_storageStatus = "Saved automatically in this browser";
		}
		catch (JSException)
		{
			_storageStatus = "Autosave failed. Export JSON to keep your work, or use Save session to retry.";
			_message = _storageStatus;
			_error = true;
		}
		if (!_disposed)
		{
			await InvokeAsync(StateHasChanged);
		}
	}

	private string SessionDisplayName => string.IsNullOrWhiteSpace(_sessionName) ? _video?.Title ?? "Untitled session" : _sessionName.Trim();

	private bool HasSessionContent => _sessionExists || _video is not null || !string.IsNullOrWhiteSpace(_sessionName) || !string.IsNullOrWhiteSpace(Url);

	private async Task SaveSessionNowAsync()
	{
		await SaveCurrentSessionAsync(true).ConfigureAwait(true);
		await ShowSessionsAsync().ConfigureAwait(true);
	}

	private async Task ShowSessionsAsync()
	{
		await SaveCurrentSessionAsync().ConfigureAwait(true);
		try
		{
			_sessions = await _module!.InvokeAsync<MemeSessionSummary[]>("listSessions").ConfigureAwait(true);
			_historyPage = 0;
			_showSessions = true;
		}
		catch (JSException exception)
		{
			await BrowserError(exception.Message).ConfigureAwait(true);
		}
	}

	private async Task OpenSessionAsync(Guid id)
	{
		await SaveCurrentSessionAsync(true).ConfigureAwait(true);
		try
		{
			var saved = await _module!.InvokeAsync<SavedMemeSession?>("getSession", id).ConfigureAwait(true)
				?? throw new ArgumentException("This browser session could not be found.");
			await RestoreSessionAsync(saved.Id, saved.Json).ConfigureAwait(true);
			if (_workspaceMode == "projects") { _workspaceMode = "source"; }
		}
		catch (Exception exception) when (exception is JSException or JsonException or ArgumentException)
		{
			await BrowserError(exception.Message).ConfigureAwait(true);
		}
	}

	private async Task RestoreSessionAsync(Guid id, string json)
	{
		var project = JsonSerializer.Deserialize<MemeProject>(json, ProjectJson)
			?? throw new ArgumentException("The JSON file does not contain a meme project.");
		project.Validate();
		_restoringSession = true;
		try
		{
			await InvokeBrowserAsync("resetSource").ConfigureAwait(true);
			ApplyProjectState(id, project);
			_message = _awaitingLocalFile ? "Session restored. Select the original local video to reconnect it; your captions and clip range are preserved." : "Session restored. Your clip, captions and export settings are ready.";
			if (_video is not null && !_awaitingLocalFile)
			{
				QueuePlayerLoad(_video);
			}
			_lastAttemptJson = null;
		}
		finally
		{
			_restoringSession = false;
		}
	}

	private void ApplyProjectState(Guid id, MemeProject project)
	{
		_showShare = false;
		_pendingPlayer = null;
		_sourcePlayerLoading = false;
		_sourcePlayerFailure = null;
		_selectedClipHandle = project.SelectedClipHandle;
		_workspaceMode = project.Video is null ? "source" : project.WorkspaceMode ?? _workspaceMode;
		_workspaceSized |= project.WorkspaceMode is not null;
		_sessionId = id;
		_sessionExists = true;
		_sessionName = project.Name;
		CaptionDurationSeconds = project.CaptionDurationSeconds;
		_video = project.Video;
		_loadedUrl = project.SourceUrl;
		Url = string.IsNullOrEmpty(project.SourceInput) ? project.SourceUrl : project.SourceInput;
		_range = new NumericRange(project.Start, project.End);
		_previousStart = project.Start;
		_captionOrigin = project.Start;
		ResetSourceCaptions();
		_captions.Clear();
		_captions.AddRange(project.Captions);
		_selectedIds.Clear();
		_selectedIds.UnionWith(project.SelectedCaptionIds.Where(id => _captions.Any(caption => caption.Id == id)));
		_selected = _captions.FirstOrDefault(caption => caption.Id == project.EditingCaptionId) ?? _captions.FirstOrDefault();
		project.Defaults.CopyTo(_defaults);
		project.Appearance.CopyTo(_appearance);
		ApplyOutputState(project);
		ResetRestoredPlayerState(project);
	}

	private void ResetRestoredPlayerState(MemeProject project)
	{
		_paddingPosition = null;
		_sourceIsPlaying = false;
		_outputReady = false;
		_timeline = null;
		_frameMarkersReady = false;
		_frameMarkerStatus = "Reading source frame times…";
		_previewFailure = null;
		_download = null;
		_downloadCreatedAt = null;
		_exportVersions = [];
		_selectedExportVersion = null;
		_versionPage = 0;
		_playhead = 0;
		_inClip = true;
		_sourceTime = project.Start;
		_awaitingLocalFile = _video is not null && string.IsNullOrEmpty(_loadedUrl);
		_choosingSource = _awaitingLocalFile;
		_showSessions = false;
		_error = false;
	}

	private void ApplyOutputState(MemeProject project)
	{
		_sourceDefaultFps = null;
		ShowSourceCaptions = project.ShowSourceCaptions;
		IncludeAudio = project.IncludeAudio;
		project.Effects.CopyTo(_effects);
		ApplyDownloadNaming(project.IncludeVersionInFileName);
		Interpolation = project.Interpolation;
		LoopExport = project.Loop;
		LoopPreview = project.PreviewLoop;
		ShowGuides = project.ShowGuides;
		OutputWidth = project.Width;
		FramesPerSecond = project.FramesPerSecond;
		OutputFormat = project.Format;
		OutputQuality = project.Quality;
		MaxSizeMegabytes = project.MaxSizeMegabytes;
	}

	private async Task NewSessionAsync()
	{
		await SaveCurrentSessionAsync(true).ConfigureAwait(true);
		var project = NewProjectWithDefaults();
		await RestoreSessionAsync(Guid.NewGuid(), JsonSerializer.Serialize(project, ProjectJson)).ConfigureAwait(true);
	}

	private async Task ExportProjectAsync()
	{
		await SaveCurrentSessionAsync(true).ConfigureAwait(true);
		await InvokeBrowserAsync("downloadProject", JsonSerializer.Serialize(CaptureProject(), ProjectJson), ExportFileName.CreateJson(SessionDisplayName)).ConfigureAwait(true);
	}

	/// <summary>Imports portable project JSON as a new session, preserving the previous session.</summary>
	[JSInvokable]
	public async Task ImportProject(string json)
	{
		try
		{
			await SaveCurrentSessionAsync(true).ConfigureAwait(true);
			await RestoreSessionAsync(Guid.NewGuid(), json).ConfigureAwait(true);
		}
		catch (Exception exception) when (exception is JsonException or ArgumentException)
		{
			_error = true;
			_message = DisplayMessage(exception.Message);
		}
		await InvokeAsync(StateHasChanged);
	}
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
