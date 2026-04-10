# ListenUp - System Design

## 1. 架构目标与技术选型

### 架构目标
- 与 `docs/specs/mvp-spec.md`（ListenUp）对齐：**LibVLCSharp 媒体内核**、**自定义多阶段播放流**、**字幕全文/导出/点词入本**、**右侧可折叠面板布局**。
- 播放与练习流逻辑与 UI 解耦，便于单测状态机与字幕解析。

### 技术选型
- **语言 / 运行时**：**C#**，**.NET 8 或以上**（与解决方案目标框架一致）。
- **UI**：**WPF** + **XAML**。
- **MVVM**：**CommunityToolkit.Mvvm**（`ObservableObject`、`RelayCommand` 等）。
- **媒体**：**LibVLCSharp** + **LibVLCSharp.WPF**（或官方推荐的 WPF 宿主方式），负责解码、倍速、音量、Seek；**不采用 MediaElement 作为 MVP 方案**。
- **字幕**：解析 **SRT**、**WebVTT（.vtt）**（可先自写 Parser，或轻量库；与播放时间轴对齐由应用层维护）。
- **持久化**：**SQLite**（生词本、练习模式/阶段配置、可选最近打开）；轻量 **JSON** 可用于用户偏好（可选）。
- **日志**：Serilog（可选）。

---

## 2. 分层结构（UI / Application / Domain / Infrastructure）

### UI Layer（WPF）
- **MainWindow**：主视口（视频宿主控件）、底栏、右侧 `TabControl`（播放流 / 生词本 / 字幕文本）、顶栏 `Menu`。
- **Behaviors / 交互**：字幕文本区使用 `RichTextBox`/`TextBlock`+命中测试，或分段 `Run` 实现 **点击单词**（实现选型在 Infrastructure 或 UI 辅助层）。
- ViewModel 通过绑定暴露：播放状态、当前阶段、字幕全文、选中的词、侧栏折叠状态等。

### Application Layer（用例编排）
- **IPlaybackSessionService**：打开媒体、附加字幕、播放/暂停/Seek、音量、倍速。
- **IPracticeFlowService / PracticeFlowEngine**：练习模式状态机（当前 Profile、Phase 索引、阶段内循环/整片策略、阶段切换）。
- **ISubtitleCatalogService**：加载字幕文件 → `SubtitleCue` 列表；提供当前时间 cue、全文拼接；导出纯文本。
- **IVocabularyService**：添加/列出/导出生词；与 UI 气泡命令对接。

### Domain Layer（模型与规则）
- **MediaDescriptor**：路径、显示名、时长（由播放器填充）。
- **SubtitleCue**：`Index`、`StartMs`、`EndMs`、`Text`。
- **PracticeProfile**：`Id`、`Name`、`Phases`（有序）。
- **PracticePhase**：`Name`、`PlaybackRate`、`SubtitlesVisible`、`Scope`（枚举：`LoopSegment` | `PlayThrough` 等，与 MVP 实现范围一致）。
- **PracticeSegment**（可选）：`StartMs`、`EndMs`（用于片段循环）。
- **VocabularyEntry**：`Id`、`Word`、`SourceMediaPath?`、`CreatedAt`、`ContextSnippet?`。
- 规则示例：阶段列表非空；`PlaybackRate` 在允许集合内；片段循环需 `Start < End`。

### Infrastructure Layer
- **VlcPlaybackAdapter**：封装 LibVLCSharp：打开 `Media`、Play/Pause、Time、Length、Rate、Volume、事件（EndReached、EncounteredError）。
- **SubtitleParsers**：`ISubtitleParser` + `SrtSubtitleParser`、`VttSubtitleParser`。
- **FileSubtitleLocator**：同名规则扫描 `srt`/`vtt`。
- **Persistence**：`SQLiteVocabularyRepository`、`SQLitePracticeProfileRepository`（或 JSON `PracticeProfileStore`）。
- **Export**：纯文本写入对话框路径。

---

## 3. 核心类图（播放、练习流、字幕、词汇）

```mermaid
classDiagram
direction LR

class MainViewModel {
  +OpenMediaCommand
  +TogglePracticeCommand
  +CurrentPhaseText
}

class IPlaybackController {
  <<interface>>
  +LoadAsync(path)
  +SetSubtitlePath(path)
  +Play()
  +Pause()
  +Seek(ms)
  +SetRate(rate)
  +SetVolume(0-100)
  +PositionMs
  +DurationMs
}

class VlcPlaybackController {
  +LoadAsync(path)
  +OnTimeChanged()
}

class IPracticeFlowEngine {
  <<interface>>
  +Start(profile, segment?)
  +Stop()
  +OnPlaybackTick(positionMs)
  +OnMediaEnded()
  +CurrentPhase
}

class PracticeFlowEngine {
  +ApplyPhase(phase)
  +AdvancePhase()
}

class ISubtitleService {
  <<interface>>
  +Load(path)
  +GetCueAt(ms)
  +BuildPlainText()
}

class SubtitleService {
  +Load(path)
}

class IVocabularyService {
  <<interface>>
  +AddWord(word, context?)
  +ListAll()
  +Export(path)
}

MainViewModel --> IPlaybackController
MainViewModel --> IPracticeFlowEngine
MainViewModel --> ISubtitleService
MainViewModel --> IVocabularyService

PracticeFlowEngine --> IPlaybackController
SubtitleService --> ISubtitleParser
class ISubtitleParser {
  <<interface>>
  +Parse(text)
}
```

