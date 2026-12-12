# 净界工具箱

弹窗拦截、文件粉碎、右键管理、文件解除占用，四件事放在一个 Windows 小工具里。

## 当前版本

- 版本：1.0.2
- 平台：Windows 10 / 11，x64
- 运行时：.NET 8（绿色版与安装版均为自包含，不要求目标机另装 .NET）
- 界面：中文，纯黑深色为默认，可切浅色
- 签名：未使用代码签名证书，首次运行可能触发 SmartScreen 提示

## 功能

### 弹窗拦截

- 常驻后台，WinEvent 实时监听窗口显示与前台切换。
- 独立“选取弹窗”功能：把窗口隐藏后，用鼠标直接点选屏幕上的目标窗口。
- 可按程序名、窗口标题、窗口类名建立拦截规则。
- 智能识别小工具弹窗、置顶弹窗、广告标题；默认跳过浏览器与系统外壳窗口。
- 托盘提供开关、打开主界面与退出。

### 文件粉碎

- 支持文件、文件夹、多选与拖放。
- 粉碎前可自动解除占用；发现占用进程时先提示，再请求正常关闭。
- 随机数据覆写后改名删除；默认 1 遍，优先速度。
- 文件夹递归处理，并在完成后清理空目录。
- 粉碎前有明确确认框，成功后显示处理文件数与字节数。

### 文件解除占用

- 使用 Windows Restart Manager 查询占用文件的进程。
- 显示进程名、路径与进程类型。
- 结束进程前有确认提示；普通进程优先正常关闭，再按需强制结束。
- 从右键菜单进入时自动查询，不需要再手动点一次“查询占用”。

### 右键管理

- 在文件、文件夹右键菜单中加入“净界粉碎”和“净界解除占用”。
- 右键管理页按“文件和文件夹 / 桌面”分类，显示可管理项数量。
- 文件与文件夹的同名菜单项合并显示，一个开关同时作用于两处注册。
- 每一项可直接开关；开关状态即时写入注册表。
- 设置页可分别开关“净界粉碎”和“净界解除占用”两个快捷入口。
- 关闭只隐藏，不删除用户原有菜单项；可恢复。
- 列表中的名称优先取系统本地化字符串，其次用内置词典翻译，图标取自注册表登记的实际图标来源。

## 清理右键入口

右键项写在 `HKCU\Software\Classes` 下，指向可执行文件的绝对路径，**不会随文件夹删除而消失**。

移动或删除程序前，任选一种方式清理：

```powershell
JingJieToolbox.exe --cleanup      # 清理右键入口与开机自启
```

- 托盘菜单 → “移除右键入口”
- 设置 → 右键菜单 → 关掉两个开关

程序启动时会自动删除指向已不存在路径的旧入口，所以移动目录后重新运行一次即可。安装版卸载器会自动调用 `--cleanup`。

## 运行方式

### 绿色版

1. 解压 `JingJieToolbox-Portable-1.0.2.zip`。
2. 运行 `JingJieToolbox.exe`。
3. 数据保存在程序目录下的 `data` 文件夹，可整体搬走。

### 安装版

1. 运行 `JingJieToolbox-Setup-1.0.2.exe`。
2. 按向导完成安装。默认安装位置由安装器决定，权限为默认用户级/管理员安装。
3. 安装器可选择创建桌面快捷方式与开机启动任务。

## 命令行

```text
JingJieToolbox.exe --shred "文件或文件夹路径"
JingJieToolbox.exe --unlock "文件或文件夹路径"
JingJieToolbox.exe --background
JingJieToolbox.exe --cleanup
```

- `--shred`：打开粉碎页并预填目标，仍需在界面确认。
- `--unlock`：打开解除占用页并自动查询。
- `--background`：后台启动，配合开机启动使用。
- `--cleanup`：清理右键菜单集成与开机启动项，供卸载器调用。

## 安全边界

- 本工具面向普通用户级文件操作，不安装内核驱动，不修改系统服务。
- 粉碎是不可逆操作。SSD 开启 TRIM 后，随机覆写不能保证物理闪存单元被擦除；请只对确认不再需要的文件使用。
- 解除占用会结束普通进程；系统进程、关键进程与自身进程会被跳过。
- 右键菜单集成写在当前用户注册表，不需要管理员权限；部分系统级菜单扩展的开关仍可能请求管理员权限。
- 程序不上传文件、不联网、不记录用户操作内容。

## 开发与构建

```powershell
# 需要 .NET 8 SDK
dotnet build 'JingJie.sln' -c Debug -v:minimal

dotnet run --project 'tests\JingJie.Tests\JingJie.Tests.csproj' -c Release

dotnet publish 'src\JingJie.App\JingJie.App.csproj' `
  -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true `
  -p:PublishReadyToRun=false -p:DebugType=None -p:DebugSymbols=false `
  -o 'dist\portable-publish'
```

安装包需要 Inno Setup 6，把 `ISCC.exe` 加入 PATH 后执行：

```powershell
iscc 'installer\JingJieToolbox.iss'
```

也可以直接跑 `build\build.ps1`，它会依次执行测试、发布、组装绿色版并编译安装包。

产物：

- `dist\绿色版\JingJieToolbox.exe`
- `dist\JingJieToolbox-Portable-1.0.2.zip`
- `dist\JingJieToolbox-Setup-1.0.2.exe`

## 参考

右键管理的交互与注册表处理方式参考 [ContextMenuManager](https://github.com/BluePointLilac/ContextMenuManager)（GPLv3）；文件粉碎与占用检测的思路参考同类开源粉碎工具（MIT）。仅作行为与架构参考，当前实现为独立代码，不复制第三方源码与图标资源，本仓库也不包含这些项目的代码。

## 许可

本工具为个人开发工具，未附带商业代码签名。使用前请先在不重要的测试文件上验证。
