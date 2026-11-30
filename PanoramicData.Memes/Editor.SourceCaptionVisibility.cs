using Microsoft.JSInterop;

namespace PanoramicData.Memes;

public partial class Editor
{
	private bool ShowSourceCaptions { get; set; }
	private bool CanToggleSourceCaptions => !string.IsNullOrEmpty(_loadedUrl) && _video?.Tracks.Count > 0 && !_busy && !_sourcePlayerLoading;
	private async Task ToggleSourceCaptionsAsync()
	{
		if (!CanToggleSourceCaptions || _module is null) { return; }
		try
		{
			var enabled = !ShowSourceCaptions;
			if (!await _module.InvokeAsync<bool>("setSourceCaptions", enabled).ConfigureAwait(true))
			{
				await BrowserError("This YouTube player could not change its captions. Retry the source player and try again.").ConfigureAwait(true);
				return;
			}
			ShowSourceCaptions = enabled;
		}
		catch (JSException exception) { await BrowserError(exception.Message).ConfigureAwait(true); }
	}
}
