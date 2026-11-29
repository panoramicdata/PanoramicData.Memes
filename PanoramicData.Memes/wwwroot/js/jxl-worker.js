let codec;
let animation;

self.onmessage = handleMessage;

function handleMessage(event) {
	const message = event.data;
	receive(message)
		.then((result) => reply(message.id, result))
		.catch((error) =>
			self.postMessage({ id: message.id, error: error.message }),
		);
}

function reply(id, result) {
	if (result instanceof Uint8Array)
		self.postMessage({ id, result }, [result.buffer]);
	else self.postMessage({ id, result });
}

async function receive(message) {
	if (message.operation === "init") {
		await initialiseCodec(message);
		return true;
	}
	if (message.operation === "frame") {
		const pixels = message.pixels;
		const pointer = codec._malloc(pixels.byteLength);
		if (!pointer) throw new Error("JPEG XL encoder ran out of memory.");
		try {
			codec.HEAPU8.set(pixels, pointer);
			if (
				!codec._jxl_add(
					animation,
					pointer,
					pixels.byteLength,
					message.duration,
					message.last ? 1 : 0,
				)
			)
				throw new Error("JPEG XL frame encoding failed.");
		} finally {
			codec._free(pointer);
		}
		return true;
	}
	if (!codec._jxl_finish(animation))
		throw new Error("JPEG XL animation could not be finalised.");
	const result = codec.HEAPU8.slice(
		codec._jxl_data(animation),
		codec._jxl_data(animation) + codec._jxl_size(animation),
	);
	codec._jxl_destroy(animation);
	animation = undefined;
	return result;
}

async function initialiseCodec(message) {
	const module = await import("../vendor/jxl/encoder-loops1.js");
	codec = await module.default({
		locateFile: (name) =>
			new URL(
				`../vendor/jxl/${name === "encoder.wasm" ? "encoder-loops1.wasm" : name}`,
				import.meta.url,
			).href,
	});
	animation = codec._jxl_create(
		message.width,
		message.height,
		message.fps * 1000,
		message.quality,
		message.loop === false ? 1 : 0,
	);
	if (!animation) throw new Error("JPEG XL encoder could not initialise.");
}
