# Local drawing links

In standalone mode, select a **saved BOM row**, open its **Documents** tab and choose **Drawing view**. Use **Link local file** to attach a reference. Linking does not copy, edit or upload the file.

- PDF, PNG and JPEG can be previewed inside BOMDesk. The default fitted view contains the whole rendered page without enlarging a smaller image. Switch to **Full preview size** to scroll detail, then **Fit page** to return. These controls change display size, not the decoded bitmap, file, or measurement scale. The file's identity, size and digest are rechecked. Changed file bytes or size require explicit relinking.
- CAD files are not rendered by BOMDesk. **Open with installed viewer** opens the Windows chooser only after confirmation. It does not install software, validate dependencies or certify the drawing.
- Links belong to the saved row and do not pass to a new revision. Archived links are read-only. **Unlink** removes the reference, not the original file. Opening Local Notes and leaving its effective values unchanged does not increase the row version or invalidate a previously linked drawing; Save is disabled if no effective change exists. A genuine edit still follows the current identity and row-version guards. If original local notes cannot be verified, a rejected save does not itself change the row version or original drawing record. Your entered edits remain available; check a known-good backup.
- If the initial file check reports a missing saved path, restore the original file to its saved location and retry. For an active revision, you may instead explicitly relink. Archived links cannot be relinked; stale or invalid archived links cannot be opened. Other file identity and access checks remain in effect. In compact layouts with long item names or document values, scroll the relevant detail area to reach the anchored Drawing action. Long identity titles in the drawing and notes windows can scroll without moving their action buttons off-screen.
- A local database or backup can contain the full drawing pathname and digest. It does not contain the drawing bytes; review the backup before sharing it.
- Use an ordinary file on a fixed local drive. Network, removable, reparse-point and cloud placeholder locations are not supported. NTFS was tested on Windows x64. The ReFS identity branch has not been tested on a physical ReFS volume.
- PDF, PNG and JPEG source files are limited to 64 MiB. PDF preview accepts up to 1,000 pages and renders within 1,280 × 1,600 pixels. PNG/JPEG source dimensions must be at most 16,000 pixels per side and 32 million pixels total; the preview is scaled to at most 1,600 pixels per side.
- External types are limited to 256 MiB: .sldprt/.sldasm/.slddrw, .eprt/.easm/.edrw, .step/.stp, .dxf/.dwg. The file/header guard is not a CAD authenticity check. Preview is not a dimensional verification tool.
- Actual Windows x64 NTFS QA checked a two-page synthetic PDF, PNG and JPEG at 180 × 120, scaling 2,000 × 200 images to 1,600 × 160, and rejection of a truncated PNG. Physical ReFS and external CAD applications were not tested.

### Reproduce the regression checks

From a Windows x64 checkout with .NET 10 Desktop, supply a new, empty folder on a fixed NTFS volume, not a OneDrive or network folder:

```powershell
$qa = Join-Path $env:LOCALAPPDATA ("BOMDesk-DrawingQA-" + [guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $qa | Out-Null
dotnet run --project DrawingQA/DrawingQA.csproj -c Release -- --empty-dir "$qa"
```

The checks create their own two-color PDF, an oversized-page-count PDF and a temporary SQLite database in this folder. They do not open a user database, launch a CAD program or submit anything to a server.

### 한국어

독립 실행 모드에서 **저장한 BOM 행 → 문서 탭 → 도면 보기**를 선택합니다. 파일을 연결해도 원본을 복사하거나 업로드하지 않습니다. PDF와 PNG/JPEG는 프로그램 안에서 확인하고, CAD 도면은 확인 후 Windows에서 설치된 뷰어를 선택합니다. 처음에는 창에 맞춰 도면 전체를 보여주며 **미리보기 원본 크기**와 **페이지 맞춤**으로 표시 크기를 바꿀 수 있습니다. 새 리비전에는 도면 링크를 자동으로 복사하지 않습니다. 연결 해제는 원본 파일을 삭제하지 않습니다. 로컬 메모의 실제 저장값이 바뀌지 않으면 행 버전은 증가하지 않고 도면 연결도 불필요하게 무효화되지 않습니다. 실제 수정 시 기존 행 버전 및 파일 무결성 검사를 따릅니다. 기존 로컬 참고 기록의 원본을 검증할 수 없어 저장이 거부되면 해당 작업으로 행 버전이나 원본 도면 기록이 변경되지 않습니다. 입력한 내용은 화면에 유지됩니다. 검증된 백업을 확인하세요. 초기 검사에서 연결 경로를 찾을 수 없다고 나오면 원본을 저장된 위치에 복원하고 다시 확인하세요. 현재 개정은 직접 다시 연결할 수 있지만 과거 개정은 읽기 전용이며 연결 정보가 유효하지 않으면 파일을 열 수 없습니다. 로컬 DB 백업에는 원본 대신 파일의 전체 경로와 해시가 들어갈 수 있으니 외부에 전달하기 전에 확인하세요. 품명·도면 값이 긴 경우 상세 영역을 스크롤하고, 좁은 창에서도 도면 보기와 메모 버튼을 사용할 수 있습니다. 긴 제목은 스크롤됩니다.
