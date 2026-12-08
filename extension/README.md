# Panoramic Memes

The optional Panoramic Memes extension retrieves public YouTube video and caption data for the [meme editor](https://memes.panoramicdata.com). Encoding stays on your device. Local video files work without the extension.

## Local developer installation

These unsigned development packages are not published in any extension store. Other extensions with similar names are unrelated.

### Chrome and Edge

1. Download [Panoramic Memes for Chromium](https://memes.panoramicdata.com/downloads/panoramic-memes-chromium.zip) and extract it to a folder you will keep.
2. Open `chrome://extensions` or `edge://extensions` and enable **Developer mode**.
3. Choose **Load unpacked** and select the extracted folder containing `manifest.json`.
4. Reload the editor and use **Check installation**. Its green indicator confirms the extension is connected.

When updating an existing Chromium installation, replace the files in its current folder and click **Reload** on its extension card. Keep one copy enabled.

### Firefox 142 or later

1. Download [Panoramic Memes for Firefox](https://memes.panoramicdata.com/downloads/panoramic-memes-firefox.zip) and extract it.
2. Open `about:debugging#/runtime/this-firefox`.
3. Choose **Load Temporary Add-on** and select the extracted `manifest.json`.
4. Open the Panoramic Memes toolbar popup and choose **Enable site access** if shown. Approve the editor and YouTube host permissions. Reload the editor and use **Check installation**.

Firefox removes temporary add-ons when it restarts. Repeat installation after restarting. Do not disable Firefox signature verification. This ZIP is unsigned and is not a permanently installable XPI.

## Build from source

```shell
npm ci
npm run build
```

Load `extension/dist/chromium` as unpacked in Chrome/Edge, or load `extension/dist/firefox/manifest.json` temporarily in Firefox. To build only the extension without the editor codec prerequisites:

```shell
npm run build:extension
```

CI supplies separate `panoramic-memes-chromium` and `panoramic-memes-firefox` artifacts. The old `youtube-companion.zip` download remains a Chromium alias for existing links. Version 0.2.0 renames the extension and adds Firefox; its messaging protocol stays compatible with the editor. Version 0.3.0 adds an `audio` operation. The editor's audio downloads use it only when the downloaded video source has no audio track; an older extension is then asked to update.

## Privacy and permissions

The extension responds only to `https://memes.panoramicdata.com` and the development editor at `http://localhost:5187`. It requests access only to YouTube API and Google video hosts. It does not request cookies, browser history, debugger, scripting, or all-sites access.

The chosen YouTube video identifier and caption language are sent to YouTube to retrieve that source; YouTube receives ordinary network information such as your IP address. Firefox declares this user-selected video request as browsing-activity transmission. Source media and captions return to the editor in the same browser. No analytics or Panoramic Data upload service is used. Firefox requires a port-free localhost match pattern; an additional URL glob and message-origin validation restrict communication to port 5187. A declarative header rule applies only to metadata requests initiated by this extension, using its actual browser origin rather than Firefox add-on ID.

## Behaviour and limits

Only directly downloadable MP4 formats are used. That fallback uses YouTube's directly downloadable audio-only track for the same video, preferring the original language, then M4A, then the highest bitrate. Videos requiring additional playback negotiation return an explicit error. YouTube availability and access checks can change, and available source resolution may be lower than YouTube player maximum. Aspect ratio is retained.

The complete source is retrieved before clipping, so long videos need more memory and download time. Cancel disconnects the source request and terminates an active encoder worker. The editor autosaves project settings; source bytes must be retrieved again when reopening a session.

## Store distribution

Store publication is deferred. Chrome [published rejection guidance](https://developer.chrome.com/docs/webstore/troubleshooting#prohibited-products) lists facilitating YouTube downloads. No store approval or signing is claimed for these developer builds.
