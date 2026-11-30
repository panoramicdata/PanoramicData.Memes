import assert from "node:assert/strict";
import { test } from "node:test";
import {
	finalClipFrame,
	completionPosition,
	previewPosition,
	syncPreview,
} from "../PanoramicData.Memes/wwwroot/js/preview.js";

test("output is visible only inside the half-open clip interval", () => {
	assert.equal(previewPosition(9.9, 10, 20).visible, false);
	assert.deepEqual(previewPosition(10, 10, 20), {
		visible: true,
		relativeTime: 0,
	});
	assert.equal(previewPosition(19.99, 10, 20).visible, true);
	assert.equal(previewPosition(20, 10, 20).visible, false);
	assert.equal(previewPosition(Number.NaN, 10, 20).visible, false);
});

test("source scrubbing seeks the output and hides and pauses it outside the clip", () => {
	const video = {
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
	syncPreview(video, 12, 10, 20, false);
	assert.equal(video.currentTime, 12);
	assert.equal(video.style.visibility, "visible");
	syncPreview(video, 13, 10, 20, true);
	assert.equal(video.paused, false);
	assert.equal(video.muted, true);
	assert.equal(video.defaultMuted, true);
	syncPreview(video, 21, 10, 20, true);
	assert.equal(video.style.visibility, "hidden");
	assert.equal(video.paused, true);
	syncPreview(video, 15, 10, 20, false);
	assert.equal(video.currentTime, 15);
	assert.equal(video.style.visibility, "visible");
	syncPreview(video, 9, 10, 20, false);
	assert.equal(video.style.visibility, "hidden");
	video.currentTime = 12;
	syncPreview(video, 12.033333, 10, 20, false);
	assert.equal(video.currentTime, 12.033333);
});

test("clip playback finishes on its last inclusive frame and waits for an asynchronous source seek", () => {
	const frames = [
		{ start: 10, end: 10.04 },
		{ start: 10.04, end: 10.12 },
		{ start: 10.12, end: 10.3 },
		{ start: 10.3, end: 10.4 },
	];
	const target = finalClipFrame(frames, 10, 10.3);
	assert.equal(target, 10.12);
	assert.equal(previewPosition(target, 10, 10.3).visible, true);
	const pending = { target, until: 2000 };
	assert.deepEqual(completionPosition(pending, 10.36, 1000), {
		time: target,
		pending,
	});
	assert.deepEqual(completionPosition(pending, target, 1100), {
		time: target,
	});
	assert.deepEqual(completionPosition(undefined, 11, 1200), { time: 11 });
	assert.equal(previewPosition(11, 10, 10.3).visible, false);
	assert.deepEqual(completionPosition(pending, 11, 2000), { time: 11 });
});
