# 선택형 Windows HTTPS 서버

일반 BOMDesk는 로컬 SQLite로 로그인·서버가 필요 없습니다. 승인된 조직에서 여러 PC가 BOM을 공유할 때만 서버 모드를 구성합니다. 클라이언트 및 서버는 Windows x64를 사용하며 서버에는 Windows SQLite와 ASP.NET Core 10 Runtime이 필요합니다.

빌드한 Server.exe를 승인된 Windows 서비스 계정으로 실행하고 새로운 전용 로컬 경로에서 초기화합니다.

    Server.exe --bom-admin <새로운 절대 경로> init
    Server.exe --bom-admin <절대 서비스 경로> list

관리자 명령: account <id> create|nocreate, rotate <id>, revoke <id>, grant <id> <기존 BOM family id> reader|editor|none, creation <id> create|nocreate, backup backup-<이름>.sqlite, check-backup backup-<이름>.sqlite, restore-new backup-<이름>.sqlite <새 절대 경로>. 개인 키는 생성·교체 시 한 번 표시되며 DB에는 해시만 저장됩니다. 새 사이트 복원 시 이전 키는 폐기되므로 권한을 다시 발급합니다.

승인된 IT가 service.json, server.crt, server.key 및 파일 권한을 따로 설정합니다. 기본은 루프백이며 승인된 주소·포트·인증서를 확인합니다. 와일드카드 주소로 공개하거나 서버 개인 키를 클라이언트에 복사하지 마세요.

    Server.exe --bom-service <절대 서비스 경로>

클라이언트에서 [사내 서버 별도 연결]을 선택하거나 --bom-company 옵션으로 실행한 뒤 승인된 HTTPS 주소와 개인 키를 입력하세요. Windows TLS 신뢰 또는 승인된 공개 서버 인증서 핀을 확인하며 HTTP로 자동 전환하지 않습니다. BOM family별 읽기·편집 권한과 등록 권한을 별도로 관리합니다. 저장 충돌·단절·권한 취소 시 안전하게 저장을 차단합니다. 로컬 및 서버 DB를 자동 복사·병합·전환하지 않습니다.

과거 연결 검토 도구는 일반 로컬/회사 HTTPS와 분리되어 있습니다. 별도 실행 시 새 일반 설정 파일을 사용하고 이전 비공개 설정을 자동 복사하지 않습니다. 과거 HTTP 서버는 CERTDESK_DB로 명시한 경로에서만 실행되고 기존 DB를 추정하지 않습니다.

이 소스에는 실제 회사 설정, 자료, 계정, 개인 키, 서명 설치판이 없습니다. 실제 LAN/계정/TLS/운영 배포는 IT와 별도 검수합니다.
