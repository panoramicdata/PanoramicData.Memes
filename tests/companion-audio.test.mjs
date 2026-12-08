import assert from "node:assert/strict";
import { test } from "node:test";

function page(version, respond) {
	const listeners = [];
	const reply = (id, message) =>
		queueMicrotask(() => {
			for (const listener of listeners)
				listener({
					data: {
						protocol: "panoramic-memes-v1",
						direction: "response",
						id,
						...message,
					},
					origin: location.origin,
					source: window,
				});
		});
	return {
		addEventListener: (_, listener) => listeners.push(listener),
		postMessage: (data) => {
			if (data.operation === "hello")
				reply(data.id, { result: { version } });
			else respond(data, reply);
		},
	};
}

async function companionFor(version, respond) {
	globalThis.location = { origin: "https://memes.panoramicdata.com" };
	globalThis.window = page(version, respond);
	return import(
		`../PanoramicData.Memes/wwwroot/js/companion.js?audio=${version}`
	);
}

test("YouTube audio arrives as bytes assembled from the companion's chunks", async () => {
	const requests = [];
	const { companionAudio } = await companionFor("0.3.0", (data, reply) => {
		requests.push(data);
		reply(data.id, { chunk: btoa("AB") });
		reply(data.id, { chunk: btoa("C") });
		reply(data.id, { result: { complete: true } });
	});
	const bytes = await companionAudio("WboggjN_G-4");
	assert.deepEqual([...bytes], [65, 66, 67]);
	assert.equal(requests[0].operation, "audio");
	assert.equal(requests[0].videoId, "WboggjN_G-4");
});

test("an older companion is asked to update instead of being sent an unknown operation", async () => {
	const requests = [];
	const { companionAudio } = await companionFor("0.2.0", (data) =>
		requests.push(data),
	);
	await assert.rejects(
		() => companionAudio("WboggjN_G-4"),
		/Update the Panoramic Memes extension/,
	);
	assert.deepEqual(requests, []);
});
