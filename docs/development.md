# Development

Use .NET 11, Node.js 22 or later, Central Package Management and tab indentation. Run npm ci and npm run build before building the application; generated FFmpeg assets and extension bundles are ignored by git.

Run npm test for extension protocol tests, dotnet test --project PanoramicData.Memes.Test for validation and component tests, and dotnet build -p:CodacyParity=true for the organisation code-quality checks. These tests use no database or live YouTube requests.

For a static preview, publish PanoramicData.Memes and serve its wwwroot directory with a local static HTTP server on port 5187. Load extension/dist as an unpacked Chromium extension for YouTube import. See extension/README.md for installation and permissions.

Keep remote YouTube checks separate from offline tests. Exercise a captioned and an uncaptained public video, cancellation, position effects, the 30-second bound, size targets and the downloaded GIF's dimensions and duration.
