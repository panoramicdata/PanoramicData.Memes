# Third-party software

Application source is MIT licensed. Third-party software retains its own licences.

| Component | Version | Licence and source |
|---|---|---|
| PanoramicData.Blazor | 10.0.665 | [MIT](https://github.com/panoramicdata/PanoramicData.Blazor) |
| Bootstrap CSS | 5.3.9 | [MIT](https://github.com/twbs/bootstrap/tree/v5.3.8) |
| DejaVu Sans Bold | 2.37 | [Font licence](PanoramicData.Memes/wwwroot/vendor/LICENSE) |
| FFmpeg WebAssembly wrapper | 0.12.15 | [MIT](https://github.com/ffmpegwasm/ffmpeg.wasm/tree/v0.12.15) |
| FFmpeg WebAssembly core | 0.12.10 | [GPL-2.0-or-later source and build scripts](https://github.com/ffmpegwasm/ffmpeg.wasm/tree/main/packages/core) |
| YouTube.js | 18.3.0 | [MIT](https://github.com/LuanRT/YouTube.js) |

The FFmpeg core is distributed as a separate WebAssembly module. Its corresponding upstream source, FFmpeg sources and build scripts are available from [ffmpeg.wasm](https://github.com/ffmpegwasm/ffmpeg.wasm) and [ffmpeg.wasm-core](https://github.com/ffmpegwasm/ffmpeg.wasm-core). The packaged npm metadata and the upstream licences are included with the generated browser assets. Preserve these notices when redistributing.

| Additional component | Version | Licence and source |
|---|---|---|
| libjxl | 0.13.0 (5a7da83447212fe4900fc29ce97430b881caa67e) | [BSD-3-Clause](https://github.com/libjxl/libjxl/tree/v0.13.0) |

The JPEG XL build pins its upstream source and Brotli, Highway and skcms submodules. Corresponding licences are distributed in `vendor/jxl/licenses`; the exact build configuration and compiler image digest are in `codecs/jxl`. The decoder used by tests is a build artifact and is not shipped with the application.

## Font Awesome Free

Font Awesome Free 7.3.1 is loaded from cdnjs with a pinned URL and integrity hash. Fonticons, Inc. Icons are CC BY 4.0, fonts SIL OFL 1.1 and code MIT. See https://fontawesome.com/license/free.
