using System.Text.Json;
using Microsoft.JSInterop;

namespace PanoramicData.Memes;

public partial class Editor
{
	private async Task QueueProjectLinkAsync(Guid id, string? json)
	{
		if (!_linkSyncReady || _module is null || id != _sessionId) { return; }
		try { await _module.InvokeVoidAsync("scheduleProjectLink", json, id, _reference).ConfigureAwait(true); }
		catch (JSException exception) { await ProjectLinkFailed(exception.Message).ConfigureAwait(true); }
	}
	private Task QueueCurrentProjectLinkAsync() => QueueProjectLinkAsync(_sessionId, HasSessionContent ? JsonSerializer.Serialize(CaptureProject(), ProjectJson) : null);
	/// <summary>Refreshes the share panel after the address bar has been updated.</summary>
	[JSInvokable]
	public Task ProjectLinkUpdated(string link)
	{
		var changed = _shareLink != link;
		_shareLink = link;
		if (_showShare && changed) { _shareStatus = "Link updated. Copy it to share the current project."; }
		return InvokeAsync(StateHasChanged);
	}
	/// <summary>Reports an actual failure to represent the project in a live URL.</summary>
	[JSInvokable]
	public Task ProjectLinkFailed(string message)
	{
		_shareLink = null;
		_shareStatus = DisplayMessage(message);
		_message = "Could not update the project link: " + _shareStatus;
		_error = true;
		return InvokeAsync(StateHasChanged);
	}
}
