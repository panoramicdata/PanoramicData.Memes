using System.Globalization;
using System.Text;

namespace PanoramicData.Memes.Core;

/// <summary>Builds timed ASS subtitles with escaped text and caption effects.</summary>
public static class AssSubtitles
{
	/// <summary>Builds an ASS subtitle document with escaped caption text.</summary>
	public static string Create(IEnumerable<Caption> captions, int width, int height)
	{
		var builder = new StringBuilder();
		builder.AppendLine(FormattableString.Invariant($"[Script Info]\nScriptType: v4.00+\nPlayResX: {width}\nPlayResY: {height}\nWrapStyle: 1\nScaledBorderAndShadow: yes"));
		builder.AppendLine("[V4+ Styles]\nFormat: Name, Fontname, Fontsize, PrimaryColour, SecondaryColour, OutlineColour, BackColour, Bold, Italic, Underline, StrikeOut, ScaleX, ScaleY, Spacing, Angle, BorderStyle, Outline, Shadow, Alignment, MarginL, MarginR, MarginV, Encoding");
		builder.AppendLine("Style: Default,DejaVu Sans,48,&H00FFFFFF,&H00FFFFFF,&H00000000,&H80000000,-1,0,0,0,100,100,0,0,1,2,2,8,0,0,0,1");
		builder.AppendLine("[Events]\nFormat: Layer, Start, End, Style, Name, MarginL, MarginR, MarginV, Effect, Text");
		foreach (var caption in captions)
		{
			AppendCaption(builder, caption, width, height);
		}
		return builder.ToString();
	}

	private static void AppendCaption(StringBuilder builder, Caption caption, int width, int height)
	{
		var layout = CaptionGeometry.Measure(caption, width, height);
		var scale = layout.Scale;
		var size = SubtitleFontSize(caption.FontSize * scale);
		var stroke = caption.Outline ? caption.OutlineWidth * scale : 0;
		var text = Escape(caption.DisplayText);
		var margin = (int)Math.Round((width - layout.Width) / 2);
		var interval = FormattableString.Invariant($"{Timestamp(caption.Start)},{Timestamp(caption.End)},Default,,{margin},{margin},0,,");
		if (caption.DropShadow && caption.ShadowOpacity > 0)
		{
			AppendShadow(builder, caption, layout, interval, text);
		}
		var style = FormattableString.Invariant($"{{\\an{layout.Alignment}\\pos({layout.X:0.##},{layout.Y:0.##})\\fs{size:0.##}\\bord{stroke:0.##}\\shad0}}");
		builder.AppendLine($"Dialogue: 1,{interval}{style}{text}");
	}

	private static void AppendShadow(StringBuilder builder, Caption caption, CaptionBox layout, string interval, string text)
	{
		var offset = caption.ShadowDepth * layout.Scale;
		var alpha = (int)Math.Round(255 * (1 - caption.ShadowOpacity / 100.0));
		var style = FormattableString.Invariant($"{{\\an{layout.Alignment}\\pos({layout.X + offset:0.##},{layout.Y + offset:0.##})\\fs{SubtitleFontSize(caption.FontSize * layout.Scale):0.##}\\bord0\\shad0\\blur{caption.ShadowBlur * layout.Scale:0.##}\\1c&H000000&\\1a&H{alpha:X2}&}}");
		builder.AppendLine($"Dialogue: 0,{interval}{style}{text}");
	}


	// libass sizes the font by Win ascent + descent; CSS uses unitsPerEm.
	// Bundled DejaVuSans-Bold.ttf: (1901 + 483) / 2048.
	private static double SubtitleFontSize(double cssPixels) => cssPixels * 2384 / 2048;

	private static string Timestamp(double seconds)
	{
		var time = TimeSpan.FromSeconds(seconds);
		return string.Create(CultureInfo.InvariantCulture, $"{(int)time.TotalHours}:{time.Minutes:00}:{time.Seconds:00}.{time.Milliseconds / 10:00}");
	}

	private static string Escape(string text)
	{
		return text.Replace("\\", "＼", StringComparison.Ordinal)
			.Replace("{", "｛", StringComparison.Ordinal).Replace("}", "｝", StringComparison.Ordinal)
			.Replace("\r", "", StringComparison.Ordinal).Replace("\n", "\\N", StringComparison.Ordinal);
	}
}
