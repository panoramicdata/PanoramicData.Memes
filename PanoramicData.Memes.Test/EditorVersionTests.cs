using Bunit;
using AwesomeAssertions;
using System.Text.Json;
using PanoramicData.Memes.Core;
using Xunit;

namespace PanoramicData.Memes.Test;

public sealed partial class EditorComponentTests
{
	[Fact]
	public async Task StoredExportCanRestoreItsSettingsAndRegenerateWithoutReplacingTheOldVersion()
	{
		var id = Guid.NewGuid();
		var project = new MemeProject { Name = "Version settings", SourceUrl = "https://www.youtube.com/watch?v=WboggjN_G-4", Video = new VideoInfo("WboggjN_G-4", "Video", 101, 480, 272, []), Start = 70, End = 80, Width = 320, FramesPerSecond = 24, Quality = 77, Format = MemeOutputFormat.WebP, Loop = false, Interpolation = FrameInterpolation.Blend, Captions = [new Caption { Text = "Original words", Start = 4, End = 6 }] };
		var json = JsonSerializer.Serialize(project, new JsonSerializerOptions(JsonSerializerDefaults.Web));
		var version = new ExportVersion(Guid.NewGuid(), id, DateTimeOffset.UtcNow, json, "1.0.0", new ExportFile(MemeOutputFormat.WebP, 1000, 320, 24));
		using var context = Context(false, savedSession: new SavedMemeSession(id, json), fixture: new SourceFixture(Versions: [version]));
		var editor = context.Render<Editor>();
		editor.WaitForElement(".change-video");
		editor.Find(".workspace-modes .mode-export").Click();
		await WriteVersionFixturesAsync(editor);
		editor.WaitForElement(".open-export-version").Click();
		editor.WaitForAssertion(() => editor.Find(".download-link").GetAttribute("href").Should().Be("blob:saved-version"));
		context.JSInterop.Invocations["exportMedia"].Should().BeEmpty();
		editor.Find(".workspace-modes .mode-export").Click();
		editor.Find(".regenerate-export-version").Click();
		editor.WaitForAssertion(() => context.JSInterop.Invocations["exportMedia"].Should().ContainSingle());
		var invocation = context.JSInterop.Invocations["exportMedia"].Single();
		var request = (MemeRequest)invocation.Arguments[0]!;
		request.Start.Should().Be(70);
		request.End.Should().Be(80);
		request.Width.Should().Be(320);
		request.FramesPerSecond.Should().Be(24);
		request.Quality.Should().Be(77);
		request.Loop.Should().BeFalse();
		request.Interpolation.Should().Be(FrameInterpolation.Blend);
		request.Captions.Should().ContainSingle(caption => caption.Text == "Original words");
		request.Captions[0].Start.Should().BeApproximately(4, 1e-9);
		request.Captions[0].End.Should().BeApproximately(6, 1e-9);
		((ExportContext)invocation.Arguments[3]!).SessionId.Should().Be(id);
	}

	private static async Task WriteVersionFixturesAsync(IRenderedComponent<Editor> editor)
	{
		var directory = Environment.GetEnvironmentVariable("MEMES_RENDER_FIXTURES");
		if (string.IsNullOrEmpty(directory)) { return; }
		foreach (var size in new[] { (1920, 1080), (1366, 768), (390, 844), (320, 568), (740, 360) })
		{
			await editor.InvokeAsync(() => editor.Instance.WorkspaceSizeChanged(size.Item2, size.Item1));
			editor.Find(".export-versions").Click();
			await File.WriteAllTextAsync(Path.Combine(directory, size.Item1 + "-export-versions.html"), editor.Markup);
		}
	}
}
