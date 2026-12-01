# Quality and verification

## Standards

The static application follows PanoramicData.NugetManagement conventions: .NET 11, Central Package Management, Nerdbank.GitVersioning, warnings as errors, MIT application licensing, standard community documents, xUnit v3, Microsoft.Testing.Platform, Microsoft code coverage and Codacy parity. Dependencies retain their own licences; see THIRD-PARTY-NOTICES.md.

This is a non-packable web application. CI-08's NuGet Trusted Publishing workflow is not used: GitHub Pages publishes the editor and CI distributes the optional browser extension. No NuGet publishing credentials are required. Codacy coverage and grade checks require the remote analysis results and are not inferred from a local build.

## Verification on 29 November 2026

- Build and Codacy parity: zero warnings and errors.
- 72 C# validation and component tests pass, with none skipped.
- 27 JavaScript/WebAssembly tests pass, including real single-thread FFmpeg WASM GIF, H.264 MP4, animated WebP and animated PNG conversions plus the exact JPEG XL worker pipeline verified by an independent libjxl decoder, synchronised preview boundary checks and companion installation detection, fixed extension operations, editor-origin enforcement, media-host restrictions and both caption-discovery cases.
- The Microsoft collector uses the organisation's shared exclusions in coverage.config, including compiler-generated code and async state machines. Live retrieval and encoding checks are separate from that figure.
- The exact extension retrieval configuration downloaded both public example videos with credentials omitted and player-script retrieval disabled: WboggjN_G-4, 2,703,954 bytes, 480 by 272, no captions; 3TNpOD6bov8, 17,682,876 bytes, 640 by 360, one English automatic track.
- The captioned video's JSON3 subtitle file was retrieved successfully. The same WebAssembly core encoded its selected captions into a 5-second 320-by-180 GIF, 902,233 bytes.
- The shipped FFmpeg WebAssembly core encoded a real 3-second GIF from the first video at 320 by 181 pixels, 1,062,267 bytes. The offline WASM test also verifies caption rendering and GIF header dimensions.
- A separate earlier hosted prototype produced live 3-second and 5-second GIFs and satisfied a 0.1 MB target with an 82,568-byte GIF. That prototype is archived locally and is not part of the deployed static app.

## Verification limit

The available computer-use surface refused the Windows browser because URL policy enforcement was unsupported. The in-app browser timed out. Browser visual inspection, extension installation and the Chrome message-port-to-editor transfer therefore need a manual check; library retrieval and WebAssembly computation were verified independently in a local JavaScript runtime. These results do not assert a fully observed browser end-to-end pass.

## Operations

Every session autosaves editing state to IndexedDB and can be resumed or imported/exported as JSON. Media remains transient and local files must be reselected after restoring. Saved caption appearance defaults persist in local browser storage. The optional companion has narrowly scoped YouTube/Google video host access and accepts fixed operations from the production editor and localhost:5187. It does not request cookies, history, debugger or scripting permissions and does not execute downloaded player scripts. Its host-scoped declarative header rule applies only to its own YouTube metadata requests; the rule scope is covered by an offline test.

The Codacy coverage token expires on 27 November 2027. Rotate it before expiry. Dependency automation covers NuGet, npm and GitHub Actions.

## Regression evidence

- Rendering twice transfers copies of cached source bytes; removing the copy reproduces the detached ArrayBuffer error. Real WASM output fits 0.03 MB and 0.015 MB targets across consecutive renders, with attempts and progress recorded.
- Same-frame in/out marks preserve the full frame, including variable frame timing and the video’s last frame, within the 30-second cap. A real last-frame GIF test failed with the default FPS rounding; explicit EOF handling and upward rounding preserve that frame. Paused output seeking is tested below the former 0.12-second tolerance.
- FFprobe in the pinned browser core returns -1 after producing complete JSON. Frame discovery validates that output; the real WASM test verifies all 45 timestamps in a synthetic 3-second clip.
- IndexedDB tests reopen the database, resume independent sessions and surface denied storage. Component tests verify JSON autosave and automatic session restore.
- Build first, then use `dotnet test --project PanoramicData.Memes.Test -c Release --no-build`. Do not forward MSBuild flags such as `-m:1` or `-nodeReuse:false` through Microsoft.Testing.Platform; they are test arguments there and can run zero tests.

