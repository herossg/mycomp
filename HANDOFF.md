# MyComp 인수인계

## 프로젝트 개요

MyComp는 Windows 11 환경에서 사용하는 C# WinForms GUI 프로그램입니다.

주요 기능:

- 로컬 폴더 트리와 파일 목록 표시
- 선택 파일을 모듈별 원격 경로로 전송
- SSH/SFTP 또는 TELNET/FTP 방식 지원
- 전송 후 모듈별 스크립트 실행
- 터미널 출력 구문 강조
- 하단 로그 출력 및 자동 스크롤
- 설정 창에서 모듈, 원격 경로, 스크립트, 강조 규칙 편집

## 기술 스택

- C#
- Windows Forms
- .NET Framework 4.8 대상 (`net48`)
- NuGet 패키지
  - FluentFTP 53.0.2
  - SSH.NET 2025.1.0
  - System.Text.Json 9.0.10

## 주요 파일

- `myComp.sln`: 솔루션 파일
- `MyCompApp/MyCompApp.csproj`: 프로젝트 설정
- `MyCompApp/Program.cs`: 앱 시작점
- `MyCompApp/Form1.cs`: 메인 화면, 파일 탐색, 전송, SSH/TELNET 실행, 로그 출력
- `MyCompApp/AppSettings.cs`: 설정 모델 및 JSON 저장/로드
- `MyCompApp/SettingsForm.cs`: 설정 화면
- `AGENTS.md`: 개발 요구사항

## 최근 변경 사항

- 대상 프레임워크를 `.NET 9`에서 `.NET Framework 4.8`로 변경
- 배포 파일 용량 감소
- .NET Framework 호환을 위해 일부 API 변경
  - `ApplicationConfiguration.Initialize()` 제거
  - `StringSplitOptions.TrimEntries` 대체
  - `Math.Clamp` 대체
  - C# range slicing 대체
  - `Control.Invoke(Action)` 형태를 호환 방식으로 변경
- 하단 로그창에 새 메시지가 들어올 때 자동으로 맨 아래로 스크롤되도록 변경
- 배포용 zip 생성: `MyComp-net48-deploy.zip`

## 다른 PC에서 작업 시작하기

```powershell
git clone https://github.com/herossg/mycomp.git
cd mycomp
dotnet restore
dotnet build myComp.sln
```

Visual Studio를 사용하는 경우:

1. Visual Studio 2022를 설치합니다.
2. `.NET Framework 4.8 targeting pack` 또는 `.NET desktop development` 워크로드가 필요합니다.
3. `myComp.sln`을 엽니다.
4. `MyCompApp` 프로젝트를 시작 프로젝트로 설정하고 실행합니다.

## 배포 파일 만들기

```powershell
dotnet publish MyCompApp\MyCompApp.csproj -c Release -o MyCompApp\bin\Release\net48\publish
```

실행에 필요한 파일은 `publish` 폴더의 `.exe`, `.config`, `.dll` 파일입니다.
`*.pdb` 파일은 디버깅용이므로 일반 배포에는 필요 없습니다.

배포 zip을 다시 만들려면:

```powershell
$publish = Resolve-Path 'MyCompApp\bin\Release\net48\publish'
$zip = Join-Path (Resolve-Path '.') 'MyComp-net48-deploy.zip'
if (Test-Path $zip) { Remove-Item -LiteralPath $zip -Force }
$files = Get-ChildItem -LiteralPath $publish -File | Where-Object { $_.Extension -ne '.pdb' }
Compress-Archive -LiteralPath $files.FullName -DestinationPath $zip -CompressionLevel Optimal
```

## 설정 저장 위치

프로그램 설정은 저장소가 아니라 사용자별 AppData에 저장됩니다.

```text
%APPDATA%\MyCompApp\settings.json
```

따라서 다른 PC에서 처음 실행하면 기본 설정이 생성됩니다. 서버 IP, 계정, 모듈별 원격 경로, 스크립트는 설정 화면에서 다시 확인해야 합니다.

## 주의 사항

- 현재 저장소에는 빌드 출력물 `bin/`, `obj/`를 커밋하지 않습니다.
- `MyCompApp.csproj.user`, `.claude/` 같은 로컬 사용자 파일도 커밋하지 않습니다.
- 빌드는 성공하지만 nullable 관련 경고가 남아 있습니다. 실행에는 문제 없지만 향후 유지보수 시 정리하면 좋습니다.
- 비밀번호는 설정 파일에 저장되므로, 실제 운영 비밀번호가 들어간 `settings.json`은 GitHub에 올리지 마세요.

