# 定时播放 timer-player

<img src="assets/icon-512.png" width="96" alt="图标">

Windows 上「到点自动播放音视频」的小工具。单文件 exe，不依赖 VLC、ffmpeg 或任何第三方播放器，拷到任何 Windows 机器上双击就能用。

![platform](https://img.shields.io/badge/platform-Windows%207%2B-FF8A00)
![runtime](https://img.shields.io/badge/.NET%20Framework-4.0%2B-FF8A00)

## 它解决什么问题

店里开门音乐、学校上下课铃、展厅循环宣传片、工厂午休广播……这些场景通常只需要「每天固定时间，把某个文件夹里的音视频放一遍」。用现成的音乐软件做不到免登录、免广告、开机自启、到点自动放，用任务计划直接调播放器又会弹窗、会留一堆进程。

这个工具把两者接了起来：**GUI 里配好任务 → 自动写入 Windows 任务计划 → 到点由系统唤起 exe → 播完自己退出，不留残余。**

## 功能

- **媒体库即文件夹**：exe 同级目录下的 `媒体库\` 就是默认播放源，递归扫描子目录，音视频混排
- **不填就播整个文件夹**：任务的「指定播放」留空 = 播放媒体库全部；选了某个文件夹或单个文件才按指定的来
- **顺序 / 随机 / 随机一首** 三种播放方式
- **多个时间点**：一个任务可以挂 `08:30,12:00,17:30` 多个时刻
- **重复规则**：每天 / 工作日 / 每周指定星期 / 仅一次
- **时长与音量**：到点播 N 分钟后自动停（0 = 整段放完），音量 0–100
- **全屏播放**：视频任务可选全屏
- **开机自启**：右上角一键开关（写 `HKCU\...\Run`，不需要管理员权限），开机后静默驻留托盘，双击图标即可打开主界面
- **便携**：配置存在 exe 同目录的 `tasks.tsv`（UTF-8，制表符分隔），换电脑把整个文件夹拷走即可；换机后在 GUI 点「重建任务」把计划任务重新写一遍
- **不离线不联网**：纯本地，无网络请求、无账号

![主界面](assets/screenshot.png)

## 下载

不想自己编译就下现成的：

**[下载最新发布包](https://github.com/dosing-xu/timer-player/releases/latest)**（约 51 KB，含 exe + 说明 + 空的 `媒体库\`）

解压到任意文件夹，双击 `定时播放.exe` 就能用。历史版本见 [Releases](https://github.com/dosing-xu/timer-player/releases)。

> 包里不带音乐文件，音视频请自己放进 `媒体库\`。

## 快速开始

1. 下载或自行编译得到 `定时播放.exe`，放进一个文件夹（路径不要含中文和空格更稳）
2. 把音视频丢进同级的 `媒体库\`
3. 双击 exe → 新建任务 → 填时间 → 保存（会自动登记到任务计划程序）
4. 到点自动播放；播放记录写在 `play.log`

详细说明见 [使用说明.md](使用说明.md)。

## 从源码编译

需要 Windows 自带的 .NET Framework 4.0+（Win7 及以上都有），不需要装 Visual Studio。

```powershell
.\build.ps1
```

脚本会调用 `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`，把 `src\*.cs` 编成带图标的单文件 exe（约 145 KB）。

> 注意：`csc.exe` 的 `/out:` 不接受带空格或中文的路径，脚本会自动把源码复制到临时目录编译，再把产物拷回当前目录。

## 目录结构

```
timer-player\
├─ src\
│  ├─ core.cs      # 任务模型、tsv 读写、任务计划 XML 生成、命令行解析
│  ├─ player.cs    # 音频 MediaPlayer / 视频 MediaElement，播放列表与自动跳过
│  └─ ui.cs        # 主窗口、新建任务对话框、命令行各分支入口
├─ assets\app.ico  # 编译时嵌入 exe 的图标
├─ build.ps1
├─ 使用说明.md
└─ README.md
```

## 命令行

GUI 之外也能直接用，方便脚本化或调试：

```
定时播放.exe --dir "D:\music" --order seq|shuffle|one
定时播放.exe --play "D:\a.mp4"
定时播放.exe --playmulti "a.mp3|b.mp4"
定时播放.exe --add "开门音乐" "" "08:30,12:00" daily "1,2,3" 30 60 seq
定时播放.exe --remove "开门音乐"
定时播放.exe --rebuild
定时播放.exe --dialog
```

`--add` 的第 2 个参数是播放目标，传空字符串表示媒体库整个文件夹。

## 实现要点

- 界面用 WinForms，播放用 WPF 的 `MediaPlayer`（音频）和 `MediaElement`（视频），都走 Windows 自带的媒体组件（WMP 解码链）
- 计划任务用 `schtasks /create /xml` 写入 `\定时播放\` 文件夹，`LogonType=InteractiveToken`、`WakeToRun=true`、`MultipleInstancesPolicy=IgnoreNew`，每个时间点一个 `<CalendarTrigger>`
- 播放失败自动跳过下一首；硬超时用计时器切断，避免某个文件卡死拖住整轮播放
- 配色：主色 `#FF8A00`，表头 `#FFF0DA`，描边 `#FFD7A8`

## 已知限制

- 只支持 `.NET Framework` 能解码的格式（mp3/wav/wma/m4a/aac/flac/ogg/ape、mp4/mkv/avi/mov/wmv/flv/ts/webm/m4v/mpg/mpeg），HEVC、AV1 等编码取决于系统是否装了对应解码器
- 依赖任务计划的「交互式登录」账户，锁屏可以播，注销/未登录不播
- 任务计划的创建/删除需要管理员权限，普通权限下 GUI 会提示失败
- 只在 Windows 11 24H2 上做过实测；Win7/10 未逐项验证

## 许可

未附加开源许可证，作者保留权利。可自由下载、使用、修改自用；如需再分发请注明来源。
