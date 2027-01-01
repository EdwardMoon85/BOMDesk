# Build from source

Use a writable Windows x64 development directory, .NET 10 SDK and installed Windows Desktop targeting packs. From the source root:

    dotnet build Client/CertDesk.Client.csproj -c Release
    dotnet build Server/Server.csproj -c Release
    dotnet build LanguageQA/LanguageQA.csproj -c Release

For development and testing, start in an isolated workspace before opening the ordinary per-user database. No earlier binary package is required. Paste the following commands into an authorized PowerShell prompt. They create a fresh local folder and use both the explicit `--bom-local` database and the separate preferences directory; a PowerShell script file is not required. Do not change the computer's execution policy to run development commands.

```powershell
# Use a short, writable local parent on a fixed drive; change this path only if needed.
$base = $env:LOCALAPPDATA
$root = Join-Path $base ("BOMDesk-Development-" + [Guid]::NewGuid().ToString("N"))
if (Test-Path -LiteralPath $root) { throw "Choose a new development folder." }
New-Item -ItemType Directory -Path $root -ErrorAction Stop | Out-Null
$db = Join-Path $root "synthetic.sqlite"
$exe = (Resolve-Path .\Client\bin\Release\net10.0-windows\CertDesk.Client.exe).Path
$old = [Environment]::GetEnvironmentVariable("BOMDESK_REVIEW_SETTINGS", "Process")
try {
    $env:BOMDESK_REVIEW_SETTINGS = Join-Path $root "preferences"
    Start-Process -FilePath $exe -ArgumentList @("--bom-local", ('"{0}"' -f $db)) -Wait
} finally {
    [Environment]::SetEnvironmentVariable("BOMDESK_REVIEW_SETTINGS", $old, "Process")
}
```

Use a short, writable local folder on a fixed drive rather than a deeply nested or network location. SQLite initialization creates temporary database and journal filenames that can be longer than the final file; if a generated fixture reports `SQLite 14: unable to open database file`, try a new shorter local folder rather than reusing the failed folder or changing Windows security settings. The development database and preferences are separate from ordinary user state; leave them in the generated folder for inspection. For source-based synthetic tests and the distinct fresh-directory requirements, see [Standalone regression](../tests/README-STANDALONE.md).

For normal local use only, start `Client\bin\Release\net10.0-windows\CertDesk.Client.exe` without arguments; that mode opens the application's per-user local SQLite database and saved preferences. Start the separately configured HTTPS service only in an approved environment, as described in [Company service](COMPANY-EN.md).

The retained compatibility package-manager source is intended for a separately assembled hash-verified installer kit, not a prerequisite to run from source. No previous binary package is shipped in this checkout. Any separately assembled new package needs its own exact digest and verification. Do not disable Windows application security or use real customer systems during development.
