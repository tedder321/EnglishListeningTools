# WPF English Listening Tool - System Design

## 1. 架构目标与技术选型

### 架构目标
- 与 `docs/specs/mvp-spec.md` 对齐，优先支持 MVP 的音频/视频播放、字幕同步、AB 循环、最近文件。
- 采用可演进设计：先以 `MediaElement` 快速落地，后续可平滑升级到 `LibVLCSharp`。
- 保持离线优先、Windows-only，核心训练链路不依赖网络。

### 技术选型
- **架构模式**：MVVM
- **UI 框架**：WPF + `CommunityToolkit.Mvvm`
- **媒体播放**：
  - MVP: `MediaElement`（内置，开发快）
  - Upgrade: `LibVLCSharp`（更强格式兼容）
- **字幕解析**：自写 SRT Parser（MVP）
- **数据存储**：SQLite（词汇、播放历史、收藏片段）
- **日志**：Serilog（可选，建议默认启用文件日志）

---

## 2. 分层结构（UI / Application / Domain / Infrastructure）

### UI Layer（WPF）
- 负责页面展示、交互输入、快捷键、进度条与字幕文本渲染。
- 通过 `ViewModel` 绑定命令与状态，不直接访问数据库或播放器底层 API。
- 典型对象：
  - `MainWindow`
  - `PlayerViewModel`
  - `SubtitlePanelViewModel`
  - `VocabularyViewModel`

### Application Layer（Use Cases / Orchestration）
- 负责编排业务流程，不包含具体 IO 实现。
- 依赖领域接口（如 `IPlayerService`, `ISubtitleService`, `ISessionService`）。
- 典型职责：
  - 打开媒体并初始化会话
  - 播放控制指令转发
  - 按播放时间驱动字幕刷新
  - 保存最近文件与学习会话

### Domain Layer（Core Model / Rules）
- 包含核心实体、值对象和业务规则，避免依赖 WPF 或 SQLite。
- 典型实体：
  - `MediaItem`
  - `ListeningSession`
  - `WordItem`
  - `SubtitleCue`
- 典型规则：
  - AB 区间合法性（A < B）
  - 字幕 cue 时间匹配
  - 收藏片段时间边界校验

### Infrastructure Layer（Adapters / External IO）
- 提供技术实现：媒体播放适配器、SRT 解析器、SQLite 仓储、日志。
- 通过接口注入给 Application 层，便于替换和测试。
- 典型实现：
  - `MediaElementPlayerAdapter`（MVP）
  - `VlcPlayerAdapter`（后续）
  - `SrtSubtitleParser`
  - `SQLiteSessionRepository`
  - `SQLiteWordRepository`
  - `SerilogLoggerAdapter`

---

## 3. 核心类图（PlayerService / SubtitleService / SessionService）

```mermaid
classDiagram
direction LR

class PlayerViewModel {
  +OpenMediaCommand()
  +PlayCommand()
  +PauseCommand()
  +SeekCommand()
  +SetLoopACommand()
  +SetLoopBCommand()
}

class IPlayerService {
  <<interface>>
  +Open(path)
  +Play()
  +Pause()
  +Stop()
  +Seek(position)
  +SetRate(rate)
  +SetLoopRange(a,b)
  +ClearLoop()
  +CurrentPosition
  +Duration
}

class PlayerService {
  +Open(path)
  +Play()
  +Pause()
  +OnPositionChanged()
}

class ISubtitleService {
  <<interface>>
  +Load(path)
  +GetCueAt(time)
  +GetNextCue(time)
  +GetPreviousCue(time)
}

class SubtitleService {
  +Load(path)
  +GetCueAt(time)
}

class ISessionService {
  <<interface>>
  +StartSession(media)
  +UpdateProgress(time)
  +SaveRecent(media)
  +EndSession()
}

class SessionService {
  +StartSession(media)
  +UpdateProgress(time)
  +SaveRecent(media)
}

class IPlayerAdapter {
  <<interface>>
  +Open(path)
  +Play()
  +Pause()
  +Seek(time)
  +SetRate(rate)
}

class MediaElementPlayerAdapter
class VlcPlayerAdapter
class ISubtitleParser {
  <<interface>>
  +Parse(srtText)
}
class SrtSubtitleParser
class ISessionRepository {
  <<interface>>
  +UpsertSession(session)
  +GetRecentMedia(limit)
}
class SQLiteSessionRepository

PlayerViewModel --> IPlayerService
PlayerViewModel --> ISubtitleService
PlayerViewModel --> ISessionService

PlayerService --> IPlayerAdapter
SubtitleService --> ISubtitleParser
SessionService --> ISessionRepository

IPlayerAdapter <|.. MediaElementPlayerAdapter
IPlayerAdapter <|.. VlcPlayerAdapter
ISubtitleParser <|.. SrtSubtitleParser
ISessionRepository <|.. SQLiteSessionRepository
```

### 服务职责说明
- **PlayerService**
  - 封装播放状态机（播放/暂停/停止/定位/倍速）
  - 执行 AB 循环判定与回跳
  - 将底层播放器事件转化为应用层可订阅事件
- **SubtitleService**
  - 负责字幕加载、解析、时间匹配
  - 提供上一句/下一句导航能力
  - 对格式异常提供可恢复错误
