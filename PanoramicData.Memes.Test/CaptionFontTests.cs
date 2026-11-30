using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using PanoramicData.Memes.Core;
using Xunit;

namespace PanoramicData.Memes.Test;

public sealed class CaptionFontTests
{
	[Fact]
	public void SubtitleFixtureUsedByThePixelTestIsProducedByTheRealCaptionGenerator()
	{
		var caption = new Caption { Text = "MEME", End = 1, Position = CaptionPosition.Center, Outline = false, DropShadow = false };
		var expected = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "font-caption.ass"));
		AssSubtitles.Create([caption], 480, 270).ReplaceLineEndings("\n").Should().Be(expected.ReplaceLineEndings("\n"));
	}
	[Theory]
	[InlineData(16, 240)]
	[InlineData(48, 480)]
	[InlineData(72, 960)]
	public void SubtitleSizeUsesTheBundledFontsMetricsForBothTextAndShadow(int size, int width)
	{
		var font = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "DejaVuSans-Bold.ttf"));
		var units = BinaryPrimitives.ReadUInt16BigEndian(font.AsSpan(Table(font, "head") + 18));
		var metrics = Table(font, "OS/2");
		var ascent = BinaryPrimitives.ReadUInt16BigEndian(font.AsSpan(metrics + 74));
		var descent = BinaryPrimitives.ReadUInt16BigEndian(font.AsSpan(metrics + 76));
		var expected = size * (width / 480.0) * (ascent + descent) / units;
		var caption = new Caption { Text = "Text with shadow", FontSize = size, End = 1 };
		var text = AssSubtitles.Create([caption], width, width / 2);
		var sizes = Regex.Matches(text, @"\\fs([0-9.]+)");
		sizes.Should().HaveCount(2);
		foreach (Match match in sizes) { double.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture).Should().BeApproximately(expected, 0.0051); }
	}
	private static int Table(byte[] font, string tag)
	{
		var count = BinaryPrimitives.ReadUInt16BigEndian(font.AsSpan(4));
		for (var index = 0; index < count; index++)
		{
			var offset = 12 + index * 16;
			if (Encoding.ASCII.GetString(font, offset, 4) == tag) { return BinaryPrimitives.ReadInt32BigEndian(font.AsSpan(offset + 8)); }
		}
		throw new InvalidDataException("Missing font table: " + tag);
	}
}
