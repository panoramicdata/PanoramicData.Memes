import assert from "node:assert/strict";
import { test } from "node:test";
import { IDBFactory } from "fake-indexeddb";
function legacyDatabase() {
	return new Promise((resolve, reject) => {
		const request = indexedDB.open("panoramic-memes", 1);
		request.onupgradeneeded = () =>
			request.result.createObjectStore("sessions", { keyPath: "id" });
		request.onsuccess = () => resolve(request.result);
		request.onerror = () => reject(request.error);
	});
}
test("the export-storage upgrade retains existing version-one sessions", async () => {
	globalThis.indexedDB = new IDBFactory();
	const legacy = await legacyDatabase();
	await new Promise((resolve, reject) => {
		const tx = legacy.transaction("sessions", "readwrite");
		tx.objectStore("sessions").put({
			id: "legacy",
			name: "Existing work",
			json: "{}",
		});
		tx.oncomplete = resolve;
		tx.onerror = () => reject(tx.error);
	});
	legacy.close();
	const storage =
		await import("../PanoramicData.Memes/wwwroot/js/storage.js?upgrade");
	assert.equal((await storage.getSession("legacy")).name, "Existing work");
	const version = await storage.saveExport(
		{ sessionId: "legacy", projectJson: "{}", appVersion: "new-code" },
		{ format: 0, size: 3, width: 64, framesPerSecond: 3 },
		new Blob(["GIF"]),
	);
	assert.equal(
		await (await storage.getExport(version.id)).blob.text(),
		"GIF",
	);
});
test("an old open tab reports a blocked upgrade and can be retried after that tab closes", async () => {
	globalThis.indexedDB = new IDBFactory();
	const legacy = await legacyDatabase();
	const storage =
		await import("../PanoramicData.Memes/wwwroot/js/storage.js?blocked-upgrade");
	await assert.rejects(
		storage.getSession("missing"),
		/Close other Panoramic Memes tabs/,
	);
	legacy.close();
	assert.equal(await storage.getSession("missing"), null);
});
