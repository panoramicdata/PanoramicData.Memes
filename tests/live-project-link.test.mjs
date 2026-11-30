import assert from "node:assert/strict";
import { test } from "node:test";
import { indexedDB } from "fake-indexeddb";
import {
	scheduleProjectLink,
	readLinkedSession,
	disposeProjectLinkSync,
} from "../PanoramicData.Memes/wwwroot/js/live-project-link.js";
import { readSharedProject } from "../PanoramicData.Memes/wwwroot/js/project-links.js";
import { saveSession } from "../PanoramicData.Memes/wwwroot/js/storage.js";
const pause = (ms) => new Promise((resolve) => setTimeout(resolve, ms));
async function waitForWrites(state, count) {
	for (
		let attempt = 0;
		attempt < 1000 && state.writes.length < count;
		attempt++
	)
		await pause(10);
	assert.equal(state.writes.length, count);
}
function surface() {
	const values = new Map();
	const writes = [];
	const calls = [];
	globalThis.indexedDB = indexedDB;
	globalThis.location = {
		href: "https://memes.panoramicdata.com/?example=1",
	};
	globalThis.history = {
		state: { preserved: true },
		replaceState(state, title, url) {
			writes.push(url);
			location.href = url;
		},
		pushState() {
			throw new Error("Must not add history entries");
		},
	};
	globalThis.sessionStorage = {
		getItem: (key) => values.get(key) ?? null,
		setItem: (key, value) => values.set(key, value),
	};
	globalThis.localStorage = {
		getItem: (key) => values.get(key) ?? null,
		setItem: (key, value) => values.set(key, value),
		removeItem: (key) => values.delete(key),
	};
	const navigation = { type: "navigate" };
	Object.defineProperty(globalThis, "performance", {
		configurable: true,
		value: { getEntriesByType: () => [navigation] },
	});
	const reference = {
		invokeMethodAsync: (...args) => {
			calls.push(args);
			return Promise.resolve();
		},
	};
	return { writes, calls, navigation, reference };
}
test("edits update the address bar with only the newest snapshot and preserve unrelated state", async () => {
	const state = surface();
	scheduleProjectLink('{"name":"Old"}', "live-one", state.reference);
	scheduleProjectLink(
		'{"name":"New","captions":[{"text":"Changed"}]}',
		"live-one",
		state.reference,
	);
	await waitForWrites(state, 1);
	assert.equal(state.writes.length, 1);
	assert.deepEqual(JSON.parse(await readSharedProject(location.href)), {
		name: "New",
		captions: [{ text: "Changed" }],
	});
	assert.equal(new URL(location.href).searchParams.get("example"), "1");
	assert.deepEqual(history.state, { preserved: true });
	disposeProjectLinkSync();
});
test("reload resumes the owning tab session even when another session is globally active", async () => {
	const state = surface();
	await saveSession("owned-live", "Mine", '{"name":"Mine"}');
	scheduleProjectLink('{"name":"Mine"}', "owned-live", state.reference);
	await waitForWrites(state, 1);
	await saveSession("another-live", "Another", '{"name":"Another"}');
	assert.equal(await readLinkedSession(), null);
	state.navigation.type = "reload";
	assert.equal((await readLinkedSession()).id, "owned-live");
	location.href = location.href.replace("example=1", "example=2");
	assert.equal(await readLinkedSession(), null);
	disposeProjectLinkSync();
});
test("disposed updates do not change the address and oversize projects clear stale links", async () => {
	const state = surface();
	scheduleProjectLink('{"name":"Canceled"}', "live-one", state.reference);
	disposeProjectLinkSync();
	await pause(250);
	assert.equal(state.writes.length, 0);
	scheduleProjectLink('{"name":"Valid"}', "live-one", state.reference);
	await waitForWrites(state, 1);
	scheduleProjectLink(
		JSON.stringify({ text: "x".repeat(2000000) }),
		"live-one",
		state.reference,
	);
	for (
		let attempt = 0;
		attempt < 1000 &&
		!state.calls.some((call) => call[0] === "ProjectLinkFailed");
		attempt++
	)
		await pause(10);
	assert.equal(await readSharedProject(location.href), null);
	assert.ok(state.calls.some((call) => call[0] === "ProjectLinkFailed"));
	disposeProjectLinkSync();
});

test("an older compression result cannot overwrite a more recent edit", async () => {
	const state = surface();
	const Compressor = Reflect.get(globalThis, "CompressionStream");
	globalThis.CompressionStream = class {
		constructor() {
			const delayed = new TransformStream({
				async transform(chunk, controller) {
					if (new TextDecoder().decode(chunk).includes("Old"))
						await pause(650);
					controller.enqueue(chunk);
				},
			});
			return {
				writable: delayed.writable,
				readable: delayed.readable.pipeThrough(new Compressor("gzip")),
			};
		}
	};
	try {
		scheduleProjectLink('{"name":"Old"}', "race", state.reference);
		await pause(230);
		scheduleProjectLink('{"name":"Latest"}', "race", state.reference);
		await pause(900);
		assert.equal(state.writes.length, 1);
		assert.deepEqual(JSON.parse(await readSharedProject(location.href)), {
			name: "Latest",
		});
	} finally {
		globalThis.CompressionStream = Compressor;
		disposeProjectLinkSync();
	}
});

test("reload retains ownership when a pending link update finishes after navigation starts", async () => {
	const state = surface();
	await saveSession("reload-race", "Mine", '{"name":"Latest"}');
	scheduleProjectLink('{"name":"Before"}', "reload-race", state.reference);
	await waitForWrites(state, 1);
	const requestedUrl = location.href;
	scheduleProjectLink('{"name":"Latest"}', "reload-race", state.reference);
	await waitForWrites(state, 2);
	assert.notEqual(location.href, requestedUrl);
	location.href = requestedUrl;
	state.navigation.type = "reload";
	assert.equal((await readLinkedSession()).id, "reload-race");
	state.navigation.type = "navigate";
	assert.equal(await readLinkedSession(), null);
	disposeProjectLinkSync();
});
