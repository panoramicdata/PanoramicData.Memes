import { providerRequest } from "./protocol.js";

export async function metadataFetch(input, options) {
	const request = providerRequest(input, options);
	const path = new URL(request.url).pathname;
	const body = request.method === "GET" ? undefined : await request.text();
	const settings = {
		method: request.method,
		headers: request.headers,
		body,
		credentials: "omit",
		redirect: "error",
		signal: request.signal,
	};
	if (path === "/sw.js_data")
		return fetch("https://www.youtube.com/sw.js_data", settings);
	if (path === "/youtubei/v1/player")
		return fetch(
			"https://www.youtube.com/youtubei/v1/player?prettyPrint=false",
			settings,
		);
	throw new Error("The YouTube library requested an unsupported endpoint.");
}
