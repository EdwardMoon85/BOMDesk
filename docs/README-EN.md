# BOMDesk user guide

New profiles start in English with the dark theme. Switch to Korean (한국어) or English and Light/Dark at any time. Valid saved language and theme preferences are retained on restart. The main window footer displays by Edwardmoon85.

## Local use

### Run the portable v0.1.1 preview

1. Download the [Windows x64 ZIP](https://github.com/EdwardMoon85/BOMDesk/releases/download/v0.1.1-preview/BOMDesk-Windows-x64-FrameworkDependent-f84e1c2-r2-final.zip) and install the [Microsoft .NET 10 Windows Desktop Runtime (x64)](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) if needed. Choose **Run apps → .NET Desktop Runtime → Windows x64 installer**, not the SDK or plain .NET Runtime.
2. Choose **Extract all** in File Explorer to a fixed local folder and run `CertDesk.Client.exe`. Keep the application files together.
3. In the left **Tools** section, choose **Open sample BOM**. A fresh example has 18 fictional parts in R1. If the sample for your current language already exists, it opens the existing BOM; it is not reset. Switching the interface language may create a separate sample.
4. Choose **Edit BOM**, change the **Base frame** (FR-1001) quantity from 1 to 2 in the fresh sample, choose **Save revision**, enter a **Change reason** in the prompt, then choose **OK**.
5. Choose **Review changes** for R1 → R2 in the fresh example. R1 stays intact; for an existing sample, compare the newly saved revision with the preceding one.

Ordinary local use needs no server, account or Internet after setup. The runtime and optional company server are not bundled. This is an unsigned portable preview, not an installer; follow Windows and workplace security policies and do not bypass warnings or protections. Check the ZIP's SHA-256 against the [release notes](https://github.com/EdwardMoon85/BOMDesk/releases/tag/v0.1.1-preview); the checksum verifies file integrity, not a digital signature. Developers building the client from source can instead follow [BUILD.md](BUILD.md).

### Local workspace

- Normal local use requires no login or web service. Its per-user SQLite database is under LocalApplicationData/BOMDesk/data, or an installation can supply an explicit local data path. Do not place an active database on a network share or synchronized folder.
- Import the fictional [English example CSV](../samples/example-bom-en.csv), or open the built-in sample. Select a BOM/project at left; search/edit the spreadsheet grid, add/remove/reuse parts in a draft, and explicitly save with a revision reason or discard. A stale simultaneous save is rejected without overwriting another revision; review and reapply as appropriate. The previous revision remains readable.
- Select **Review changes** to compare the selected saved revision with its immediate predecessor in the main workspace. Filter changed, added, removed, review-needed or unchanged keys, search both versions, and select a row to inspect exact before/after values. Open comparison for the separate report window, or compare two local files. In local file comparisons, Not provided identifies an omitted optional column and Blank identifies a present empty cell. Export BOM writes the whole saved BOM, not the filtered view. File headers and reversible Type codes follow the selected language, but all other stored values remain intact. See FILE-FORMAT.md.
- Use XLSX for identifiers with leading zeros or long part numbers. Third-party spreadsheet applications may reinterpret CSV text. Existing file limits and formula/macro and ambiguous-workbook protections remain.
- Use the local Backup panel to create a verified snapshot. Restore to a new local file/site and verify before disposing of old data. Binary rollback is not database rollback.
- Different computers' local databases are separate. Choose explicitly configured HTTPS server mode for authorized shared work; see COMPANY-EN.md. There is no automatic fallback, copying or synchronization.

This source snapshot does not claim signed installer, real corporate deployment, accounts, or access to actual company data. Respect Windows security and your organization's policies.
