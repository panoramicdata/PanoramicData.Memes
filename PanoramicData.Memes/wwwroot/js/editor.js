import { followCaptionLists } from "./caption-follow.js";
import { playbackShortcut } from "./playback-keys.js";
import { persistExport, releaseExportDownload } from "./export-history.js";
export { openExportVersion } from "./export-history.js";
import {
	renderPresetSamples as encodePresetSamples,
	releasePresetSamples,
} from "./preset-samples.js";
import {
	initialiseWorkspace,
	disposeWorkspace,
	fitPreviews,
} from "./workspace.js";
import {
	timelineKey,
	markShortcut,
	ignoreTimelineKey,
} from "./timeline-keys.js";
import { syncPreview, finalClipFrame, completionPosition } from "./preview.js";
import { frameAt } from "./frames.js";
import { createYouTubePlayer, youtubePosition } from "./youtube.js";
export { checkCompanion, getVideoInfo, getCaptions } from "./companion.js";
export {
	saveSession,
	getSession,
	getActiveSession,
	listSessions,
	listExports,
	deleteSession,
	getCaptionDefaults,
	saveCaptionDefaults,
	downloadProject,
} from "./storage.js";

import {
	cancelEncoding,
	disposeEncoding,
	localSource,
	previewSource,
	probeSource,
} from "./encoder.js";
let player;
let timer;
let reference;
let rangeStart = 0;
let cuedStart = 0;
let rangeEnd = 5;
let looping = false;
let repeatPreview = false;
let completionSeek;
let resizeObserver;
let mutationObserver;
let localVideo;
let localUrl;
let fileChangeHandler;
let outputVideo;
let previewUrl;
let sourceGeneration = 0;
let sourceFrames;
let keyHandler;
let handleSelection;
let timelineScope = "video";
let playbackScope = "source";

export function initialise(dotnet) {
	reference = dotnet;
	outputVideo = document.getElementById("output-player");
	initialiseWorkspace(dotnet);
	installMarkShortcuts();
	installFilePicker();
	observeRanges();
	handleSelection = (event) => {
		const transport = event.target.closest?.("[data-playback]");
		if (transport) playbackScope = transport.dataset.playback;
		const scope = event.target.closest?.("[data-timeline]");
		if (scope) timelineScope = scope.dataset.timeline;
		const handle = event.target.closest?.(
			"#clip-range .handle, #caption-range .handle",
		);
		if (handle) {
			handle.focus({ preventScroll: true });
			reference.invokeMethodAsync(
				timelineScope === "caption"
					? "SelectCaptionHandle"
					: "SelectClipHandle",
				handle.classList.contains("start") ? "in" : "out",
			);
		}
	};
	document.addEventListener("pointerdown", handleSelection, true);
	document.addEventListener("focusin", handleSelection);
}

function installMarkShortcuts() {
	keyHandler = (event) => {
		if (ignoreTimelineKey(event)) return;
		if (playbackShortcut(event, reference, playbackScope)) return;
		if (timelineKey(event, reference, timelineScope)) return;
		const operation = markShortcut(event.key, timelineScope);
		if (!operation) return;
		event.preventDefault();
		reference
			?.invokeMethodAsync(operation)
			.catch(() => clearInterval(timer));
	};
	document.addEventListener("keydown", keyHandler);
}

function installFilePicker() {
	fileChangeHandler = (event) => {
		if (event.target.id === "project-import" && event.target.files?.[0]) {
			event.target.files[0]
				.text()
				.then((json) => {
					event.target.value = "";
					return reference.invokeMethodAsync("ImportProject", json);
				})
				.catch((error) =>
					reference.invokeMethodAsync("BrowserError", error.message),
				);
			return;
		}
		openLocalFile(event).catch((error) =>
			reference.invokeMethodAsync("BrowserError", error.message),
		);
	};
	document.addEventListener("change", fileChangeHandler);
}

function observeRanges() {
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
		followCaptionLists();
		for (const id of ["clip-range", "caption-range"]) {
			const element = document.getElementById(id);
			if (element && !element.dataset.observed) {
				element.dataset.observed = "true";
				resizeObserver.observe(element);
			}
			if (element) decorateHandles(element);
		}
	};
	mutationObserver = new MutationObserver(observe);
	mutationObserver.observe(document.getElementById("app"), {
		childList: true,
		subtree: true,
		attributes: true,
		attributeFilter: [
			"data-in",
			"data-out",
			"data-max",
			"data-current",
			"data-follow",
		],
	});
	observe();
}

