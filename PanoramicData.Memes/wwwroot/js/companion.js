const protocol = "panoramic-memes-v1";
const pending = new Map();

window.addEventListener("message", (event) => {
	if (
		event.origin !== "https://memes.panoramicdata.com" &&
		event.origin !== "http://localhost:5187"
	)
		return;
	if (event.source !== window) return;
	receiveResponse(event.data);
});

function receiveResponse(data) {
	if (data?.protocol !== protocol || data.direction !== "response") return;
	const job = pending.get(data.id);
	if (!job) return;
	if (data.chunk) {
		const text = atob(data.chunk);
		job.chunks.push(
			Uint8Array.from(text, (character) => character.charCodeAt(0)),
		);
		return;
	}
	clearTimeout(job.timeout);
	pending.delete(data.id);
	if (data.error) {
		job.reject(new Error(data.error));
		return;
	}
	if (job.operation === "source" || job.operation === "audio") {
		const size = job.chunks.reduce(
			(total, chunk) => total + chunk.length,
			0,
		);
		const result = new Uint8Array(size);
		let offset = 0;
		for (const chunk of job.chunks) {
			result.set(chunk, offset);
			offset += chunk.length;
		}
		job.resolve(result);
	} else job.resolve(data.result);
}

function send(operation, details, timeoutMilliseconds) {
	return new Promise((resolve, reject) => {
		const id = crypto.randomUUID();
		const timeout = setTimeout(() => {
			pending.delete(id);
			window.postMessage(
				{ protocol, direction: "request", operation: "cancel", id },
				location.origin,
			);
			reject(
				new Error(
					operation === "hello"
						? "The Panoramic Memes extension was not detected. Install the matching browser ZIP using the developer instructions above, then reload this page."
						: "YouTube retrieval timed out. Please try again.",
				),
			);
		}, timeoutMilliseconds);
		pending.set(id, { resolve, reject, timeout, operation, chunks: [] });
		window.postMessage(
			{ protocol, direction: "request", operation, id, ...details },
			location.origin,
		);
	});
}

export async function companion(operation, details) {
	await send("hello", {}, 1500);
	return send(operation, details, 600000);
}

function supportsAudio(version) {
	const [major, minor] = String(version).split(".").map(Number);
	return major > 0 || minor >= 3;
}

export async function companionAudio(videoId) {
	const hello = await send("hello", {}, 1500);
	if (!supportsAudio(hello?.version))
		throw new Error(
			"This video's source has no audio. Update the Panoramic Memes extension to 0.3.0 or later, then reload, to fetch its audio track.",
		);
	return send("audio", { videoId }, 600000);
}

export function checkCompanion() {
	return send("hello", {}, 1500).then(
		(result) => typeof result?.version === "string",
		() => false,
	);
}

export function cancelCompanion() {
	for (const [id, job] of pending) {
		clearTimeout(job.timeout);
		window.postMessage(
			{ protocol, direction: "request", operation: "cancel", id },
			location.origin,
		);
		job.reject(new DOMException("Cancelled", "AbortError"));
	}
	pending.clear();
}

export function getVideoInfo(url) {
	return companion("info", { videoId: new URL(url).searchParams.get("v") });
}

export function getCaptions(request) {
	return companion("captions", {
		videoId: new URL(request.videoUrl).searchParams.get("v"),
		language: request.language,
		automatic: request.automatic,
	});
}
