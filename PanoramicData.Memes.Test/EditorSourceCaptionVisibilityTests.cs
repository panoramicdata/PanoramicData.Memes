using System.Text.Json;
using AwesomeAssertions;
using Bunit;
using PanoramicData.Memes.Core;
using Xunit;

namespace PanoramicData.Memes.Test;

public sealed partial class EditorComponentTests
{
	[Fact]
	public async Task SourceCaptionToggleUsesThePlayerAndSavesItsPreferenceWithoutChangingMemeCaptions()
	{
		using var context = Context(true);
		var editor = Load(context);
		editor.WaitForElement(".source-copy");
		await editor.InvokeAsync(() => editor.Instance.SourcePlayerReady());
		editor.Find("#source-captions-toggle").GetAttribute("aria-pressed").Should().Be("false");
		editor.Find("#source-captions-toggle").Click();
		editor.WaitForAssertion(() => SavedProject(context).ShowSourceCaptions.Should().BeTrue());
		context.JSInterop.Invocations["setSourceCaptions"].Single().Arguments[0].Should().Be(true);
		editor.FindAll(".source-caption-row").Should().ContainSingle();
		SavedProject(context).Captions.Should().BeEmpty();
		editor.Find("#source-captions-toggle").Click();
		editor.WaitForAssertion(() => SavedProject(context).ShowSourceCaptions.Should().BeFalse());
		editor.Find("#source-captions-toggle").GetAttribute("aria-pressed").Should().Be("false");
	}
	[Fact]
	public async Task VideosWithoutCaptionTracksDoNotOfferTheToggle()
	{
		using var context = Context(false);
		var editor = Load(context);
		editor.WaitForElement(".change-video");
		await editor.InvokeAsync(() => editor.Instance.SourcePlayerReady());
		editor.Find("#source-captions-toggle").HasAttribute("disabled").Should().BeTrue();
		context.JSInterop.Invocations["setSourceCaptions"].Should().BeEmpty();
	}
	[Fact]
	public async Task FailedCaptionToggleDoesNotClaimCaptionsWereEnabled()
	{
		using var context = Context(true, fixture: new SourceFixture(CaptionToggleSupported: false));
		var editor = Load(context);
		editor.WaitForElement(".source-copy");
		await editor.InvokeAsync(() => editor.Instance.SourcePlayerReady());
		editor.Find("#source-captions-toggle").Click();
		editor.WaitForElement(".notice.error").TextContent.Should().Contain("could not change its captions");
		editor.Find("#source-captions-toggle").GetAttribute("aria-pressed").Should().Be("false");
	}
	[Fact]
	public void RestoringASessionPassesItsCaptionPreferenceToTheNewSourcePlayer()
	{
		var project = new MemeProject { SourceUrl = "https://www.youtube.com/watch?v=3TNpOD6bov8", Video = new VideoInfo("3TNpOD6bov8", "Saved", 101, 640, 360, [new CaptionTrack("en", "English", true)]), ShowSourceCaptions = true };
		using var context = Context(true, savedSession: new SavedMemeSession(Guid.NewGuid(), JsonSerializer.Serialize(project, ProjectJsonOptions)));
		var editor = context.Render<Editor>();
		editor.WaitForAssertion(() => context.JSInterop.Invocations["load"].Last().Arguments[4].Should().Be(true));
	}
}
