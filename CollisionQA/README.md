# Draft collision regression

Run on Windows with a .NET SDK that targets .NET 10 Windows Desktop. From the repository root in PowerShell:

```powershell
$settings = Join-Path ([IO.Path]::GetTempPath()) ("bomdesk-qa-" + [Guid]::NewGuid().ToString("N"))
dotnet run --project CollisionQA/CollisionQA.csproj -- $settings
```

Pass a fresh, absolute path that does not exist. Existing files or directories are refused. The test creates the real WPF window and raises its Save button event without showing a window. An in-memory repository supplies existing, cancelled, and newly created outcomes. A separate generated SQLite database in the fresh directory exercises two real editor windows saving consecutive revisions. No operational database or company service is involved. It checks the typed draft, current project, navigation and status text; it does not click through the modal dialog. Exit code 0 means all checks passed.

Readback checks cover delayed lists, duplicate identities, list/snapshot failures, an unexpected snapshot identity, manual selection and a later refresh. They verify that a refresh never resubmits the write.

Revision readback also covers a second operator saving R3 before the first operator refreshes R2. R2 remains readable but archived: only its exact ID is shown; refresh never silently selects R3 or repeats the write.

File-import tests read a generated CSV in the fresh settings folder. They dispatch the actual Import button for new, existing, historical, cancelled, failed, mismatched and delayed results. No existing files are opened.

Navigation tests use the same real WPF controls with a synthetic repository. Project/revision changes are staged until an exact snapshot has been read and validated. Failed reads, including during cancellation of a new draft, preserve the last confirmed view and any draft rows. Retry succeeds without an unintended write. Refreshing the requested archived revision never silently opens the first unrelated latest BOM. No existing database or file is used.

Revision-pair tests operate through the actual WPF review button and comparison controls, with an isolated synthetic repository. They verify that an archived R1 cannot compare; unordered R3 history selects only its recorded R2 parent; mismatched or ambiguous parents and incompatible snapshots never publish a comparison or metric. They do not open a modal comparison, external file picker, operational database, or server.

Draft-state tests use the same hidden WPF controls and in-memory saved R1 fixture in English and Korean. They verify raw quantity edit and exact revert, clean and dirty captions, disabled Save and no revision-reason prompt or repository write after the revert, add/delete identity preservation, and conservative raw-text changes. An existing test-only prompt callback records any unexpected prompt without opening a native modal. These tests do not certify native keyboard, file-picker or production database behavior.

Row-transaction model tests exercise the actual DraftPart IEditableObject API: exact nine raw values, repeated BeginEdit, row cancellation/change notifications, accepted draft retention, other-row isolation and blank new-row identity. They open no realized WPF editor or native keyboard/file-picker, and do not write a repository; actual cell/row UI cancellation is verified separately.

Multiline storage tests call the actual local import/revision storage API against separate generated SQLite DBs inside the isolated QA directory. They cover retained LF/CRLF source text, effective drawing and unavailable quantity issue preservation, and rejection without DB-byte changes for new/edited controls, malformed persisted text (NUL/invalid UTF-8) and stale row versions. They do not use an operational database, company network, realized WPF editor or native file picker.

Raw-copy storage tests use the same generated SQLite fixture helpers. They verify that another row's edit, an explicit replacement on a retained source row, a hidden malformed root title, SaveOne, and data beyond the first 128 retained rows cannot silently discard persisted source bytes. They check that rejection leaves the original database byte-identical; explicit row omission and valid exact Unicode/copying across 130 rows continue to work. They include bounded synthetic hidden-NUL and invalid UTF-8 values only, and never access an existing user database.

History-successor storage tests build real consecutive revisions in separate synthetic databases, then change only generated revision numbers to exercise a numbered gap and a malformed lowered head. They verify historical read-only status, explicit conflict without database-byte changes, the exact latest head and valid new revision, and preservation of the former conservative no-save behavior. They never inspect or renumber existing databases. Realized WPF, physical input and company networking are outside this test.

Source-notice storage tests verify the exact structured source-integrity token only on malformed retained rows or root titles (including SaveOne); unrelated invalid input, version conflicts and valid revisions keep their ordinary status and no source-mismatch token. Each rejected generated fixture preserves original database bytes. These are shared storage API assertions only, not HTTP, live WPF or real company/network behavior.

XLSX coordinate tests use tiny generated in-memory workbooks and the actual loaded decoder in both legacy and import modes. They verify exact canonical output from valid sparse, implicit and repeated-part rows, and reject conflicting or duplicate worksheet addresses, descending physical row numbers and out-of-range row or column coordinates. These are decoder assertions only, not an actual file picker, database import, live WPF or company/network test.

Local Notes raw integrity tests call the actual shared notes storage API on separate generated SQLite databases. They verify typed rejection and unchanged DB bytes for hidden-NUL/invalid UTF-8 source fields, stale/archived row versions, missing original drawing overlays and ignored updates, while preserving ordinary edits, legacy review aliases, multiline Unicode and unrelated raw BOM/overlay fields. These are shared storage assertions only, not native modal, picker or company network verification.

Reserved-marker tests invoke the actual loaded-product database classifier and standalone guard on eight generated marker-only SQLite files. The reserved table is protected independently of ASCII identifier case or marker contents, while ordinary unrelated tables and views keep their existing classification. Each fixture is checked for byte preservation. No actual company service, credentials, account/role logic, live network, user database or application operation is tested.

Worksheet notice contract tests extend the existing in-memory XLSX coordinate fixtures with exact typed classification for every coordinate guard, unchanged generic and formula-header classification, and the central comparison notice mapping. Untagged exception text cannot select a specialized notice. These are decoder/notice contract assertions only, not realized WPF, native file-picker, or operational data checks.

Catalog projection tests use separate generated SQLite fixtures and the actual shared storage API. They verify exact ordered seven-field catalog values, selected malformed raw text and effective source drawing refusal (including a second batch and an explicitly selected out-of-limit row), unchanged database bytes, and normal current-only/limit/search behavior. They never open an operational database, a live modal or company/network service; separate realized native UI and fake HTTP tests cover the user-facing notices.

Catalog presentation tests materialize the actual item template in a non-window ContentPresenter using fictional rows and the generated settings root. They check seven distinct localized one-way field bindings and accessibility name properties, exact bounded tooltip contents, known type display without source mutation, separator and blank fields, a 999-character drawing, and single-line display markers for eight hard breaks with original text preserved. These are template component checks, not actual modal layout, popup scrolling, physical input, screen-reader, CSV acceptance of all control characters, operational database or network certification.

Same-name collision identity tests use fresh generated local SQLite fixtures and the actual shared storage API. They verify that a normal revision and a distinct independent project can legitimately have the same name, the rejected ordinary import returns exact separate IDs and creation metadata, each ID resolves its own family/revision/rows, and a valid alias does not overwrite either. A bounded 31-entry synthetic historical fixture verifies the existing newest-30 result and More flag. Rejected attempts preserve source DB bytes. These are storage identity tests only; realized chooser labels, native file picker, remote company networking and operational data are not tested.
