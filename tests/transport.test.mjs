import assert from "node:assert/strict";
import { readFile } from "node:fs/promises";
import { test } from "node:test";

test("the real editor transport plays once by default, optionally repeats, and permits source-only controls", async () => {
	let tick;
	let events;
	const calls = [];
	const output = {
		style: {},
		duration: 100,
		currentTime: 0,
		paused: true,
		pause() {
			this.paused = true;
		},
		play() {
			this.paused = false;
			return Promise.resolve();
		},
	};
	const source = {
		state: 5,
		time: 10,
		getPlayerState() {
			return this.state;
		},
		getCurrentTime() {
			return this.time;
		},
		cueVideoById(value) {
			this.time = value.startSeconds;
		},
		seekTo(time) {
			this.time = time;
		},
		pauseVideo() {
			this.state = 2;
		},
		playVideo() {
			this.state = 1;
		},
		destroy() {},
	};
	const elements = {
		app: {},
		"output-player": output,
		"local-player": { hidden: true },
		"youtube-player": { replaceChildren() {} },
	};
	globalThis.location = { origin: "https://memes.panoramicdata.com" };
	globalThis.window = {
		innerHeight: 1080,
		innerWidth: 1920,
		addEventListener() {},
		removeEventListener() {},
		YT: {
			Player: function (frame, options) {
				events = options.events;
				return source;
			},
		},
	};
	globalThis.document = {
		documentElement: { style: { setProperty() {} }, dataset: {} },
		getElementById: (id) => elements[id],
		querySelectorAll: () => [],
		createElement: () => ({ isConnected: true }),
		addEventListener() {},
		removeEventListener() {},
	};
	globalThis.ResizeObserver = class {
		observe() {}
		disconnect() {}
	};
	globalThis.MutationObserver = class {
		observe() {}
		disconnect() {}
	};
	globalThis.setInterval = (callback) => {
		tick = callback;
		return 1;
	};
	globalThis.clearInterval = () => {};
	const original = await readFile(
		new URL("../PanoramicData.Memes/wwwroot/js/editor.js", import.meta.url),
		"utf8",
	);
	const base = new URL("../PanoramicData.Memes/wwwroot/js/", import.meta.url);
	const fixture = new URL(
		"./fixtures/transport-encoder.mjs",
		import.meta.url,
	);
	const code = original
		.replaceAll('from "./', 'from "' + base.href)
		.replace(
			'from "' + new URL("encoder.js", base).href + '"',
			'from "' + fixture.href + '"',
		);
	const editor = await import(
		"data:text/javascript;base64," + Buffer.from(code).toString("base64")
	);
	const reference = {
		invokeMethodAsync: (...args) => {
			calls.push(args);
			return Promise.resolve();
		},
	};
	editor.initialise(reference);
	await editor.load({ id: "WboggjN_G-4" }, reference, 10, 12);
	events.onReady({ target: source });
	await new Promise((resolve) => setImmediate(resolve));
	editor.preview(10, 12);
	source.time = 12.2;
	tick();
	assert.equal(source.time, 11);
	assert.equal(source.state, 2);
	assert.equal(output.style.visibility, "visible");
	editor.preview(10, 12, true);
	source.time = 12.2;
	tick();
	assert.equal(source.time, 10);
	assert.equal(source.state, 1);
	assert.equal(await editor.toggleSourcePlayback(), false);
	assert.equal(await editor.toggleSourcePlayback(), true);
	editor.seek(13);
	tick();
	assert.equal(output.style.visibility, "hidden");
	assert.ok(calls.some((call) => call[0] === "PlaybackStateChanged"));
});
