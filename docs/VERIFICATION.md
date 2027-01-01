# Verification

Previous isolated Windows tests on synthetic data established direct-local operation, 1k/5k/10k BOM handling, immutable revisions, concurrent-save protection, safe file limits, exact-value exports, backup/restore, language/theme combinations and explicitly configured loopback TLS. They are not a verification of every future build.

LanguageQA exercises actual language preferences, file aliases, author footer, direct local DB and WPF UI. See [test instructions](../tests/README-LANGUAGE.md). A fresh package must have its own verified digest before running package-bound tests. No real company deployment, live credentials or signed installer are claimed.

## Revision workspace update — Debug validation

The latest private Windows x64 Debug build completed 72 targeted checks for omitted optional columns versus blank cells across CSV/XLSX, both directions and both locales, plus 54 revised workspace checks, 60 retained UI checks, four explicit-theme preference checks and four restart checks (194 total) on fictional data. Separate CSV and XLSX exports matched across 243 cells. The updated UI screenshots are from that actual build. A new public Release binary must be built and verified separately; these results do not certify an older download, a company deployment, network service, CAD integration or a new backup/restore run.

## v0.1.1-preview — Published Release verification

The [published release notes](https://github.com/EdwardMoon85/BOMDesk/releases/tag/v0.1.1-preview) report that the Windows x64 Release build passed 194 actual WPF checks and 22 independent startup, reopen and database checks, with 243 CSV/XLSX export cells matching. These are the recorded release results; this section does not represent a new native test run.

- Source: [v0.1.1-preview commit](https://github.com/EdwardMoon85/BOMDesk/commit/f84e1c2d8d335754ee2272c7ae25fed4e24defe7) (`f84e1c2d8d335754ee2272c7ae25fed4e24defe7`).
- Package: [`BOMDesk-Windows-x64-FrameworkDependent-f84e1c2-r2-final.zip`](https://github.com/EdwardMoon85/BOMDesk/releases/download/v0.1.1-preview/BOMDesk-Windows-x64-FrameworkDependent-f84e1c2-r2-final.zip) (365,282 bytes).
- ZIP SHA-256: `39942c7c0ff15e9068332cef451186429620703c580c13ec3c4467bceda12ac4` (also reported by GitHub for the uploaded asset).

This is a framework-dependent, unsigned portable preview. Install the [Microsoft .NET 10 Windows Desktop Runtime (x64)](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) on Windows x64 if needed, extract all files, and run `CertDesk.Client.exe`. Ordinary local use requires no SDK, account or server. A matching checksum verifies the archive's integrity, not a digital signature or publisher identity. The reported checks do not certify a company deployment, network service, CAD/SOLIDWORKS integration or a new backup/restore run.

## v0.1.2-preview — Release verification

- Source: `b60d5e5b38f1ea5844e8fc65dc066cdb5fd5d5a1`.
- Package: [`BOMDesk-Windows-x64-FrameworkDependent-b60d5e5b-v0.1.2-preview.zip`](https://github.com/EdwardMoon85/BOMDesk/releases/download/v0.1.2-preview/BOMDesk-Windows-x64-FrameworkDependent-b60d5e5b-v0.1.2-preview.zip) (393,080 bytes).
- ZIP SHA-256: `f7284e9b3eb66068236944568b2b8ac1e703fad9aa47ddf684373bc1da69faea`.
- Windows x64 portable, unsigned, framework-dependent .NET 10 Windows Desktop Runtime (x64). The .NET SDK is not required to run this client.
- Full WPF Release build: Client, CollisionQA and DrawingQA built in Windows x64 Release with 0 warnings and 0 errors, using SDK 10.0.403 and the verified Microsoft win-x64 apphost pack 10.0.14.
- Save/readback, drawing storage and actual WPF preview regression: 183/183 checks passed both before packaging and against the exact extracted runtime: 105 save/import/navigation checks, 14 generated drawing/storage checks and 64 actual WPF drawing interactions.
- Packaged executable checks: The extracted CertDesk.Client.exe returned exit code 0 in --bom-local-check mode on a synthetic SQLite database. Actual drawing UI tests used the exact extracted DLL in a separate, non-input Windows desktop; a full packaged executable GUI startup was not certified.
- ZIP extraction: 13/13 archived files matched after extraction and after testing; the internal release manifest covers 11 payload files, and SHA256SUMS.txt covers those files plus the manifest. The executable and managed DLL are x64, the package is unsigned, and the managed DLL contains no CodeView record. The official .NET 10.0.14 host-pack license/third-party notices and exact apphost template were verified.

All tests described here used isolated generated data. Actual WPF drawing checks loaded the exact DLL from the extracted package in a separate non-input desktop; they are not a test of every picker or external viewer. No real company deployment, network service, physical ReFS, external CAD viewer compatibility or signed installer is certified.

## v0.1.3-preview — Release verification

- Source: `1736ba7f504accda02ad6b01ea48a1c5cfc3da79`.
- Package: [`BOMDesk-Windows-x64-FrameworkDependent-1736ba7f-v0.1.3-preview.zip`](https://github.com/EdwardMoon85/BOMDesk/releases/download/v0.1.3-preview/BOMDesk-Windows-x64-FrameworkDependent-1736ba7f-v0.1.3-preview.zip) (393,465 bytes).
- ZIP SHA-256: `a079223eced5d124df16c1bb0685f7650b16d84a48f5afc5976c8aa95502e4fd`.
- Windows x64 portable; unsigned framework-dependent .NET 10 Windows Desktop Runtime (x64). SDK 10.0.403, verified Microsoft host pack 10.0.14; application assembly 1.0.0.0 and file version 0.1.3.0.
- Four isolated Windows Release projects built with 0 warnings and 0 errors. The 204 native checks passed before packaging and against the exact extracted runtime: 105 save/import/navigation, 24 drawing/schema, 64 actual WPF drawing interactions, and 11 normal legacy-migration checks.
- The incompatible optional drawing table fixtures cover missing columns, missing part reference, a view in place of a table, and an incorrect primary key type. Each is rejected before migration changes or a migration backup is made. Valid current and old-without-table fixtures remain accepted. This is not a check of every SQL constraint, default or column type.
- The normal migration fixture originated in the earlier released client. The original database remained unchanged; verified copy/backup, exact ID/value readback, legacy drawing-reference backfill, reopen and restore-to-new behavior were checked on generated data.
- The packaged executable separately returned exit code 0 for a valid generated SQLite database in --bom-local-check mode and code 12 for four incompatible schema fixtures, without changing their bytes. The 64 WPF checks used the extracted DLL on a separate, non-input desktop; a full packaged executable GUI startup was not certified.
- Archive/extraction and post-test hashes matched all 13 files. The internal manifest covers 11 payload files and the checksum list covers those files plus the manifest. x64 PE identity, unsigned status, managed CodeView absence, exact official host-pack notices/template and known private-path markers were checked.

All tests used isolated generated data. No company/production deployment, network service, external CAD viewer, physical ReFS volume, signed installer or production backup/restore certification is claimed. The v0.1.2 screenshots in the main README remain historical UI evidence; no new interface change is represented by this patch.

## v0.1.4-preview — Release verification

- Source: [v0.1.4-preview commit](https://github.com/EdwardMoon85/BOMDesk/commit/d030093017af1bf6af7a7da5829e0d4d61e76fda) (`d030093017af1bf6af7a7da5829e0d4d61e76fda`), tree `bf7033fa220347e6aef9647f963e6e762b5ce15b`.
- Package: [`BOMDesk-Windows-x64-FrameworkDependent-d030093-v0.1.4-preview.zip`](https://github.com/EdwardMoon85/BOMDesk/releases/download/v0.1.4-preview/BOMDesk-Windows-x64-FrameworkDependent-d030093-v0.1.4-preview.zip) (393,922 bytes).
- ZIP SHA-256: `30ed4255d24aecfe80e7e08d39b8639596b57dedadf79e86853e241be87eb95f`.
- Windows x64 portable, unsigned, framework-dependent .NET 10 Windows Desktop Runtime (x64). SDK 10.0.403; verified Microsoft host pack 10.0.14; installed test Desktop Runtime 10.0.14. Application assembly version 1.0.0.0, native apphost and managed file version 0.1.4.0; both product versions include the exact source commit.
- Actual native Release build completed with 0 warnings and 0 errors. Pre-package regression: **204/204** (105 save/import/navigation, 24 drawing/schema, 64 actual WPF preview and 11 normal legacy-migration checks).
- The exact extracted runtime passed **424/424**: the same 204 categories rerun, plus 48 actual WPF import, 75 actual WPF Local Notes, 36 actual WPF catalog, 32 exact loaded-assembly backup API and 29 packaged EXE outcome checks. The pre-package 204 are not added to the extracted total. All tests used isolated generated fixtures; no actual user or company DB was used.
- Catalog and import checks cover active-revision search results, ordering and permissions, malformed header/encoding rejection, and valid nine-column samples. Local Notes preserves canonical review status and localized selection, including legacy aliases for display. Backup validation rejects incompatible reserved revision/source-drawing schema objects without overwriting the original file; valid old databases and compatible additive schema remain supported. The existing drawing-schema guard is retained. These are scoped format and regression tests, not exhaustive validation of every SQL constraint.
- Known limitation: on Windows, one generated valid database with mixed-case optional table names reopened successfully but made an extra pre-migration backup (count 1 to 2); active database SHA-256 was unchanged. This release does not change migration-detection naming logic.
- Independent static archive verification: 28/28 curated integrity/allowlist checks and 17/17 supplementary version/receipt/semantic checks. Two sets of 15 deliberately malformed synthetic archive copies were correctly rejected. These negative tests are not part of the 424 native checks. All 13 archived-stage/extracted files matched; manifest verified 11 payload members and SHA256SUMS covered 12 records. Exact source LICENSE/NOTICE/sample and official 10.0.14 notices were checked; both PE version resources were verified, the binaries are x64 and unsigned, managed CodeView is absent, and bounded private marker scans found no known markers. The earlier released ZIP remains unchanged.

Actual WPF tests ran against the exact extracted DLL in an isolated non-input desktop. The packaged executable outcome checks are separate; no GUI picker interaction, production database backup/restore, company-server or network deployment, physical ReFS, external CAD viewer, signed installer or certification of all user environments is implied. The v0.1.3 workflow demo in the README is historical footage, not a v0.1.4 recording.
