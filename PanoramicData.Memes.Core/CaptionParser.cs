using System.Net;
using System.Text.Json;

namespace PanoramicData.Memes.Core;

/// <summary>Converts YouTube JSON3 caption events into clip-relative captions.</summary>
public static class CaptionParser
{
	/// <summary>Imports caption events intersecting the selected source interval.</summary>
	public static List<Caption> Parse(string json, double clipStart, double clipEnd)
	{
		using var document = JsonDocument.Parse(json);
		var captions = new List<Caption>();
		if (!document.RootElement.TryGetProperty("events", out var events))
		{
			return captions;
		}
		foreach (var item in events.EnumerateArray())
		{
			var caption = ReadEvent(item, clipStart, clipEnd);
			if (caption is not null)
			{
				captions.Add(caption);
			}
		}
		return captions;
	}

	private static Caption? ReadEvent(JsonElement item, double clipStart, double clipEnd)
	{
		if (!item.TryGetProperty("segs", out var segments) || !item.TryGetProperty("dDurationMs", out var duration))
		{
			return null;
		}
		var start = item.GetProperty("tStartMs").GetDouble() / 1000;
		var end = start + duration.GetDouble() / 1000;
		var text = WebUtility.HtmlDecode(string.Concat(segments.EnumerateArray().Select(x => x.GetProperty("utf8").GetString()))).Trim();
		if (end <= clipStart || start >= clipEnd || string.IsNullOrWhiteSpace(text))
		{
			return null;
		}
		return new Caption { Text = text, Start = Math.Max(start, clipStart) - clipStart, End = Math.Min(end, clipEnd) - clipStart };
	}
}
