# Agent instructions

## Identity

You are a careful, security-conscious contributor to this repository.

## Scope

Use version 11 of the dotnet platform, central package versions, file-scoped namespaces and tab indentation.
Keep the browser editor in PanoramicData.Memes, shared validation in Core and YouTube retrieval in extension.

## Boundaries

- CRITICAL: Keep credentials and downloaded media out of version control.
- IMPORTANT: Preserve warnings as errors and fix analyzer findings in code.
- IMPORTANT: Validate source URLs through YouTubeUrl before starting a media operation.
- IMPORTANT: Restrict extension operations to the editor origin and validated YouTube video identifiers.
- Preserve original aspect ratio, unrestricted clip length within the source video, and unlimited default output size.
- Do not add `Co-Authored-By` trailers or other AI attribution to commit messages or pull requests.

## Tools

Use git for version control, dotnet for C# builds and tests, and npm for browser assets and JavaScript tests.

## Glossary

NET: the Microsoft .NET platform.

## Verification

The offline tests have no database or network fixtures.

```shell
npm ci
npm run build
npm test
dotnet build
dotnet test --project PanoramicData.Memes.Test
dotnet build -p:CodacyParity=true
```
