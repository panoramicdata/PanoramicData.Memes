using System.Text;
using AwesomeAssertions;
using PanoramicData.Memes.Core;
using Xunit;

namespace PanoramicData.Memes.Test;

public sealed class ExportFileNameTests
{
	[Theory]
	[InlineData("My project", "My project.gif")]
	[InlineData("Ben & Jerry's 🧙", "Ben & Jerry's 🧙.gif")]
	[InlineData("Another:/clip?", "Another__clip_.gif")]
	[InlineData("CON", "_CON.gif")]
	[InlineData("NUL.txt", "_NUL.txt.gif")]
	[InlineData("  . ", "Untitled session.gif")]
	public void DownloadsUseTheProjectNameWithoutAnImplicitVersion(string project, string expected) => ExportFileName.Create(project, MemeOutputFormat.Gif).Should().Be(expected);
	[Fact]
	public void JsonDocumentsUseTheProjectName() => ExportFileName.CreateJson("Mordor").Should().Be("Mordor.json");
	[Theory]
	[InlineData("Mordor", "Mordor audio")]
	[InlineData("Another:/clip?", "Another__clip_ audio")]
	[InlineData("CON", "_CON audio")]
	public void WholeAudioDownloadsAreNamedAfterTheProject(string project, string expected) => ExportFileName.CreateAudioStem(project).Should().Be(expected);
	[Theory]
	[InlineData(10, 15.5, "Mordor audio 10-15.5s")]
	[InlineData(0, 3723.0416, "Mordor audio 0-3723.042s")]
	public void RangeAudioDownloadsNameTheirSourceSeconds(double start, double end, string expected) => ExportFileName.CreateAudioStem("Mordor", start, end).Should().Be(expected);
	[Fact]
	public void VersionSuffixIsExplicitAndStableForTheStoredExport()
	{
		var date = new DateTimeOffset(2026, 11, 30, 2, 0, 0, 123, TimeSpan.Zero);
		ExportFileName.Create("Mordor", MemeOutputFormat.Mp4, date).Should().Be("Mordor-v20261130-020000-123.mp4");
	}
	[Fact]
	public void LongUnicodeNamesAreTruncatedAtRuneBoundariesWithinPortableByteLimits()
	{
		var name = ExportFileName.Create(string.Concat(Enumerable.Repeat("🧙", 200)), MemeOutputFormat.Jxl);
		Encoding.UTF8.GetByteCount(name).Should().BeLessThan(230);
		name.Should().NotContain("�").And.EndWith(".jxl");
	}
}
