import assert from "node:assert/strict";
import { test } from "node:test";
import {
	createYouTubePlayer,
	youtubePosition,
} from "../PanoramicData.Memes/wwwroot/js/youtube.js";

function page() {
	const frames = [];
	globalThis.location = { origin: "https://memes.panoramicdata.com" };
	globalThis.document = {
		createElement: (tag) => ({ tag, isConnected: true, remove() {} }),
		head: { append: (script) => frames.push(script) },
	};
	globalThis.window = {};
	const host = {
		replaceChildren(frame) {
			this.frame = frame;
		},
	};
	return { host, frames };
}

test("restored YouTube embeds retain a visible iframe and cue a poster without a seek/pause race", async () => {
	const { host } = page();
	const calls = [];
	let events;
	const instance = { cueVideoById: (request) => calls.push(request) };
	window.YT = {
		Player: function (frame, options) {
			assert.equal(frame, host.frame);
			events = options.events;
			return instance;
		},
	};
	const failures = [];
	let ready = false;
	await createYouTubePlayer(host, { id: "3TNpOD6bov8" }, 86.5, {
		ready: () => (ready = true),
		state() {},
		error: (message) => failures.push(message),
	});
	assert.equal(new URL(host.frame.src).pathname, "/embed/3TNpOD6bov8");
	assert.equal(
		new URL(host.frame.src).searchParams.get("origin"),
		location.origin,
	);
	assertHiddenControls(host.frame.src);
	assert.equal(host.frame.referrerPolicy, "strict-origin-when-cross-origin");
	events.onReady({ target: instance });
	assert.deepEqual(calls, [{ videoId: "3TNpOD6bov8", startSeconds: 86.5 }]);
	assert.equal(ready, true);
	await assertInvalidVideoIds(host);
	assert.equal(
		youtubePosition(
			{ getPlayerState: () => 5, getCurrentTime: () => 0 },
			86.5,
		),
		86.5,
	);
	assert.equal(
		youtubePosition(
			{ getPlayerState: () => 2, getCurrentTime: () => 87 },
			86.5,
		),
		87,
	);
	events.onError({ data: 150 });
	assert.match(failures[0], /does not allow YouTube embedding/);
});

test("a blocked API reports a failure, retains the regular embed and permits a retry", async () => {
	const { host, frames } = page();
	const first = createYouTubePlayer(host, { id: "WboggjN_G-4" }, 0, {});
	frames[0].onerror();
	await assert.rejects(first, /YouTube player API could not load/);
	assert.match(host.frame.src, /youtube.com\/embed\/WboggjN_G-4/);
	const retry = createYouTubePlayer(host, { id: "WboggjN_G-4" }, 0, {});
	assert.equal(frames.length, 2);
	window.YT = {
		Player: function () {
			return { loaded: true };
		},
	};
	window.onYouTubeIframeAPIReady();
	assert.equal((await retry).loaded, true);
});

function assertHiddenControls(src) {
	for (const [key, value] of [
		["controls", "0"],
		["disablekb", "1"],
		["fs", "0"],
		["iv_load_policy", "3"],
	])
		assert.equal(new URL(src).searchParams.get(key), value);
}

async function assertInvalidVideoIds(host) {
	await assert.rejects(
		createYouTubePlayer(host, { id: "x".repeat(100000) }, 0, {}),
		/valid YouTube video/,
	);
	await assert.rejects(
		createYouTubePlayer(host, { id: "bad.videoid" }, 0, {}),
		/valid YouTube video/,
	);
}
