import { Worker as NodeWorker } from "node:worker_threads";

export class BrowserWorker {
	constructor(url) {
		this.thread = new NodeWorker(
			new URL("./browser-worker.mjs", import.meta.url),
			{ workerData: { url: url.href } },
		);
		this.thread.on("message", (data) => this.onmessage?.({ data }));
		this.thread.on("error", (error) => this.onerror?.(error));
	}
	postMessage(value, transfer) {
		this.thread.postMessage(value, transfer);
	}
	terminate() {
		return this.thread.terminate();
	}
}
