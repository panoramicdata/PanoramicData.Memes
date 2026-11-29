namespace PanoramicData.Memes.Core;

/// <summary>Reusable caption appearance, measured against a 480-pixel-wide video.</summary>
public class CaptionAppearance
{
	/// <summary>Gets or sets the centred vertical anchor.</summary>
	public CaptionPosition Position { get; set; } = CaptionPosition.Bottom;
	/// <summary>Gets or sets font size in reference pixels.</summary>
	public int FontSize { get; set; } = 48;
	/// <summary>Gets or sets whether rendered text is uppercase, preserving the original text.</summary>
	public bool AllCaps { get; set; } = true;
	/// <summary>Gets or sets whether the black outline is enabled.</summary>
	public bool Outline { get; set; } = true;
	/// <summary>Gets or sets black outline thickness in reference pixels.</summary>
	public double OutlineWidth { get; set; } = 3;
	/// <summary>Gets or sets whether the drop shadow is enabled.</summary>
	public bool DropShadow { get; set; } = true;
	/// <summary>Gets or sets shadow offset in reference pixels.</summary>
	public double ShadowDepth { get; set; } = 2;
	/// <summary>Gets or sets shadow blur in reference pixels.</summary>
	public double ShadowBlur { get; set; } = 3;
	/// <summary>Gets or sets shadow opacity as a percentage.</summary>
	public int ShadowOpacity { get; set; } = 75;

	/// <summary>Copies only appearance, preserving caption text, identity and timing.</summary>
	public void CopyTo(CaptionAppearance target)
	{
		ArgumentNullException.ThrowIfNull(target);
		target.Position = Position;
		target.FontSize = FontSize;
		target.AllCaps = AllCaps;
		target.Outline = Outline;
		target.OutlineWidth = OutlineWidth;
		target.DropShadow = DropShadow;
		target.ShadowDepth = ShadowDepth;
		target.ShadowBlur = ShadowBlur;
		target.ShadowOpacity = ShadowOpacity;
	}

	/// <summary>Rejects unsupported positions and non-finite or out-of-range effects.</summary>
	public void Validate()
	{
		if (!Enum.IsDefined(Position) || FontSize is < 8 or > 200)
		{
			throw new ArgumentException("Choose a supported position and a font size from 8 to 200.");
		}
		if (!ValidAmount(OutlineWidth) || !ValidAmount(ShadowDepth) || !ValidAmount(ShadowBlur) || ShadowOpacity is < 0 or > 100)
		{
			throw new ArgumentException("Outline, shadow offset and blur must be from 0 to 20; shadow opacity must be from 0 to 100.");
		}
	}

	private static bool ValidAmount(double value) => double.IsFinite(value) && value is >= 0 and <= 20;
}
