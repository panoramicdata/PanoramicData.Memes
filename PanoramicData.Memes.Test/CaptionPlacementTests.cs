using AwesomeAssertions;
using PanoramicData.Memes.Core;
using Xunit;

namespace PanoramicData.Memes.Test;

public sealed class CaptionPlacementTests
{
	[Theory]
	[InlineData(CaptionPosition.TopLeft, 7, 16, 9)]
	[InlineData(CaptionPosition.Top, 8, 240, 9)]
	[InlineData(CaptionPosition.TopRight, 9, 464, 9)]
	[InlineData(CaptionPosition.MiddleLeft, 4, 16, 135)]
	[InlineData(CaptionPosition.Center, 5, 240, 135)]
	[InlineData(CaptionPosition.MiddleRight, 6, 464, 135)]
	[InlineData(CaptionPosition.BottomLeft, 1, 16, 261)]
	[InlineData(CaptionPosition.Bottom, 2, 240, 261)]
	[InlineData(CaptionPosition.BottomRight, 3, 464, 261)]
	public void AllAnchorsUseTheSameGeometryInPreviewAndEncodedCaptions(CaptionPosition position, int alignment, int x, int y)
	{
		var caption = new Caption { Position = position, Text = "Words", End = 1 };
		var box = CaptionGeometry.Measure(caption, 480, 270);
		box.X.Should().BeApproximately(x, 0.00001);
		box.Y.Should().BeApproximately(y, 0.00001);
		box.Width.Should().BeApproximately(448, 0.00001);
		AssSubtitles.Create([caption], 480, 270).Should().Contain($@"\an{alignment}\pos({x},{y})");
	}

	[Fact]
	public void CustomPositionWidthPaddingAndAnchorSurviveStyleCopies()
	{
		var caption = new Caption { Position = CaptionPosition.Custom, CustomAnchor = CaptionPosition.MiddleRight, XPercent = 25, YPercent = 75, PaddingPercent = 10, MaxWidthPercent = 50, Text = "Custom", End = 2 };
		var clone = new Caption();
		caption.CopyTo(clone);
		var box = CaptionGeometry.Measure(clone, 400, 200);
		box.X.Should().Be(120);
		box.Y.Should().Be(140);
		box.Width.Should().Be(160);
		box.Alignment.Should().Be(6);
		AssSubtitles.Create([caption], 400, 200).Should().Contain(@",Default,,120,120,0,,").And.Contain(@"\an6\pos(120,140)");
	}
	[Fact]
	public void SwitchingToCustomPreservesTheCurrentAnchorPosition()
	{
		foreach (var position in CaptionGeometry.Anchors)
		{
			var caption = new CaptionAppearance { Position = position };
			var before = CaptionGeometry.Measure(caption, 640, 360);
			CaptionGeometry.UseCustomPosition(caption);
			CaptionGeometry.Measure(caption, 640, 360).Should().Be(before);
		}
	}
	[Theory]
	[InlineData(-1, 50, 100, 0)]
	[InlineData(50, 101, 100, 0)]
	[InlineData(50, 50, 0, 0)]
	[InlineData(50, 50, 100, 50)]
	[InlineData(double.NaN, 50, 100, 0)]
	public void InvalidLayoutIsRejected(double x, double y, double width, double padding)
	{
		var caption = new CaptionAppearance { XPercent = x, YPercent = y, MaxWidthPercent = width, PaddingPercent = padding };
		caption.Invoking(value => value.Validate()).Should().Throw<ArgumentException>();
	}
	[Theory]
	[InlineData(-1)]
	[InlineData(1801)]
	public void InvalidFrameCountsAreRejected(int count) => new ClipEffects { FadeInFrames = count }.Invoking(value => value.Validate()).Should().Throw<ArgumentException>();
}
