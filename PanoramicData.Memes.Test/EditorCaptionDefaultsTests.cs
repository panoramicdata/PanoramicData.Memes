using AwesomeAssertions;
using Bunit;
using System.Text.Json;
using PanoramicData.Memes.Core;
using Xunit;

namespace PanoramicData.Memes.Test;

public sealed partial class EditorComponentTests
{
	[Theory]
	[InlineData(4, 8.12)]
	[InlineData(8, 10)]
	public async Task NewCaptionStartsAtTheActualFrameAndUsesTheProjectDuration(double duration, double expectedEnd)
	{
		using var context = Context(false, fixture: new SourceFixture(CurrentFrame: new SourceFrame(74.12, 74.16)));
		var editor = Load(context);
		editor.WaitForElement(".change-video");
		editor.Find("input[aria-label='Clip start seconds']").Change("70");
		editor.Find("input[aria-label='Clip end seconds']").Change("80");
		await editor.InvokeAsync(() => editor.Instance.SourceFramesReady(new SourceFrameMetadata("WboggjN_G-4", 101, 25, 0.04) { Frames = Enumerable.Range(0, 2525).Select(i => new SourceFrame(i / 25.0, (i + 1) / 25.0)).ToArray() }));
		await editor.InvokeAsync(() => editor.Instance.PlaybackChanged(74.1));
		editor.Find("#caption-duration").Input(duration.ToString(System.Globalization.CultureInfo.InvariantCulture));
		editor.Find(".caption-actions button").Click();
		editor.WaitForAssertion(() => {
			var project = SavedProject(context);
			project.CaptionDurationSeconds.Should().BeApproximately(duration, 1e-9);
			project.Captions.Should().ContainSingle();
			project.Captions[0].Start.Should().BeApproximately(4.12, 1e-9);
			project.Captions[0].End.Should().BeApproximately(expectedEnd, 1e-9);
		});
	}

	[Fact]
	public void NewProjectsInheritGlobalDefaultsWhileExistingProjectsKeepTheirOwnSettings()
	{
		var global = new MemeProject { CaptionDurationSeconds = 6, Width = 640, Format = MemeOutputFormat.WebP };
		global.Defaults.FontSize = 72;
		var json = JsonSerializer.Serialize(global, ProjectJsonOptions);
		using var context = Context(false, fixture: new SourceFixture(ProjectDefaults: json));
		var editor = Load(context);
		editor.WaitForElement(".change-video");
		editor.Find("#caption-duration").GetAttribute("value").Should().Be("6");
		editor.Find("#caption-duration").Input("2");
		editor.Find(".caption-actions button").Click();
		editor.WaitForAssertion(() => SavedProject(context).Captions[0].FontSize.Should().Be(72));
		editor.Find(".workspace-modes .mode-projects").Click();
		editor.FindAll(".session-toolbar button").Single(button => button.TextContent == "New session").Click();
		editor.WaitForElement(".source-input button:not([disabled])");
		editor.Find("#video-url").Input("https://www.youtube.com/watch?v=WboggjN_G-4");
		editor.Find(".source-input button").Click();
		editor.WaitForAssertion(() => editor.Find("#caption-duration").GetAttribute("value").Should().Be("6"));
		SavedProject(context).Width.Should().Be(480);
	}

	[Fact]
	public void SavedGlobalDefaultsAreDetachedFromLaterProjectEdits()
	{
		using var context = Context(false);
		var editor = Load(context);
		editor.WaitForElement(".change-video");
		editor.Find("#caption-duration").Input("7");
		editor.Find(".workspace-modes .mode-projects").Click();
		editor.Find(".project-defaults-button").Click();
		editor.Find(".save-project-defaults").Click();
		editor.WaitForAssertion(() => context.JSInterop.Invocations["saveProjectDefaults"].Should().ContainSingle());
		var saved = (string)context.JSInterop.Invocations["saveProjectDefaults"].Single().Arguments[0]!;
		var defaults = JsonSerializer.Deserialize<MemeProject>(saved, ProjectJsonOptions)!;
		defaults.CaptionDurationSeconds.Should().Be(7);
		defaults.Video.Should().BeNull();
		defaults.Captions.Should().BeEmpty();
		editor.Find("#caption-duration").Input("1");
		editor.FindAll(".session-toolbar button").Single(button => button.TextContent == "New session").Click();
		editor.WaitForAssertion(() => editor.Find("#caption-duration").GetAttribute("value").Should().Be("7"));
	}

	private static readonly JsonSerializerOptions ProjectJsonOptions = new(JsonSerializerDefaults.Web);
	private static MemeProject SavedProject(BunitContext context) => JsonSerializer.Deserialize<MemeProject>((string)context.JSInterop.Invocations["saveSession"].Last().Arguments[2]!, ProjectJsonOptions)!;
}
