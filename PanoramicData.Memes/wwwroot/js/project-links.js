const maxJsonBytes = 2_000_000;
const maxPayloadLength = 1_000_000;
const encoder = new TextEncoder();

function encodeBytes(bytes) {
	let binary = "";
	for (let offset = 0; offset < bytes.length; offset += 8192)
		binary += String.fromCharCode(...bytes.subarray(offset, offset + 8192));
	return btoa(binary)
		.replaceAll("+", "-")
		.replaceAll("/", "_")
		.replace(/=+$/, "");
}

function decodeBytes(value) {
	if (!/^[\w-]+$/.test(value))
		throw new Error("Invalid project link encoding.");
	const binary = atob(value.replaceAll("-", "+").replaceAll("_", "/"));
	return Uint8Array.from(binary, (character) => character.charCodeAt(0));
}

async function readLimited(stream) {
	const reader = stream.getReader();
	const chunks = [];
	let size = 0;
	try {
		let result = await reader.read();
		while (!result.done) {
			const value = result.value;
			size += value.length;
			if (size > maxJsonBytes)
				throw new Error(
					"This project is too large for a share link. Use Export JSON.",
				);
			chunks.push(value);
			result = await reader.read();
		}
	} finally {
		await reader.cancel();
	}
	const bytes = new Uint8Array(size);
	let offset = 0;
	for (const chunk of chunks) {
		bytes.set(chunk, offset);
		offset += chunk.length;
	}
	return bytes;
}

export async function encodeProject(json, compress) {
	const Compressor = Reflect.get(globalThis, "CompressionStream");
	compress = compress !== false && typeof Compressor === "function";
	const bytes = encoder.encode(JSON.stringify(JSON.parse(json)));
	if (bytes.length > maxJsonBytes)
		throw new Error(
			"This project is too large for a share link. Use Export JSON.",
		);
	const data = compress
		? await readLimited(
				new Blob([bytes]).stream().pipeThrough(new Compressor("gzip")),
			)
		: bytes;
	const payload = (compress ? "gz1." : "json1.") + encodeBytes(data);
	if (payload.length > maxPayloadLength)
		throw new Error(
			"This project is too large for a share link. Use Export JSON.",
		);
	return payload;
}

export async function decodeProject(payload) {
	if (payload.length > maxPayloadLength)
		throw new Error("This project link is too large.");
	const separator = payload.indexOf(".");
	const format = payload.slice(0, separator);
	const bytes = decodeBytes(payload.slice(separator + 1));
	let data = bytes;
	if (format === "gz1") {
		if (typeof DecompressionStream === "undefined")
			throw new Error(
				"This browser cannot open compressed projects. Import the project's JSON instead.",
			);
		data = await readLimited(
			new Blob([bytes])
				.stream()
				.pipeThrough(new DecompressionStream("gzip")),
		);
	} else if (format !== "json1")
		throw new Error("Unsupported project link version.");
	if (data.length > maxJsonBytes)
		throw new Error("This project link is too large.");
	const json = new TextDecoder("utf-8", { fatal: true }).decode(data);
	JSON.parse(json);
	return json;
}

export async function createProjectLink(json, base = location.href) {
	const url = new URL(base);
	url.searchParams.delete("project");
	url.hash = "";
	const payload = await encodeProject(json);
	url.searchParams.set("project", payload);
	if (url.href.length > 6000) {
		url.searchParams.delete("project");
		url.hash = new URLSearchParams({ project: payload }).toString();
	}
	return url.href;
}

export async function readSharedProject(base = location.href) {
	const url = new URL(base);
	const payload =
		url.searchParams.get("project") ??
		new URLSearchParams(url.hash.slice(1)).get("project");
	return payload === null ? null : decodeProject(payload);
}

export function clearProjectLink() {
	const url = new URL(location.href);
	url.searchParams.delete("project");
	const hash = new URLSearchParams(url.hash.slice(1));
	if (hash.has("project")) {
		hash.delete("project");
		url.hash = hash.toString();
	}
	history.replaceState(history.state, "", url.href);
}

export function copyProjectLink(value) {
	return Promise.resolve()
		.then(() => navigator.clipboard.writeText(value))
		.then(
			() => true,
			() => false,
		);
}
