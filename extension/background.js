import { Innertube } from "youtubei.js/web";
import { metadataFetch } from "./transport.js";
import {
	allowedMediaUrl,
	audioFormats,
	downloadableFormats,
	protocol,
	publicVideoInfo,
	providerRequest,
	validateRequest,
	youtubeHeaderRule,
} from "./protocol.js";

const extensionApi = globalThis.browser ?? globalThis.chrome;
let session;

async function youtube() {
	if (!session) {
		await extensionApi.declarativeNetRequest.updateDynamicRules({
			removeRuleIds: [1],
			addRules: [
				youtubeHeaderRule(
					new URL(extensionApi.runtime.getURL("/")).hostname,
				),
			],
		});
		session = Innertube.create({
			retrieve_player: false,
			fetch: metadataFetch,
		}).catch((error) => {
			session = undefined;
			throw error;
		});
	}
	return session;
}

extensionApi.runtime.onConnect.addListener((port) => {
	if (port.name !== protocol) return;
	let busy = false;
	const abort = new AbortController();
	port.onDisconnect.addListener(() => abort.abort());
	port.onMessage.addListener(async (request) => {
		if (busy) return;
		busy = true;
		try {
			validateRequest(request, port.sender?.url ?? "");
			const yt = await youtube();
			const info = await yt.getBasicInfo(request.videoId, {
				client: "ANDROID",
			});
			const metadata = publicVideoInfo(info, request.videoId);
			if (request.operation === "info")
				port.postMessage({ result: metadata });
			else if (request.operation === "captions")
				port.postMessage({
					result: await captions(info, request, abort.signal),
				});
			else if (request.operation === "audio")
				await streamMedia(port, audioFormat(info), abort.signal);
			else
				await streamMedia(
					port,
					downloadableFormats(info)[0],
					abort.signal,
				);
		} catch (error) {
			if (!abort.signal.aborted)
				port.postMessage({
					error: error.message || "YouTube retrieval failed.",
				});
		}
	});
});

async function captions(info, request, signal) {
	const track = info.captions?.caption_tracks?.find(
		(item) =>
			item.language_code === request.language &&
			(item.kind === "asr") === request.automatic,
	);
	if (!track) throw new Error("That caption track is no longer available.");
	const url = new URL(track.base_url);
	if (
		url.protocol !== "https:" ||
		url.hostname !== "www.youtube.com" ||
		url.pathname !== "/api/timedtext"
	) {
		throw new Error(
			"The video provider returned an unsupported caption address.",
		);
	}
	const allowedHosts = new Set(["www.youtube.com"]);
	if (allowedHosts.has(url.hostname)) {
		url.searchParams.set("fmt", "json3");
		const response = await fetch(
			"https://www.youtube.com/api/timedtext?" +
				[...url.searchParams]
					.map(
						([name, value]) =>
							`${encodeURIComponent(name)}=${encodeURIComponent(value)}`,
					)
					.join("&"),
			{ credentials: "omit", redirect: "error", signal },
		);
		if (!response.ok)
			throw new Error("YouTube could not provide this caption track.");
		return response.text();
	}
	throw new Error("The caption host is not supported.");
}

function audioFormat(info) {
	const format = audioFormats(info)[0];
	if (!format)
		throw new Error(
			"YouTube did not provide a downloadable audio track for this video.",
		);
	return format;
}

async function streamMedia(port, format, signal) {
	const url = allowedMediaUrl(format.url);
	const response = await fetch(providerRequest(url, { signal }));
	if (!response.ok || !response.body)
		throw new Error(
			"YouTube refused the media download. Reload the video and try again.",
		);
	const reader = response.body.getReader();
	try {
		let part = await reader.read();
		while (!part.done) {
			const value = part.value;
			for (let offset = 0; offset < value.length; offset += 49152) {
				const chunk = value.subarray(offset, offset + 49152);
				port.postMessage({
					chunk: btoa(String.fromCharCode(...chunk)),
				});
			}
			part = await reader.read();
		}
		port.postMessage({ result: { complete: true } });
	} finally {
		reader.releaseLock();
	}
}
