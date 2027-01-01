# Local drawing links

In standalone mode, select a **saved BOM row**, open its **Documents** tab and choose **Drawing view**. Use **Link local file** to attach a reference. Linking does not copy, edit or upload the file.

- PDF, PNG and JPEG can be previewed inside BOMDesk. The file's identity, size and digest are rechecked. A replacement at the same pathname must be explicitly relinked.
- CAD files are not rendered by BOMDesk. **Open with installed viewer** opens the Windows chooser only after confirmation. It does not install software, validate dependencies or certify the drawing.
- Links belong to the saved row and do not pass to a new revision. Archived links are read-only. **Unlink** removes the reference, not the original file.
- A local database or backup can contain the full drawing pathname and digest. It does not contain the drawing bytes; review the backup before sharing it.
- Use an ordinary file on a fixed local drive. Network, removable, reparse-point and cloud placeholder locations are not supported. NTFS was tested on Windows x64. The ReFS identity branch has not been tested on a physical ReFS volume.
- PDF preview is limited to 1,000 pages and 64 MiB. Larger or unsupported files remain closed. Preview is not a metrology tool. External CAD viewer behavior has not been tested.

### Reproduce the regression checks

From a Windows x64 checkout with .NET 10 Desktop, supply a new, empty folder on a fixed NTFS volume, not a OneDrive or network folder:

```powershell
$qa = Join-Path $env:LOCALAPPDATA ("BOMDesk-DrawingQA-" + [guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $qa | Out-Null
dotnet run --project DrawingQA/DrawingQA.csproj -c Release -- --empty-dir "$qa"
```

The checks create their own two-color PDF, an oversized-page-count PDF and a temporary SQLite database in this folder. They do not open a user database, launch a CAD program or submit anything to a server.

### 한국어

독립 실행 모드에서 **저장한 BOM 행 → 문서 탭 → 도면 보기**를 선택합니다. 파일을 연결해도 원본을 복사하거나 업로드하지 않습니다. PDF와 PNG/JPEG는 프로그램 안에서 확인하고, CAD 도면은 확인 후 Windows에서 설치된 뷰어를 선택합니다. 새 리비전에는 도면 링크를 자동으로 복사하지 않습니다. 연결 해제는 원본 파일을 삭제하지 않습니다. 로컬 DB 백업에는 원본 대신 파일의 전체 경로와 해시가 들어갈 수 있으니 외부에 전달하기 전에 확인하세요.
