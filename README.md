# BOMDesk

**Bill of materials management for Windows** · by Edwardmoon85

BOMDesk is a desktop workspace for equipment and project bills of materials. Its default mode stores data directly in a local SQLite database; no HTTP listener, background service, company account or Internet connection is needed. An optional explicitly configured HTTPS mode supports shared workspaces.

## Quick start

1. On Windows x64, install the .NET 10 SDK and Windows Desktop Runtime. Follow [build from source](docs/BUILD.md).
2. Open the desktop application. New or invalid language preferences default to English; valid saved English or Korean preferences are retained.
3. Create, import, search, edit and save BOM revisions. Try the fictional [English sample BOM](samples/example-bom-en.csv), or open the built-in example.
4. Compare saved revisions and export the whole saved BOM. Old revisions stay intact; conflicting saves do not overwrite another edit.
5. Select English/Korean and light/dark independently. Imports accept both languages regardless of display language; exports use the selected language's column headers and reversible Type codes.

## Documentation

- [English user guide](docs/README-EN.md) · [한국어 사용 안내](docs/README-KO.md)
- [File format and examples](docs/FILE-FORMAT.md)
- [Optional company-server mode](docs/COMPANY-EN.md) · [선택형 회사 서버](docs/COMPANY-KO.md)
- [Build](docs/BUILD.md) · [Development architecture](docs/DEVELOPMENT-STANDALONE.md) · [Verification and tests](docs/VERIFICATION.md)

## Scope

The workspace supports up to 10,000 rows per BOM with guarded file, cell and text limits. Use a fixed local database location, not an active shared or synchronized disk. The source snapshot does not bundle a signed installer, previous private releases, accounts, certificates or real company data. Compatibility assembly and API identifiers remain for data and client interoperability. Some explicitly invoked historical linked-review tools retain Korean labels; normal local UI and company login are bilingual.

Author: **Edwardmoon85**
