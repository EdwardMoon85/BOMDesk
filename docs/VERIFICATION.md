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
