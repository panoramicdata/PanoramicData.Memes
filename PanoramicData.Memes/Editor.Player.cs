using Microsoft.JSInterop;
using PanoramicData.Memes.Core;

namespace PanoramicData.Memes;

public partial class Editor
{
	private VideoInfo? _pendingPlayer;
	private bool _sourcePlayerLoading;
	private string? _sourcePlayerFailure;

	private void QueuePlayerLoad(VideoInfo video)
	{
		_pendingPlayer = video;
		_sourcePlayerLoading = true;
		_sourcePlayerFailure = null;
	}

	private async Task LoadPendingPlayerAsync()
	{
		var video = _pendingPlayer;
		if (video is null)
		{
			return;
		}
		_pendingPlayer = null;
		try
		{
			await _module!.InvokeVoidAsync("load", video, _reference, _range.Start, _range.End, ShowSourceCaptions).ConfigureAwait(true);
			await LoadSourceCaptionsAsync().ConfigureAwait(true);
		}
		catch (JSException exception)
		{
			await SourcePlayerFailed(exception.Message).ConfigureAwait(true);
		}
	}

	private void RetrySourcePlayer()
	{
		if (_video is not null)
		{
			QueuePlayerLoad(_video);
		}
	}

	/// <summary>Confirms the embedded YouTube player is ready.</summary>
	[JSInvokable]
	public Task SourcePlayerReady()
	{
		_sourcePlayerLoading = false;
		_sourcePlayerFailure = null;
		return InvokeAsync(StateHasChanged);
	}

	/// <summary>Shows an embedded-player failure without losing the editing session.</summary>
	[JSInvokable]
	public Task SourcePlayerFailed(string message)
	{
		_sourcePlayerLoading = false;
		_sourcePlayerFailure = DisplayMessage(message);
		return InvokeAsync(StateHasChanged);
	}
}