function decorateHandles(element) {
	for (const handle of element.querySelectorAll(".handle")) {
		const start = handle.classList.contains("start");
		handle.setAttribute("tabindex", "0");
		handle.setAttribute("role", "slider");
		handle.setAttribute(
			"aria-label",
			start ? "In frame" : "Out frame inclusive",
		);
		handle.setAttribute("aria-valuemin", element.dataset.min ?? "0");
		handle.setAttribute("aria-valuemax", element.dataset.max ?? "30");
		handle.setAttribute(
			"aria-valuenow",
			(start ? element.dataset.in : element.dataset.out) ?? "1",
		);
	}
}

async function openLocalFile(event) {
	if (event.target.id !== "local-video" || !event.target.files?.[0]) return;
	const generation = ++sourceGeneration;
	sourceFrames = undefined;
	cancelEncoding();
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
	if (!validLocalVideo(localVideo))
		throw new Error(
			"Choose a recorded video with readable dimensions and duration.",
		);
	const id = crypto.randomUUID();
	if (generation !== sourceGeneration) return;
	rangeStart = 0;
	rangeEnd = Math.min(5, localVideo.duration);
	looping = false;
	const accepted = await reference.invokeMethodAsync("LocalVideoLoaded", {
		id,
		title: file.name,
		duration: localVideo.duration,
		width: localVideo.videoWidth,
		height: localVideo.videoHeight,
		tracks: [],
	});
	if (!accepted) return;
	fitPreviews();
	localSource(file, id);
	await reference.invokeMethodAsync("OutputPreviewReady");
	readSourceFrames({ id }, generation);
	timer = setInterval(tick, 100);
}

function validLocalVideo(video) {
	return (
		Number.isFinite(video.duration) &&
		video.duration > 0 &&
		video.videoWidth > 0
	);
}

export async function load(video, dotnet, start, end) {
	const generation = ++sourceGeneration;
	sourceFrames = undefined;
	cancelEncoding();
	if (localVideo) {
		localVideo.pause();
		localVideo.hidden = true;
		localVideo = undefined;
	}
	localSource(undefined, undefined);
	clearInterval(timer);
	player?.destroy();
	player = undefined;
	reference = dotnet;
	rangeStart = start;
	cuedStart = start;
	rangeEnd = end;
	looping = false;
	document.getElementById("local-player").hidden = true;
	fitPreviews();
	prepareOutput(video, generation);
	const callbacks = sourceCallbacks(generation);
	const current = await createYouTubePlayer(
		document.getElementById("youtube-player"),
		video,
		start,
		callbacks,
	);
	if (generation !== sourceGeneration) {
		current?.destroy();
		return;
	}
	player = current;
}

function sourceCallbacks(generation) {
	const report = (method, ...args) => {
		if (generation === sourceGeneration)
			reference
				?.invokeMethodAsync(method, ...args)
				.catch(() => clearInterval(timer));
	};
	const callbacks = {
		ready: () => {
			if (generation !== sourceGeneration) return;
			timer = setInterval(tick, 100);
			report("SourcePlayerReady");
		},
		state: (state) => {
			if (generation === sourceGeneration && state === 0 && looping)
				endPreview();
		},
		error: (message) => report("SourcePlayerFailed", message),
	};
	return callbacks;
}

function prepareOutput(video, generation) {
	previewSource(video)
		.then(async (url) => {
			if (generation !== sourceGeneration) {
				URL.revokeObjectURL(url);
				return;
			}
			if (previewUrl) URL.revokeObjectURL(previewUrl);
			previewUrl = url;
			outputVideo.src = url;
			await reference.invokeMethodAsync("OutputPreviewReady");
			readSourceFrames(video, generation);
		})
		.catch((error) => {
			if (generation === sourceGeneration) {
				reference
					?.invokeMethodAsync("OutputPreviewFailed", error.message)
					.catch(() => clearInterval(timer));
			}
		});
}

function readSourceFrames(video, generation) {
	probeSource(video)
		.then((result) => {
			if (generation !== sourceGeneration) return undefined;
			sourceFrames = result.frames;
			return reference.invokeMethodAsync("SourceFramesReady", {
				videoId: video.id,
				duration: result.duration,
				frameRate: result.frameRate,
				minimumFrameDuration: result.minimumFrameDuration,
				frames: result.frames,
			});
		})
		.catch((error) => {
			if (generation === sourceGeneration)
				reference
					?.invokeMethodAsync("SourceFramesFailed", error.message)
					.catch(() => clearInterval(timer));
		});
}

