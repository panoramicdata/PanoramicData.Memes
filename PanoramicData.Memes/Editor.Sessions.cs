using System.Text.Json;
using Microsoft.JSInterop;
using PanoramicData.Memes.Core;

namespace PanoramicData.Memes;

public partial class Editor
{
	private Guid? _pendingDeleteSession;
	private async Task DeleteSessionAsync(Guid id)
	{
		if (_busy || !_sessionsReady || _pendingDeleteSession != id) { return; }
		await SaveCurrentSessionAsync().ConfigureAwait(true);
		await _saveQueue.ConfigureAwait(true);
		try
		{
			await _module!.InvokeVoidAsync("deleteSession", id).ConfigureAwait(true);
			if (_sessionId == id)
			{
				await RestoreSessionAsync(Guid.NewGuid(), JsonSerializer.Serialize(NewProjectWithDefaults(), ProjectJson)).ConfigureAwait(true);
				_sessionExists = false;
				_workspaceMode = "projects";
			}
			var sessions = await _module!.InvokeAsync<MemeSessionSummary[]>("listSessions").ConfigureAwait(true);
			_sessions = [.. sessions.Where(session => session.Id != id)];
			_historyPage = Math.Min(_historyPage, Math.Max(0, (_sessions.Count - 1) / _captionPageSize));
			_showSessions = true;
			_pendingDeleteSession = null;
			_message = "Session deleted.";
			_storageStatus = HasSessionContent ? "Saved automatically in this browser" : "Choose a session or start a new one";
		}
		catch (JSException exception)
		{
			await BrowserError(exception.Message).ConfigureAwait(true);
		}
	}
}
