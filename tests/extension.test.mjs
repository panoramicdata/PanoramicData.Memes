import assert from "node:assert/strict";
import { test } from "node:test";
import { metadataFetch } from "../extension/transport.js";
import {
	allowedMediaUrl,
	downloadableFormats,
	downloadableInfo,
	publicVideoInfo,
	providerRequest,
	validateRequest,
	youtubeHeaderRule,
} from "../extension/protocol.js";

test("header rules affect only this extension's YouTube metadata requests", () => {
	const rule = youtubeHeaderRule("companion-extension-id");
	assert.deepEqual(rule.condition.initiatorDomains, [
		"companion-extension-id",
	]);
	assert.deepEqual(rule.condition.requestDomains, ["www.youtube.com"]);
	assert.equal(
		rule.condition.urlFilter,
		"|https://www.youtube.com/youtubei/v1/player",
	);
	assert.deepEqual(rule.condition.resourceTypes, ["xmlhttprequest"]);
	assert.equal(
		rule.action.requestHeaders[0].value,
		"https://www.youtube.com",
	);
});

test("metadata requests use fixed endpoints and reject unsupported paths", async () => {
	const original = globalThis.fetch;
	const urls = [];
	globalThis.fetch = async (url) => {
		urls.push(url);
		return new Response("{}");
	};
	try {
		await metadataFetch(
			"https://www.youtube.com/youtubei/v1/player?next=https://127.0.0.1",
		);
		assert.deepEqual(urls, [
			"https://www.youtube.com/youtubei/v1/player?prettyPrint=false",
		]);
		await assert.rejects(() =>
			metadataFetch("https://www.youtube.com/unsupported"),
		);
	} finally {
		globalThis.fetch = original;
	}
});

test("provider requests reject private hosts and omit credentials and redirects", () => {
	assert.throws(() => providerRequest("https://127.0.0.1/private"));
	assert.throws(() =>
		providerRequest("https://www.youtube.com.evil.example/"),
	);
	const request = providerRequest(
		"https://www.youtube.com/youtubei/v1/player",
	);
	assert.equal(request.credentials, "omit");
	assert.equal(request.redirect, "error");
});

test("companion accepts only the editor origin and fixed operations", () => {
	const request = { operation: "info", videoId: "WboggjN_G-4" };
	assert.doesNotThrow(() =>
		validateRequest(request, "https://memes.panoramicdata.com/"),
	);
	assert.throws(() => validateRequest(request, "https://evil.example/"));
	assert.throws(() => validateRequest(request, "http://localhost:5188/"));
	assert.throws(() =>
		validateRequest(
			{ ...request, operation: "fetch" },
			"https://memes.panoramicdata.com/",
		),
	);
	assert.throws(() =>
		validateRequest(
			{ ...request, videoId: "https://localhost/" },
			"https://memes.panoramicdata.com/",
		),
	);
});

test("media addresses are limited to HTTPS Google video hosts", () => {
	assert.equal(
		allowedMediaUrl("https://r1.googlevideo.com/videoplayback").hostname,
		"r1.googlevideo.com",
	);
	for (const url of [
		"http://r1.googlevideo.com/video",
		"https://googlevideo.com.evil.example/video",
		"https://127.0.0.1/video",
		"https://user@r1.googlevideo.com/video",
	])
		assert.throws(() => allowedMediaUrl(url));
});

test("formats without a direct URL do not prevent selecting a downloadable format", () => {
	const info = {
		streaming_data: {
			formats: [
				{
					has_video: true,
					width: 640,
					height: 360,
					url: "https://r1.googlevideo.com/video",
					mime_type: "video/mp4",
				},
			],
			adaptive_formats: [
				{
					has_video: true,
					width: 2560,
					height: 1440,
					mime_type: "video/mp4",
				},
			],
		},
	};
	assert.equal(downloadableFormats(info)[0].width, 640);
});

const withFormat = {
	streaming_data: {
		formats: [
			{
				has_video: true,
				has_audio: true,
				width: 480,
				url: "https://r1.googlevideo.com/video",
				mime_type: "video/mp4",
			},
		],
	},
};
const withoutFormat = { streaming_data: { adaptive_formats: [] } };

function scripted(...responses) {
	const calls = { info: 0, waits: [], attempts: [] };
	return {
		calls,
		getInfo: async (attempt) => {
			calls.attempts.push(attempt);
			return responses[calls.info++];
		},
		wait: async (milliseconds) => calls.waits.push(milliseconds),
	};
}

test("a response without a downloadable format is retried after a pause, numbering each attempt so it can use a new session", async () => {
	const youtube = scripted(withoutFormat, withoutFormat, withFormat);
	const info = await downloadableInfo(youtube.getInfo, youtube.wait);
	assert.equal(info, withFormat);
	assert.deepEqual(youtube.calls.attempts, [0, 1, 2]);
	assert.deepEqual(youtube.calls.waits, [5000, 10000]);
});

test("the first downloadable response is used without waiting", async () => {
	const youtube = scripted(withFormat);
	assert.equal(await downloadableInfo(youtube.getInfo, youtube.wait), withFormat);
	assert.deepEqual(youtube.calls.waits, []);
});

test("after three responses without a format the last one is returned for an honest error", async () => {
	const youtube = scripted(withoutFormat, withoutFormat, withoutFormat, withFormat);
	const info = await downloadableInfo(youtube.getInfo, youtube.wait);
	assert.equal(info, withoutFormat);
	assert.equal(youtube.calls.info, 3);
	assert.throws(
		() =>
			publicVideoInfo(
				{ ...info, basic_info: { title: "Fixture", duration: 10 } },
				"WboggjN_G-4",
			),
		/YouTube didn't offer a downloadable copy of this video this time\. Try again in a minute\./,
	);
});

test("both no-caption and automatic-caption videos produce editor metadata", () => {
	const format = {
		fps: 60000 / 1001,
		has_video: true,
		width: 480,
		height: 272,
		url: "https://r1.googlevideo.com/video",
		mime_type: "video/mp4",
	};
	const info = {
		basic_info: { title: "Fixture", duration: 101 },
		streaming_data: { formats: [format] },
	};
	assert.deepEqual(publicVideoInfo(info, "WboggjN_G-4").tracks, []);
	assert.equal(publicVideoInfo(info, "WboggjN_G-4").frameRate, 60000 / 1001);
	info.captions = {
		caption_tracks: [{ language_code: "en", name: "English", kind: "asr" }],
	};
	assert.deepEqual(publicVideoInfo(info, "3TNpOD6bov8").tracks, [
		{ language: "en", name: "English", automatic: true },
	]);
});

test("live and private videos fail before a source is exposed", () => {
	for (const basic_info of [
		{ duration: 0 },
		{ duration: 10, is_live: true },
		{ duration: 10, is_private: true },
	])
		assert.throws(() => publicVideoInfo({ basic_info }, "WboggjN_G-4"));
});
