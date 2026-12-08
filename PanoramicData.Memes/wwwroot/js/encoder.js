import { effectFilter, outputFrameCount } from "./clip-effects.js";
import { mp4AudioOptions } from "./mp4-audio.js";
import { frameRateFilter } from "./frame-rate.js";
import { companion, companionAudio, cancelCompanion } from "./companion.js";
import { extractAudio, NoAudioTrackError } from "./source-audio.js";
import { outputFormat } from "./formats.js";
import { encodeJxl, cancelJxl } from "./jxl.js";
import { parseFrameProbe } from "./frames.js";

function ignoreProgress() {}

let engine;
let engineReady;
let engineEpoch = 0;
let sourceId;
let source;
let sourceRequest;
let localFile;
let localFileId;
let sourceEpoch = 0;
let audioTrack;

export function localSource(file, id) {
	sourceEpoch++;
	localFile = file;
	localFileId = id;
	sourceId = id;
	source = undefined;
	sourceRequest = undefined;
}

function encoder() {
	if (!engineReady) {
		const epoch = engineEpoch;
		engineReady = initialiseEncoder(epoch).catch((error) => {
			if (epoch === engineEpoch) {
				engine?.terminate();
				engine = undefined;
				engineReady = undefined;
			}
			throw error;
		});
	}
	return engineReady;
}

async function initialiseEncoder(epoch) {
	const { FFmpeg } = await import("../vendor/ffmpeg/wrapper/index.js");
	if (epoch !== engineEpoch)
		throw new DOMException("Cancelled", "AbortError");
	const current = new FFmpeg();
	engine = current;
	await current.load({
		coreURL: new URL(
			"../vendor/ffmpeg/core/ffmpeg-core.js",
			import.meta.url,
		).href,
		wasmURL: new URL(
			"../vendor/ffmpeg/core/ffmpeg-core.wasm",
			import.meta.url,
		).href,
	});
	const font = await fetch(
		new URL("../vendor/DejaVuSans-Bold.ttf", import.meta.url),
	);
	if (!font.ok) throw new Error("The caption font could not load.");
	await current.writeFile(
		"DejaVuSans-Bold.ttf",
		new Uint8Array(await font.arrayBuffer()),
	);
	return current;
}

async function sourceBytes(video) {
	if (sourceId !== video.id) {
		sourceEpoch++;
		sourceId = video.id;
		source = undefined;
		sourceRequest = undefined;
	}
	if (source) return source;
	if (!sourceRequest) sourceRequest = retrieveSource(video.id, sourceEpoch);
	return sourceRequest;
}

async function retrieveSource(id, epoch) {
	try {
		const bytes =
			localFile && localFileId === id
				? new Uint8Array(await localFile.arrayBuffer())
				: await companion("source", { videoId: id });
		if (sourceEpoch === epoch) source = bytes;
		return bytes;
	} catch (error) {
		if (sourceEpoch === epoch) sourceRequest = undefined;
		throw error;
	}
}

async function companionAudioBytes(video) {
	if (audioTrack?.id !== video.id)
		audioTrack = { id: video.id, bytes: await companionAudio(video.id) };
	return audioTrack.bytes;
}

export async function sourceAudio(video, range) {
	return sourceAudioWithEngine(await encoder(), video, range);
}

export async function sourceAudioWithEngine(ffmpeg, video, range) {
	try {
		return await extractAudio(
			ffmpeg,
			(await sourceBytes(video)).slice(),
			range,
		);
	} catch (error) {
		const local = localFile && localFileId === video.id;
		if (local || !(error instanceof NoAudioTrackError)) throw error;
		return extractAudio(
			ffmpeg,
			(await companionAudioBytes(video)).slice(),
			range,
		);
	}
}

export async function previewSource(video) {
	return URL.createObjectURL(
		new Blob([await sourceBytes(video)], { type: "video/mp4" }),
	);
}

export async function probeSource(video) {
	return probeWithEngine(await encoder(), video);
}

export async function probeWithEngine(ffmpeg, video) {
	await ffmpeg.writeFile(
		"frame-probe-source.mp4",
		(await sourceBytes(video)).slice(),
	);
	try {
		await ffmpeg.ffprobe([
			"-v",
			"error",
			"-select_streams",
			"v:0",
			"-show_packets",
			"-show_streams",
			"-show_format",
			"-show_entries",
			"packet=pts,duration,pts_time,duration_time:stream=avg_frame_rate,time_base:format=start_time,duration",
			"-of",
			"json",
			"-o",
			"frame-probe.json",
			"frame-probe-source.mp4",
		]);
		// This core returns -1 after ffprobe writes its complete JSON; validate the output itself.
		const json = new TextDecoder().decode(
			await ffmpeg.readFile("frame-probe.json"),
		);
		return parseFrameProbe(JSON.parse(json));
	} finally {
		await ffmpeg.deleteFile("frame-probe-source.mp4");
		await ffmpeg.deleteFile("frame-probe.json").catch(() => {});
	}
}

export function renderMedia(request, video, subtitles, report) {
	const update = report ?? ignoreProgress;
	update(null, "Loading encoder");
	return encoder().then((ffmpeg) =>
		renderWithEngine(ffmpeg, request, video, subtitles, update),
	);
}

