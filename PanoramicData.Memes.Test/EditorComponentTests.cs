using AwesomeAssertions;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using PanoramicData.Blazor.Extensions;
using PanoramicData.Memes.Core;
using Xunit;

namespace PanoramicData.Memes.Test;

public sealed class EditorComponentTests
{
	[Fact]
	public void BulkAppearanceChangesOnlyCheckedCaptionsUntilApplyAllIsUsed()
	{
		using var context = Context(false);
		var editor = Load(context);
		editor.WaitForElement(".generate-button:not([disabled])");
		for (var index = 0; index < 3; index++)
		{
			editor.Find(".caption-actions button").Click();
		}
		editor.FindAll(".caption-actions button").Single(button => button.TextContent == "Clear selection").Click();
		editor.FindAll(".caption-checkbox")[0].Change(true);
		editor.FindAll(".caption-checkbox")[1].Change(true);
		editor.Find("#style-position").Change("Top");
		editor.Find("#style-font-size").Change("64");
		editor.Find("#style-all-caps").Change(false);
		editor.Find(".apply-selected").Click();
		var rows = editor.FindAll(".caption-table tbody tr");
		rows[0].TextContent.Should().Contain("64 px").And.Contain("Top").And.Contain("Your caption here");
		rows[1].TextContent.Should().Contain("64 px").And.Contain("Top");
		rows[2].TextContent.Should().Contain("48 px").And.Contain("Bottom").And.Contain("YOUR CAPTION HERE");
		editor.Find(".apply-all").Click();
		editor.FindAll(".position-badge").Should().OnlyContain(badge => badge.TextContent == "Top");
		editor.FindAll(".time-cell").Should().OnlyContain(cell => cell.TextContent.Contains("0.00") && cell.TextContent.Contains("5.00"));
	}

	[Fact]
	public void SavedDefaultsApplyToNewCaptionsAndAreReadInAnotherSession()
	{
		using var context = Context(false);
		var editor = Load(context);
		editor.WaitForElement(".generate-button:not([disabled])");
		editor.Find("#style-position").Change("Center");
		editor.Find("#style-font-size").Change("72");
		editor.Find(".save-defaults").Click();
		editor.WaitForAssertion(() => editor.Markup.Should().Contain("Defaults saved"));
		var saved = (string)context.JSInterop.Invocations["saveCaptionDefaults"].Single().Arguments[0]!;
		editor.Find(".caption-actions button").Click();
		editor.Find(".position-badge").TextContent.Should().Be("Center");
		editor.Find(".caption-select small").TextContent.Should().Contain("72 px");
		using var nextContext = Context(true, savedDefaults: saved);
		var nextEditor = Load(nextContext);
		nextEditor.WaitForElement(".import-bar button").Click();
		nextEditor.WaitForAssertion(() => nextEditor.Find(".position-badge").TextContent.Should().Be("Center"));
		nextEditor.Find(".caption-select small").TextContent.Should().Contain("72 px");
	}

	[Fact]
	public async Task EditingHidesSetupAndOutputGoesBlackOutsideTheSelectedRange()
	{
		using var context = Context(false);
		var editor = Load(context);
		editor.WaitForElement(".change-video");
		editor.Find(".source-setup").HasAttribute("hidden").Should().BeTrue();
		editor.FindAll(".preview-half").Should().HaveCount(2);
		editor.FindAll(".source-stage .caption-overlay").Should().BeEmpty();
		editor.Find(".caption-actions button").Click();
		await editor.InvokeAsync(() => editor.Instance.OutputPreviewReady());
		await editor.InvokeAsync(() => editor.Instance.PlaybackChanged(2));
		editor.FindAll(".output-stage .preview-caption").Should().ContainSingle();
		await editor.InvokeAsync(() => editor.Instance.PlaybackChanged(5));
		editor.FindAll(".output-stage.outside-clip").Should().ContainSingle();
		editor.FindAll(".output-stage .preview-caption").Should().BeEmpty();
		await editor.InvokeAsync(() => editor.Instance.PlaybackChanged(1));
		editor.FindAll(".output-stage.outside-clip").Should().BeEmpty();
		editor.Find(".change-video").Click();
		editor.WaitForAssertion(() => editor.Find(".source-setup").HasAttribute("hidden").Should().BeFalse());
		editor.Find(".back-to-editor").Click();
		editor.Find(".source-setup").HasAttribute("hidden").Should().BeTrue();
	}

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
		editor.Find(".caption-select span").TextContent.Should().Be("A NEW CAPTION");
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
		editor.Find(".caption-select span").TextContent.Should().Be("IMPORTED WORDS");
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

	private static BunitContext Context(bool captioned, bool installed = false, string? savedDefaults = null)
	{
		var context = new BunitContext();
		context.JSInterop.Mode = JSRuntimeMode.Loose;
		var module = context.JSInterop.SetupModule(_ => true);
		module.Mode = JSRuntimeMode.Loose;
		module.Setup<bool>("checkCompanion", _ => true).SetResult(installed);
		module.Setup<string?>("getCaptionDefaults", _ => true).SetResult(savedDefaults);
		module.Setup<VideoInfo>("getVideoInfo", _ => true).SetResult(new VideoInfo("WboggjN_G-4", "Video fixture", 101, 480, 272, captioned ? [new CaptionTrack("en", "English", true)] : []));
		module.Setup<string>("getCaptions", _ => true).SetResult("{\"events\":[{\"tStartMs\":0,\"dDurationMs\":2000,\"segs\":[{\"utf8\":\"Imported words\"}]}]}");
		context.Services.AddPanoramicDataBlazor();
		return context;
	}

}
