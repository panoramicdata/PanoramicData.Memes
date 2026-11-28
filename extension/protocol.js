export const protocol = "panoramic-memes-v1";
const operations = new Set(["info", "captions", "source"]);

export function validateRequest(request, senderUrl) {
	const origin = new URL(senderUrl).origin;
	if (
		origin !== "https://memes.panoramicdata.com" &&
		origin !== "http://localhost:5187"
	) {
		throw new Error(
			"This companion only serves the Panoramic Memes editor.",
		);
	}
	if (
		!operations.has(request.operation) ||
		!/^[\w-]{11}$/.test(request.videoId)
	) {
		throw new Error("Invalid YouTube request.");
	}
	if (
		request.operation === "captions" &&
		!/^[\w.-]{1,40}$/.test(request.language)
	) {
		throw new Error("Invalid caption language.");
	}
}

export function downloadableFormats(info) {
	return [
		...(info.streaming_data?.formats ?? []),
		...(info.streaming_data?.adaptive_formats ?? []),
	]
		.filter(
			(format) =>
				format.has_video &&
				format.url &&
				format.mime_type?.startsWith("video/mp4"),
		)
		.sort((left, right) => right.width - left.width);
}

export function publicVideoInfo(info, videoId) {
	if (
		!info.basic_info.duration ||
		info.basic_info.is_live ||
		info.basic_info.is_private
	) {
		throw new Error(
			"Choose a public recorded video with a known duration.",
		);
	}
	const formats = downloadableFormats(info);
	if (!formats.length)
		throw new Error(
			"YouTube did not provide a browser-downloadable format for this video.",
		);
	const format = formats[0];
	return {
		id: videoId,
		title: info.basic_info.title,
		duration: info.basic_info.duration,
		width: format.width,
		height: format.height,
		tracks: (info.captions?.caption_tracks ?? []).map((track) => ({
			language: track.language_code,
			name: track.name.toString(),
			automatic: track.kind === "asr",
		})),
	};
}

export function allowedMediaUrl(value) {
	const url = new URL(value);
	if (
		url.protocol !== "https:" ||
		!url.hostname.endsWith(".googlevideo.com") ||
		url.port ||
		url.username ||
		url.password
	) {
		throw new Error(
			"The video provider returned an unsupported media address.",
		);
	}
	return url;
}