All workflows that run the browser build restore the codec prerequisite, including both CodeQL language jobs. Omitting that step caused an initial security-workflow build failure and is now fixed.

Codacy public API responses can be cached: verify `lastAnalysedCommit.sha` against HEAD, using a fresh query parameter when necessary. The initial cached response incorrectly appeared clean; fresh analysis found issues that were corrected before the final release.

## Restored YouTube player regression

Player creation now runs after Blazor renders the selected or restored editor, inside a stable child component that leaves iframe contents to JavaScript. Reinstating the old restore-time call made the new regression test fail: the player was initialised while the rendered heading was still `Video source`, before the restored `YouTube source` view existed. Restoring the deferred call passes. The source uses an explicit origin-bearing iframe, cues a poster without an immediate seek/pause race, surfaces embed/API errors and permits retry without discarding edits. Offline tests cover successful cueing and blocked-API retry. Browser visual verification remains separate.

Pages artifact readiness checks inspect the actual artifact ID and byte size, rather than `total_count`: GitHub once returned a positive total with an empty metadata array, causing deploy-pages to fail on `size_in_bytes`.

## Frame workspace verification

The viewport workspace uses Bootstrap 5.3.9. Source frame-number mapping is tested with variable presentation timestamps, inclusive same-frame intervals, cap enforcement and invalid long frames. Component tests cover frame inputs, selected handle state, mark buttons and nudging; keyboard tests cover bracket selection and one/ten-frame steps. Caption and session lists use pagination instead of page scrolling.

Set `MEMES_RENDER_FIXTURES` to an absolute output directory before running the managed suite to export raw rendered workspace markup for five viewport sizes and all nine modes. For verification, these fixtures were wrapped with the application CSS and rendered using the shared screenshot skill; the fixtures use placeholder media and do not claim a live YouTube playback test. Visual checks caught and fixed inherited grid alignment, mobile minimum track width and the old caption-table height cap.

Viewport tests cover 1920×1080, 1366×768, 390×844, 320×568 and 740×360 across Projects, Source, Transcript, Output, Clip, Captions, Style, Export and Help modes. Checks include visible control bounds and table overflow. Source video regions use placeholders in this offline layout check. Selected clip boundary and workflow mode are included in session autosave and JSON projects.


## Media and caption frame timelines

Video Frames sits directly beneath the source at half the previous track height; desktop frame and playback tools occupy columns beside each preview. The output clip playhead seeks exact source timestamps within the inclusive clip. Caption timing uses one-based clip-relative source frames and an inclusive Out frame, with exact exclusive timestamps retained for rendering and JSON. The focused video or caption panel scopes I/O, bracket selection and one/ten-frame arrow shortcuts; text editing remains unaffected.

The component test uses a non-zero clip start and variable frame durations to verify output seeking, caption-only range changes, boundary clamping, inclusive same-frame intervals and autosaved timestamps. The browser shortcut test verifies that caption steps never call video-boundary operations.


## Transcript discovery and playback completion

The source video and full-track searchable transcript occupy the left column; the synchronised output preview and editable captions occupy the right. Both sets of media tools sit to the left of their video, and timelines sit underneath. Source selections survive filtering and paging: set In from the earliest selected cue, Out from the latest, and copy selected cues as independent clip-relative captions. The component scenario searches two cues twenty minutes into an hour-long video, marks their interval, copies both and edits Mordor to Ben and Jerrys without changing the source.

All 68 managed tests and 25 browser-code tests pass. Completion chooses the last frame strictly before the exclusive Out timestamp, pauses/seeks there, and tolerates the asynchronous YouTube seek acknowledgement. A later manual scrub outside the clip still makes the output black. The regression test caught a timestamp-tolerance error that initially selected the next frame at Out. Forty offline viewport/mode combinations and editing-keyboard checks pass; media placeholders are used for layout verification.


## Transcript navigation regression

