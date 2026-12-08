import { setYouTubeCaptions } from "./youtube-captions.js";
import { disposeProjectLinkSync } from "./live-project-link.js";
export { scheduleProjectLink, readLinkedSession } from "./live-project-link.js";
import { initialiseRanges, disposeRanges } from "./editor-ranges.js";
import { installFilePicker, validLocalVideo } from "./editor-file-picker.js";
import {
	clearPadding,
	paddingActive,
	setPadding,
	paddingState,
	pausePadding,
	resumePadding,
} from "./padding-preview.js";
import { effectCounts } from "./clip-effects.js";
export {
	createProjectLink,
	readSharedProject,
	clearProjectLink,
	copyProjectLink,
} from "./project-links.js";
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
import { syncPreview, finalClipFrame, completionPosition } from "./preview.js";
import { frameAt, frameSeekTime } from "./frames.js";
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
	getProjectDefaults,
	saveProjectDefaults,
	downloadProject,
} from "./storage.js";

import {
	cancelEncoding,
	disposeEncoding,
	localSource,
	previewSource,
	probeSource,
	sourceAudio,
} from "./encoder.js";
import { saveBlob } from "./storage.js";
let clipEffects = {};
let effectFps = 15;
let player;
let timer;
let reference;
let rangeStart = 0;
let cuedStart = 0;
let rangeEnd = 5;
let looping = false;
let repeatPreview = false;
let completionSeek;
let localVideo;
let localUrl;
let fileChangeHandler;
let outputVideo;
let previewUrl;
let sourceGeneration = 0;
let sourceFrames;

export function initialise(dotnet) {
	reference = dotnet;
	outputVideo = document.getElementById("output-player");
	outputVideo.muted = true;
	initialiseWorkspace(dotnet);
	initialiseRanges(dotnet, () => clearInterval(timer));
	fileChangeHandler = installFilePicker(reference, openLocalFile);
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

export async function load(video, dotnet, start, end, captions = false) {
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
		captions,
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
	clearPadding();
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
	if ((clipEffects.endBlackFrames ?? 0) > 0) {
		seek(finalClipFrame(sourceFrames, rangeStart, rangeEnd));
		pauseSource();
		looping = true;
		setPadding(
			rangeEnd - rangeStart,
			true,
			rangeEnd - rangeStart + clipEffects.endBlackFrames / effectFps,
		);
		return rangeEnd;
	}
	if (!repeatPreview) return finishPreview();
	preview(rangeStart, rangeEnd, true);
	return rangeStart;
}

export function playSource() {
	clearPadding();
	looping = false;
	completionSeek = undefined;
	return resumeSource();
}
function resumeSource() {
	return localVideo ? localVideo.play() : player?.playVideo?.();
}
export function playPreview(start, end, repeat = false) {
	if (paddingActive()) {
		if (paddingState().done) {
			clearPadding();
			return preview(start, end, repeat);
		}
		repeatPreview = repeat;
		looping = true;
		resumePadding();
		return;
	}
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
	if (tickPadding()) return;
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
		syncPreview(
			outputVideo,
			time,
			rangeStart,
			rangeEnd,
			playing,
			sourceFrames,
		);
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
	pausePadding();
	looping = false;
	localVideo?.pause();
	player?.pauseVideo?.();
	outputVideo?.pause();
}

export function resetSource() {
	clearPadding();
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
	clearPadding();
	completionSeek = undefined;
	looping = false;
	cuedStart = seconds;
	if (localVideo) {
		localVideo.pause();
		localVideo.currentTime = frameSeekTime(sourceFrames, seconds);
		return;
	}
	player?.pauseVideo?.();
	player?.seekTo?.(frameSeekTime(sourceFrames, seconds), true);
}

export function preview(start, end, repeat = false) {
	if ((clipEffects.startBlackFrames ?? 0) > 0) {
		seek(start);
		rangeStart = start;
		rangeEnd = end;
		repeatPreview = repeat;
		looping = true;
		setPadding(-clipEffects.startBlackFrames / effectFps, true, 0);
		return;
	}
	repeatPreview = repeat;
	completionSeek = undefined;
	cuedStart = start;
	rangeStart = start;
	rangeEnd = end;
	looping = true;
	if (localVideo) {
		localVideo.currentTime = frameSeekTime(sourceFrames, start);
		return localVideo.play();
	}
	player?.seekTo?.(frameSeekTime(sourceFrames, start), true);
	player?.playVideo?.();
}

export function exportMedia(request, video, subtitles, context) {
	return persistExport(request, video, subtitles, context, (percent, stage) =>
		reference
			?.invokeMethodAsync("RenderProgress", percent, stage)
			.catch(() => cancelEncoding()),
	);
}

export async function downloadSourceAudio(video, range, stem) {
	const result = await sourceAudio(video, range ?? undefined);
	saveBlob(result.blob, stem + "." + result.extension);
}

export function cancel() {
	cancelEncoding();
}

export function dispose() {
	disposeProjectLinkSync();
	disposeRanges();
	releasePresetSamples();
	disposeWorkspace();
	sourceGeneration++;
	disposeEncoding();
	document.removeEventListener("change", fileChangeHandler);
	localVideo?.pause();
	outputVideo?.pause();
	outputVideo?.removeAttribute("src");
	if (previewUrl) URL.revokeObjectURL(previewUrl);
	if (localUrl) URL.revokeObjectURL(localUrl);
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

export function setClipEffects(effects, fps) {
	effectCounts({ effects });
	clipEffects = effects;
	effectFps = fps;
}
export function seekClipOutput(relative) {
	if (relative >= 0 && relative < rangeEnd - rangeStart) {
		seek(rangeStart + relative);
		tick();
		return;
	}
	pauseSource();
	const position = Math.max(
		-clipEffects.startBlackFrames / effectFps,
		Math.min(
			rangeEnd -
				rangeStart +
				clipEffects.endBlackFrames / effectFps -
				1 / effectFps,
			relative,
		),
	);
	setPadding(
		position,
		false,
		position < 0
			? 0
			: rangeEnd - rangeStart + clipEffects.endBlackFrames / effectFps,
	);
	tickPadding();
}
function tickPadding() {
	const state = paddingState();
	if (!state) return false;
	if (state.done && state.playing && state.position <= 0) {
		seek(rangeStart);
		looping = true;
		resumeSource();
		return false;
	}
	if (state.done && state.playing) completePadding();
	syncPreview(outputVideo, -1, rangeStart, rangeEnd, false);
	reference
		?.invokeMethodAsync(
			"ClipPaddingChanged",
			state.position,
			state.playing && !state.done,
		)
		.catch(() => clearPadding());
	return true;
}

function completePadding() {
	if (repeatPreview) {
		clearPadding();
		preview(rangeStart, rangeEnd, true);
	} else {
		pausePadding();
		looping = false;
	}
}

export function setSourceCaptions(enabled) {
	return setYouTubeCaptions(player, enabled);
}
