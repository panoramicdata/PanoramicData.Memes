import assert from "node:assert/strict";
import { test } from "node:test";
import {
	effectFilter,
	outputFrameCount,
	audioEffectFilter,
} from "../PanoramicData.Memes/wwwroot/js/clip-effects.js";
import {
	setPadding,
	paddingState,
	pausePadding,
	resumePadding,
	clearPadding,
} from "../PanoramicData.Memes/wwwroot/js/padding-preview.js";
test("black frames are additional and fade frames stay within the chosen clip", () => {
	const request = {
		start: 74,
		end: 75,
		effects: {
			startBlackFrames: 2,
			fadeInFrames: 2,
			fadeOutFrames: 2,
			endBlackFrames: 2,
		},
	};
	assert.equal(outputFrameCount(request, 5), 9);
	assert.match(
		effectFilter(request, 5),
		/trim=end_frame=5,fade=t=in:start_frame=0:nb_frames=2,fade=t=out:start_frame=2:nb_frames=2,tpad/,
	);
	assert.match(
		audioEffectFilter(request, 5),
		/adelay=400:all=1,apad=pad_dur=0.4/,
	);
	assert.equal(outputFrameCount({ start: 0, end: 1 }, 5), 5);
	assert.throws(
		() => effectFilter({ ...request, effects: { fadeInFrames: -1 } }, 5),
		/Invalid/,
	);
});
test("padding playback pauses, resumes and reaches its boundary without moving source In or Out", () => {
	setPadding(-0.4, true, 0, 100);
	assert.equal(paddingState(300).position, -0.2);
	pausePadding(300);
	assert.equal(paddingState(1000).position, -0.2);
	resumePadding(1000);
	assert.equal(paddingState(1200).done, true);
	clearPadding();
	assert.equal(paddingState(1300), null);
});

test("JPEG XL batches keep synthetic pixels opaque and fade only source frames", async () => {
	const { paddedRgba } =
		await import("../PanoramicData.Memes/wwwroot/js/jxl-padding.js");
	const request = {
		start: 0,
		end: 1,
		effects: {
			startBlackFrames: 2,
			fadeInFrames: 2,
			fadeOutFrames: 2,
			endBlackFrames: 2,
		},
	};
	const frames = [];
	const calls = [];
	for (let first = 0; first < 9; first += 2) {
		const bytes = await paddedRgba(
			request,
			{
				width: 1,
				height: 1,
				fps: 5,
				first,
				count: Math.min(2, 9 - first),
			},
			async (start, count) => {
				calls.push([start, count]);
				return new Uint8Array(count * 4).fill(255);
			},
		);
		for (let pixel = 0; pixel < bytes.length; pixel += 4) {
			frames.push(bytes[pixel]);
			assert.equal(bytes[pixel + 3], 255);
		}
	}
	assert.deepEqual(frames, [0, 0, 0, 128, 255, 128, 0, 0, 0]);
	assert.deepEqual(calls, [
		[0, 2],
		[2, 2],
		[4, 1],
	]);
});
