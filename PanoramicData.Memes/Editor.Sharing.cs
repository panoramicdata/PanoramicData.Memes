using System.Text.Json;
using Microsoft.JSInterop;
using PanoramicData.Memes.Core;

namespace PanoramicData.Memes;

public partial class Editor
{
	private bool _showShare;
	private string? _shareLink;
	private string _shareStatus = string.Empty;

	private async Task ShareProjectAsync()
	{
		try
		{
			var project = CaptureProject();
			project.Validate();
			await SaveCurrentSessionAsync().ConfigureAwait(true);
			_shareLink = await _module!.InvokeAsync<string>("createProjectLink", JsonSerializer.Serialize(project, ProjectJson)).ConfigureAwait(true);
			_showShare = true;
			_showProjectDefaults = false;
			_workspaceMode = "projects";
			await CopyShareLinkAsync().ConfigureAwait(true);
		}
		catch (Exception exception) when (exception is JSException or ArgumentException)
		{
			await BrowserError(exception.Message).ConfigureAwait(true);
		}
	}

	private async Task CopyShareLinkAsync()
	{
		try {
			var copied = await _module!.InvokeAsync<bool>("copyProjectLink", _shareLink).ConfigureAwait(true);
			_shareStatus = copied ? "Link copied. Anyone with the link can edit their own copy." : "Select and copy the link below.";
		} catch (JSException) { _shareStatus = "Select and copy the link below."; }
	}

	private async Task ImportSharedProjectAsync()
	{
		try
		{
			var json = await _module!.InvokeAsync<string?>("readSharedProject").ConfigureAwait(true);
			if (json is null) { return; }
			var project = JsonSerializer.Deserialize<MemeProject>(json, ProjectJson)
				?? throw new ArgumentException("The link does not contain a project.");
			project.Validate();
			await SaveCurrentSessionAsync().ConfigureAwait(true);
			await RestoreSessionAsync(Guid.NewGuid(), json).ConfigureAwait(true);
			_workspaceMode = "source";
			_message = _awaitingLocalFile ? "Shared project opened as your own copy. Select the original video file to continue." : "Shared project opened as your own editable copy.";
			await SaveCurrentSessionAsync(true).ConfigureAwait(true);
			await _module!.InvokeVoidAsync("clearProjectLink").ConfigureAwait(true);
		}
		catch (Exception exception) when (exception is JSException or JsonException or ArgumentException)
		{
			await BrowserError($"Could not open shared project: {exception.Message}").ConfigureAwait(true);
		}
	}
}
