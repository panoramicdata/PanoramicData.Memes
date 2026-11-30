using AwesomeAssertions;
using System.Text.Json;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using PanoramicData.Blazor.Extensions;
using PanoramicData.Memes.Core;
using Xunit;

namespace PanoramicData.Memes.Test;

public sealed partial class EditorComponentTests
{
	[Fact]
	public async Task SourceTransportRepeatSettingsAndNamedProjectSavesAreIndependent()
	{
		using var context = Context(false, fixture: new SourceFixture(Sessions: [new MemeSessionSummary(Guid.NewGuid(), "Previous edit", DateTimeOffset.UtcNow)]));
		var editor = Load(context);
		editor.WaitForElement(".change-video");
		await editor.InvokeAsync(() => editor.Instance.SourcePlayerReady());
		editor.Find(".workspace-modes button").TextContent.Should().Be("Projects");
		editor.Find("input[aria-label='Clip start seconds']").Change("10");
		editor.Find(".source-start").Click();
		context.JSInterop.Invocations["seek"].Last().Arguments[0].Should().Be(0.0);
		editor.Find("select[aria-label='source playback mode']").Change("clip");
		editor.Find(".source-start").Click();
		context.JSInterop.Invocations["seek"].Last().Arguments[0].Should().Be(10.0);
		editor.Find(".output-play").Click();
		context.JSInterop.Invocations["playPreview"].Last().Arguments[2].Should().Be(false);
		editor.Find("#preview-loop").Change(true);
		editor.Find(".output-play").Click();
		context.JSInterop.Invocations["playPreview"].Last().Arguments[2].Should().Be(true);
		editor.Find("#export-loop").HasAttribute("checked").Should().BeTrue();
		editor.Find("#export-loop").Change(false);
		editor.Find("#output-interpolation").Change("Motion");
		editor.Find(".workspace-modes .mode-projects").Click();
		editor.WaitForElement(".projects-workspace .session-history");
		editor.Find(".session-row").TextContent.Should().Contain("Previous edit");
		editor.Find("#session-name").Input("Mordor edit");
		editor.Find(".save-session").Click();
		editor.WaitForAssertion(() => {
			var save = context.JSInterop.Invocations["saveSession"].Last();
			save.Arguments[1].Should().Be("Mordor edit");
			var project = JsonSerializer.Deserialize<MemeProject>((string)save.Arguments[2]!, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
			project.Name.Should().Be("Mordor edit");
			project.Interpolation.Should().Be(FrameInterpolation.Motion);
			project.Loop.Should().BeFalse();
			project.PreviewLoop.Should().BeTrue();
		});
		await editor.InvokeAsync(() => editor.Instance.PlaybackStateChanged(11, true));
		editor.FindAll(".source-play .fa-pause").Should().ContainSingle();
	}

	[Fact]
	public async Task PresetComparisonUsesTheCurrentFrameAndCanApplyItsSettings()
	{
		using var context = Context(false);
		var editor = Load(context);
		editor.WaitForElement(".change-video");
		await editor.InvokeAsync(() => editor.Instance.SourceFramesReady(new SourceFrameMetadata("WboggjN_G-4", 101, 25, 0.04)));
		editor.Find(".mark-in").Click();
		editor.Find(".mark-out").Click();
		await editor.InvokeAsync(() => editor.Instance.PlaybackChanged(12.04));
		editor.Find(".caption-actions button").Click();
		await editor.InvokeAsync(() => editor.Instance.OutputPreviewReady());
		await editor.InvokeAsync(() => editor.Instance.PlaybackChanged(12.04));
		editor.Find(".render-preset-frames").Click();
		editor.WaitForElement(".apply-preset");
		var requests = (PresetRender[])context.JSInterop.Invocations["renderPresetSamples"].Single().Arguments[0]!;
		requests.Should().HaveCount(4);
		requests.Should().AllSatisfy(preset => { preset.Request.Start.Should().BeApproximately(12.04, 1e-9); preset.Request.End.Should().BeApproximately(12.08, 1e-9); preset.Request.Loop.Should().BeFalse(); });
		requests[0].Subtitles.Should().Contain("YOUR CAPTION HERE");
		await WriteExportFixturesAsync(editor);
		editor.FindAll(".preset-card").Single(card => card.QuerySelector("h3")!.TextContent == "Balanced").QuerySelector(".apply-preset")!.Click();
		editor.Find("#output-interpolation").GetAttribute("value").Should().Be("Blend");
	}

	private static async Task WriteExportFixturesAsync(IRenderedComponent<Editor> editor)
	{
		var output = Environment.GetEnvironmentVariable("MEMES_RENDER_FIXTURES");
		if (string.IsNullOrEmpty(output)) { return; }
		editor.Find(".workspace-modes .mode-export").Click();
		editor.Find(".export-settings").Click();
		editor.Find(".generate-button").Click();
		editor.WaitForElement(".download-link");
		foreach (var size in new[] { (1920, 1080), (1366, 768), (390, 844), (320, 568), (740, 360) })
		{
			await editor.InvokeAsync(() => editor.Instance.WorkspaceSizeChanged(size.Item2, size.Item1));
			foreach (var view in new[] { "settings", "compare", "result" })
			{
				editor.Find(".workspace-modes .mode-export").Click();
				editor.Find(".export-" + view).Click();
				await File.WriteAllTextAsync(Path.Combine(output, size.Item1 + "-export-" + view + ".html"), editor.Markup);
			}
		}
		editor.Find(".export-compare").Click();
	}

}
