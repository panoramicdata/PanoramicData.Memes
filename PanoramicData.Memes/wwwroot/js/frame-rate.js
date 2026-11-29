export function frameRateFilter(request, fps, duration) {
	const mode = request.interpolation ?? 0;
	const seconds = duration ?? request.end - request.start;
	if (mode === 0) return `fps=${fps}:eof_action=pass:round=up`;
	const interpolation = { 1: "blend", 2: "mci" }[mode];
	if (!interpolation)
		throw new Error("Choose a supported frame interpolation mode.");
	return `trim=duration=${seconds},setpts=PTS-STARTPTS,tpad=stop_mode=clone:stop=3,minterpolate=fps=${fps}:mi_mode=${interpolation},trim=duration=${seconds}`;
}
