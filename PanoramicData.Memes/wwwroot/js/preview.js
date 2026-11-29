export function previewPosition(seconds, start, end) {
	const position = {
		visible: Number.isFinite(seconds) && seconds >= start && seconds < end,
		relativeTime: seconds - start,
	};
	return position;
}

export function syncPreview(video, seconds, start, end, playing) {
	const state = previewPosition(seconds, start, end);
	video.style.visibility = state.visible ? "visible" : "hidden";
	if (!state.visible) {
		video.pause();
		return state;
	}
	if (!playing) video.pause();
	if (Number.isFinite(video.duration)) alignOutput(video, seconds, playing);
	return state;
}

function alignOutput(video, seconds, playing) {
	if (Math.abs(video.currentTime - seconds) > 0.12)
		video.currentTime = seconds;
	if (playing && video.paused) video.play().catch(() => video.pause());
}
