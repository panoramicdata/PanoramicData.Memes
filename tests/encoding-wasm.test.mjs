import assert from "node:assert/strict";
import { readFile } from "node:fs/promises";
import { test } from "node:test";
import createCore from "@ffmpeg/core";
import { BrowserWorker } from "./fixtures/worker-adapter.mjs";

globalThis.window = { addEventListener() {} };
globalThis.self = {
	location: { href: "https://local.invalid/ffmpeg-core.js" },
};
globalThis.Worker = BrowserWorker;
const { localSource, renderWithEngine, probeWithEngine } =
	await import("../PanoramicData.Memes/wwwroot/js/encoder.js");
const subtitles =
	"[Script Info]\nScriptType: v4.00+\nPlayResX: 480\nPlayResY: 270\n[V4+ Styles]\nFormat: Name, Fontname, Fontsize, PrimaryColour, SecondaryColour, OutlineColour, BackColour, Bold, Italic, Underline, StrikeOut, ScaleX, ScaleY, Spacing, Angle, BorderStyle, Outline, Shadow, Alignment, MarginL, MarginR, MarginV, Encoding\nStyle: Default,DejaVu Sans,48,&H00FFFFFF,&H00FFFFFF,&H00000000,&H80000000,-1,0,0,0,100,100,0,0,1,3,2,2,16,16,16,1\n[Events]\nFormat: Layer, Start, End, Style, Name, MarginL, MarginR, MarginV, Effect, Text\nDialogue: 0,0:00:00.00,0:00:03.00,Default,,0,0,0,,SIZE TARGET TEST\n";

function adapter(core) {
	return {
		on: (_, listener) => core.setProgress(listener),
		off: () => core.setProgress(() => {}),
		terminate() {},
		async writeFile(path, bytes) {
			const data =
				typeof bytes === "string"
					? bytes
					: structuredClone(bytes, { transfer: [bytes.buffer] });
			core.FS.writeFile(path, data);
		},
		async readFile(path) {
			return core.FS.readFile(path);
		},
		async ffprobe(args) {
			core.reset();
			return core.ffprobe(...args);
		},
		async deleteFile(path) {
			core.FS.unlink(path);
		},
		async exec(args) {
			core.reset();
			return core.exec(...args);
		},
	};
}

test("real WebAssembly GIF encoding respects two size targets across repeated worker transfers", async () => {
	const core = await createCore({
		wasmBinary: await readFile(
			"PanoramicData.Memes/wwwroot/vendor/ffmpeg/core/ffmpeg-core.wasm",
		),
	});
	const source = await createSource(core);
	let reads = 0;
	localSource(
		{
			arrayBuffer: async () => {
				reads++;
				return source.slice().buffer;
			},
		},
		"sizing-source",
	);
	await verifySizeTargets(core);
	assert.equal(reads, 1);
	const timeline = await probeWithEngine(adapter(core), {
		id: "sizing-source",
	});
	assert.equal(timeline.frames.length, 45);
	assert.equal(timeline.duration, 3);
	assert.equal(timeline.frameRate, 15);
	await verifyAdditionalFormats(core);
	await verifySingleFrame(core);
	await verifyLoopMetadata(core);
	await verifyEffectFrames(core);
});

async function verifyAdditionalFormats(core) {
	for (const format of [2, 3, 4]) {
		const request = {
			start: 0,
			end: 3,
			width: 160,
			framesPerSecond: 5,
			maxSizeMegabytes: 0,
			format,
			quality: 100,
		};
		const result = await renderWithEngine(
			adapter(core),
			request,
			{ id: "sizing-source", width: 480, height: 270 },
			subtitles,
		);
		const bytes = new Uint8Array(await result.blob.arrayBuffer());
		if (format === 2)
			assert.ok(Buffer.from(bytes).includes(Buffer.from("ANIM")));
		if (format === 3)
			assert.ok(Buffer.from(bytes).includes(Buffer.from("acTL")));
		if (format === 4) await verifyJxl(bytes);
	}
}

async function verifyJxl(
	bytes,
	expected = {
		frames: 15,
		width: 160,
		height: 90,
		duration: 3,
		loopCount: 0,
	},
) {
	const { default: createDecoder } =
		await import("../temp/jxl-codec/inspect.js");
	const lines = [];
	const decoder = await createDecoder({
		wasmBinary: await readFile("temp/jxl-codec/inspect.wasm"),
		noInitialRun: true,
		noExitRuntime: true,
		print: (line) => lines.push(line),
	});
	decoder.FS.writeFile("clip.jxl", bytes);
	assert.equal(decoder.callMain(["clip.jxl"]) ?? 0, 0);
	const info = JSON.parse(lines.find((line) => line.startsWith("{")));
	assert.equal(info.frames, expected.frames);
	assert.equal(info.width, expected.width);
	assert.equal(info.height, expected.height);
	assert.equal(info.durationTicks / info.ticksPerSecond, expected.duration);
	assert.equal(info.loopCount, expected.loopCount);
}

async function createSource(core) {
	core.FS.writeFile(
		"DejaVuSans-Bold.ttf",
		await readFile(
			"PanoramicData.Memes/wwwroot/vendor/DejaVuSans-Bold.ttf",
		),
	);
	assert.equal(
		core.exec(
			"-f",
			"lavfi",
			"-i",
			"testsrc=size=480x270:rate=15",
			"-t",
			"3",
			"-c:v",
			"libx264",
			"-preset",
			"ultrafast",
			"-pix_fmt",
			"yuv420p",
			"-y",
			"input.mp4",
		),
		0,
	);
	return core.FS.readFile("input.mp4");
}

