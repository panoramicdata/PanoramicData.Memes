/* global cloneInto */
(() => {
	const protocol = "panoramic-memes-v1";
	const active = new Map();
	window.addEventListener("message", (event) => {
		if (
			event.origin !== "https://memes.panoramicdata.com" &&
			event.origin !== "http://localhost:5187"
		)
			return;
		if (event.source !== window) return;
		receiveRequest(event.data);
	});
	function receiveRequest(data) {
		if (data?.protocol !== protocol || data.direction !== "request") return;
		const { id, operation, videoId, language, automatic } = data;
		if (operation === "hello") {
			reply(id, { result: { version: "0.3.0" } });
			return;
		}
		if (operation === "cancel") {
			active.get(id)?.disconnect();
			active.delete(id);
			return;
		}
		if (active.has(id) || active.size >= 2) {
			reply(id, { error: "The companion is busy. Try again shortly." });
			return;
		}
		const extensionApi = globalThis.browser ?? globalThis.chrome;
		const port = extensionApi.runtime.connect({ name: protocol });
		active.set(id, port);
		port.onMessage.addListener((message) => {
			reply(id, message);
			if (message.result !== undefined || message.error) {
				active.delete(id);
				port.disconnect();
			}
		});
		port.onDisconnect.addListener(() => {
			if (active.has(id)) {
				active.delete(id);
				reply(id, {
					error: "Panoramic Memes disconnected. Reload the page and try again.",
				});
			}
		});
		port.postMessage({ operation, videoId, language, automatic });
	}
	function reply(id, message) {
		const response = { protocol, direction: "response", id, ...message };
		const payload =
			typeof cloneInto === "function"
				? cloneInto(response, window)
				: response;
		window.postMessage(payload, location.origin);
	}
})();