export async function renderWithEngine(ffmpeg, request, video, ass, report) {
	const notify = report ?? ignoreProgress;
	let stage = "Preparing export";
	const update = (percent, label) => {
		stage = label;
		notify(percent, label);
	};
	const progress = ({ time }) => {
		if (request.format !== 4 && Number.isFinite(time))
			notify(
				Math.min(
					99,
					Math.max(
						0,
						time /
							10000 /
							(outputFrameCount(
								request,
								request.framesPerSecond,
							) /
								request.framesPerSecond),
					),
				),
				stage,
			);
	};
	ffmpeg.on("progress", progress);
	try {
		notify(null, "Preparing source video");
		await ffmpeg.writeFile(
			"source.mp4",
			(await sourceBytes(video)).slice(),
		);
		await ffmpeg.writeFile("captions.ass", ass);
		return await fitMedia(ffmpeg, request, video, update);
	} finally {
		ffmpeg.off("progress", progress);
		ffmpeg.terminate();
		if (engine === ffmpeg) {
			engine = undefined;
			engineReady = undefined;
		}
	}
}

async function fitMedia(ffmpeg, request, video, report) {
	const output = outputFormat(request.format);
	let width = encoderWidth(request.width, request.format);
	let fps = request.framesPerSecond;
	let attempts = 0;
	while (width >= 64 && fps > 0) {
		attempts++;
		report(0, `Encoding attempt ${attempts}: ${width}px, ${fps}fps`);
		const encoded = await encode(
			ffmpeg,
			request,
			video,
			width,
			fps,
			report,
		);
		const data = encoded ?? (await ffmpeg.readFile(output.path));
		if (
			request.maxSizeMegabytes <= 0 ||
			data.byteLength <= request.maxSizeMegabytes * 1000000
		) {
			const result = {
				blob: new Blob([data], { type: output.type }),
				width,
				framesPerSecond: fps,
				attempts,
			};
			return result;
		}
		if (width <= 64 && fps <= 1)
			throw new Error(
				"This size target is too small. Increase it or shorten the clip.",
			);
		width = encoderWidth(
			Math.max(64, Math.floor(width * 0.8)),
			request.format,
		);
		fps = Math.min(fps, Math.max(1, Math.floor(fps * 0.8)));
	}
}

function encoderWidth(width, format) {
	return format === 1 ? Math.floor(width / 2) * 2 : width;
}

async function encode(ffmpeg, request, video, width, fps, report) {
	if (request.format === 1) return encodeMp4(ffmpeg, request, width, fps);
	if (request.format === 2 || request.format === 3)
		return encodeAnimation(ffmpeg, request, width, fps);
	if (request.format === 4)
		return encodeJxl(
			ffmpeg,
			request,
			width,
			Math.max(1, Math.round((width * video.height) / video.width)),
			fps,
			report,
		);
	const filter = `scale=${width}:-1:flags=lanczos,${frameRateFilter(request, fps)},setsar=1,ass=captions.ass:fontsdir=.,${effectFilter(request, fps)},split[a][b];[a]palettegen=stats_mode=diff:reserve_transparent=0[p];[b][p]paletteuse=dither=sierra2_4a:alpha_threshold=0`;
	const code = await ffmpeg.exec([
		"-ss",
		String(request.start),
		"-t",
		String(request.end - request.start),
		"-i",
		"source.mp4",
		"-filter_complex",
		filter,
		"-an",
		"-loop",
		String(request.loop === false ? -1 : 0),
		"-y",
		"meme.gif",
	]);
	if (code !== 0)
		throw new Error(
			"The browser could not encode this clip. Try a smaller width or shorter clip.",
		);
}

async function encodeAnimation(ffmpeg, request, width, fps) {
	const options =
		request.format === 2
			? [
					"-c:v",
					"libwebp_anim",
					"-quality",
					String(request.quality ?? 85),
					"-loop",
					String(request.loop === false ? 1 : 0),
				]
			: ["-f", "apng", "-plays", String(request.loop === false ? 1 : 0)];
	const filter = `scale=${width}:-1:flags=lanczos,${frameRateFilter(request, fps)},setsar=1,ass=captions.ass:fontsdir=.,${effectFilter(request, fps)}`;
	const status = await ffmpeg.exec([
		"-ss",
		String(request.start),
		"-t",
		String(request.end - request.start),
		"-i",
		"source.mp4",
		"-vf",
		filter,
		"-an",
		...options,
		"-y",
		outputFormat(request.format).path,
	]);
	if (status !== 0)
		throw new Error(
			"The browser could not encode this animation. Try a smaller width or shorter clip.",
		);
}

async function encodeMp4(ffmpeg, request, width, fps) {
	const filter = `scale=${Math.floor(width / 2) * 2}:-2:flags=lanczos,${frameRateFilter(request, fps)},setsar=1,ass=captions.ass:fontsdir=.,${effectFilter(request, fps)}`;
	const code = await ffmpeg.exec([
		"-ss",
		String(request.start),
		"-t",
		String(request.end - request.start),
		"-i",
		"source.mp4",
		"-vf",
		filter,
		"-c:v",
		"libx264",
		...mp4AudioOptions(request, fps),
		"-preset",
		"ultrafast",
		"-crf",
		String(Math.round(40 - (request.quality ?? 85) * 0.3)),
		"-pix_fmt",
		"yuv420p",
		"-movflags",
		"+faststart",
		"-y",
		"meme.mp4",
	]);
	if (code !== 0)
		throw new Error(
			"The browser could not encode this MP4. Try a smaller width or shorter clip.",
		);
}

export function cancelEncoding() {
	engineEpoch++;
	engineReady = undefined;
	cancelJxl();
	cancelCompanion();
	engine?.terminate();
	engine = undefined;
}

export function disposeEncoding() {
	sourceEpoch++;
	cancelEncoding();
	source = undefined;
	sourceRequest = undefined;
	sourceId = undefined;
	localFile = undefined;
	audioTrack = undefined;
}
