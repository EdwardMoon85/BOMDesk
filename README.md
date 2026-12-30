# BOMDesk

**Compare equipment BOM revisions on Windows, without a server or account.**

BOMDesk is a desktop bill of materials (BOM) workspace for engineers and small manufacturing teams. Start with a local SQLite database, organize equipment and project BOMs, and keep a clear history of every saved revision.

**[Download the currently packaged Windows x64 preview (ZIP)](https://github.com/EdwardMoon85/BOMDesk/releases/download/v0.1.0-preview/BOMDesk-Windows-x64-FrameworkDependent-a5f7d27.zip)** · [Release notes](https://github.com/EdwardMoon85/BOMDesk/releases/tag/v0.1.0-preview)

The existing downloadable preview uses the earlier interface. The updated source-screen examples below show the new revision workspace; a new packaged build is verified separately.

Extract the portable preview and run `CertDesk.Client.exe` (the compatibility filename for the BOMDesk UI). It requires the [Microsoft .NET 10 Windows Desktop Runtime (x64)](https://dotnet.microsoft.com/en-us/download/dotnet/10.0). No server, account or SDK is required to run the preview.

## The workspace

<img alt="BOMDesk Windows dark workspace with an 18-part fictional assembly BOM, two saved revisions, four compared changes, search, and local database status" src="docs/images/bomdesk-r4-workspace-dark.png" width="1374">

*Actual updated Windows application on fictional sample data.* Dark is the initial theme for new preferences; [light mode](docs/images/bomdesk-r4-workspace-light.png) remains available and valid saved preferences are honored.

## What you can do

- **Manage BOMs:** create, import, search and edit equipment or project BOMs, with a reusable item catalog.
- **Track revisions:** edit a draft, save it as a new revision with a reason, and keep previous revisions intact. Conflicting saves are rejected instead of overwriting another edit.
- **Compare changes:** review the selected saved revision against its immediate predecessor inside the main workspace; filter the real change groups, search both revisions, and inspect exact before/after values. In local file comparisons, omitted optional fields are distinguished from explicit blank cells. Open the separate comparison report or compare two local files when needed.
- **Exchange CSV and XLSX:** import either English or Korean headers, retain canonical part values, and export the entire saved BOM in the selected language.
- **Work locally:** no login, server or Internet connection is needed for ordinary local use. Back up the local database, or opt into a separately configured Windows HTTPS server for authorized shared work.
- **Choose your workspace:** English and dark theme by default for new preferences, Korean and Light available, saved choices retained, and up to 10,000 rows per BOM within the documented file limits.

## Revision comparison

Save a revision explicitly, then choose **Review changes** to compare it with the preceding saved revision. The review shows the actual difference groups, separates the earlier and current values, and keeps the original revision intact.

<img alt="Actual BOMDesk integrated revision review with two changed keys, one added key, one removed key, and selected base-frame quantity 1 to 2" src="docs/images/bomdesk-r4-review-dark.png" width="1374">

*Actual Windows revision review using fictional sample data: two changed, one added, one removed, and 15 unchanged part keys.* [Light mode review](docs/images/bomdesk-r4-review-light.png)

## Earlier workflow demo

The following 30-second recording demonstrates the previous preview's real edit, save and compare workflow. The screenshots above show the updated source UI; the video has not been represented as a recording of the new interface.

[![BOMDesk animated workflow preview](docs/images/bomdesk-revision-demo-preview.gif)](https://raw.githubusercontent.com/EdwardMoon85/BOMDesk/main/docs/images/bomdesk-revision-demo.mp4)

[Watch the silent 30-second MP4](https://raw.githubusercontent.com/EdwardMoon85/BOMDesk/main/docs/images/bomdesk-revision-demo.mp4) · Synthetic data; animated preview sped up 2×.

## Get started

For the ready-to-run Windows preview, use the download above. To build from source, the requirements are Windows x64, .NET 10 SDK and Windows Desktop Runtime.

From PowerShell:

```powershell
git clone https://github.com/EdwardMoon85/BOMDesk.git
cd BOMDesk
dotnet build Client/CertDesk.Client.csproj -c Release
.\Client\bin\Release\net10.0-windows\CertDesk.Client.exe
```

1. Open or create a BOM.
2. Import the fictional [English sample BOM](samples/example-bom-en.csv).
3. Edit rows in a draft, save a revision, compare revisions, and export as CSV or XLSX.

The default database is local to your Windows user. Keep active database files off network shares and synchronized folders. For shared work, configure the optional HTTPS server deliberately; local databases do not automatically synchronize.

## Documentation

- [English user guide](docs/README-EN.md) · [한국어 사용 안내](docs/README-KO.md)
- [Build from source](docs/BUILD.md)
- [CSV/XLSX headers and examples](docs/FILE-FORMAT.md)
- [Optional Windows HTTPS server](docs/COMPANY-EN.md) · [한국어 서버 안내](docs/COMPANY-KO.md)
- [Architecture](docs/DEVELOPMENT-STANDALONE.md) · [Verification and tests](docs/VERIFICATION.md)

## Roadmap

Planned, not available yet: optional drawing previews for PDF and image files, and a connector to an installed eDrawings viewer for supported SOLIDWORKS drawing formats. No CAD viewer, eDrawings SDK or SOLIDWORKS integration is bundled today.

## License

BOMDesk is source-available under the [PolyForm Internal Use License 1.0.0](LICENSE). You may use and modify BOMDesk for your organization’s internal business operations under its terms. Redistribution or sale to others requires separate permission. This is not an open-source license; third-party components retain their own license terms. See [NOTICE](NOTICE).

## Scope

This is a Windows desktop source snapshot. Ordinary local use and the optional company login are bilingual; explicitly invoked historical linked-review tools may still use Korean labels. No real company data, credentials, signed installer or corporate deployment is included or claimed.

**by Edwardmoon85**
