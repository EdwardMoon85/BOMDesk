# BOMDesk user guide

New profiles start in English with the dark theme. Switch to Korean (한국어) or English and Light/Dark at any time. Valid saved language and theme preferences are retained on restart. The main window footer displays by Edwardmoon85.

## Local use

- Windows x64 with .NET 10 Windows Desktop Runtime. Build the desktop client as described in BUILD.md. Start it directly or use a separately verified kit if provided.
- Normal local use requires no login or web service. Its per-user SQLite database is under LocalApplicationData/BOMDesk/data, or an installation can supply an explicit local data path. Do not place an active database on a network share or synchronized folder.
- Import the fictional [English example CSV](../samples/example-bom-en.csv), or open the built-in sample. Select a BOM/project at left; search/edit the spreadsheet grid, add/remove/reuse parts in a draft, and explicitly save with a revision reason or discard. A stale simultaneous save is rejected without overwriting another revision; review and reapply as appropriate. The previous revision remains readable.
- Select **Review changes** to compare the selected saved revision with its immediate predecessor in the main workspace. Filter changed, added, removed, review-needed or unchanged keys, search both versions, and select a row to inspect exact before/after values. Open comparison for the separate report window, or compare two local files. In local file comparisons, Not provided identifies an omitted optional column and Blank identifies a present empty cell. Export BOM writes the whole saved BOM, not the filtered view. File headers and reversible Type codes follow the selected language, but all other stored values remain intact. See FILE-FORMAT.md.
- Use XLSX for identifiers with leading zeros or long part numbers. Third-party spreadsheet applications may reinterpret CSV text. Existing file limits and formula/macro and ambiguous-workbook protections remain.
- Use the local Backup panel to create a verified snapshot. Restore to a new local file/site and verify before disposing of old data. Binary rollback is not database rollback.
- Different computers' local databases are separate. Choose explicitly configured HTTPS server mode for authorized shared work; see COMPANY-EN.md. There is no automatic fallback, copying or synchronization.

This source snapshot does not claim signed installer, real corporate deployment, accounts, or access to actual company data. Respect Windows security and your organization's policies.
