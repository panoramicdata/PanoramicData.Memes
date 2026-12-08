export function localSource() {}
export function cancelEncoding() {}
export function disposeEncoding() {}
export function renderMedia() {}
export async function sourceAudio() {}
export async function previewSource() { return "blob:fixture"; }
export async function probeSource() { return { duration: 100, frameRate: 1, minimumFrameDuration: 1, frames: [{ start: 0, end: 10 }, { start: 10, end: 11 }, { start: 11, end: 12 }, { start: 12, end: 13 }] }; }
