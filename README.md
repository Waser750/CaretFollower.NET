# CaretFollower.NET

[한국어](docs/README.ko.md) · [简体中文](docs/README.zh-CN.md) · [Video (MP4)](docs/orbit.mp4) · [MIT](LICENSE)

Position a small window beside the **text insertion point** on Windows. Read the caret rectangle alone, or use the optional typing session and placement helpers to make an overlay appear on first input, glide as the caret moves and disappear on Enter.

![Orbit glides beside the insertion point, follows a line break, waits when focus changes and hides on Enter](docs/orbit.gif)

The recording shows **Orbit**, a standalone WinForms example with two local text boxes. Try Home, End, Shift+Enter, Tab and Enter. Drag the orange ball to adjust the gap.

## Build and run

Use Windows 10 or 11, .NET Framework 4.8, the .NET 8 SDK and Windows PowerShell 5.1. The first restore needs NuGet access or a cached copy of the .NET Framework reference assemblies.

```powershell
dotnet build CaretFollower.sln -c Release -m:1
.\tests\bin\Release\net48\Tests.exe
.\demo\bin\Release\net48\Orbit.exe
```

Reference [src/CaretFollower.csproj](src/CaretFollower.csproj) from a .NET Framework 4.8 project, or use the built `src/bin/Release/net48/CaretFollower.dll`. During build, [Import-Uia.ps1](src/Import-Uia.ps1) generates COM declarations from the Windows UI Automation type library under `obj`. The compiler embeds the declarations it uses.

## Read geometry

Create one monitor per host and dispose it on shutdown. Supply a process ID to limit sampling to that process when it is in the foreground. Omit the ID for the current foreground application across processes. Use a DPI-aware host.

```csharp
using CaretFollower;
using System.Diagnostics;

// Keep the monitor alive between frames.
var monitor = new CaretMonitor(Process.GetCurrentProcess().Id);

// In a UI timer, after the first background sample arrives
var sample = monitor.Latest;
if (sample != null)
    Debug.WriteLine($"{sample.Source} {sample.Bounds}");

// On shutdown
monitor.Dispose();
```

`Latest` is a nonblocking snapshot. A missing, stale or out-of-focus result is null. Coordinates are screen pixels. WPF applications should convert the target point to their window's device-independent units.

## Follow only while typing

Use one [FollowSession](src/FollowSession.cs) on the UI thread. Feed it events from the host's existing input handling. Keep the same monotonic clock for input and frame updates.

```csharp
var clock = Stopwatch.StartNew();
var session = new FollowSession();

void OnTextInput() => session.Input(CaretMonitor.ForegroundWindow,
    InputKind.Text, clock.ElapsedMilliseconds);

void OnReturn(bool modified, bool? composing) => session.Input(
    CaretMonitor.ForegroundWindow,
    modified ? InputKind.ModifiedEnter : InputKind.Enter,
    clock.ElapsedMilliseconds, composing);

CaretSample? OnFrame() => session.Update(
    CaretMonitor.ForegroundWindow, monitor.Latest, clock.ElapsedMilliseconds);
```

- Call `OnTextInput` on real input, including a paste or the start of composition. Ignore navigation keys. Plain Enter ends the session unless it commits an IME composition. Modified Enter keeps following.
- Pass the IME state **before** the key commits. If unavailable, pass null and use `Letter` for possible unmodified spelling letters, `Backspace` to shorten the spelling, `CancelComposition` for Escape and `Text` for candidate selection. The optional Simplified Chinese heuristic consumes at most one commit Enter per spelling. Very fast input or stale provider data can fool it.
- Call `Reset()` on known focus changes. The session also checks window and editor identity, tolerates 110 ms of missing geometry, and waits up to 500 ms for a first sample.
- When `OnFrame()` returns null, hide the overlay or restore the host's saved position. Otherwise call [Placement.Target](src/Placement.cs) with the caret, overlay size, monitor work area and offset. The offset goes from the caret's top right to the overlay's bottom left. The helper flips near edges, then clamps. Pass the result to `Placement.Glide` with frame time in milliseconds. Pass null as the previous point to snap on first appearance.

[Orbit's source](demo/Program.cs) wires these pieces together, including IME messages and a non-activating overlay.

## How positioning works

1. [GetGUIThreadInfo](https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-getguithreadinfo) and ClientToScreen locate a native caret.
2. A dedicated MTA worker checks [UI Automation caret ranges](https://learn.microsoft.com/windows/win32/api/uiautomationclient/nf-uiautomationclient-iuiautomationtextpattern2-getcaretrange) or a single collapsed selection. Wide line rectangles are rejected.
3. For a focused, non-password edit with a collapsed selection and inactive or missing UIA geometry, the reader checks the visible MSAA `OBJID_CARET` on the top-level window against the editor bounds.

**Privacy.** The library requests geometry, focus, control and composition metadata. It never calls text retrieval APIs, installs keyboard hooks, stores typed characters, or uses the network. Orbit handles only its own fields. Standard password indicators are checked on a best-effort basis. A host handling sensitive input should disable monitoring there.

**Coverage.** The demo was exercised on Windows with native WinForms fields. A separate Edge test observed moving UIA selections in input, textarea and contenteditable controls and no caret on a button. The console suite checks state and placement with synthetic samples. Custom editors, applications running at higher privilege, mixed-DPI setups and IME providers can behave differently. The MSAA fallback and IME heuristic need app-specific testing. A slow provider can delay readings. Hosts should offer an off switch.

This independent implementation includes no third-party desktop pet application, skin or installer.
