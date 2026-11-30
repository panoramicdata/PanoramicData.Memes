using Bunit;

namespace PanoramicData.Memes.Test;

internal static class EditorWorkspaceFixtures
{
	internal static async Task WriteAsync(IRenderedComponent<Editor> editor)
	{
		var output = Environment.GetEnvironmentVariable("MEMES_RENDER_FIXTURES");
		if (string.IsNullOrEmpty(output)) { return; }
		Directory.CreateDirectory(output);
		for (var index = 0; index < 6; index++) { editor.Find(".caption-actions button").Click(); }
		await editor.InvokeAsync(() => editor.Instance.OutputPreviewReady());
		await editor.InvokeAsync(() => editor.Instance.PlaybackChanged(12.04));
		foreach (var size in new[] { (1920, 1080), (1366, 768), (390, 844), (320, 568), (740, 360) })
		{
			await editor.InvokeAsync(() => editor.Instance.WorkspaceSizeChanged(size.Item2, size.Item1));
			foreach (var mode in new[] { "projects", "source", "transcript", "output", "clip", "captions", "style", "export", "help" })
			{
			editor.Find(".workspace-modes .mode-" + mode).Click();
			await File.WriteAllTextAsync(Path.Combine(output, size.Item1 + "-" + mode + ".html"), editor.Markup);
			}
			await WriteAdditionalWorkspaceFixturesAsync(editor, output, size.Item1);
		}
	}

	private static async Task WriteAdditionalWorkspaceFixturesAsync(IRenderedComponent<Editor> editor, string output, int width)
	{
		editor.Find(".workspace-modes .mode-export").Click();
		editor.Find("#output-format").Change("Mp4");
		await File.WriteAllTextAsync(Path.Combine(output, width + "-export-audio.html"), editor.Markup);
		editor.Find("#output-format").Change("Gif");
		editor.Find(".workspace-modes .mode-captions").Click();
		editor.Find(".caption-table tr:last-child .caption-position-select").Change("Custom");
		await File.WriteAllTextAsync(Path.Combine(output, width + "-captions-custom.html"), editor.Markup);
		editor.Find(".caption-table tr:last-child .caption-position-select").Change("Bottom");
		editor.Find(".workspace-modes .mode-projects").Click();
		editor.Find(".project-defaults-button").Click();
		await File.WriteAllTextAsync(Path.Combine(output, width + "-projects-defaults.html"), editor.Markup);
		editor.Find(".project-defaults-button").Click();
		editor.Find(".share-project").Click();
		await File.WriteAllTextAsync(Path.Combine(output, width + "-projects-share.html"), editor.Markup);
		editor.FindAll(".project-share button").Last().Click();
	}

}