### 职责说明
- **IPlaybackController**：唯一对接 LibVLC 的抽象，向上提供毫秒时间与统一错误语义。
- **PracticeFlowEngine**：在 Tick / 媒体结束事件上判断 **阶段是否完成**，并设置下一阶段的 **Rate**、**字幕可见**、**是否循环 Seek 回片段起点**。
- **SubtitleService**：解析与查询；**不负责**解码视频。
- **IVocabularyService**：持久化与导出，与 UI 气泡解耦。

---

## 4. 数据模型与存储建议

### 实体摘要
| 实体 | 关键字段 |
|------|-----------|
| `VocabularyEntry` | `Id`, `Word`, `CreatedAt`, `SourcePath?`, `Note?` |
| `PracticeProfile` | `Id`, `Name`, `PhasesJson` 或关联表 |
| `PracticePhaseRow` | `ProfileId`, `Order`, `Rate`, `SubtitlesOn`, `ScopeKind` |
| `AppSettings` | `LastMediaPath?`, `SidebarExpanded`, `DefaultExportEncoding`（JSON 亦可） |

### SQLite 表（建议）
- `vocabulary_entries`
- `practice_profiles`
- `practice_phases`（`profile_id` + `sort_order`）

---

## 5. UI 布局与 ViewModel 映射

| UI 区域 | 主要绑定 / 命令 |
|---------|------------------|
| 主视口 | LibVLC 视频视图；`IsHitTestVisible` 与侧栏不冲突 |
| 底栏 | `PlayPauseCommand`、`Position`、`Duration`、`Volume`、`SelectedRate` |
| 右侧 Tab「播放流」 | `Profiles`、`SelectedProfile`、`PhasesEditor`、`StartPracticeCommand` |
| 右侧 Tab「生词本」 | `VocabularyItems`、`ExportVocabularyCommand` |
| 右侧 Tab「字幕文本」 | `SubtitlePlainText` 或分段模型、`ToggleSubtitlePaneCommand`、`ExportSubtitleTextCommand`、`WordTappedCommand` |
| 顶栏菜单 | `OpenMedia`、`OpenSubtitle`、`Export...`、`Settings` |

---

## 6. 练习流状态机（概念）

- **Idle**：未练习；用户可自由拖动进度与倍速。
- **Running**：已应用 `CurrentPhase` 的 Rate 与 `SubtitlesVisible`。
- **PhaseCompleting**：满足「片段循环回到 A」或「EndReached 且策略为整片一次」时触发。
- **Completed**：所有阶段完成；恢复 Idle 或提示用户。

状态迁移由 `PracticeFlowEngine` 驱动，**禁止**在 View 代码后置中散落阶段判断逻辑。

---

## 7. 异常与恢复策略

| 场景 | 策略 |
|------|------|
| 媒体无法打开 | 提示路径/解码器；不崩溃；可重新选择文件 |
| 字幕解析失败 | 提示；字幕 Tab 显示不可用；播放继续 |
| LibVLC 错误事件 | 记录日志；状态回到 Paused/Idle；可重试加载 |
| SQLite 写入失败 | 重试一次；失败则内存队列提示用户导出备份（可选） |
| 导出失败 | 提示路径权限；不修改播放状态 |

---

## 8. 目录结构建议（C# 多项目或单项目分层）

```text
src/
  ListenUp.App/                 # WPF 启动、Views、Resources
    Views/
    ViewModels/
  ListenUp.Application/         # 接口、应用服务、PracticeFlowEngine
  ListenUp.Domain/              # 实体、枚举、纯规则
  ListenUp.Infrastructure/     # VLC、SQLite、Parsers、Export
```

若初期单项目，可用文件夹模拟上述命名空间。

---

## 9. 与 MVP Spec 的追踪关系

- `FR-1 ~ FR-5` → `VlcPlaybackController` + `MainViewModel` 底栏  
- `FR-6 ~ FR-10` → `PracticeFlowEngine` + 右栏「播放流」  
- `FR-11 ~ FR-16` → `SubtitleService` + 右栏「字幕文本」+ `IVocabularyService`  
- `FR-17 ~ FR-18` → `MainWindow` 布局与 `Menu`  
- `FR-19 ~ FR-20` → 持久化扩展  

本文档取代原「MediaElement + AB 循环」导向的架构描述；实现迁移时以本设计为准。
