import assert from "node:assert/strict";
import { test } from "node:test";

test("installation probe detects the real content script and reports its absence", async () => {
	const originalWindow = globalThis.window;
	const originalLocation = globalThis.location;
	try {
		globalThis.location = { origin: "https://memes.panoramicdata.com" };
		for (const installed of [false, true]) {
			const listeners = [];
			const page = {
				addEventListener: (_, listener) => listeners.push(listener),
				postMessage: (data) =>
					queueMicrotask(() => {
						for (const listener of listeners) {
							listener({
								data,
								origin: location.origin,
								source: page,
							});
						}
					}),
			};
			globalThis.window = page;
			if (installed) await import("../extension/content.js");
			const { checkCompanion } = await import(
				`../PanoramicData.Memes/wwwroot/js/companion.js?installed=${installed}`
			);
			assert.equal(await checkCompanion(), installed);
		}
	} finally {
		globalThis.window = originalWindow;
		globalThis.location = originalLocation;
	}
});
