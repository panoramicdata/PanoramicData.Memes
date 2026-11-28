const protocol = "panoramic-memes-v1";
const pending = new Map();

window.addEventListener("message", (event) => {
	if (
		event.source !== window ||
		event.origin !== location.origin ||
		event.data?.protocol !== protocol ||
		event.data.direction !== "response"
	)
		return;
	const job = pending.get(event.data.id);
	if (!job) return;
	if (event.data.chunk) {
		const text = atob(event.data.chunk);
		job.chunks.push(
			Uint8Array.from(text, (character) => character.charCodeAt(0)),
		);
		return;
	}
	clearTimeout(job.timeout);
	pending.delete(event.data.id);
	if (event.data.error) {
		job.reject(new Error(event.data.error));
		return;
	}
	if (job.operation === "source") {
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
	} else job.resolve(event.data.result);
});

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
						? "Install the YouTube Companion extension, then reload this page to import a YouTube video."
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
