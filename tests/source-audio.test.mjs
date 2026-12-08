import assert from "node:assert/strict";
import { readFile } from "node:fs/promises";
import { test } from "node:test";
import createCore from "@ffmpeg/core";
import { extractAudio } from "../PanoramicData.Memes/wwwroot/js/source-audio.js";

globalThis.self = {
	location: { href: "https://local.invalid/ffmpeg-core.js" },
};
const core = await createCore({
	wasmBinary: await readFile(
		"PanoramicData.Memes/wwwroot/vendor/ffmpeg/core/ffmpeg-core.wasm",
	),
});
const engine = {
	async writeFile(path, bytes) {
		core.FS.writeFile(path, bytes);
	},
	async readFile(path) {
		return core.FS.readFile(path);
	},
	async deleteFile(path) {
		core.FS.unlink(path);
	},
	async ffprobe(args) {
		core.reset();
		return core.ffprobe(...args);
	},
	async exec(args) {
		core.reset();
		return core.exec(...args);
	},
};
const sine = ["-f", "lavfi", "-i", "sine=frequency=440:sample_rate=44100"];
const picture = ["-f", "lavfi", "-i", "testsrc=size=160x90:rate=15"];
const sparseKeyframes = ["-c:v", "libx264", "-g", "250", "-pix_fmt", "yuv420p"];

function source(name, ...args) {
	core.reset();
	assert.equal(core.exec(...args, "-t", "3", "-y", name), 0);
	return core.FS.readFile(name);
}

async function inspect(result) {
	const name = "inspect." + result.extension;
	core.FS.writeFile(name, new Uint8Array(await result.blob.arrayBuffer()));
	core.reset();
	core.ffprobe(
		"-v",
		"error",
		"-show_entries",
		"stream=codec_type,codec_name:format=duration",
		"-of",
		"json",
		"-o",
		"inspect.json",
		name,
	);
	const info = JSON.parse(
		new TextDecoder().decode(core.FS.readFile("inspect.json")),
	);
	return { streams: info.streams, duration: Number(info.format.duration) };
}

const movie = source(
	"movie.mp4",
	...picture,
	...sine,
	...sparseKeyframes,
	"-c:a",
	"aac",
);

test("the full audio track is copied out of a video without re-encoding", async () => {
	const result = await extractAudio(engine, movie);
	assert.equal(result.extension, "m4a");
	assert.equal(result.blob.type, "audio/mp4");
	const { streams, duration } = await inspect(result);
	assert.deepEqual(streams, [{ codec_name: "aac", codec_type: "audio" }]);
	assert.ok(Math.abs(duration - 3) < 0.08, "duration " + duration);
});

test("a selected range yields only that range's audio", async () => {
	const result = await extractAudio(engine, movie, { start: 1, end: 2.5 });
	const { streams, duration } = await inspect(result);
	assert.deepEqual(streams, [{ codec_name: "aac", codec_type: "audio" }]);
	assert.ok(Math.abs(duration - 1.5) < 0.08, "duration " + duration);
});

function loudness(result, name) {
	core.reset();
	assert.equal(
		core.exec("-i", name, "-f", "s16le", "-ac", "1", "-y", "level.raw"),
		0,
	);
	const raw = core.FS.readFile("level.raw");
	const samples = new Int16Array(raw.buffer, raw.byteOffset, raw.length >> 1);
	return samples.reduce((total, value) => total + Math.abs(value), 0);
}

test("a range starts at its own In point, not at the preceding video keyframe", async () => {
	const quietThenTone = source(
		"late.mp4",
		...picture,
		"-f",
		"lavfi",
		"-i",
		"aevalsrc=if(lt(t\\,1.5)\\,0\\,sin(2*PI*440*t)):s=44100",
		...sparseKeyframes,
		"-c:a",
		"aac",
	);
	const quiet = await extractAudio(engine, quietThenTone, {
		start: 0.2,
		end: 1.3,
	});
	const tone = await extractAudio(engine, quietThenTone, {
		start: 1.7,
		end: 2.8,
	});
	await inspect(quiet);
	assert.equal(loudness(quiet, "inspect.m4a"), 0);
	await inspect(tone);
	const samples = 1.1 * 44100;
	assert.ok(loudness(tone, "inspect.m4a") / samples > 5000);
});

test("local videos supply their own audio through the shared source cache", async () => {
	globalThis.window = { addEventListener() {} };
	const { localSource, sourceAudioWithEngine } =
		await import("../PanoramicData.Memes/wwwroot/js/encoder.js");
	let reads = 0;
	localSource(
		{
			arrayBuffer: async () => {
				reads++;
				return movie.slice().buffer;
			},
		},
		"local-id",
	);
	const video = { id: "local-id" };
	const full = await sourceAudioWithEngine(engine, video);
	const part = await sourceAudioWithEngine(engine, video, {
		start: 0,
		end: 1,
	});
	assert.equal(reads, 1);
	assert.ok(part.blob.size < full.blob.size);
});

test("each source codec keeps its own format in a matching container", async () => {
	const cases = [
		["sound.webm", ["-c:a", "libopus"], "opus", "opus"],
		["sound.mp3", ["-c:a", "libmp3lame"], "mp3", "mp3"],
		["sound.mkv", ["-c:a", "pcm_s16le"], "pcm_s16le", "mka"],
	];
	for (const [name, codec, expected, extension] of cases) {
		const result = await extractAudio(
			engine,
			source(name, ...sine, ...codec),
		);
		assert.equal(result.extension, extension);
		const { streams, duration } = await inspect(result);
		assert.equal(streams.length, 1);
		assert.equal(streams[0].codec_name, expected);
		assert.ok(Math.abs(duration - 3) < 0.08, name + " " + duration);
	}
});

test("a silent video reports that it has no audio and leaves no working files", async () => {
	const silent = source("silent.mp4", ...picture, ...sparseKeyframes);
	await assert.rejects(
		() => extractAudio(engine, silent),
		/no audio track/,
	);
	const left = core.FS.readdir("/").filter((name) =>
		name.startsWith("audio-"),
	);
	assert.deepEqual(left, []);
});
