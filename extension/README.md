# YouTube Companion

The optional Chromium extension retrieves public YouTube video and caption data for [Panoramic Memes](https://memes.panoramicdata.com). The editor encodes GIFs on your device with WebAssembly. Local video files work without the extension.

## Install

Download [youtube-companion.zip](https://memes.panoramicdata.com/downloads/youtube-companion.zip) and extract it. A copy is also available as the youtube-companion artifact in the latest successful CI run. In Chrome or Edge, open the Extensions page, enable Developer mode, choose **Load unpacked**, and select the extracted folder containing manifest.json. Reload the meme editor after installing.

Our extension is not yet published in an extension store. Other extensions named YouTube Companion will not connect to this editor. Install the ZIP linked above using **Load unpacked**. Installing it is a manual user action. It requests access to YouTube and Google video hosts to retrieve the chosen public source. It does not request cookies, history, debugger, scripting or all-sites permissions. It responds only to memes.panoramicdata.com and the local development editor at http://localhost:5187. A declarative header rule sets YouTube's expected origin/referrer only on metadata requests initiated by this extension; it does not change normal browser traffic.

To build from source:

```shell
npm ci
npm run build
```

Load `extension/dist` as the unpacked extension. No server, API key or account is required.

## Behaviour and limits

Only directly downloadable MP4 formats are used. Some videos provide only adaptive formats that require additional playback negotiation; those videos return an explicit error. YouTube format availability and access checks can change. The available source can be lower resolution than the maximum offered by YouTube's player, but its aspect ratio is retained.

Source bytes pass from the extension to the editor and remain on your device. The complete source is retrieved before clipping, so long videos need more memory and download time. Closing the editor discards the source and edits. Cancel disconnects the source request and terminates an active encoder worker.
