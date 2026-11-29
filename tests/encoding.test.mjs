import assert from "node:assert/strict";
import { test } from "node:test";
globalThis.window = { addEventListener() {} };
const { localSource, renderWithEngine } = await import(
	"../PanoramicData.Memes/wwwroot/js/encoder.js"
);

function fakeEncoder() {
	let width = 480;
	return {
		attempts: 0,
		sources: [],
		on() {},
		off() {},
		terminate() {},
		async writeFile(path, data) {
			if (path === "source.mp4") {
				const transferred = structuredClone(data, {
					transfer: [data.buffer],
				});
				this.sources.push([...transferred]);
			}
		},
		async exec(args) {
			this.attempts++;
			const filter = args[args.indexOf("-filter_complex") + 1];
			width = Number(/scale=(\d+)/.exec(filter)[1]);
			return 0;
		},
		async readFile() {
			return new Uint8Array(Math.round(1000000 * (width / 480) ** 2));
		},
	};
}

test("rendering twice preserves cached video bytes across worker transfers", async () => {
	localSource(
		{ arrayBuffer: async () => new Uint8Array([1, 2, 3, 4]).buffer },
		"local-test",
	);
	const request = {
		start: 0,
		end: 5,
		width: 480,
		framesPerSecond: 15,
		maxSizeMegabytes: 0,
	};
	const first = fakeEncoder();
	const second = fakeEncoder();
	await renderWithEngine(first, request, { id: "local-test" }, "subtitles");
	await renderWithEngine(second, request, { id: "local-test" }, "subtitles");
	assert.deepEqual(first.sources, [[1, 2, 3, 4]]);
	assert.deepEqual(second.sources, [[1, 2, 3, 4]]);
});

test("a positive size target re-encodes and returns a result within the requested bytes", async () => {
	localSource(
		{ arrayBuffer: async () => new Uint8Array([1]).buffer },
		"local-size",
	);
	const engine = fakeEncoder();
	const progress = [];
	const result = await renderWithEngine(
		engine,
		{
			start: 0,
			end: 5,
			width: 480,
			framesPerSecond: 15,
			maxSizeMegabytes: 0.3,
		},
		{ id: "local-size" },
		"subtitles",
		(percent, stage) => progress.push({ percent, stage }),
	);
	assert.ok(result.blob.size <= 300000);
	assert.ok(result.width < 480);
	assert.ok(result.attempts > 1);
	assert.ok(progress.some(({ stage }) => stage.includes("attempt 2")));
});
