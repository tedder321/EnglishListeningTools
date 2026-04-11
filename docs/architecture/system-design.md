# ListenUp — 系统架构（与当前实现对齐）

## 1. 概述

**ListenUp** 是 **Windows WPF** 本地英语精听播放器：**LibVLCSharp** 负责解码与显示；**SRT/VTT** 解析与可选 **FFmpeg/ffprobe** 抽取内封文本字幕；**练习流** 在内存中按阶段切换倍速；**SQLite** 仅保存 **最近打开的媒体路径**；**画面底部遮挡条**（`Popup`）用于盖住硬字幕。

---

## 2. 技术栈

| 层级 | 选型 |
|------|------|
| 运行时 / UI | .NET 10（`net10.0-windows`）、WPF |
| MVVM | CommunityToolkit.Mvvm（源生成器） |
| 播放 | VideoLAN.LibVLCSharp.WPF + LibVLC Windows 运行时 |
| 字幕解析 | 手写 SRT/VTT 解析（`ListenUp/Subtitle`） |
| 内封字幕 | 进程调用便携 `ffmpeg`/`ffprobe`（`ListenUp/ffmpeg`，复制到输出目录） |
| 本地数据 | Microsoft.Data.Sqlite，`%LocalAppData%\ListenUp\listenup.db` |

---

## 3. 解决方案与目录

- 入口：`ListenUp/ListenUp.csproj`（WPF）。
- 便携 FFmpeg：内容在 `ListenUp/ffmpeg/`，通过 `csproj` `Content` + `CopyToOutputDirectory` 复制到 `$(OutDir)ffmpeg\`。

```
ListenUp/
├── App.xaml / App.xaml.cs
├── MainWindow.xaml / MainWindow.xaml.cs   # 布局、遮挡 Popup 定位、快捷键
├── ViewModels/
│   ├── MainViewModel.cs                   # 核心：播放、字幕、菜单、遮挡
│   ├── MainViewModel.*.cs                 # 分文件：练习、字幕、持久化等
│   ├── PracticeProfileEditVm.cs
│   ├── PracticePhaseEditVm.cs
│   └── RecentMediaItemVm.cs
├── Domain/
│   ├── SubtitleCue.cs
│   ├── PracticeProfile.cs / PracticePhase.cs
│   ├── PracticePlaybackRates.cs
│   └── PracticeProfileValidation.cs
├── Subtitle/
│   ├── SrtParser.cs / VttParser.cs
│   ├── SubtitleFileLoader.cs
│   └── EmbeddedSubtitleExtractor.cs       # FFmpeg 抽轨
├── Media/
│   └── FfmpegPaths.cs                     # 解析 exe 路径（基目录 / 输出目录）
├── Practice/
│   └── PracticeFlowEngine.cs              # 整片结束 → 下一阶段
├── Persistence/
│   ├── AppDataPaths.cs
│   ├── ListenUpDatabase.cs                # 建库、recent_media 表
│   └── RecentMediaRepository.cs
└── ffmpeg/
    ├── README.txt
    ├── ffmpeg.exe
    └── ffprobe.exe
```

---

## 4. 运行时数据流

### 4.1 打开媒体

1. `MainViewModel` 调用 LibVLC `Media` / `Play`。
2. 尝试 **同名 `.srt`/`.vtt`**（`SubtitleFileLoader.TryFindDefaultSubtitlePath`）。
3. 若用户选择 **抽取内封字幕**：`EmbeddedSubtitleExtractor` 调 `ffprobe` 列轨、`ffmpeg` 输出临时 SRT，再经 `SubtitleFileLoader.LoadFromPath` 解析。
4. 成功则填充 `SubtitleCues`，右侧 **字幕文本** Tab 绑定为拼接纯文本；失败则提示，不阻断播放。

### 4.2 练习流

- **PracticeFlowEngine**：持有当前 `PracticeProfile`（内存默认「精听流」）；`MediaPlayer.EndReached` 时若处于练习态则 **前进阶段** 并 `ApplyPracticePhase`（名称 + 倍速）；全部阶段完成后回调结束。
- **不写入数据库**；配置随进程结束丢失。

### 4.3 字幕遮挡

- `MainWindow` 中 `Popup` + 半透明 `Border` 锚在 `VideoView` 底部；`CustomPopupPlacementCallback` / `UpdateSubtitleOcclusionLayout` 与窗口尺寸、遮挡高度百分比同步；`AllowsTransparency`、`StaysOpen`，条带 `IsHitTestVisible="False"` 以穿透点击。

### 4.4 持久化

- **ListenUpDatabase**：打开/创建 `listenup.db`，迁移版本 1：`recent_media(path, opened_at_utc)`。
- **RecentMediaRepository**：插入/查询/修剪最多 10 条；失效路径在打开时移除。

---

## 5. UI 结构（摘要）

- **顶栏**：文件（打开媒体/字幕、内封抽取、最近、导出字幕、退出）、设置（数据文件夹、说明）。
- **主区**：`VideoView`。
- **底栏**：播放控制、倍速、音量、**字幕遮挡** 开关与高度、右侧栏折叠。
- **右侧 `TabControl`**：**播放设置**（练习阶段列表）、**字幕文本**（纯文本 + 导出）。

---

## 6. 非目标 / 已移除

- **无生词本、无点词、无 IVocabularyService**。
- **练习配置与生词本不入库**；数据库仅最近媒体。
- 早期文档中的「三 Tab（含生词本）」「字幕区勾选显示」等已不适用；以本文档与 `docs/specs/mvp-spec.md` 为准。

---

## 7. 扩展注意点

- 新增持久化：扩展 `ListenUpDatabase` 迁移与对应 Repository，在 `MainViewModel` 生命周期内显式调用。
- 内封位图字幕：需 OCR 或外部工具链，当前未实现。
