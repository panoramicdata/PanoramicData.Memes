using System.Text.Json;
using AwesomeAssertions;
using Bunit;
using PanoramicData.Memes.Core;
using Xunit;

namespace PanoramicData.Memes.Test;

public sealed partial class EditorComponentTests
{
	[Fact]
	public async Task NewVideoUsesSourceWidthAndRefinesFrameRateWithoutOverwritingUserEdits()
	{
		using var context = Context(false);
		var editor = Load(context);
		editor.WaitForElement(".change-video");
		SavedProject(context).Width.Should().Be(480);
		SavedProject(context).FramesPerSecond.Should().Be(30);
		await editor.InvokeAsync(() => editor.Instance.SourceFramesReady(new SourceFrameMetadata("WboggjN_G-4", 101, 30000.0 / 1001, 1001.0 / 30000)));
		editor.WaitForAssertion(() => SavedProject(context).FramesPerSecond.Should().BeApproximately(30000.0 / 1001, 1e-9));
		editor.Find("#output-fps").Input("24");
		await editor.InvokeAsync(() => editor.Instance.SourceFramesReady(new SourceFrameMetadata("WboggjN_G-4", 101, 60, 1.0 / 60)));
		SavedProject(context).FramesPerSecond.Should().Be(24);
		await editor.InvokeAsync(() => editor.Instance.LocalVideoLoaded(new VideoInfo("new-source", "4K", 60, 3840, 2160, []) { FrameRate = 60000.0 / 1001 }));
		editor.WaitForAssertion(() => SavedProject(context).Width.Should().Be(3840));
		SavedProject(context).FramesPerSecond.Should().BeApproximately(60000.0 / 1001, 1e-9);
	}
	[Fact]
	public void Mp4AudioIsOptInAndSavedWithTheProjectAndRenderRequest()
	{
		using var context = Context(false);
		var editor = Load(context);
		editor.WaitForElement(".change-video");
		editor.Find("#output-format").Change("Mp4");
		editor.Find("#export-audio").HasAttribute("checked").Should().BeFalse();
		editor.Find("#export-audio").Change(true);
		editor.Find(".generate-button").Click();
		editor.WaitForAssertion(() => context.JSInterop.Invocations["exportMedia"].Should().ContainSingle());
		((MemeRequest)context.JSInterop.Invocations["exportMedia"].Single().Arguments[0]!).IncludeAudio.Should().BeTrue();
		editor.WaitForAssertion(() => SavedProject(context).IncludeAudio.Should().BeTrue());
	}
	[Fact]
	public async Task RestoredProjectsKeepChosenWidthFrameRateAndAudioWhenSourceFramesArrive()
	{
		var project = new MemeProject { SourceUrl = "https://www.youtube.com/watch?v=WboggjN_G-4", Video = new VideoInfo("WboggjN_G-4", "Saved", 101, 1920, 1080, []), Width = 320, FramesPerSecond = 12.5, IncludeAudio = true };
		using var context = Context(false, savedSession: new SavedMemeSession(Guid.NewGuid(), JsonSerializer.Serialize(project, ProjectJsonOptions)));
		var editor = context.Render<Editor>();
		editor.WaitForElement(".change-video");
		await editor.InvokeAsync(() => editor.Instance.SourceFramesReady(new SourceFrameMetadata("WboggjN_G-4", 101, 60, 1.0 / 60)));
		editor.WaitForAssertion(() => SavedProject(context).FramesPerSecond.Should().Be(12.5));
		SavedProject(context).Width.Should().Be(320);
		SavedProject(context).IncludeAudio.Should().BeTrue();
	}
}
