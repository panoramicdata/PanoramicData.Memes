using AwesomeAssertions;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using PanoramicData.Blazor.Extensions;
using PanoramicData.Memes.Core;
using Xunit;

namespace PanoramicData.Memes.Test;

public sealed class EditorComponentTests
{
	[Theory]
	[InlineData(true, "Companion detected.")]
	[InlineData(false, "Companion not detected.")]
	public void InstallationCheckShowsWhetherOurCompanionResponded(bool installed, string expected)
	{
		using var context = Context(false, installed);
		var editor = context.Render<Editor>();
		editor.WaitForAssertion(() => editor.Find(".companion-status").TextContent.Should().StartWith(expected));
		editor.FindAll(".companion-setup ol li").Should().HaveCount(4);
		editor.Find(".companion-check button").Click();
		editor.WaitForAssertion(() => editor.Find(".companion-status").TextContent.Should().StartWith(expected));
	}

	[Fact]
	public async Task BrowserErrorsShowTheMessageWithoutTheJavaScriptStack()
	{
		using var context = Context(false);
		var editor = context.Render<Editor>();
		await editor.InvokeAsync(() => editor.Instance.BrowserError("Companion not detected.\r\nError: Companion not detected.\n    at https://memes.panoramicdata.com/js/companion.js:56:5"));
		editor.Find(".notice.error").TextContent.Should().Be("Companion not detected.");
	}

	[Fact]
	public async Task LocalVideoEnablesEditingWithoutTheYouTubeCompanion()
	{
		using var context = Context(false);
		var editor = context.Render<Editor>();
		await editor.InvokeAsync(() => editor.Instance.LocalVideoLoaded(new VideoInfo("local-source", "Local video", 12, 1920, 1080, [])));
		editor.Find(".generate-button").HasAttribute("disabled").Should().BeFalse();
		editor.Find(".video-title").TextContent.Should().Be("Local video");
		editor.Find(".caption-actions button").Click();
		editor.FindAll(".caption-table tbody tr").Should().ContainSingle();
	}

	[Fact]
	public void EmptyEditorExplainsTheWorkflowAndDisablesExport()
	{
		using var context = Context(false);
		var editor = context.Render<Editor>();
		editor.Find("h1").TextContent.Should().Be("Make it a GIF.");
		editor.Find(".generate-button").HasAttribute("disabled").Should().BeTrue();
		editor.Find(".empty-captions").TextContent.Should().Contain("Add a caption");
	}

	[Fact]
	public void VideoWithoutCaptionsAllowsManualCaptionsAndTheirRemoval()
	{
		using var context = Context(false);
		var editor = Load(context);
		editor.WaitForAssertion(() => editor.Markup.Should().Contain("No existing caption tracks"));
		editor.Find(".caption-actions button").Click();
		editor.FindAll(".caption-table tbody tr").Should().ContainSingle();
		editor.Find("#caption-text").Input("A new caption");
		editor.Find(".caption-select span").TextContent.Should().Be("A new caption");
		editor.Find(".icon-button").Click();
		editor.FindAll(".caption-table tbody tr").Should().BeEmpty();
	}

	[Fact]
	public void CaptionedVideoOffersImportAndEditableClipRelativeTimes()
	{
		using var context = Context(true);
		var editor = Load(context);
		editor.WaitForElement(".import-bar button").Click();
		editor.WaitForAssertion(() => editor.FindAll(".caption-table tbody tr").Should().ContainSingle());
		editor.Find(".caption-select span").TextContent.Should().Be("Imported words");
		editor.Find(".time-cell").TextContent.Should().Contain("0.00").And.Contain("2.00");
	}

	[Fact]
	public void ManualClipEndClampsTheRangeToThirtySeconds()
	{
		using var context = Context(false);
		var editor = Load(context);
		editor.WaitForElement(".generate-button:not([disabled])");
		editor.Find("input[aria-label='Clip end seconds']").Change("40");
		editor.WaitForAssertion(() => editor.Find(".duration-badge").TextContent.Should().Contain("30.0s"));
		editor.Find("input[aria-label='Clip start seconds']").GetAttribute("value").Should().Be("10");
	}

	[Fact]
	public void InvalidUrlShowsAnErrorWithoutLoadingAVideo()
	{
		using var context = Context(false);
		var editor = context.Render<Editor>();
		editor.Find("#video-url").Change("https://localhost/private");
		editor.Find(".source-input button").Click();
		editor.WaitForAssertion(() => editor.Find(".notice.error").TextContent.Should().Contain("YouTube"));
		editor.Find(".generate-button").HasAttribute("disabled").Should().BeTrue();
	}

	private static IRenderedComponent<Editor> Load(BunitContext context)
	{
		var editor = context.Render<Editor>();
		editor.Find("#video-url").Change("https://www.youtube.com/watch?v=WboggjN_G-4");
		editor.Find(".source-input button").Click();
		return editor;
	}

	private static BunitContext Context(bool captioned, bool installed = false)
	{
		var context = new BunitContext();
		context.JSInterop.Mode = JSRuntimeMode.Loose;
		var module = context.JSInterop.SetupModule(_ => true);
		module.Mode = JSRuntimeMode.Loose;
		module.Setup<bool>("checkCompanion", _ => true).SetResult(installed);
		module.Setup<VideoInfo>("getVideoInfo", _ => true).SetResult(new VideoInfo("WboggjN_G-4", "Video fixture", 101, 480, 272, captioned ? [new CaptionTrack("en", "English", true)] : []));
		module.Setup<string>("getCaptions", _ => true).SetResult("{\"events\":[{\"tStartMs\":0,\"dDurationMs\":2000,\"segs\":[{\"utf8\":\"Imported words\"}]}]}");
		context.Services.AddPanoramicDataBlazor();
		return context;
	}

}
