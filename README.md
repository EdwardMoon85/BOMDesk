# BOMDesk

**Compare equipment BOM revisions on Windows, without a server or account.**

BOMDesk is a desktop bill of materials (BOM) workspace for engineers and small manufacturing teams. Start with a local SQLite database, organize equipment and project BOMs, and keep a clear history of every saved revision.

**[Download BOMDesk for Windows x64 (portable ZIP)](https://github.com/EdwardMoon85/BOMDesk/releases)**

Choose the published preview you want on the Releases page (if viewing a version tag, choose that same version). Open **Assets** and download the file named `BOMDesk-Windows-x64-FrameworkDependent-…zip`. GitHub’s **Source code (zip)** and **Source code (tar.gz)** are source archives, not the runnable Windows application. Use the selected release notes for its source commit and ZIP checksum.

Windows x64 · .NET 10 Windows Desktop Runtime (x64) required · Unsigned portable preview · [Source-available / internal use](LICENSE).

**[v0.1.15-preview release notes](https://github.com/EdwardMoon85/BOMDesk/releases/tag/v0.1.15-preview)** · [Verification](docs/VERIFICATION.md#v0115-preview--release-verification). This published preview improves BOM quantity and unit handling, including explicit notices for unknown quantities, and clarifies offline company-workspace notices so an unavailable BOM list is not treated as a confirmed empty workspace. The exact extracted Windows package passed **10,075/10,075 assertions across 117 suites**; the separate prepackage checks passed 852/852. See [earlier release notes](https://github.com/EdwardMoon85/BOMDesk/releases) for other versions.

## The workspace

<img alt="Actual BOMDesk v0.1.9 Windows dark workspace showing a fictional 18-part assembly BOM, saved R1 to R2 comparison, and the Base frame quantity changing from 1 to 3" src="docs/images/bomdesk-v019-workspace-dark.png" width="1280">

*Actual v0.1.9-preview Windows x64 capture on fictional sample data:* 18 parts, 2 saved revisions, and 1 verified difference (FR-1001 quantity **1 → 3**). Dark is the initial theme for new preferences. [Earlier dark workspace (v0.1.1)](docs/images/bomdesk-r4-workspace-dark.png) · [Earlier light workspace (v0.1.1)](docs/images/bomdesk-r4-workspace-light.png); light mode remains available and valid saved preferences are honored.

## See it in action (45 seconds)

Open the built-in sample BOM, edit the base-frame quantity, save R2 with a change reason, compare R1 → R2, and inspect a linked two-page PDF without changing the original file.

[![Actual BOMDesk v0.1.3 Windows revision comparison, quantity 1 to 2](https://github.com/EdwardMoon85/BOMDesk/blob/4ce17bee3e9b0cf9526068819bcb62fb43e7a61d/demo-media/bomdesk-v013-review.png?raw=true)](https://github.com/EdwardMoon85/BOMDesk/raw/4ce17bee3e9b0cf9526068819bcb62fb43e7a61d/demo-media/bomdesk-v013-workflow.mp4)

**[Watch / download the 45-second Windows workflow (MP4)](https://github.com/EdwardMoon85/BOMDesk/raw/4ce17bee3e9b0cf9526068819bcb62fb43e7a61d/demo-media/bomdesk-v013-workflow.mp4)**

Actual v0.1.3-preview Windows interactions, assembled captured frames with English captions; fictional sample data, no audio, local drawing pathname masked. The PDF was pre-linked using the application storage API; the file picker is not shown. External CAD viewers are not demonstrated.

## Revision comparison

Save a revision explicitly, then choose **Review changes** to compare it with the preceding saved revision. The review shows the actual difference groups, separates the earlier and current values, and keeps the original revision intact. R1 has no previous revision; if the recorded previous revision cannot be verified, refresh and try again. Failed revalidation of the same BOM clears the stale comparison and its metrics.

<img alt="Actual BOMDesk integrated revision review with two changed keys, one added key, one removed key, and selected base-frame quantity 1 to 2" src="docs/images/bomdesk-r4-review-dark.png" width="1374">

*Actual earlier Windows revision review using fictional sample data:* **2 changed · 1 added · 1 removed** (15 unchanged part keys). [Full-size capture](docs/images/bomdesk-r4-review-dark.png) · [Light mode review](docs/images/bomdesk-r4-review-light.png)

## Try it in five steps

1. Download the runnable Windows x64 ZIP from the selected release’s **Assets**, as described above. On Windows x64, install the [Microsoft .NET 10 Windows Desktop Runtime (x64)](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) if needed: choose **Run apps → .NET Desktop Runtime → Windows x64 installer**, not the SDK or the plain .NET Runtime.
2. In File Explorer, choose **Extract all** to a local folder and run `CertDesk.Client.exe` (BOMDesk's compatibility executable name). Keep the application files together rather than running inside the ZIP.
3. In a confirmed empty local workspace, choose **Open sample BOM** in the center; the same action remains in **Tools** on the left. A fresh copy contains 18 fictional parts in R1. If the current-language sample exists, it opens without resetting it. If readback is pending after creation, choose **Refresh**. Switching the interface language may create a separate sample.
4. Choose **Edit BOM**, change the **Base frame** (FR-1001) quantity from 1 to 2 in the fresh sample, choose **Save revision**, enter a **Change reason** in the prompt, and choose **OK**. This creates R2 without changing R1.
5. Choose **Review changes** to inspect R1 → R2 in the fresh sample, including the exact quantity before and after. For an existing sample, the newly saved revision is compared with its immediate predecessor.

After setup, ordinary local use needs no account, no server and no Internet connection. The runtime is not bundled. The optional shared HTTPS server is configured separately and is not included in this portable client ZIP.

**Upgrading from an earlier preview?** The new executable uses the existing per-user local database. Make a verified database backup before upgrading and preserve original drawing files separately. Switching back to an older executable does not restore database contents. If compatibility is reported, preserve the original database. v0.1.5 avoids redundant migration backups on repeated opens of valid mixed-case optional tables; genuine older missing-table migration and incompatible-schema checks are retained. See [release verification](docs/VERIFICATION.md).

**Preview and security:** this is an unsigned portable application, not a signed installer. Follow Windows and your organization's security policies; do not bypass warnings or protections. To check download integrity, open PowerShell in the folder containing the downloaded ZIP. Run this command and enter that exact filename when prompted:

```powershell
Get-FileHash -Algorithm SHA256 -LiteralPath (Read-Host "Downloaded BOMDesk ZIP filename")
```

Compare the result with the SHA-256 published for that exact asset in the selected [release notes](https://github.com/EdwardMoon85/BOMDesk/releases). A matching checksum verifies file integrity, not a digital signature or publisher identity.

## What you can do

- **Manage BOMs:** create, import, search and edit equipment or project BOMs, with a reusable item catalog.
- **Track revisions:** edit a draft, save it as a new revision with a reason, and keep previous revisions intact. Conflicting saves are rejected instead of overwriting another edit. Revert all changes in an existing draft to return to its clean editing state without saving another revision. If the original saved data cannot be verified exactly, the save is rejected and the draft is kept; check a known-good backup.
- **Compare changes:** review the selected saved revision against its immediate predecessor inside the main workspace; filter the real change groups, search both revisions, and inspect exact before/after values. In local file comparisons, omitted optional fields are distinguished from explicit blank cells. Open the separate comparison report or compare two local files when needed. If a selected local BOM file has invalid structure, UTF-8 or formula headers, the notice names that file and explains what to correct; a previously verified saved-revision comparison stays intact. On a successful local file comparison, the status reports the actual difference count without replacing the selected saved-revision comparison or its metrics. **Export comparison** writes the complete comparison, including unchanged groups, into a separate 16-column report. Generated report captions follow the selected language; source values are not translated.
- **Exchange CSV and XLSX:** import UTF-8 CSV or macro-free XLSX with English or Korean headers, retain canonical part values, and export the entire saved BOM in the selected language. CSV/XLSX are for nine-field BOM exchange, not complete database backup; see [file format and repeated rows](docs/FILE-FORMAT.md).
- **Work locally:** no login, server or Internet connection is needed for ordinary local use. Back up the local database, or opt into a separately configured Windows HTTPS server for authorized shared work.
- **Choose your workspace:** English and dark theme by default for new preferences, Korean and Light available, saved choices retained, and up to 10,000 rows per BOM within the documented file limits.

## Local drawings

Keep a drawing with a saved BOM part, without copying the file into the database.

<img alt="Actual BOMDesk Windows drawing dialog with a complete fictional flange front view fitted into the dark preview area, page 1 of 2" src="docs/images/bomdesk-v012-drawing-front.png" width="780">

*Actual Windows v0.1.2-preview screenshot, using a generated fictional drawing and cropped only to omit its local pathname.* [Second page](docs/images/bomdesk-v012-drawing-section.png) · [Compact 500×500 dialog](docs/images/bomdesk-v012-drawing-compact.png)

1. Open a saved BOM revision and select one part row.
2. Choose **Documents → Drawing view → Link local file** to connect a local PDF, PNG or JPEG.
3. Choose **Preview** to fit the whole drawing in the window. Use **Full preview size** to inspect details and **Fit page** to return. Use **Previous page** and **Next page** for PDFs.
4. Use **Unlink** to remove a link without deleting the original file. Archived revision links are read-only, and a new revision does not inherit a drawing automatically.

Links are local-only. The database backup contains connection metadata, including the pathname and SHA-256 digest, not the original drawing. Keep a separate backup of your drawings. Use ordinary files on fixed local drives.

For supported CAD files, **Open with installed viewer** requests an explicitly chosen Windows app. No SOLIDWORKS or eDrawings viewer/SDK is bundled. PDF paging and PNG/JPEG decoding were checked on Windows x64 NTFS with generated files. Physical ReFS volumes and external CAD viewer behavior remain unverified.

[Local drawing guide and limits](docs/LOCAL-DRAWINGS.md) · [한국어 사용 안내](docs/README-KO.md)

## Earlier workflow demo (previous Light UI)

The following 30-second recording demonstrates the previous preview's edit, save and compare workflow with a three-part fictional sample. It predates the v0.1.2-preview interface and drawing feature shown above.

[![Earlier BOMDesk workflow demo — previous Light UI, not v0.1.1-preview](docs/images/bomdesk-revision-demo-preview.gif)](https://raw.githubusercontent.com/EdwardMoon85/BOMDesk/main/docs/images/bomdesk-revision-demo.mp4)

[Watch the silent 30-second MP4](https://raw.githubusercontent.com/EdwardMoon85/BOMDesk/main/docs/images/bomdesk-revision-demo.mp4) · Synthetic data; animated preview sped up 2×.

## Build from source (optional)

Only developers building the application need the .NET 10 SDK. For the ready-to-run Windows preview, use the five steps above. To build from source, use Windows x64, the .NET 10 SDK and Windows Desktop Runtime.

From PowerShell:

```powershell
git clone https://github.com/EdwardMoon85/BOMDesk.git
cd BOMDesk
dotnet build Client/CertDesk.Client.csproj -c Release
```

For development and the fictional sample workflow below, start the built application with a separate database and preferences using the [isolated launch instructions](docs/BUILD.md). Do not import test data into your ordinary per-user database.

1. Open or create a BOM in the isolated development database.
2. Import the fictional [English sample BOM](samples/example-bom-en.csv).
3. Edit rows in a draft, save a revision, compare revisions, and export as CSV or XLSX.

For intentional normal local use only, launching the built executable without arguments opens your ordinary per-user database and saved preferences. Make a verified backup before opening an existing database with a newer source build. Keep active database files off network shares and synchronized folders. For shared work, configure the optional HTTPS server deliberately; local databases do not automatically synchronize.

## Documentation

- [English user guide](docs/README-EN.md) · [한국어 사용 안내](docs/README-KO.md)
- [Link and preview local drawings](docs/LOCAL-DRAWINGS.md)
- [Build from source](docs/BUILD.md)
- [CSV/XLSX headers and examples](docs/FILE-FORMAT.md)
- [Optional Windows HTTPS server](docs/COMPANY-EN.md) · [한국어 서버 안내](docs/COMPANY-KO.md)
- [Architecture](docs/DEVELOPMENT-STANDALONE.md) · [Verification and tests](docs/VERIFICATION.md)

## Roadmap

Planned: richer CAD previews and separately licensed integrations with installed CAD tools. No embedded CAD viewer or native SOLIDWORKS integration is bundled.

## License

BOMDesk is source-available under the [PolyForm Internal Use License 1.0.0](LICENSE). You may use and modify BOMDesk for your organization’s internal business operations under its terms. Redistribution or sale to others requires separate permission. This is not an open-source license; third-party components retain their own license terms. See [NOTICE](NOTICE).

## Scope

This is a Windows desktop source snapshot. Ordinary local use and the optional company login are bilingual; explicitly invoked historical linked-review tools may still use Korean labels. No real company data, credentials, signed installer or corporate deployment is included or claimed.

**by Edwardmoon85**
