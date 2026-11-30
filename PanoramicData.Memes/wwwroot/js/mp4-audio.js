import { audioEffectFilter } from "./clip-effects.js";
export function mp4AudioOptions(request, fps) {
	return request.includeAudio
		? [
				"-af",
				audioEffectFilter(request, fps),
				"-c:a",
				"aac",
				"-b:a",
				"128k",
			]
		: ["-an"];
}
