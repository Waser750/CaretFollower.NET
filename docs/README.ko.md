# CaretFollower.NET

[English API guide](../README.md) · [데모 영상](orbit.mp4) · [MIT 라이선스](../LICENSE)

Windows에서 글자를 입력하는 위치를 따라 작은 창을 움직이는 .NET Framework 4.8 라이브러리입니다. 텍스트 커서의 화면 좌표만 가져오거나, 입력을 시작할 때 표시하고 Enter를 누르면 숨기는 동작까지 사용할 수 있습니다.

![두 입력란에서 텍스트 커서를 따라가는 원형 캐릭터](orbit.gif)

## 실행 방법

Windows 10 또는 11에서 .NET Framework 4.8, .NET 8 SDK, Windows PowerShell 5.1이 필요합니다. 저장소 최상위 폴더에서 다음 명령을 실행하세요.

```powershell
dotnet build CaretFollower.sln -c Release -m:1
.\tests\bin\Release\net48\Tests.exe
.\demo\bin\Release\net48\Orbit.exe
```

첫 번째 입력란에 글자를 입력한 뒤 Home과 End를 눌러 보세요. Shift+Enter로 줄을 바꿔도 계속 따라갑니다. Tab으로 옆 입력란으로 이동하면 다시 입력할 때까지 기다립니다. 주황색 공을 드래그하면 커서와의 간격을 조절할 수 있습니다.

## 앱에 연결하기

- `CaretMonitor`는 별도 스레드에서 Win32, UI Automation, MSAA를 사용해 커서의 화면 좌표를 확인합니다. 프로세스 ID를 지정하면 해당 앱이 활성화되었을 때만 동작합니다.
- `FollowSession`에는 앱이 이미 처리하는 입력 이벤트를 전달합니다. 글자를 조합하는 중에 Enter를 눌렀다면 조합을 확정하기 직전의 상태를 전달해 주세요.
- `Placement`는 화면 가장자리를 고려해 위치를 정하고 움직임을 부드럽게 만듭니다.

[예제 코드](../demo/Program.cs)는 자체 입력란에서만 동작합니다. 전역 키보드 후크를 설치하지 않으며 입력 내용을 수집하거나 전송하지 않습니다. 편집기나 입력기에 따라 커서 위치와 조합 상태를 정확히 알 수 없는 경우가 있습니다. 한국어 IME 환경에서는 별도 확인이 필요합니다.
