import { frameSeekTime } from "./frames.js";
export function previewPosition(seconds, start, end) {
	const position = {
		visible: Number.isFinite(seconds) && seconds >= start && seconds < end,
		relativeTime: seconds - start,
	};
	return position;
}

export function syncPreview(video, seconds, start, end, playing, frames) {
	video.muted = true;
	video.defaultMuted = true;
	const state = previewPosition(seconds, start, end);
	video.style.visibility = state.visible ? "visible" : "hidden";
	if (!state.visible) {
		video.pause();
		return state;
	}
	if (!playing) video.pause();
	if (Number.isFinite(video.duration))
		alignOutput(video, seconds, playing, frames);
	return state;
}

function alignOutput(video, seconds, playing, frames) {
	const target = playing ? seconds : frameSeekTime(frames, seconds);
	const tolerance = playing ? 0.12 : 1 / 1000000;
	if (Math.abs(video.currentTime - target) > tolerance)
		video.currentTime = target;
	if (playing && video.paused) video.play().catch(() => video.pause());
}

export function finalClipFrame(frames, start, end) {
	if (!frames?.length) return Math.max(start, end - 1 / 30);
	let low = 0;
	let high = frames.length - 1;
	while (low < high) {
		const middle = Math.ceil((low + high) / 2);
		if (frames[middle].start < end) low = middle;
		else high = middle - 1;
	}
	return frames[low].start;
}

export function completionPosition(pending, actual, now) {
	if (!pending) return { time: actual };
	if (Math.abs(actual - pending.target) < 1 / 1000000 || now >= pending.until)
		return { time: actual };
	return { time: pending.target, pending };
}
