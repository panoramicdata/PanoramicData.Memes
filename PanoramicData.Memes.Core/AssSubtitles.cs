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
		builder.AppendLine(FormattableString.Invariant($"[Script Info]\nScriptType: v4.00+\nPlayResX: {width}\nPlayResY: {height}\nWrapStyle: 0\nScaledBorderAndShadow: yes"));
		builder.AppendLine("[V4+ Styles]\nFormat: Name, Fontname, Fontsize, PrimaryColour, SecondaryColour, OutlineColour, BackColour, Bold, Italic, Underline, StrikeOut, ScaleX, ScaleY, Spacing, Angle, BorderStyle, Outline, Shadow, Alignment, MarginL, MarginR, MarginV, Encoding");
		builder.AppendLine("Style: Default,DejaVu Sans,48,&H00FFFFFF,&H00FFFFFF,&H00000000,&H80000000,-1,0,0,0,100,100,0,0,1,2,2,8,16,16,16,1");
		builder.AppendLine("[Events]\nFormat: Layer, Start, End, Style, Name, MarginL, MarginR, MarginV, Effect, Text");
		foreach (var caption in captions)
		{
			AppendCaption(builder, caption, width);
		}
		return builder.ToString();
	}

	private static void AppendCaption(StringBuilder builder, Caption caption, int width)
	{
		var alignment = caption.Position == CaptionPosition.Top ? 8 : 5;
		var size = caption.FontSize * width / 480.0;
		var stroke = caption.Outline ? 2 : 0;
		var shadow = caption.DropShadow ? 2 : 0;
		var style = FormattableString.Invariant($"{{\\an{alignment}\\fs{size:0.##}\\bord{stroke}\\shad{shadow}}}");
		builder.AppendLine($"Dialogue: 0,{Timestamp(caption.Start)},{Timestamp(caption.End)},Default,,0,0,0,,{style}{Escape(caption.Text)}");
	}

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
