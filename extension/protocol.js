export const protocol = "panoramic-memes-v1";
const operations = new Set(["info", "captions", "source"]);

export function youtubeHeaderRule(extensionId) {
	const rule = {
		id: 1,
		priority: 1,
		action: {
			type: "modifyHeaders",
			requestHeaders: [
				{
					header: "origin",
					operation: "set",
					value: "https://www.youtube.com",
				},
				{
					header: "referer",
					operation: "set",
					value: "https://www.youtube.com/",
				},
			],
		},
		condition: {
			requestDomains: ["www.youtube.com"],
			initiatorDomains: [extensionId],
			urlFilter: "|https://www.youtube.com/youtubei/v1/player",
			resourceTypes: ["xmlhttprequest"],
		},
	};
	return rule;
}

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
	if (!operations.has(request.operation) || !validVideoId(request.videoId)) {
		throw new Error("Invalid YouTube request.");
	}
	if (
		request.operation === "captions" &&
		!validCharacters(request.language, 1, 40)
	) {
		throw new Error("Invalid caption language.");
	}
}

function validVideoId(value) {
	return validCharacters(value, 11, 11) && !value.includes(".");
}

export function providerRequest(input, options) {
	const request = new Request(input, options);
	const url = new URL(request.url);
	const hosts = new Set(["www.youtube.com", "youtubei.googleapis.com"]);
	if (
		url.protocol !== "https:" ||
		(!hosts.has(url.hostname) &&
			!url.hostname.endsWith(".googlevideo.com")) ||
		url.port ||
		url.username ||
		url.password
	) {
		throw new Error(
			"Only public YouTube provider addresses are supported.",
		);
	}
	return new Request(request, { credentials: "omit", redirect: "error" });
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

// Some YouTube sessions never get the downloadable format; a new session after a pause usually does.
const retryPauses = [5000, 10000];

export async function downloadableInfo(getInfo, wait) {
	let info = await getInfo(0);
	for (const [index, pause] of retryPauses.entries()) {
		if (downloadableFormats(info).length) return info;
		await wait(pause);
		info = await getInfo(index + 1);
	}
	return info;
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
			"YouTube didn't offer a downloadable copy of this video this time. Try again in a minute.",
		);
	const format = formats[0];
	const result = {
		id: videoId,
		title: info.basic_info.title,
		duration: info.basic_info.duration,
		width: format.width,
		height: format.height,
		frameRate: sourceFrameRate(format),
		tracks: (info.captions?.caption_tracks ?? []).map((track) => ({
			language: track.language_code,
			name: track.name.toString(),
			automatic: track.kind === "asr",
		})),
	};
	return result;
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

function validCharacters(value, minimum, maximum) {
	const allowed =
		"ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789_.-";
	return (
		typeof value === "string" &&
		value.length >= minimum &&
		value.length <= maximum &&
		[...value].every((character) => allowed.includes(character))
	);
}

function sourceFrameRate(format) {
	return Number.isFinite(format.fps) && format.fps > 0 ? format.fps : 30;
}
