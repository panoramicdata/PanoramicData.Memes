import { effectCounts, contentFrameCount } from "./clip-effects.js";
export async function paddedRgba(request, batch, extract) {
	const [start, fadeIn, fadeOut] = effectCounts(request);
	const contentFrames = contentFrameCount(request, batch.fps);
	const frameBytes = batch.width * batch.height * 4;
	const result = new Uint8Array(batch.count * frameBytes);
	for (let pixel = 3; pixel < result.length; pixel += 4) result[pixel] = 255;
	const contentFirst = Math.max(0, batch.first - start);
	const contentEnd = Math.min(
		contentFrames,
		batch.first + batch.count - start,
	);
	if (contentEnd <= contentFirst) return result;
	const content = await extract(contentFirst, contentEnd - contentFirst);
	if (content.length !== (contentEnd - contentFirst) * frameBytes)
		throw new Error("The source ended before the selected JPEG XL clip.");
	fadeFrames(content, frameBytes, contentFirst, contentEnd, {
		contentFrames,
		fadeIn,
		fadeOut,
	});
	result.set(content, (start + contentFirst - batch.first) * frameBytes);
	return result;
}

function fadeFrames(
	content,
	frameBytes,
	contentFirst,
	contentEnd,
	{ contentFrames, fadeIn, fadeOut },
) {
	for (let frame = contentFirst; frame < contentEnd; frame++) {
		const opacity = Math.max(
			0,
			Math.min(
				fadeIn ? frame / fadeIn : 1,
				fadeOut ? (contentFrames - 1 - frame) / fadeOut : 1,
				1,
			),
		);
		const offset = (frame - contentFirst) * frameBytes;
		if (opacity >= 1) continue;
		for (let pixel = offset; pixel < offset + frameBytes; pixel += 4) {
			content[pixel] = Math.round(content[pixel] * opacity);
			content[pixel + 1] = Math.round(content[pixel + 1] * opacity);
			content[pixel + 2] = Math.round(content[pixel + 2] * opacity);
		}
	}
}
