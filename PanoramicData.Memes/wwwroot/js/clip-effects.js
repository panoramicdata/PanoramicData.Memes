export function effectCounts(request) {
	const effects = request.effects ?? {};
	const counts = [
		"startBlackFrames",
		"fadeInFrames",
		"fadeOutFrames",
		"endBlackFrames",
	].map((key) => effects[key] ?? 0);
	if (
		counts.some(
			(value) => !Number.isInteger(value) || value < 0 || value > 1800,
		)
	)
		throw new Error("Invalid black or fade frame count.");
	return counts;
}
export function effectFilter(request, fps) {
	const [start, fadeIn, fadeOut, end] = effectCounts(request);
	const frames = contentFrameCount(request, fps);
	const filters = [`trim=end_frame=${frames}`];
	if (fadeIn) filters.push(`fade=t=in:start_frame=0:nb_frames=${fadeIn}`);
	if (fadeOut)
		filters.push(
			`fade=t=out:start_frame=${Math.max(0, frames - fadeOut - 1)}:nb_frames=${fadeOut}`,
		);
	if (start || end)
		filters.push(
			`tpad=start_mode=add:stop_mode=add:start=${start}:stop=${end}:color=black`,
		);
	return filters.join(",");
}
export function outputFrameCount(request, fps) {
	const [start, , , end] = effectCounts(request);
	return (
		Math.max(
			1,
			Math.ceil((request.end - request.start) * fps - 0.000000001),
		) +
		start +
		end
	);
}
export function audioEffectFilter(request, fps) {
	const [start, fadeIn, fadeOut, end] = effectCounts(request);
	const duration = request.end - request.start;
	const filters = [`atrim=duration=${duration}`, "asetpts=PTS-STARTPTS"];
	if (fadeIn) filters.push(`afade=t=in:d=${fadeIn / fps}`);
	if (fadeOut)
		filters.push(
			`afade=t=out:st=${Math.max(0, duration - fadeOut / fps)}:d=${fadeOut / fps}`,
		);
	if (start) filters.push(`adelay=${(start * 1000) / fps}:all=1`);
	if (end) filters.push(`apad=pad_dur=${end / fps}`);
	return filters.join(",");
}

export function contentFrameCount(request, fps) {
	const frames = (request.end - request.start) * fps;
	const tolerance =
		Number.EPSILON *
		Math.max(1, Math.abs(request.start), Math.abs(request.end)) *
		fps *
		8;
	return Math.max(1, Math.ceil(frames - tolerance));
}
