import { parentPort, workerData } from "node:worker_threads";

globalThis.self = {
	postMessage: (value, transfer) => parentPort.postMessage(value, transfer),
};
await import(workerData.url);
parentPort.on("message", (data) => self.onmessage({ data }));
