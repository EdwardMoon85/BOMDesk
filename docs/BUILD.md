# Build from source

Use a writable Windows x64 development directory, .NET 10 SDK and installed Windows Desktop targeting packs. From the source root:

    dotnet build Client/CertDesk.Client.csproj -c Release
    dotnet build Server/Server.csproj -c Release
    dotnet build LanguageQA/LanguageQA.csproj -c Release

Open the built desktop client directly (no earlier binary package is required):

    .\Client\bin\Release\net10.0-windows\CertDesk.Client.exe

Normal startup uses the application's per-user local SQLite database and saved preferences. For isolated development, use a fresh explicit local database path and preference directory. Start the separately configured HTTPS service only in an approved environment, as described in COMPANY-EN.md.

The retained compatibility package-manager source is intended for a separately assembled hash-verified installer kit, not a prerequisite to run from source. No previous binary package is shipped in this checkout. Any separately assembled new package needs its own exact digest and verification. Do not disable Windows application security or use real customer systems during development.
