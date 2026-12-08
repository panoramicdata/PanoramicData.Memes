import assert from "node:assert/strict";
import { readFile } from "node:fs/promises";
import { test } from "node:test";
import createCore from "@ffmpeg/core";

globalThis.self = {
	location: { href: "https://local.invalid/ffmpeg-core.js" },
};
const core = await createCore({
	wasmBinary: await readFile(
		"PanoramicData.Memes/wwwroot/vendor/ffmpeg/core/ffmpeg-core.wasm",
	),
});
const engine = {
	writeFile: async (path, bytes) => core.FS.writeFile(path, bytes),
	readFile: async (path) => core.FS.readFile(path),
	deleteFile: async (path) => core.FS.unlink(path),
	ffprobe: async (args) => {
		core.reset();
		return core.ffprobe(...args);
	},
	exec: async (args) => {
		core.reset();
		return core.exec(...args);
	},
};

function encode(name, ...args) {
	core.reset();
	assert.equal(
		core.exec(
			"-f",
			"lavfi",
			"-i",
			"testsrc=size=160x90:rate=15",
			...args,
			"-t",
			"3",
			"-c:v",
			"libx264",
			"-pix_fmt",
			"yuv420p",
			"-y",
			name,
		),
		0,
	);
	return core.FS.readFile(name);
}
const muxed = encode(
	"muxed.mp4",
	"-f",
	"lavfi",
	"-i",
	"sine=frequency=440:sample_rate=44100",
	"-c:a",
	"aac",
);
const silent = encode("silent.mp4");

const media = { source: muxed, audio: muxed };
const requests = [];
const listeners = [];
globalThis.location = { origin: "https://memes.panoramicdata.com" };
globalThis.window = {
	addEventListener: (_, listener) => listeners.push(listener),
	postMessage(data) {
		if (data.operation === "cancel") return;
		requests.push(data.operation);
		const reply = (message) =>
			queueMicrotask(() => {
				for (const listener of listeners)
					listener({
						data: {
							protocol: "panoramic-memes-v1",
							direction: "response",
							id: data.id,
							...message,
						},
						origin: location.origin,
						source: window,
					});
			});
		if (data.operation === "hello") {
			reply({ result: { version: "0.3.0" } });
			return;
		}
		reply({ chunk: Buffer.from(media[data.operation]).toString("base64") });
		reply({ result: { complete: true } });
	},
};
const { sourceAudioWithEngine } = await import(
	"../PanoramicData.Memes/wwwroot/js/encoder.js"
);

test("YouTube audio comes from the downloaded source when it carries an audio track", async () => {
	requests.length = 0;
	const result = await sourceAudioWithEngine(engine, { id: "WboggjN_G-4" });
	assert.equal(result.extension, "m4a");
	assert.deepEqual(
		requests.filter((operation) => operation !== "hello"),
		["source"],
	);
});

test("a YouTube source without audio falls back to the companion's audio track", async () => {
	media.source = silent;
	requests.length = 0;
	const result = await sourceAudioWithEngine(engine, { id: "3TNpOD6bov8" });
	assert.equal(result.extension, "m4a");
	assert.deepEqual(
		requests.filter((operation) => operation !== "hello"),
		["source", "audio"],
	);
});
