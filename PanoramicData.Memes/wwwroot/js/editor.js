import { companion } from "./companion.js";
import { syncPreview } from "./preview.js";
export { checkCompanion } from "./companion.js";

export function getCaptionDefaults() {
	return localStorage.getItem("panoramic-memes-caption-defaults");
}

export function saveCaptionDefaults(json) {
	localStorage.setItem("panoramic-memes-caption-defaults", json);
}
import {
	renderMedia,
	cancelEncoding,
	disposeEncoding,
	localSource,
	previewSource,
} from "./encoder.js";
let player;
let timer;
let reference;
let rangeStart = 0;
let rangeEnd = 5;
let looping = false;
let downloadUrl;
let apiReady;
let resizeObserver;
let mutationObserver;
let localVideo;
let localUrl;
let fileChangeHandler;
let outputVideo;
let previewUrl;

export function initialise(dotnet) {
	reference = dotnet;
	outputVideo = document.getElementById("output-player");
	fileChangeHandler = (event) => {
		openLocalFile(event).catch((error) =>
			reference.invokeMethodAsync("BrowserError", error.message),
		);
	};
	document.addEventListener("change", fileChangeHandler);
	resizeObserver = new ResizeObserver((entries) => {
		for (const entry of entries) {
			const kind = entry.target.id === "clip-range" ? "clip" : "caption";
			reference?.invokeMethodAsync(
				"RangeWidthChanged",
				kind,
				Math.max(100, entry.contentRect.width),
			);
		}
	});
	const observe = () => {
		for (const id of ["clip-range", "caption-range"]) {
			const element = document.getElementById(id);
			if (element && !element.dataset.observed) {
				element.dataset.observed = "true";
				resizeObserver.observe(element);
			}
		}
	};
	mutationObserver = new MutationObserver(observe);
	mutationObserver.observe(document.getElementById("app"), {
		childList: true,
		subtree: true,
	});
	observe();
}

async function openLocalFile(event) {
	if (event.target.id !== "local-video" || !event.target.files?.[0]) return;
	const file = event.target.files[0];
	clearInterval(timer);
	player?.destroy();
	player = undefined;
	if (localUrl) URL.revokeObjectURL(localUrl);
	if (previewUrl) URL.revokeObjectURL(previewUrl);
	previewUrl = undefined;
	localUrl = URL.createObjectURL(file);
	localVideo = document.getElementById("local-player");
	localVideo.hidden = false;
	localVideo.src = localUrl;
	outputVideo.src = localUrl;
	await new Promise((resolve, reject) => {
		localVideo.onloadedmetadata = resolve;
		localVideo.onerror = () =>
			reject(new Error("This browser cannot open that video."));
	});
	if (
		!Number.isFinite(localVideo.duration) ||
		localVideo.duration <= 0 ||
		!localVideo.videoWidth
	)
		throw new Error(
			"Choose a recorded video with readable dimensions and duration.",
		);
	const id = crypto.randomUUID();
	localSource(file, id);
	rangeStart = 0;
	rangeEnd = Math.min(5, localVideo.duration);
	looping = false;
	rangeStart = 0;
	rangeEnd = Math.min(5, localVideo.duration);
	looping = false;
	await reference.invokeMethodAsync("LocalVideoLoaded", {
		id,
		title: file.name,
		duration: localVideo.duration,
		width: localVideo.videoWidth,
		height: localVideo.videoHeight,
		tracks: [],
	});
	await reference.invokeMethodAsync("OutputPreviewReady");
	timer = setInterval(tick, 100);
}

function youtubeApi() {
	if (window.YT?.Player) return Promise.resolve();
	if (!apiReady) {
		apiReady = new Promise((resolve, reject) => {
			window.onYouTubeIframeAPIReady = resolve;
			const script = document.createElement("script");
			script.src = "https://www.youtube.com/iframe_api";
			script.onerror = () =>
				reject(new Error("The YouTube player could not load."));
			document.head.append(script);
		});
	}
	return apiReady;
}

export async function load(video, dotnet, start, end) {
	if (localVideo) {
		localVideo.pause();
		localVideo.hidden = true;
		localVideo = undefined;
	}
	localSource(undefined, undefined);
	await youtubeApi();
	clearInterval(timer);
	player?.destroy();
	reference = dotnet;
	rangeStart = start;
	rangeEnd = end;
	looping = false;
	const host = document.getElementById("youtube-player");
	host.replaceChildren(document.createElement("div"));
	player = new window.YT.Player(host.firstChild, {
		videoId: video.id,
		width: "100%",
		height: "100%",
		playerVars: { playsinline: 1, rel: 0, origin: location.origin },
		events: {
			onReady: () => {
				timer = setInterval(tick, 100);
			},
			onStateChange: (event) => {
				if (event.data === 0 && looping)
					player.seekTo(rangeStart, true);
			},
		},
	});
	if (previewUrl) URL.revokeObjectURL(previewUrl);
	previewUrl = await previewSource(video);
	outputVideo.src = previewUrl;
	await reference.invokeMethodAsync("OutputPreviewReady");
}

function tick() {
	const time = localVideo
		? localVideo.currentTime
		: player?.getCurrentTime?.();
	if (!Number.isFinite(time)) return;
	if (looping && time >= rangeEnd) {
		looping = false;
		if (localVideo) localVideo.pause();
		else player.pauseVideo();
	}
	const playing = localVideo
		? !localVideo.paused
		: player?.getPlayerState?.() === 1;
	if (outputVideo)
		syncPreview(outputVideo, time, rangeStart, rangeEnd, playing);
	reference
		?.invokeMethodAsync("PlaybackChanged", time)
		.catch(() => clearInterval(timer));
}

export function range(start, end) {
	rangeStart = start;
	rangeEnd = end;
	looping = false;
	seek(start);
}

export function pauseSource() {
	looping = false;
	localVideo?.pause();
	player?.pauseVideo?.();
	outputVideo?.pause();
}

export function seek(seconds) {
	looping = false;
	if (localVideo) {
		localVideo.pause();
		localVideo.currentTime = seconds;
		return;
	}
	player?.pauseVideo?.();
	player?.seekTo?.(seconds, true);
}

export function preview(start, end) {
	rangeStart = start;
	rangeEnd = end;
	looping = true;
	if (localVideo) {
		localVideo.currentTime = start;
		return localVideo.play();
	}
	player?.seekTo?.(start, true);
	player?.playVideo?.();
}

export function getVideoInfo(url) {
	return companion("info", { videoId: new URL(url).searchParams.get("v") });
}

export function getCaptions(request) {
	return companion("captions", {
		videoId: new URL(request.videoUrl).searchParams.get("v"),
		language: request.language,
		automatic: request.automatic,
	});
}

export async function exportMedia(request, video, subtitles) {
	const blob = await renderMedia(request, video, subtitles);
	if (downloadUrl) URL.revokeObjectURL(downloadUrl);
	downloadUrl = URL.createObjectURL(blob);
	const result = { url: downloadUrl, size: blob.size };
	return result;
}

export function cancel() {
	cancelEncoding();
}

export function dispose() {
	disposeEncoding();
	document.removeEventListener("change", fileChangeHandler);
	localVideo?.pause();
	outputVideo?.pause();
	outputVideo?.removeAttribute("src");
	if (previewUrl) URL.revokeObjectURL(previewUrl);
	if (localUrl) URL.revokeObjectURL(localUrl);
	resizeObserver?.disconnect();
	mutationObserver?.disconnect();
	clearInterval(timer);
	player?.destroy();
	player = undefined;
	reference = undefined;
	if (downloadUrl) URL.revokeObjectURL(downloadUrl);
}
