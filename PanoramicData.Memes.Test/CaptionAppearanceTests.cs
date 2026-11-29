using AwesomeAssertions;
using PanoramicData.Memes.Core;
using Xunit;

namespace PanoramicData.Memes.Test;

public sealed class CaptionAppearanceTests
{
	[Fact]
	public void FactoryDefaultsAreBottomCentredUppercaseWithThickerOutline()
	{
		var caption = new Caption { Text = "Mixed Case" };
		caption.Position.Should().Be(CaptionPosition.Bottom);
		caption.OutlineWidth.Should().Be(3);
		caption.DisplayText.Should().Be("MIXED CASE");
		caption.AllCaps = false;
		caption.DisplayText.Should().Be("Mixed Case");
		caption.Text.Should().Be("Mixed Case");
	}

	[Fact]
	public void CopyingAppearancePreservesIdentityTextAndTiming()
	{
		var target = new Caption { Text = "Original", Start = 1, End = 4 };
		var id = target.Id;
		var style = new CaptionAppearance { Position = CaptionPosition.Top, FontSize = 64, AllCaps = false, OutlineWidth = 4, ShadowDepth = 5, ShadowBlur = 6, ShadowOpacity = 50 };
		style.CopyTo(target);
		target.Id.Should().Be(id);
		target.Text.Should().Be("Original");
		target.Start.Should().Be(1);
		target.End.Should().Be(4);
		target.FontSize.Should().Be(64);
		target.Position.Should().Be(CaptionPosition.Top);
		target.ShadowBlur.Should().Be(6);
		target.ShadowOpacity.Should().Be(50);
	}

	[Theory]
	[InlineData(CaptionPosition.Top, 8, 9)]
	[InlineData(CaptionPosition.Center, 5, 135)]
	[InlineData(CaptionPosition.Bottom, 2, 261)]
	public void ExportUsesTheSelectedAnchorAndScaledEffects(CaptionPosition position, int alignment, int y)
	{
		var subtitle = AssSubtitles.Create([new Caption { Text = "Mixed", Position = position, ShadowDepth = 4, ShadowBlur = 5, ShadowOpacity = 100 }], 480, 270);
		subtitle.Should().Contain($"\\an{alignment}\\pos(240,{y})");
		subtitle.Should().Contain($"\\pos(244,{y + 4})");
		subtitle.Should().Contain("\\blur5\\1c&H000000&\\1a&H00&");
		subtitle.Should().Contain("}MIXED");
	}

	[Theory]
	[InlineData(double.NaN)]
	[InlineData(double.PositiveInfinity)]
	[InlineData(-1)]
	[InlineData(21)]
	public void InvalidEffectAmountsAreRejected(double amount)
	{
		var style = new CaptionAppearance { OutlineWidth = amount };
		style.Invoking(value => value.Validate()).Should().Throw<ArgumentException>();
		style.OutlineWidth = 3;
		style.ShadowDepth = amount;
		style.Invoking(value => value.Validate()).Should().Throw<ArgumentException>();
		style.ShadowDepth = 2;
		style.ShadowBlur = amount;
		style.Invoking(value => value.Validate()).Should().Throw<ArgumentException>();
	}
}