export function currentFrame() {
	const seconds = localVideo
		? localVideo.currentTime
		: youtubePosition(player, cuedStart);
	return frameAt(sourceFrames, seconds);
}

export function markRange(start, end) {
	completionSeek = undefined;
	rangeStart = start;
	rangeEnd = end;
	looping = false;
	tick();
}

function sourcePlaying() {
	return localVideo ? !localVideo.paused : player?.getPlayerState?.() === 1;
}

function finishPreview() {
	const time = finalClipFrame(sourceFrames, rangeStart, rangeEnd);
	seek(time);
	completionSeek = { target: time, until: performance.now() + 1500 };
	return time;
}

function endPreview() {
	if (!repeatPreview) return finishPreview();
	preview(rangeStart, rangeEnd, true);
	return rangeStart;
}

export function playSource() {
	looping = false;
	completionSeek = undefined;
	return resumeSource();
}
function resumeSource() {
	return localVideo ? localVideo.play() : player?.playVideo?.();
}
export function playPreview(start, end, repeat = false) {
	const time = localVideo
		? localVideo.currentTime
		: youtubePosition(player, cuedStart);
	if (time < start || time >= end) seek(start);
	rangeStart = start;
	rangeEnd = end;
	repeatPreview = repeat;
	completionSeek = undefined;
	looping = true;
	return resumeSource();
}

function tick() {
	const actual = localVideo
		? localVideo.currentTime
		: youtubePosition(player, cuedStart);
	if (!Number.isFinite(actual)) return;
	const position = completionPosition(
		completionSeek,
		actual,
		performance.now(),
	);
	completionSeek = position.pending;
	const time =
		looping && position.time >= rangeEnd ? endPreview() : position.time;
	const playing = !completionSeek && sourcePlaying();
	if (outputVideo)
		syncPreview(outputVideo, time, rangeStart, rangeEnd, playing);
	reference
		?.invokeMethodAsync("PlaybackStateChanged", time, playing)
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

export function resetSource() {
	releasePresetSamples();
	completionSeek = undefined;
	sourceFrames = undefined;
	sourceGeneration++;
	pauseSource();
	disposeEncoding();
	player?.destroy();
	player = undefined;
	document.getElementById("youtube-player")?.replaceChildren();
	const sourceVideo = document.getElementById("local-player");
	if (sourceVideo) sourceVideo.hidden = true;

	localVideo?.removeAttribute("src");
	localVideo = undefined;
	outputVideo?.removeAttribute("src");
	for (const url of [localUrl, previewUrl]) {
		if (url) URL.revokeObjectURL(url);
	}
	localUrl = undefined;
	previewUrl = undefined;
	releaseExportDownload();
	clearInterval(timer);
	const picker = document.getElementById("local-video");
	if (picker) picker.value = "";
}

export function seek(seconds) {
	completionSeek = undefined;
	looping = false;
	cuedStart = seconds;
	if (localVideo) {
		localVideo.pause();
		localVideo.currentTime = seconds;
		return;
	}
	player?.pauseVideo?.();
	player?.seekTo?.(seconds, true);
}

export function preview(start, end, repeat = false) {
	repeatPreview = repeat;
	completionSeek = undefined;
	cuedStart = start;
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

export function exportMedia(request, video, subtitles, context) {
	return persistExport(request, video, subtitles, context, (percent, stage) =>
		reference
			?.invokeMethodAsync("RenderProgress", percent, stage)
			.catch(() => cancelEncoding()),
	);
}

export function cancel() {
	cancelEncoding();
}

export function dispose() {
	releasePresetSamples();
	disposeWorkspace();
	sourceGeneration++;
	disposeEncoding();
	document.removeEventListener("change", fileChangeHandler);
	document.removeEventListener("keydown", keyHandler);
	document.removeEventListener("pointerdown", handleSelection, true);
	document.removeEventListener("focusin", handleSelection);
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
	releaseExportDownload();
}

export function setPreviewLoop(value) {
	repeatPreview = !!value;
}

export function renderPresetSamples(presets, video) {
	return encodePresetSamples(presets, video, (percent, stage) =>
		reference
			.invokeMethodAsync("RenderProgress", percent, stage)
			.catch(() => cancelEncoding()),
	);
}
