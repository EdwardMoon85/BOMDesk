# BOMDesk user guide

New profiles start in English with the dark theme. Switch to Korean (한국어) or English and Light/Dark at any time. Valid saved language and theme preferences are retained on restart. The main window footer displays by Edwardmoon85.

## Local use

### Run the portable v0.1.8-preview

1. Download the [Windows x64 ZIP](https://github.com/EdwardMoon85/BOMDesk/releases/download/v0.1.8-preview/BOMDesk-Windows-x64-FrameworkDependent-be33d9bf-v0.1.8-preview.zip) and install the [Microsoft .NET 10 Windows Desktop Runtime (x64)](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) if needed. Choose **Run apps → .NET Desktop Runtime → Windows x64 installer**, not the SDK or plain .NET Runtime.
2. Choose **Extract all** in File Explorer to a fixed local folder and run `CertDesk.Client.exe`. Keep the application files together.
3. In a confirmed empty workspace, choose **Open sample BOM** in the center. The same action remains in **Tools** on the left. A fresh example contains 18 fictional parts in R1. If the current-language sample already exists, it opens without resetting it. If readback is pending after creation, choose **Refresh**. Switching the interface language may create a separate sample.
4. Choose **Edit BOM**, change the **Base frame** (FR-1001) quantity from 1 to 2 in the fresh sample, choose **Save revision**, enter a **Change reason** in the prompt, then choose **OK**.
5. Choose **Review changes** for R1 → R2 in the fresh example. R1 stays intact; for an existing sample, compare the newly saved revision with the preceding one.

Ordinary local use needs no server, account or Internet after setup. The runtime and optional company server are not bundled. This is an unsigned portable preview, not an installer; follow Windows and workplace security policies and do not bypass warnings or protections. Check the ZIP's SHA-256 against the [release notes](https://github.com/EdwardMoon85/BOMDesk/releases/tag/v0.1.8-preview); the checksum verifies file integrity, not a digital signature. Developers building the client from source can instead follow [BUILD.md](BUILD.md).

### Upgrading

The new preview opens the existing per-user local database. Create a verified database backup before upgrading, and retain original drawing files separately. Returning to an earlier executable is not a database rollback.

v0.1.4 improved catalog search on current revisions and Local Notes review status, and added guards for incompatible revision/source-drawing schema objects before backup publication or migration. v0.1.5 retains these checks and avoids repeated migration backups when reopening valid databases with mixed-case optional table names. Genuine older compatible databases still migrate as required. Preserve the original database if an incompatibility is reported. The current preview retains those checks. Compact backup actions and Close stay reachable while the explanation scrolls; the shortened database path displays its full value on hover. No-op Local Notes changes do not write a new row version. A stale catalog search failure cannot replace the status of a newer result.

### Local workspace

- Normal local use requires no login or web service. Its per-user SQLite database is under LocalApplicationData/BOMDesk/data, or an installation can supply an explicit local data path. Do not place an active database on a network share or synchronized folder.
- Import the fictional [English example CSV](../samples/example-bom-en.csv), or open the built-in sample. Select a BOM/project at left; search/edit the spreadsheet grid, add/remove/reuse parts in a draft, and explicitly save with a revision reason or discard. A stale simultaneous save is rejected without overwriting another revision; review and reapply as appropriate. The previous revision remains readable.
- Select **Review changes** to compare the selected saved revision with its recorded immediate predecessor in the main workspace. R1 has no earlier revision. If the previous revision cannot be verified, refresh and retry; failed revalidation clears a stale comparison for the same BOM. A successful retry now reports the verified revision pair and exact difference count instead of a stale failure notice. Filter changed, added, removed, review-needed or unchanged keys, search both versions, and select a row to inspect exact before/after values. Open comparison for the separate report window, or compare two local files. A malformed local BOM file is rejected without showing a comparison for that file pair. The notice identifies the selected filename and suggests a correction; a prior verified saved-revision view is preserved. Successful local-file comparison reports its actual difference count separately. Any saved-receipt readback warning retains priority. Export comparison writes all comparison groups into a separate 16-column report, with generated captions in the selected language and original source values unchanged. This report is not the nine-column BOM exchange format. In local file comparisons, Not provided identifies an omitted optional column and Blank identifies a present empty cell. Export BOM writes the whole saved BOM, not the filtered view. File headers and reversible Type codes follow the selected language; the nine canonical BOM fields are preserved. CSV and XLSX do not contain revision history, local notes, drawing links or quantity issue diagnostics. Use a database backup to retain them. See [file format and repeated rows](FILE-FORMAT.md).
- Use XLSX for identifiers with leading zeros or long part numbers. Third-party spreadsheet applications may reinterpret CSV text. If import reports invalid UTF-8, save the CSV as UTF-8 and retry. If the detected XLSX BOM header contains formulas, replace them with literal header text. Existing file limits and formula/macro and ambiguous-workbook protections remain.
- Use the local Backup panel to create a verified snapshot. Restore to a new local file/site and verify before disposing of old data. Binary rollback is not database rollback.
- Different computers' local databases are separate. Choose explicitly configured HTTPS server mode for authorized shared work; see COMPANY-EN.md. There is no automatic fallback, copying or synchronization.

### Local drawing links

Available in this preview in standalone local mode.

- Open a saved BOM, finish or discard any draft edit, and select one saved part row. Open **Documents → Drawing view → Link local file**. Choose a PDF, PNG or JPEG, then **Preview**. The drawing fits the available window by default. Choose **Full preview size** to scroll the rendered preview, or **Fit page** to see it all. PDF pages use the Previous/Next page controls; these display controls do not change the original.
- Links belong to the selected saved revision and row. Archived links are read-only. A new revision does not inherit the drawing link. Replacing a link or choosing **Unlink** does not edit or delete the file. If the initial check reports a missing saved path, restore the original file at that location and retry; active revisions can instead be explicitly relinked. Stale or invalid archived links cannot be opened.
- Use an ordinary file on a fixed local drive. The active file is not copied or uploaded. Database backups can contain the full pathname and digest, not the drawing bytes; review backups before sharing them and save original drawings separately.
- **Open with installed viewer** allows explicit selection of a compatible installed Windows app for supported CAD formats. No SOLIDWORKS/eDrawings viewer or SDK is included. Company-server mode does not offer local drawing links.
- See the [local drawing guide](LOCAL-DRAWINGS.md) for limits and validation scope. Actual PDF paging, PNG/JPEG rendering and oversized-image preview scaling were tested with generated files on Windows x64 NTFS. Physical ReFS and particular external CAD apps remain unverified.

This source snapshot does not claim signed installer, real corporate deployment, accounts, or access to actual company data. Respect Windows security and your organization's policies.
