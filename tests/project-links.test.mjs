import assert from "node:assert/strict";
import { test } from "node:test";
import {
	encodeProject,
	decodeProject,
	createProjectLink,
	readSharedProject,
} from "../PanoramicData.Memes/wwwroot/js/project-links.js";
const project = {
	sourceUrl: "https://www.youtube.com/watch?v=3TNpOD6bov8",
	captions: [
		{
			text: "One does not simply eat 🍦 at Ben and Jerry’s",
			xPercent: 42,
			customAnchor: 7,
		},
	],
	effects: { startBlackFrames: 2 },
};
test("Unicode projects round-trip compressed and uncompressed with complete settings", async () => {
	for (const compressed of [true, false]) {
		const payload = await encodeProject(
			JSON.stringify(project),
			compressed,
		);
		assert.deepEqual(JSON.parse(await decodeProject(payload)), project);
	}
});
test("query links open independently and unrelated query parameters survive", async () => {
	const link = await createProjectLink(
		JSON.stringify(project),
		"https://memes.panoramicdata.com/?example=1#old",
	);
	assert.equal(new URL(link).searchParams.get("example"), "1");
	assert.ok(new URL(link).searchParams.has("project"));
	assert.deepEqual(JSON.parse(await readSharedProject(link)), project);
	assert.equal(
		await readSharedProject("https://memes.panoramicdata.com/"),
		null,
	);
});
test("large projects use fragment payloads that do not reach GitHub Pages", async () => {
	const value = {
		text: Array.from({ length: 1500 }, () => crypto.randomUUID()).join(""),
	};
	const link = await createProjectLink(
		JSON.stringify(value),
		"https://memes.panoramicdata.com/",
	);
	assert.ok(link.includes("#project="));
	assert.deepEqual(JSON.parse(await readSharedProject(link)), value);
});
test("malformed, unsupported and excessively expanded links are rejected", async () => {
	for (const payload of [
		"old1.e30",
		"json1.<>",
		"gz1.e30",
		"x".repeat(1000001),
	])
		await assert.rejects(() => decodeProject(payload));
	await assert.rejects(
		() => encodeProject(JSON.stringify({ text: "x".repeat(2000000) })),
		/too large/,
	);
	const bytes = new TextEncoder().encode(
		JSON.stringify({ text: "x".repeat(2100000) }),
	);
	const compressed = new Uint8Array(
		await new Response(
			new Blob([bytes])
				.stream()
				.pipeThrough(new CompressionStream("gzip")),
		).arrayBuffer(),
	);
	await assert.rejects(
		() =>
			decodeProject(
				"gz1." + Buffer.from(compressed).toString("base64url"),
			),
		/too large/,
	);
});
