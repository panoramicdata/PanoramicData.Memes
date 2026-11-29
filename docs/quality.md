# Quality and verification

## Standards

The static application follows PanoramicData.NugetManagement conventions: .NET 11, Central Package Management, Nerdbank.GitVersioning, warnings as errors, MIT application licensing, standard community documents, xUnit v3, Microsoft.Testing.Platform, Microsoft code coverage and Codacy parity. Dependencies retain their own licences; see THIRD-PARTY-NOTICES.md.

This is a non-packable web application. CI-08's NuGet Trusted Publishing workflow is not used: GitHub Pages publishes the editor and CI distributes the optional browser extension. No NuGet publishing credentials are required. Codacy coverage and grade checks require the remote analysis results and are not inferred from a local build.

## Verification on 29 November 2026

- Build and Codacy parity: zero warnings and errors.
- 44 C# validation and component tests pass, with none skipped.
- 12 JavaScript/WebAssembly tests pass, including real single-thread FFmpeg WASM GIF and H.264 MP4 conversions, synchronised preview boundary checks and companion installation detection, fixed extension operations, editor-origin enforcement, media-host restrictions and both caption-discovery cases.
- The Microsoft collector uses the organisation's shared exclusions in coverage.config, including compiler-generated code and async state machines. Live retrieval and encoding checks are separate from that figure.
- The exact extension retrieval configuration downloaded both public example videos with credentials omitted and player-script retrieval disabled: WboggjN_G-4, 2,703,954 bytes, 480 by 272, no captions; 3TNpOD6bov8, 17,682,876 bytes, 640 by 360, one English automatic track.
- The captioned video's JSON3 subtitle file was retrieved successfully. The same WebAssembly core encoded its selected captions into a 5-second 320-by-180 GIF, 902,233 bytes.
- The shipped FFmpeg WebAssembly core encoded a real 3-second GIF from the first video at 320 by 181 pixels, 1,062,267 bytes. The offline WASM test also verifies caption rendering and GIF header dimensions.
- A separate earlier hosted prototype produced live 3-second and 5-second GIFs and satisfied a 0.1 MB target with an 82,568-byte GIF. That prototype is archived locally and is not part of the deployed static app.

## Verification limit

The available computer-use surface refused the Windows browser because URL policy enforcement was unsupported. The in-app browser timed out. Browser visual inspection, extension installation and the Chrome message-port-to-editor transfer therefore need a manual check; library retrieval and WebAssembly computation were verified independently in a local JavaScript runtime. These results do not assert a fully observed browser end-to-end pass.

## Operations

The application stores edits and media only in the browser session. Saved caption appearance defaults persist in local browser storage. The optional companion has narrowly scoped YouTube/Google video host access and accepts fixed operations from the production editor and localhost:5187. It does not request cookies, history, debugger or scripting permissions and does not execute downloaded player scripts. Its host-scoped declarative header rule applies only to its own YouTube metadata requests; the rule scope is covered by an offline test.

The Codacy coverage token expires on 27 November 2027. Rotate it before expiry. Dependency automation covers NuGet, npm and GitHub Actions.
