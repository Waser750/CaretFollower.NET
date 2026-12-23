# CaretFollower.NET

[英文 API 文档](../README.md) · [演示视频](orbit.mp4) · [MIT 许可证](../LICENSE)

让 Windows 上的小窗口跟随文字插入光标。可以只取坐标，也可以接入首次打字显示、换行跟随、回车隐藏和屏幕边缘避让。

![小球跟随文字光标移动，切换输入框后等待重新打字](orbit.gif)

## 运行演示

在 Windows 10 或 11 上使用 .NET Framework 4.8、.NET 8 SDK 和 Windows PowerShell 5.1。在仓库根目录执行以下命令。

```powershell
dotnet build CaretFollower.sln -c Release -m:1
.\tests\bin\Release\net48\Tests.exe
.\demo\bin\Release\net48\Orbit.exe
```

在第一个输入框打字，再按 Home、End 移动光标。Shift+Enter 换行时小球会继续跟随，单按 Enter 隐藏。Tab 切换输入框后需要重新打字。拖动小球可调间距。

## 接入自己的应用

- `CaretMonitor` 在独立线程查询 Win32、UI Automation 和 MSAA。传入进程 ID 可限定采样范围，省略时可跨进程读取前台窗口的光标位置。
- `FollowSession` 由宿主提供输入事件。优先传递回车前的输入法组字状态。无法取得时可使用简体中文拼音推断，快速输入或无障碍接口返回旧状态时可能误判。
- `Placement` 计算屏幕内的目标位置并平滑移动。坐标以屏幕像素表示，WPF 宿主需要换算到自己的坐标系。

[演示程序](../demo/Program.cs)只响应自身输入框。库不安装全局键盘钩子，不读取文本内容，不联网。自绘编辑器、混合缩放和不同输入法需要单独验证。此项目只提供独立组件，不包含任何第三方桌宠程序或皮肤。
