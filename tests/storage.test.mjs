import assert from "node:assert/strict";
import { test } from "node:test";
import { indexedDB } from "fake-indexeddb";

globalThis.indexedDB = indexedDB;
const values = new Map();
globalThis.localStorage = {
	getItem: (key) => values.get(key) ?? null,
	setItem: (key, value) => values.set(key, value),
};
const { saveSession, getSession, getActiveSession, listSessions } =
	await import("../PanoramicData.Memes/wwwroot/js/storage.js");

test("autosaved sessions survive reopening and remain independently resumable", async () => {
	await saveSession("first", "First edit", '{"captions":[{"text":"First"}]}');
	await saveSession(
		"second",
		"Second edit",
		'{"captions":[{"text":"Second"}]}',
	);
	assert.equal((await getActiveSession()).id, "second");
	assert.equal(
		JSON.parse((await getSession("first")).json).captions[0].text,
		"First",
	);
	assert.equal((await listSessions()).length, 2);
	await saveSession(
		"first",
		"First edit",
		'{"captions":[{"text":"Updated"}]}',
	);
	assert.equal((await listSessions()).length, 2);
	assert.equal(
		JSON.parse((await getSession("second")).json).captions[0].text,
		"Second",
	);
	assert.equal((await getActiveSession()).id, "first");
	assert.equal(await getSession("missing"), null);
});

test("storage permission failures are surfaced instead of claiming autosave succeeded", async () => {
	const original = localStorage.setItem;
	localStorage.setItem = () => {
		throw new DOMException("Storage is blocked", "SecurityError");
	};
	try {
		await assert.rejects(
			saveSession("blocked", "Blocked storage", "{}"),
			/Storage is blocked/,
		);
	} finally {
		localStorage.setItem = original;
	}
});
