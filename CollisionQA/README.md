# Draft collision regression

Run on Windows with a .NET SDK that targets .NET 10 Windows Desktop. From the repository root in PowerShell:

```powershell
$settings = Join-Path ([IO.Path]::GetTempPath()) ("bomdesk-qa-" + [Guid]::NewGuid().ToString("N"))
dotnet run --project CollisionQA/CollisionQA.csproj -- $settings
```

Pass a fresh, absolute path that does not exist. Existing files or directories are refused. The test creates the real WPF window and raises its Save button event without showing a window. An in-memory repository supplies existing, cancelled, and newly created outcomes. No operational database or company service is involved. It checks the typed draft, current project, navigation and status text; it does not click through the modal dialog. Exit code 0 means all checks passed.

Readback checks cover delayed lists, duplicate identities, list/snapshot failures, an unexpected snapshot identity, manual selection and a later refresh. They verify that a refresh never resubmits the write.
