function rate(value, fallback = 30) {
	const [numerator, denominator] = String(value ?? "0/0")
		.split("/")
		.map(Number);
	const result = numerator / denominator;
	return Number.isFinite(result) && result > 0 ? result : fallback;
}

export function parseFrameProbe(probe) {
	const frameRate = rate(probe.streams?.[0]?.avg_frame_rate);
	const timeBase = rate(probe.streams?.[0]?.time_base, 0);
	const origin = Number(probe.format?.start_time) || 0;
	const packets = new Map();
	for (const packet of probe.packets ?? []) {
		const start =
			packetTime(packet.pts, packet.pts_time, timeBase) - origin;
		if (Number.isFinite(start) && start >= -0.000001)
			packets.set(
				Math.max(0, start),
				packetTime(packet.duration, packet.duration_time, timeBase),
			);
	}
	const starts = [...packets.keys()].sort((first, second) => first - second);
	if (!starts.length)
		throw new Error(
			"Source frame information is unavailable. You can still use the range fields.",
		);
	const frames = starts.map((start, index) => ({
		start,
		end:
			starts[index + 1] ??
			start + positiveDuration(packets.get(start), frameRate),
	}));
	const minimumFrameDuration = frames.reduce(
		(minimum, frame) => Math.min(minimum, frame.end - frame.start),
		Infinity,
	);
	return {
		frames,
		frameRate,
		duration: frames.at(-1).end,
		minimumFrameDuration,
	};
}

function packetTime(ticks, seconds, timeBase) {
	return timeBase > 0 && Number.isFinite(Number(ticks))
		? Number(ticks) * timeBase
		: Number(seconds);
}

function positiveDuration(duration, frameRate) {
	return Number.isFinite(duration) && duration > 0 ? duration : 1 / frameRate;
}

export function frameAt(frames, seconds) {
	if (!frames?.length || !Number.isFinite(seconds))
		throw new Error("Source frame information is still loading.");
	let low = 0;
	let high = frames.length - 1;
	while (low < high) {
		const middle = Math.ceil((low + high) / 2);
		if (frames[middle].start <= seconds + 0.0000001) low = middle;
		else high = middle - 1;
	}
	return frames[low];
}

export function frameSeekTime(frames, seconds) {
	if (!frames?.length) return seconds;
	const frame = frameAt(frames, seconds);
	if (Math.abs(seconds - frame.start) > 1 / 1000000) return seconds;
	// Native media seeks can truncate a fractional microsecond into the previous frame.
	if (Math.floor(frame.start * 1000000) / 1000000 >= frame.start)
		return seconds;
	return frame.start + Math.min(1 / 1000000, (frame.end - frame.start) / 4);
}
