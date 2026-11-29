# Architecture

GitHub Pages serves the Blazor WebAssembly editor at memes.panoramicdata.com. PanoramicData.Blazor supplies buttons and the existing dual-handle PDRange control. Core holds URL and clip validation, caption parsing and ASS subtitle generation.

A single-thread FFmpeg WebAssembly worker encodes GIF, animated WebP, animated PNG and H.264/AAC MP4 clips inside the browser. Local video files work without the extension. Generated subtitle text is escaped before encoding and uses the bundled DejaVu Sans Bold font, the same font used in preview.

The optional Manifest V3 Chromium companion retrieves public YouTube metadata, direct MP4 formats and available caption tracks using YouTube.js. Retrieval is restricted to the editor origin and fixed operations. It does not expose an arbitrary URL proxy, request cookies/history permissions, use credentials, execute downloaded player scripts or require an application server. The companion chooses the highest-resolution directly downloadable MP4 exposed by YouTube; unsupported adaptive-only videos fail explicitly.

Source bytes travel through an origin-checked content-script bridge into the editor. The extension has access only to YouTube and Google video hosts. It supports the production editor and localhost:5187 for development. Signed media URLs stay inside the extension. Encoding and caption composition stay in the browser. The clean YouTube source player drives a separate, muted local-video preview with caption overlays. A shared half-open clip interval controls its visibility; scrubbing outside that interval hides both output video and captions against black. The output preview is live composition, and final media is encoded on demand.

Caption appearance includes bottom/centre/top anchors, uppercase, font size, outline thickness and shadow offset, blur and opacity. Appearance copying preserves caption identity, text and timing. New captions default to bottom-centred uppercase text with a 3-pixel outline. Browser local storage retains saved appearance defaults for future manual and imported captions.

The extension is a separate optional installation. It is built and downloadable through CI. End-to-end browser installation and visual inspection remain manual because the available computer-use browser surface did not support URL policy enforcement.

A separate single-thread WebAssembly worker built from pinned libjxl v0.13.0 encodes animated JPEG XL from bounded RGBA batches extracted by FFmpeg. It requires no SharedArrayBuffer or isolation headers. CI caches the reproducible Docker build; generated binaries and their licences are copied into the browser bundle. An independent reference decoder verifies animation frames, duration, looping and lossless pixel values.

Source downloads are shared between background preview and rendering. Cached source buffers are copied before transfer to the media worker so repeated renders cannot detach the cache. Positive size targets trigger bounded width/frame-rate reductions and never silently return an oversized result. Encoder progress reports time or JPEG XL frame counts; download metadata records the actual settings.

FFprobe reads source packet presentation timestamps, including reordered and variable-duration frames. In/out buttons read the current source position when invoked; out uses the next frame boundary so the chosen frame is included. Marking preserves playback and enforces the 30-second maximum. Paused preview seeks use frame-level precision.

IndexedDB retains independent JSON session snapshots. Blazor compares snapshots after rendering, queues changed snapshots in order and reports storage failures. Reload restores the active session; JSON import validates schema/source metadata before replacing the editor. Media bytes and signed URLs are excluded; local files must be reselected. Appearance controls, selected captions, defaults and export settings are included, even for unfinished text edits.
