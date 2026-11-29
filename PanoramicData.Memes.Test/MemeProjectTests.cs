using System.Text.Json;
using AwesomeAssertions;
using PanoramicData.Memes.Core;
using Xunit;

namespace PanoramicData.Memes.Test;

public sealed class MemeProjectTests
{
	[Fact]
	public void UnknownWorkspaceModesAndClipHandlesAreRejected()
	{
		new MemeProject { SelectedClipHandle = "out", WorkspaceMode = "style" }.Invoking(project => project.Validate()).Should().NotThrow();
		new MemeProject { SelectedClipHandle = "unknown" }.Invoking(project => project.Validate()).Should().Throw<ArgumentException>();
		new MemeProject { WorkspaceMode = "unknown" }.Invoking(project => project.Validate()).Should().Throw<ArgumentException>();
	}

	[Fact]
	public void ProjectJsonRoundTripsTheClipCaptionsAppearanceAndExportSettings()
	{
		var project = Project();
		project.Captions.Add(new Caption { Text = "Mixed case", Start = 1.2, End = 3.4, ShadowBlur = 7, OutlineWidth = 4 });
		var json = JsonSerializer.Serialize(project);
		var restored = JsonSerializer.Deserialize<MemeProject>(json)!;
		restored.Validate();
		restored.Should().BeEquivalentTo(project);
		json.Should().NotContain("googlevideo.com");
	}

	[Theory]
	[InlineData("https://localhost/private")]
	[InlineData("javascript:alert(1)")]
	public void RestoringProjectsRejectsNonYouTubeRemoteSources(string url)
	{
		var project = Project();
		project.SourceUrl = url;
		project.Invoking(value => value.Validate()).Should().Throw<ArgumentException>();
	}

	[Fact]
	public void UnsupportedSchemasAndDuplicateCaptionIdsAreRejected()
	{
		var project = Project();
		project.SchemaVersion = 2;
		project.Invoking(value => value.Validate()).Should().Throw<ArgumentException>();
		project.SchemaVersion = 1;
		var caption = new Caption { Text = "One" };
		project.Captions = [caption, caption];
		project.Invoking(value => value.Validate()).Should().Throw<ArgumentException>();
	}

	[Fact]
	public void UnfinishedCaptionTextAndTimingCanBeAutosavedAsADraft()
	{
		var project = Project();
		project.Captions.Add(new Caption { Text = "", Start = 4, End = 2 });
		project.Invoking(value => value.Validate()).Should().NotThrow();
	}

	private static MemeProject Project() => new()
	{
		SourceUrl = "https://www.youtube.com/watch?v=WboggjN_G-4",
		Video = new VideoInfo("WboggjN_G-4", "Saved video", 101, 480, 272, []),
		Start = 2, End = 12, Format = MemeOutputFormat.Jxl, Quality = 90, MaxSizeMegabytes = 0.3
	};
}
