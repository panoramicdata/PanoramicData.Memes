import assert from "node:assert/strict";
import { test } from "node:test";
import { indexedDB } from "fake-indexeddb";

globalThis.indexedDB = indexedDB;
const values = new Map();
globalThis.localStorage = {
	getItem: (key) => values.get(key) ?? null,
	setItem: (key, value) => values.set(key, value),
	removeItem: (key) => values.delete(key),
};
const {
	saveSession,
	getSession,
	getActiveSession,
	listSessions,
	deleteSession,
	saveExport,
	listExports,
	getExport,
} = await import("../PanoramicData.Memes/wwwroot/js/storage.js");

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

test("deletion removes only its session and clears the active pointer when necessary", async () => {
	await saveSession("keep", "Keep", "{}");
	await saveSession("remove", "Remove", "{}");
	await deleteSession("keep");
	assert.equal(await getSession("keep"), null);
	assert.equal((await getActiveSession()).id, "remove");
	await deleteSession("remove");
	assert.equal(await getSession("remove"), null);
	assert.equal(await getActiveSession(), null);
	assert.ok(
		!(await listSessions()).some((session) => session.id === "remove"),
	);
});

test("export versions preserve files and settings across reloads and regeneration creates a new version", async () => {
	const context = {
		sessionId: "version-session",
		projectJson:
			'{"start":70,"end":80,"captions":[{"text":"Saved words"}]}',
		appVersion: "1.2.3",
	};
	const file = { format: 0, size: 4, width: 480, framesPerSecond: 15 };
	const blob = new Blob([new Uint8Array([71, 73, 70, 56])], {
		type: "image/gif",
	});
	const first = await saveExport(context, file, blob);
	const second = await saveExport(context, file, blob);
	assert.notEqual(first.id, second.id);
	assert.ok(Number.isFinite(Date.parse(first.createdAt)));
	const reopened =
		await import("../PanoramicData.Memes/wwwroot/js/storage.js?versions-reload");
	const stored = await reopened.getExport(first.id);
	assert.deepEqual(
		[...new Uint8Array(await stored.blob.arrayBuffer())],
		[71, 73, 70, 56],
	);
	assert.equal(stored.projectJson, context.projectJson);
	assert.deepEqual(stored.file, file);
	assert.equal((await listExports(context.sessionId)).length, 2);
	const other = await saveExport(
		{ ...context, sessionId: "other-session" },
		file,
		blob,
	);
	await saveSession(context.sessionId, "Owned versions", context.projectJson);
	await deleteSession(context.sessionId);
	assert.equal(await getExport(first.id), null);
	assert.equal(await getExport(second.id), null);
	assert.ok(await getExport(other.id));
});