- **SessionService**
  - 管理一次听力会话生命周期
  - 保存最近文件、播放进度、训练片段
  - 协调 SQLite 持久化

---

## 4. 数据模型（WordItem / ListeningSession / MediaItem）

## 4.1 Domain Models

### MediaItem
- `Id: Guid`
- `FilePath: string`
- `FileName: string`
- `MediaType: Audio | Video`
- `DurationMs: long`
- `LastOpenedAt: DateTime`
- `LastPositionMs: long`

### ListeningSession
- `Id: Guid`
- `MediaId: Guid`
- `StartedAt: DateTime`
- `EndedAt: DateTime?`
- `TotalListenMs: long`
- `LoopCount: int`
- `LastPositionMs: long`
- `PlaybackRate: decimal`

### WordItem
- `Id: Guid`
- `Word: string`
- `Definition: string?`
- `ExampleSentence: string?`
- `SourceMediaId: Guid?`
- `CueStartMs: long?`
- `CueEndMs: long?`
- `CreatedAt: DateTime`
- `ReviewState: New | Learning | Mastered`

### Supporting Models
- `SubtitleCue`
  - `Index: int`
  - `StartMs: long`
  - `EndMs: long`
  - `Text: string`
- `FavoriteSegment`
  - `Id: Guid`
  - `MediaId: Guid`
  - `StartMs: long`
  - `EndMs: long`
  - `Note: string?`

## 4.2 SQLite Tables（建议）
- `media_items`
- `listening_sessions`
- `word_items`
- `favorite_segments`
- `recent_media`（也可由 `media_items.last_opened_at` 计算）

---

## 5. 媒体播放可升级设计（MediaElement -> LibVLCSharp）

### 5.1 适配器抽象
- 定义统一 `IPlayerAdapter`，Application/Domain 不感知具体播放器实现。
- `MediaElementPlayerAdapter` 与 `VlcPlayerAdapter` 提供相同能力集合：
  - 打开/播放/暂停/停止
  - 定位/读取时长/读取当前位置
  - 倍速设置
  - 播放结束和错误事件

### 5.2 升级策略
- MVP 仅注册 `MediaElementPlayerAdapter`。
- 当遇到格式兼容需求（如更多容器/编码）时，通过 DI 切换为 `VlcPlayerAdapter`。
- 保持 `PlayerService` 与 `ViewModel` 无需改动，控制升级影响面。

---

## 6. 异常与恢复策略（文件损坏、字幕不同步）

### 6.1 文件损坏/不支持格式
- **触发点**：打开媒体文件时失败、播放时解码错误。
- **处理策略**：
  - UI 提示可读错误（文件损坏/格式不支持/路径不存在）。
  - 记录日志（文件路径、异常类型、时间）。
  - 会话不中断：允许用户重新选择文件并继续操作。
- **恢复路径**：
  - 一键“重新选择文件”
  - 从最近文件中移除无效路径

### 6.2 字幕文件缺失或格式异常
- **触发点**：字幕文件不存在、SRT 解析失败、时间戳非法。
- **处理策略**：
  - 不阻断媒体播放；字幕区域显示“字幕不可用”状态。
  - 记录解析错误上下文（行号/片段）。
  - 允许用户重新加载字幕文件。
- **恢复路径**：
  - 支持手动禁用字幕并继续听力训练
  - 提供“重新加载字幕”按钮

### 6.3 字幕不同步（时间偏移）
- **触发点**：用户观察到字幕提前/滞后。
- **处理策略**：
  - 提供全局偏移量（ms）调节（正负偏移）。
  - 偏移设置按媒体文件持久化存储。
- **恢复路径**：
  - 一键重置偏移为 0
  - 同步配置随会话保存

### 6.4 数据库写入失败（SQLite 锁/IO 异常）
- **触发点**：会话保存或词汇保存失败。
- **处理策略**：
  - 重试一次（短延迟），仍失败则写入内存缓存并提示“稍后重试保存”。
  - 关键数据（最近文件、会话进度）优先落盘。
- **恢复路径**：
  - 应用空闲时后台重试
  - 错误日志用于诊断

---

## 7. 目录与命名建议（可直接用于实现）

```text
src/
  ListeningTool.UI/
    Views/
    ViewModels/
  ListeningTool.Application/
    Services/
    Interfaces/
  ListeningTool.Domain/
    Entities/
    ValueObjects/
    Rules/
  ListeningTool.Infrastructure/
    Player/
    Subtitle/
    Persistence/
    Logging/
```

---

## 8. 与 MVP Spec 的追踪关系

- `FR-1 ~ FR-5` -> `PlayerService + IPlayerAdapter + PlayerViewModel`
- `FR-6 ~ FR-8` -> `PlayerService(AB Loop) + SubtitleService(句子导航)`
- `FR-9 ~ FR-11` -> `SubtitleService + SrtSubtitleParser`
- `FR-12 ~ FR-14` -> `SessionService + SQLiteSessionRepository + UI Error Handling`
- `NFR-7 ~ NFR-10` -> 分层架构、接口隔离、可测试服务、日志追踪

该文档作为实现前架构基线，后续若引入 `LibVLCSharp` 或扩展词汇复习算法，仅在 Infrastructure 与 Application 层增量演进。

