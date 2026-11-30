using System.Text.Json;
using AwesomeAssertions;
using Bunit;
using PanoramicData.Memes.Core;
using Xunit;

namespace PanoramicData.Memes.Test;

public sealed partial class EditorComponentTests
{
	[Fact]
	public void ProjectNamedDownloadsHaveNoVersionUnlessOptedInAndTheChoiceCanBecomeAGlobalDefault()
	{
		using var context = Context(false);
		var editor = Load(context);
		editor.WaitForElement(".generate-button:not([disabled])");
		editor.FindAll(".virtual-frames").Should().BeEmpty();
		editor.Find(".output-timeline").TextContent.Should().Contain("frame 3 / 154");
		editor.Find("#session-name").Input("Ben and Jerrys");
		editor.FindAll(".session-toolbar button").Single(button => button.TextContent == "Export JSON").Click();
		context.JSInterop.Invocations["downloadProject"].Single().Arguments[1].Should().Be("Ben and Jerrys.json");
		editor.Find("#include-version-filename").HasAttribute("checked").Should().BeFalse();
		editor.Find(".generate-button").Click();
		editor.WaitForAssertion(() => editor.Find(".download-link").GetAttribute("download").Should().Be("Ben and Jerrys.gif"));
		editor.Find("#include-version-filename").Change(true);
		editor.Find(".download-link").GetAttribute("download").Should().MatchRegex(@"^Ben and Jerrys-v[0-9]{8}-[0-9]{6}-[0-9]{3}\.gif$");
		editor.Find(".project-defaults-button").Click();
		editor.Find(".save-project-defaults").Click();
		editor.WaitForAssertion(() => context.JSInterop.Invocations["saveProjectDefaults"].Should().ContainSingle());
		var defaults = JsonSerializer.Deserialize<MemeProject>((string)context.JSInterop.Invocations["saveProjectDefaults"].Single().Arguments[0]!, ProjectJsonOptions)!;
		defaults.IncludeVersionInFileName.Should().BeTrue();
		editor.Find(".project-defaults-button").Click();
		editor.FindAll(".session-toolbar button").First().Click();
		editor.WaitForAssertion(() => editor.Find("#include-version-filename").HasAttribute("checked").Should().BeTrue());
	}

	[Fact]
	public void StoredVersionsUseTheirProjectNameAndOriginalTimestampWhenVersionSuffixesAreSelected()
	{
		var project = new MemeProject { Name = "Original project", SourceUrl = "https://www.youtube.com/watch?v=WboggjN_G-4", Video = new VideoInfo("WboggjN_G-4", "Video", 101, 480, 272, []), IncludeVersionInFileName = true };
		var date = new DateTimeOffset(2026, 11, 30, 2, 0, 0, 123, TimeSpan.Zero);
		var version = new ExportVersion(Guid.NewGuid(), Guid.NewGuid(), date, JsonSerializer.Serialize(project, ProjectJsonOptions), "1.0", new ExportFile(MemeOutputFormat.Mp4, 1000, 480, 15));
		using var context = Context(false, fixture: new SourceFixture(Versions: [version]));
		var editor = Load(context);
		editor.WaitForElement(".change-video");
		editor.Find(".workspace-modes .mode-export").Click();
		editor.Find(".export-versions").Click();
		editor.WaitForElement(".open-export-version").Click();
		editor.WaitForAssertion(() => editor.Find(".download-link").GetAttribute("download").Should().Be("Original project-v20261130-020000-123.mp4"));
		editor.Find("#include-version-filename").Change(false);
		editor.Find(".download-link").GetAttribute("download").Should().Be("Original project.mp4");
	}
}
