const formats = [
	{ extension: "gif", path: "meme.gif", type: "image/gif" },
	{ extension: "mp4", path: "meme.mp4", type: "video/mp4" },
	{ extension: "webp", path: "meme.webp", type: "image/webp" },
	{ extension: "apng", path: "meme.apng", type: "image/apng" },
	{ extension: "jxl", path: "meme.jxl", type: "image/jxl" },
];

export function outputFormat(value = 0) {
	const format = formats[value];
	if (!format) throw new Error("Choose a supported export format.");
	return format;
}
