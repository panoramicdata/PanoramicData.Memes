using Bunit;
using AwesomeAssertions;
using System.Text.Json;
using PanoramicData.Memes.Core;
using Xunit;

namespace PanoramicData.Memes.Test;

public sealed partial class EditorComponentTests
{
	[Fact]
	public async Task CopiedCaptionControlsUseSourceTimeWhileSavedTimingRemainsClipRelative()
	{
		const string transcript = """{"events":[{"tStartMs":74000,"dDurationMs":2000,"segs":[{"utf8":"Copied timing"}]}]}""";
		using var context = Context(true, fixture: new SourceFixture(transcript));
		var editor = Load(context);
		editor.WaitForElement(".source-copy");
		editor.Find("input[aria-label='Clip start seconds']").Change("70");
		editor.Find("input[aria-label='Clip end seconds']").Change("80");
		editor.Find(".source-copy").Click();
		editor.Find("input[aria-label='Caption start video seconds']").GetAttribute("value").Should().Be("74");
		editor.Find("input[aria-label='Caption end video seconds']").GetAttribute("value").Should().Be("76");
		editor.Find(".time-cell").TextContent.Should().Contain("00:01:14.000").And.Contain("00:01:16.000");
		editor.Find("input[aria-label='Caption start video seconds']").Input("75");
		editor.WaitForAssertion(() => {
			var project = JsonSerializer.Deserialize<MemeProject>((string)context.JSInterop.Invocations["saveSession"].Last().Arguments[2]!, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
			project.Captions.Should().ContainSingle();
			project.Captions[0].Start.Should().BeApproximately(5, 1e-9);
			project.Captions[0].End.Should().BeApproximately(6, 1e-9);
		});
		await editor.InvokeAsync(() => editor.Instance.SourceFramesReady(new SourceFrameMetadata("WboggjN_G-4", 101, 25, 0.04) { Frames = Enumerable.Range(0, 2525).Select(i => new SourceFrame(i / 25.0, (i + 1) / 25.0)).ToArray() }));
		editor.Find("input[aria-label='Caption In frame number']").ParentElement!.TextContent.Should().Contain("00:01:15.000");
	}

	[Fact]
	public async Task DeletingTheActiveSessionRequiresConfirmationAndDoesNotAutosaveItAgain()
	{
		var id = Guid.NewGuid();
		var project = new MemeProject { Name = "Delete this", SourceUrl = "https://www.youtube.com/watch?v=WboggjN_G-4", Video = new VideoInfo("WboggjN_G-4", "Video", 101, 480, 272, []) };
		var saved = new SavedMemeSession(id, JsonSerializer.Serialize(project, new JsonSerializerOptions(JsonSerializerDefaults.Web)));
		using var context = Context(false, savedSession: saved, fixture: new SourceFixture(Sessions: [new MemeSessionSummary(id, "Delete this", DateTimeOffset.UtcNow)]));
		var editor = context.Render<Editor>();
		editor.WaitForElement(".change-video");
		editor.Find(".workspace-modes .mode-projects").Click();
		editor.WaitForElement(".delete-session").Click();
		await WriteDeleteFixturesAsync(editor);
		context.JSInterop.Invocations["deleteSession"].Should().BeEmpty();
		editor.Find(".cancel-delete-session").Click();
		editor.Find(".delete-session").Click();
		editor.Find(".confirm-delete-session").Click();
		editor.WaitForAssertion(() => context.JSInterop.Invocations["deleteSession"].Should().ContainSingle());
		editor.WaitForAssertion(() => editor.FindAll(".session-row").Should().BeEmpty());
		var count = context.JSInterop.Invocations["saveSession"].Count;
		editor.Find(".workspace-modes .mode-projects").Click();
		editor.WaitForAssertion(() => context.JSInterop.Invocations["saveSession"].Should().HaveCount(count));
	}

	private static async Task WriteDeleteFixturesAsync(IRenderedComponent<Editor> editor)
	{
		var directory = Environment.GetEnvironmentVariable("MEMES_RENDER_FIXTURES");
		if (string.IsNullOrEmpty(directory)) { return; }
		foreach (var size in new[] { (1920, 1080), (1366, 768), (390, 844), (320, 568), (740, 360) })
		{
			await editor.InvokeAsync(() => editor.Instance.WorkspaceSizeChanged(size.Item2, size.Item1));
			await File.WriteAllTextAsync(Path.Combine(directory, size.Item1 + "-projects-delete.html"), editor.Markup);
		}
	}
}
