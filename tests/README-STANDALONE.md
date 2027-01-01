# Standalone synthetic regression

Build the desktop directly from source in a writable Windows x64 development directory with a .NET 10 SDK and Windows Desktop targeting packs; see [Build from source](../docs/BUILD.md). No previous binary package is required for the following source-based tests. Paste these commands into an authorized PowerShell prompt from the repository root. Use a new, short local test folder on a fixed drive for each run. These are prompt commands; do not change the execution policy to run them:

```powershell
dotnet build Client/CertDesk.Client.csproj -c Release
if ($LASTEXITCODE -ne 0) { throw "Client build failed." }
$dll = (Resolve-Path .\Client\bin\Release\net10.0-windows\CertDesk.Client.dll).Path
# Use a short, writable local parent on a fixed drive; change this path only if needed.
$base = $env:LOCALAPPDATA
$qa = Join-Path $base ("BOMDesk-QA-" + [Guid]::NewGuid().ToString("N"))
if (Test-Path -LiteralPath $qa) { throw "Choose a new test folder." }
New-Item -ItemType Directory -Path $qa -ErrorAction Stop | Out-Null

# LanguageQA and CollisionQA need paths that do not exist yet.
dotnet run --project LanguageQA/LanguageQA.csproj -c Release -- $dll (Join-Path $qa "language")
if ($LASTEXITCODE -ne 0) { throw "LanguageQA failed." }
dotnet run --project CollisionQA/CollisionQA.csproj -c Release -- (Join-Path $qa "collision")
if ($LASTEXITCODE -ne 0) { throw "CollisionQA failed." }

# DrawingQA instead requires a pre-created, empty directory.
$drawing = Join-Path $qa "drawing"
New-Item -ItemType Directory -Path $drawing -ErrorAction Stop | Out-Null
dotnet run --project DrawingQA/DrawingQA.csproj -c Release -- --empty-dir $drawing
if ($LASTEXITCODE -ne 0) { throw "DrawingQA failed." }
```

- [LanguageQA](README-LANGUAGE.md) checks the matching actual Client DLL, localized UI and generated file exchange on synthetic data. Retain its JSON result and screenshots in the generated folder.
- [CollisionQA](../CollisionQA/README.md) exercises real WPF save, import, navigation and revision-pair controls, direct draft-model rollback, and generated local SQLite source-preservation checks. It does not automate a native file picker or certify physical keyboard input.
- DrawingQA exercises generated drawing metadata, schema and storage fixtures; it is not an actual external CAD-viewer certification.

If a nested generated fixture reports `SQLite 14: unable to open database file`, choose a shorter writable local parent on a fixed drive and use a new QA folder. See the path guidance in [Build from source](../docs/BUILD.md). Do not reuse the failed output or change system security settings.

An exit code of 0 means the selected suite passed. These source-level suites are not a verification of a separately downloaded ZIP or a full production test. Do not reuse an output directory or point the tests at your normal preferences, a real BOM database or a company server.

Additional payload-bound acceptance scripts require a separately verified new candidate kit and its exact manifest. Some historical native captures additionally require an authorized synthetic helper and fixed-reference workbook, supplied with BOMDESK_QA_HELPER_DIR and BOMDESK_QA_WORKBOOK. Prior private binaries, helper and fixture files are not included here. Do not run against real user data or company systems.