async function verifySizeTargets(core) {
	for (const maxSizeMegabytes of [0.03, 0.015]) {
		const progress = [];
		const request = {
			start: 0,
			end: 3,
			width: 480,
			framesPerSecond: 15,
			maxSizeMegabytes,
		};
		const result = await renderWithEngine(
			adapter(core),
			request,
			{ id: "sizing-source", width: 480, height: 270 },
			subtitles,
			(percent) => progress.push(percent),
		);
		assert.ok(result.blob.size <= maxSizeMegabytes * 1000000);
		assert.ok(result.attempts > 1);
		assert.ok(progress.some((percent) => percent > 0));
		const bytes = new Uint8Array(await result.blob.arrayBuffer());
		assert.equal(bytes[6] + bytes[7] * 256, result.width);
	}
}

async function verifySingleFrame(core) {
	const single = await renderWithEngine(
		adapter(core),
		{
			start: 2.933333333333333,
			end: 3,
			width: 160,
			framesPerSecond: 5,
			maxSizeMegabytes: 0,
			format: 0,
		},
		{ id: "sizing-source", width: 480, height: 270 },
		subtitles,
	);
	assert.ok(
		single.blob.size > 100,
		"The inclusive last frame must produce a nonempty GIF",
	);
}

async function verifyLoopMetadata(core) {
	for (const format of [0, 2, 3, 4]) {
		for (const loop of [true, false]) {
			const result = await renderWithEngine(
				adapter(core),
				{
					start: 0,
					end: 1,
					width: 64,
					framesPerSecond: 3,
					maxSizeMegabytes: 0,
					quality: 85,
					format,
					loop,
				},
				{ id: "sizing-source", width: 480, height: 270 },
				subtitles,
			);
			const bytes = new Uint8Array(await result.blob.arrayBuffer());
			await assertRepeatMetadata(bytes, format, loop);
		}
	}
}

async function assertRepeatMetadata(bytes, format, loop) {
	const buffer = Buffer.from(bytes);
	const view = new DataView(bytes.buffer, bytes.byteOffset, bytes.byteLength);
	if (format === 0)
		assert.equal(buffer.includes(Buffer.from("NETSCAPE2.0")), loop);
	if (format === 2)
		assert.equal(
			view.getUint16(buffer.indexOf("ANIM") + 12, true),
			loop ? 0 : 1,
		);
	if (format === 3)
		assert.equal(
			view.getUint32(buffer.indexOf("acTL") + 8, false),
			loop ? 0 : 1,
		);
	if (format === 4)
		await verifyJxl(bytes, {
			frames: 3,
			width: 64,
			height: 36,
			duration: 1,
			loopCount: loop ? 0 : 1,
		});
}

async function verifyEffectFrames(core) {
	createWhiteSource(core);
	const request = {
		start: 0,
		end: 1,
		width: 160,
		framesPerSecond: 5,
		maxSizeMegabytes: 0,
		quality: 100,
		effects: {
			startBlackFrames: 2,
			fadeInFrames: 2,
			fadeOutFrames: 2,
			endBlackFrames: 2,
		},
	};
	for (const format of [0, 1, 3, 4])
		await verifyEffectFormat(core, request, format);
}

async function verifyEffectFormat(core, request, format) {
	const result = await renderWithEngine(
		adapter(core),
		{ ...request, format },
		{ id: "effect-source", width: 160, height: 90 },
		subtitles.replace("SIZE TARGET TEST", ""),
	);
	const bytes = new Uint8Array(await result.blob.arrayBuffer());
	if (format === 4) {
		await verifyJxl(bytes, {
			frames: 9,
			width: 160,
			height: 90,
			duration: 1.8,
			loopCount: 0,
		});
		return;
	}
	verifyEffectPixels(core, bytes, format);
}

function verifyEffectPixels(core, bytes, format) {
	const pixels = decodeEffectPixels(core, bytes);
	const frameSize = 160 * 90 * 3;
	assert.equal(
		pixels.length / frameSize,
		9,
		"padding retained for format " + format,
	);
	for (const frame of [0, 1, 2, 6, 7, 8])
		assert.ok(
			pixels[frame * frameSize + 100] < 10,
			"black frame " +
				frame +
				" format " +
				format +
				" samples=" +
				Array.from(
					{ length: 9 },
					(_, index) => pixels[index * frameSize + 100],
				).join(","),
		);
	assert.ok(pixels[4 * frameSize + 100] > 240, "middle frame stays white");
	assert.ok(
		pixels[3 * frameSize + 100] > 80 && pixels[3 * frameSize + 100] < 180,
		"fade-in frame is intermediate",
	);
	assert.ok(
		pixels[5 * frameSize + 100] > 80 && pixels[5 * frameSize + 100] < 180,
		"fade-out frame is intermediate",
	);
}

function createWhiteSource(core) {
	core.reset();
	assert.equal(
		core.exec(
			"-f",
			"lavfi",
			"-i",
			"color=white:size=160x90:rate=5",
			"-t",
			"1",
			"-c:v",
			"libx264",
			"-pix_fmt",
			"yuv420p",
			"-y",
			"white.mp4",
		),
		0,
	);
	const source = core.FS.readFile("white.mp4");
	localSource(
		{ arrayBuffer: async () => source.slice().buffer },
		"effect-source",
	);
}

function decodeEffectPixels(core, bytes) {
	core.FS.writeFile("effect-output", bytes);
	core.reset();
	assert.equal(
		core.exec(
			"-i",
			"effect-output",
			"-an",
			"-vsync",
			"0",
			"-f",
			"rawvideo",
			"-pix_fmt",
			"rgb24",
			"-y",
			"effect.rgb",
		),
		0,
	);
	return core.FS.readFile("effect.rgb");
}