The source list previously remained on page one even when the restored clip and playhead were much later in the video. It now follows the video position by default, highlights the current cue and cues overlapping the clip, and offers explicit selected-clip and manual-browse views. Search stays global. Page calculations run after transcript loading, playhead updates and viewport resizing.

The 74–76-second regression test covers following, clip-only filtering, global search, preserved selections and manual navigation without playback snapping it back. Neutralising automatic page selection made exactly that test fail because the current 74-second cue was absent; restoring it passes. All 69 managed tests pass, and the 40 mode/viewport layout checks remain clean.


## Export, transport and project controls

Managed component scenarios verify named session saves in the first Projects tab, source start/clip start and play/pause controls, independent preview/export repeat settings, 60 fps validation, and four preset requests captured at the current frame. Preset samples encode actual pixels using each chosen codec; one-second samples also exercise interpolation. Actual WASM tests verify distinct intermediate pixels for repeat/drop, blending and motion interpolation. GIF, WebP, APNG and JPEG XL repeat metadata is checked in generated files, with JPEG XL independently decoded. MP4 repetition is a viewer setting. The real editor transport integration checks play-once completion, optional repeat, source-only controls and black output after manual scrubbing outside the clip.

JPEG XL loop metadata changes use versioned worker and codec URLs so a cached older codec cannot silently discard the requested repeat count. Both play-once and looping outputs are independently decoded, and the extended codec remains callable by the previous four-argument worker during deployment.

The expanded workspace check covers 60 viewport/view combinations (nine main tabs plus Export Settings, Compare and Result) and eight reduced-height editing-keyboard views. It caught landscape control overflow and a fixture setup that failed to reselect Export after the first viewport callback; both are corrected. Explicit tab selection now also takes precedence over the initial automatic mode choice.

Run both the normal Release build and CodacyParity: the parity configuration disables the framework analyzer that enforces explicit JS interop guards. CI caught unguarded new preset/transport calls after a clean parity-only build; guarded calls now surface failures through the editor.


## 30 November: transports, continuous captions and stored export versions

The managed regressions cover source-clock caption controls with clip-relative render timing, confirmed deletion of the active session without autosave recreating it, saved export reopening without rendering, and regeneration using identical settings. Frame transport buttons move the playhead by one or ten actual source frames without moving clip In/Out. Video playback can pass Out; Clip playback clamps to its inclusive last frame. Source and output use the same Font Awesome transport component, centered below the video between the boundary fields. Space targets the focused side outside typing controls.

Both caption lists render all matching rows in scrollable regions. Tests cover overlapping active captions and exactly one first-active row, global transcript search and clip filtering. Browser tests exercise list-local scrolling and Spacebar handling. IndexedDB tests preserve generated Blob bytes, settings and dated version metadata across a module reload, create separate versions for identical regenerations, cascade session deletion to its own exports, preserve unrelated versions and migrate existing version-one sessions. A blocked storage upgrade reports the old open tab and supports retry after it closes. Export versions record the informational build version, including the commit.

The final local checks pass 77 managed tests and 33 JavaScript/WebAssembly tests, with zero warnings in both Release and CodacyParity builds. The viewport harness now permits the intended internal caption-list scrolling while continuing to reject page/control overflow. It covers 70 viewport/view combinations, including saved export history and delete confirmation, plus eight editing-keyboard layouts.

## Firefox developer extension compatibility

The Chromium and Firefox archives share the Panoramic Memes name and messaging protocol. Firefox uses an event background script, clones responses into the page compartment, and scopes metadata rules to the actual moz-extension origin UUID. Its localhost match must omit the port: include_globs and runtime origin validation retain the port-5187 boundary. Regression tests cover packaging, rejected foreign origins, both browser APIs, cancellation and the site-access popup. Mozilla web-ext 10.8.0 validates the Firefox package without errors or warnings. A fresh temporary Firefox profile confirmed the 0.2.0 handshake and background request/error delivery; YouTube returned no directly downloadable format for both sample videos during this check, so successful live source import was not demonstrated. Temporary installation is documented, and no store signing or publication is claimed.
