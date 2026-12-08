# PanoramicData.Memes

[![CI](https://github.com/panoramicdata/PanoramicData.Memes/actions/workflows/ci.yml/badge.svg)](https://github.com/panoramicdata/PanoramicData.Memes/actions/workflows/ci.yml)
[![Codacy](https://app.codacy.com/project/badge/Grade/18d7883acd3846f8a8175b780baa7794)](https://app.codacy.com/gh/panoramicdata/PanoramicData.Memes/dashboard)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](LICENSE)

> Need help with APIs or .NET? [Contact Panoramic Data](https://www.panoramicdata.com/contact-us) or see our [software services](https://www.panoramicdata.com/services/software).

An open source meme editor at **https://memes.panoramicdata.com**, hosted on GitHub Pages. Built with .NET 11, Blazor WebAssembly and PanoramicData.Blazor. Video processing runs on your device, with no application server or account.

## Make an animated clip

1. Paste a YouTube URL with the optional [Panoramic Memes extension](extension/README.md) installed, or open a local video without the extension.
2. Choose a source interval of any length using the existing PanoramicData.Blazor `PDRange` control or exact start/end fields. While paused or playing, use **Set here** in the source In/Out groups (Shift+I / Shift+O) to include the current source frame. Keyboard shortcuts work outside text fields, with focus in the editor rather than the embedded YouTube player.
3. Search the source transcript on the left. Select caption rows, set In from the first and Out from the last, then Copy selected to create editable, timed captions on the right. You can also add captions manually. Edit text, font size and original video timing. Captions default to bottom-centred uppercase text with a 3-pixel black outline. Select individual rows, multiple checkboxes or all captions to apply position, font size, casing, outline thickness and shadow offset, blur and opacity. Save appearance defaults in this browser for new and copied captions. Position guides appear only in the preview.
4. Set output width, frame rate, interpolation and repeat, choose GIF, MP4, animated WebP, animated PNG or animated JPEG XL, then generate and download the clip. MP4 is silent by default; enable **Include audio** to retain available source audio. Source proportions are preserved and no watermark is added.
5. To keep the sound on its own, use **AUDIO ↓** above the source timeline on the left: **Full** downloads the whole original audio track and **Selected range** downloads only the audio between source In and Out. The audio is copied without re-encoding from the source the editor already holds, so it keeps its source format (usually M4A). If a YouTube source has no audio, extension version 0.3.0 or later fetches the video's audio-only track instead, where YouTube offers one.

There is no caption count limit or application GIF byte limit. A size target of **0 means unlimited**. Set a positive MB target to progressively reduce width and frame rate until the output fits, or receive an explicit error if it cannot. Browser memory and WebAssembly runtime limits still apply.

The encoder's WebAssembly core is about 32 MB and loads when first needed. Source videos are downloaded in full before clipping. Some YouTube videos expose only formats requiring additional playback negotiation; the companion reports an error for those. The downloadable source can be lower resolution than YouTube's highest player quality. Use videos you own or have permission to process.

## Develop

Install .NET SDK 11.0.100, Node.js 22 or later, Docker and a browser. Build the pinned JPEG XL codec once before the browser bundle (CI restores it from cache):

```shell
docker build --tag memes-jxl-codec codecs/jxl
docker create --name memes-jxl-extract memes-jxl-codec
mkdir -p temp/jxl-codec
docker cp memes-jxl-extract:/codec/out/. temp/jxl-codec/
docker rm memes-jxl-extract
node scripts/test-jxl-codec.mjs
```
 No database, yt-dlp installation or media backend is needed.

```shell
npm ci
npm run build
npm test
dotnet build
dotnet test --project PanoramicData.Memes.Test
dotnet build -p:CodacyParity=true
dotnet publish PanoramicData.Memes -c Release -o temp/site
python -m http.server 5187 --directory temp/site/wwwroot
```

Open http://localhost:5187 and load `extension/dist` as an unpacked Chromium extension to test YouTube import. Local files need no extension. Changes to source require rebuilding and republishing the local preview.

## Hosting and quality

The Pages workflow publishes the static WebAssembly app and its single-thread encoder. It does not need cross-origin isolation headers or an API URL. Panoramic Memes extension builds for Chromium and Firefox are available as separate CI artifacts and developer ZIP downloads. Distribution is restricted to local developer installation; there are no store submissions.

Central Package Management, Nerdbank.GitVersioning, warnings as errors, Codacy parity, xUnit v3 with Microsoft.Testing.Platform, Microsoft code coverage, CodeQL and Dependabot are included. This is a non-packable application; NuGet package publishing does not apply. See [verification evidence](docs/quality.md), [architecture](docs/architecture.md), and [third-party notices](THIRD-PARTY-NOTICES.md).

The source video and its searchable transcript appear on the left; the output preview and editable captions appear on the right. Matching icon transports sit centered beneath each preview, flanked by In/Out frame and video-time fields, with timelines beneath. Scrubbing the source scrubs the output; outside the selected interval the output is black. Preview clip stops on its last inclusive source frame and keeps that frame visible. The preview is a synchronised video with live caption overlays; the final GIF or MP4 is encoded when you select Generate. Use Change video to return to setup without losing the current edit until another source is loaded.

Every editing session autosaves in this browser using IndexedDB. Reloading restores the active session; the first tab, **Projects**, lists saved sessions. Give a session a name and choose **Save session**, or open an older session to resume it. **Export JSON** and **Import JSON** transfer clip bounds, captions, appearance and output settings between browsers. JSON files contain no video bytes or credentials. Local-video sessions ask you to reselect the original file; YouTube sessions retrieve the source again. Generated downloads are recreated on demand. Browser storage can be cleared or evicted, so export JSON for a portable backup. Loading another video creates a separate session. Changing clip timing preserves caption times, and export clips captions to the chosen interval while retaining their full times in the project. Simultaneous captions share their chosen anchor.

Rendering shows measured progress and each size-fitting attempt. The result reports actual output width, frame rate and bytes. Animated exports loop by default; turn off **Loop export** for a single play. MP4 repetition is controlled by the viewer. JPEG XL is animated; quality 100 uses lossless coding. Browser preview support varies, so a downloadable JPEG XL can be valid even when the browser cannot display it.

## Viewport workspace

The editor fills the viewport. Desktop shows the two videos next to each other, above source discovery and output editing. Mobile uses Projects, Source, Transcript, Output, Clip, Captions, Style, Export and Help modes instead of a scrolling editor. Source search preserves selected rows across searches and pages. Caption lists scroll continuously and highlight every caption active at the playhead. Session and export-history lists use pages. Projects is the first tab and contains the session list, naming, Save session and JSON actions. Hover over timing controls for shortcuts or open Help for the full workflow.

After source frame discovery, the existing PDRange control uses one-based integer source frame numbers, with an inclusive Out frame. Timestamp labels show the source clock alongside each boundary. Click/focus/drag a handle or use I/O to select it; [ and ] select In/Out, then left/right arrows move one source frame (Alt moves ten; Shift targets the source). Text fields retain their normal keyboard behavior. Frame marks are derived from presentation timestamps, including variable frame rates, rather than approximating frame numbers from average FPS. Clip length is limited only by the available source duration.

Bootstrap is pinned to the latest stable 5.3.9 release and copied from its npm package during the browser build.


The source transcript defaults to **Follow video position**, which keeps the current cue visible as you play or scrub. **Selected clip only** filters to cues overlapping the chosen In/Out interval. **Browse all captions** supports manual scrolling; Follow mode scrolls the first active cue into view when it changes. Phrase search always checks the full transcript, and selections survive filtering and scrolling.

Source controls provide Play/Pause, frame steps and boundary navigation beneath the video. Preview playback stops on the last inclusive frame by default; **Repeat preview** enables independent repetition. YouTube embeds hide their supported native controls, while YouTube may retain branding and overlays.

Export offers repeat/drop, frame blending and motion interpolation. Compare the current frame to see actual encoded resolution/compression, or render a one-second motion sample to compare frame rates and interpolation. Small, Balanced, High and Current settings samples use the chosen output format and include their encoded byte size. Applying a preset updates the export settings. Motion interpolation is more demanding and can introduce artefacts; render again after edits to refresh samples.

Exports are saved in IndexedDB as dated versions, including the actual generated file, exact project settings and application version. Open **Export → Versions** to download a previous file or regenerate its settings using the current code; regeneration adds a version. Projects has confirmed session deletion, including its saved export files. JSON transfers editing settings; stored output files remain in this browser.

The source defaults to **Video playback** (ignores the clip end); the output defaults to **Clip playback** (stops or repeats at Out). Each transport can switch modes. Space toggles Play/Pause for the focused side outside text inputs. One- and ten-frame transport steps move only the playhead, preserving In/Out; boundary controls and their shortcuts remain separate. Caption time controls show original video timestamps, while saved render timing is relative to the clip start.

### Editable project links and defaults

Use **Projects → Share editable project** to copy a portable link containing the video URL, clip, captions, per-caption layout and export settings. Opening it creates an independent, autosaved session and preserves existing work. Short links carry gzip-compressed JSON in the query string; larger links use the URL fragment to avoid request-size limits on GitHub Pages. Media files and stored exports are not embedded. A local-video recipient must select the original file; YouTube retrieval uses the optional companion. Very large projects can use JSON import/export instead.

New captions begin at the current source frame and use the project's default duration (four seconds initially), clipped at the selected Out point. Clone preserves text, layout, effects and duration, appending after the latest caption; it extends the clip when source duration permits. **Project & global defaults** saves the current default caption style, caption duration, preview and export settings for future projects in this browser. Existing projects keep their saved settings.

Each caption has nine placement anchors, custom X/Y coordinates, a custom alignment anchor, maximum width and video padding. Bottom center, full padded width remains the default. The same geometry is used in the preview and rendered subtitles.

Clip effects add black frames before/after the chosen source range and fade within that range. New projects initially inherit two black frames and two fade frames at each end. Counts use the selected export frame rate, including when size optimisation reduces it. Padding does not seek beyond the source: synthetic black frames appear in the output timeline, with virtual boundary frame labels on the source side. Fades affect video, captions and included MP4 audio; black padding adds silence when audio is included. Zero disables an effect. Existing saved projects retain zero effects until edited. Exported versions and shared JSON retain all four counts.

Downloads use the project name with the selected format extension. **Clip → Include version in filename** adds the stored export’s timestamp only when selected; this setting defaults off and can be saved in global defaults for new projects. Repeated downloads otherwise keep the same suggested filename and let the browser handle duplicate names.

The address-bar link and share panel update automatically as project settings change. Edits replace the current history entry. Reloading the same tab resumes its saved session; opening a shared link creates an independent copy. Click a timeline track to seek without changing its boundaries. Caption timing and Set here buttons sit under the output video, with the caption text and placement form above the list. Playback is fixed to full Video on the left and selected Clip on the right.

Output preview is explicitly muted so playback has one audio stream, from the source. Black-in, fade-in, fade-out and black-out frame counts sit around the output transport. Each caption row has its own position selector; only Custom opens the numeric placement details and three on-video drag handles (anchor, left width, right width).

Shortcuts default to the output/caption side; hold Shift for matching source controls. Space plays/pauses, Home/End seeks the start/end, comma/period step one frame, J/L step ten, I/O mark In/Out, brackets select a boundary, arrows nudge it and Alt+arrows nudge ten. R toggles repeat, N adds a caption, D clones, Delete removes the selected caption and F focuses transcript search. Hover/focus the question-mark icon or press ? for labels; G then a control number and Enter activates any control or focuses its field. Text fields retain typing and browser shortcuts. **Select all in clip** selects source captions overlapping the current video range, independent of transcript search or view.

New source selections initialize export width and frame rate from the source, preserving fractional rates. Frame discovery refines the detected rate while leaving manual changes and restored projects intact. MP4 audio is off by default and the choice is stored with project JSON, global defaults and export versions. The bundled caption font is converted from CSS em sizing to libass font metrics so encoded glyph dimensions match the preview at each output width.

The **CC** icon above the source transport toggles the YouTube player’s own captions (Shift+C). It starts off, is disabled for sources without caption tracks, and is saved with the project. It does not hide the searchable source transcript or change output captions. Player module changes retain the selected state without seeking or restarting playback.

Selecting an output caption changes only the editing selection and style controls. It preserves the current frame, playback state and outside-clip black preview. Source transcript rows continue to seek when clicked.

Caption timings stay anchored to the original video when clip In/Out changes. Caption controls use absolute source frame numbers and timestamps. Trimming preserves captions outside the clip in saved projects; exports include only caption portions overlapping the chosen range.
