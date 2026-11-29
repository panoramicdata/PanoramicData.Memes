import assert from "node:assert/strict";
import { test } from "node:test";
import {
	parseFrameProbe,
	frameAt,
} from "../PanoramicData.Memes/wwwroot/js/frames.js";

test("inclusive frame marks use container timestamps and include the full variable-duration frame", () => {
	const timeline = parseFrameProbe({
		streams: [{ avg_frame_rate: "25/1", time_base: "1/1000" }],
		format: { start_time: "0" },
		packets: [
			{ pts: 0, duration: 40 },
			{ pts: 40, duration: 80 },
			{ pts: 120, duration: 40 },
		],
	});
	assert.deepEqual(frameAt(timeline.frames, 0.075), {
		start: 0.04,
		end: 0.12,
	});
	assert.equal(frameAt(timeline.frames, 0.12).start, 0.12);
	assert.equal(timeline.duration, 0.16);
	assert.equal(timeline.frameRate, 25);
	assert.equal(timeline.minimumFrameDuration, 0.04);
});

test("frame discovery sorts reordered packets and handles missing duration metadata", () => {
	const timeline = parseFrameProbe({
		streams: [{ avg_frame_rate: "30/1" }],
		packets: [
			{ pts_time: "0.066667" },
			{ pts_time: "0" },
			{ pts_time: "0.033333" },
		],
	});
	assert.equal(frameAt(timeline.frames, 0.01).start, 0);
	assert.equal(frameAt(timeline.frames, 1).start, 0.066667);
	assert.throws(() => frameAt([], 0));
	assert.throws(() => parseFrameProbe({ packets: [] }));
});
