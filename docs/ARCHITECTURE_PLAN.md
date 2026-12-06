# 游戏框架落地计划（已确认版）

> 状态：**P0 已完成**（2026-12-06），下一步 P1 战斗竖切
> 相机、场景美术等参数打磨放到最后，不在本计划内。

## 1. 目标

把现有 TopDown 工程重构成四层可编译边界（Data / Core / Game / UI），按模块分配给不同 Agent 并行实现，最终跑通「Boot → Login → Town → Battle」的完整流程与一场可玩的战斗。

## 2. 模块划分

| 模块 | 包 / 目录 | 职责 | 不负责 | 依赖 |
|---|---|---|---|---|
| Data | `com.topdown.data` → `Packages/com.topdown.data/Runtime` | 配置表、枚举、协议/DTO、存档结构 | 逻辑、表现 | 无 |
| Core | `com.topdown.core` → `Packages/com.topdown.core/Runtime` | 接口、事件总线、对象池、资源管理、服务定位/单例、时间日志 | 玩法、UI、流程 | Data |
| Game.Managers | `com.topdown.managers` → `Packages/com.topdown.managers/Runtime` | **启动装配** + 游戏模式状态机（Boot/Loading/Login/Town/Battle）+ 场景加载 | 战斗规则、界面布局 | Core, Data, Battle.Logic, Battle.View, UI |
| Battle.Logic | `com.topdown.logic` → `Packages/com.topdown.logic/Runtime` | 角色状态机、碰撞/命中、伤害、技能、AI 决策 | 动画/特效/相机/输入；不引用 UnityEngine 表现 | Core, Data |
| Battle.View | `Assets/Scripts/Game/Battle/View`（在 Unity 工程内，不做 UPM 包） | 读 Logic 状态驱动模型/动画/特效/相机；输入采集 | 改数值、写规则、改 UI | Battle.Logic（只读）, Core, Data |
| UI | `com.topdown.ui` → `Packages/com.topdown.ui/Runtime` | UI 栈/路由、HUD、背包、设置 | 引用 Battle.Logic/View；直接改角色 | Core, Data |

Data / Core / Managers / Logic / UI 是 **embedded UPM 包**（`Client/Packages/`），每个包的 `package.json` 声明包依赖，包内 asmdef 强制编译边界；两者保持一致。
**Battle.View 例外**：它直接引用场景对象与预制体，放在 `Assets/Scripts/Game/Battle/View`（asmdef 仍为 `TopDown.View`），Managers 包通过 asmdef 名称引用它。

**无 Bootstrap 层**：启动装配并入 Game.Managers（原决定）。

## 3. 依赖矩阵（asmdef 强制）

```
Data         → （无）
Core         → Data
Managers     → Core, Data, Battle.Logic, Battle.View, UI
Battle.Logic → Core, Data
Battle.View  → Battle.Logic, Core, Data
UI           → Core, Data
```

硬规则：

1. 只有 Managers 可以引用具体模块；其他模块之间只认 Core 接口。
2. 模块不得反向引用 Managers；需要游戏模式等上下文时，用 Core 中的接口（如 `IGameContext`），由 Managers 实现并注入。
3. asmdef、场景（.unity）、prefab 只有 Lead（我）可以改。

## 4. 启动装配（并入 GameManager）

```
Game/Managers/
  GameManager.cs       入口 Mono：Awake 调 ServiceInstaller，Start 进 Loading
  ServiceInstaller.cs  只负责 new 服务（事件、配置、资源、对象池）
  GameModeFlow.cs      只负责模式切换与场景加载
```

启动顺序：装配服务 → 平台初始化（帧率/多指）→ `Enter(GameMode.Loading)`。

装配代码集中在 `ServiceInstaller`，`GameModeFlow` 不 new 服务，`GameManager` 只做入口与持有。

## 5. Agent 分工

| Agent | 唯一可写目录 | 职责 | 交付 |
|---|---|---|---|
| Lead（我） | Core、Data 契约、所有 asmdef、场景/prefab | 定契约、装配 review、集成、验收 | 骨架 + 最终集成 |
| A1 战斗逻辑 | `Game/Battle/Logic` | 状态机、碰撞、伤害、AI | 纯 C# 逻辑 + EditMode 单测 |
| A2 战斗表现 | `Game/Battle/View` | 状态→动画/特效/相机、输入 | Play 可看的战斗表现 |
| A3 UI | `UI` | UI 栈/路由、HUD、面板 | 事件驱动界面 + 截图 |
| A4 游戏管理器 | `Game/Managers` | 启动装配、模式流程、加载 | 可跑通 Boot→Battle |

协作规则：任务自包含；按文件分工；契约改动走 Lead；每人交付含编译通过 + 自测说明 + 改动清单；合并后由 Lead 统一编译、测试、review。

## 6. 阶段计划与验收

### P0 骨架与契约（Lead，约 0.5 天）
- 目录 + 5 个 asmdef + 依赖矩阵
- Core：EventBus、IObjectPool、IResourceService、ServiceLocator、GameTime
- Data：BattleConfig、CharacterStats、DamageInfo、GameMode
- GameManager / ServiceInstaller / GameModeFlow 空壳
- 出口：编译 0 错误，Play 能进入 Loading

### P1 战斗竖切（A1 + A2，1.5–2 天）
- Logic：Idle/Move/Aim/Fire/Dodge/Hit/Die 状态机、圆形碰撞 + 空间网格、命中与伤害
- View：迁移现有 HeroController/HeroVisual，绑定状态机；靶子接命中反馈
- 出口：移动/闪避/射击/受击/死亡可玩；Logic 单测通过；Play 截图

### P2 UI（A3，1 天）
- UI 栈/路由 + HUD（血条、冷却、暂停）
- 只订阅 Core 事件
- 出口：HUD 实时变化；面板开关不影响战斗

### P3 模式流程（A4，1 天）
- Boot → Login → Town → Battle 切换、Loading、场景加载
- 出口：模式切换不丢服务、不重复初始化

### P4 内容与打磨（后续）
- 敌人种类、数值表、相机参数、美术替换、音效

## 7. 现有代码归位

| 现有文件 | 去向 |
|---|---|
| `Character/HeroController.cs` | 拆：输入/移动 → View；状态与数值 → Logic |
| `Character/HeroVisual.cs` | `Battle.View` |
| `Mobile/VirtualJoystick.cs`、`MobileHUD.cs` | `UI` |
| `Combat/TargetDummy.cs` | Logic 数据 + View 表现 |
| Cinemachine vcam / Brain | 保持场景配置，View 只提供跟随目标 |

## 8. 待确认决策（默认值）

1. 战斗逻辑：纯 C#（默认）
2. 碰撞：自写 2D 圆 + 网格（默认）
3. 配置表：ScriptableObject（默认）
4. 状态机：enum + switch（默认）

## 9. 配置与资源管线（已落地）

### Luban 配置表

- 工具链在服务器仓库 `Server/Tools/Luban/`：`Datas/`（Excel 源表）、`Tools/Luban/`（Luban 4.10.2）、`luban.conf`、`gen_client.sh`、`generate_tables.py`。
- 生成命令：`bash ../Server/Tools/Luban/gen_client.sh`（在 Client 仓库根目录，或直接在 Server 仓库执行）
  - C# 代码 → `Client/Packages/com.topdown.data/Runtime/Generated`
  - JSON 数据 → `Client/Assets/Data/Table`
- 初始表：`hero`（角色属性/初始武器/模型路径）、`item`（装备：武器/护甲）、`game_const`（全局常量）。
- 新增表：在 `Server/Tools/Luban/Datas` 加 xlsx（`##var`/`##type`/`##group`/`##` 四行头），再跑生成脚本；`generate_tables.py` 会自动更新 `__tables__.xlsx`。
- Luban 运行时：`Client/Assets/Plugins/Luban/Runtime`（`Luban.Runtime.asmdef`，autoReferenced）。

### YooAsset 资源

- 版本 `com.tuyoogame.yooasset@2.3.19`（OpenUPM，`com.tuyoogame` 作用域）。
- 收集器配置：`Client/Assets/AssetBundleCollectorSetting.asset`，`DefaultPackage` 下 9 个分组：config / character / equipment / ui / scenes / audio / vfx / textures / localization。
- 资源分类与新增步骤见 `Client/Assets/Data/README.md`。
- 待接：Core 的 `IResourceService` 初始化 YooAsset、加载 `Assets/Data/Table/tb*.json`（P0 完成）。

## 10. 场景划分与游戏模式（已落地）

### 场景

| 场景 | 内容 | Build 索引 |
|---|---|---|
| `Assets/Data/Scenes/Enter.unity` | 仅 `Game`(GameManager) + `LoadingCanvas` | 0 |
| `Assets/Data/Scenes/MainMenu.unity` | 相机/灯光/EventSystem + 标题/「开始游戏」 | 1 |
| `Assets/Data/Scenes/Town.unity` | 相机/灯光/EventSystem/地面 + 标题/「进入副本」 | 2 |
| `Assets/Data/Scenes/Battle.unity` | 原 SampleScene 玩法内容（无 GameManager）+「退出战斗」 | 3 |

原 `SampleScene` 已备份到 `Client/backup/scene-split/SampleScene.unity`。

### 模式状态机

`GameMode`：`Boot / Loading / MainMenu / Town / Battle`
`GameModeFlow`：`BeginLoad(target)`（Loading + 事件）、`CompleteLoad()`（切目标模式）、`CancelLoad(fallback)`。
`GameManager` 实现 `IGameFlow`，负责 `SceneManager.LoadSceneAsync`、进度事件、失败回退。

### 流转

```
Enter(Boot) → Loading → MainMenu --开始游戏--> Loading → Town
Town --进入副本--> Loading → Battle
Battle --退出战斗--> Loading → Town
加载中重复请求被忽略
```

### UI 组件（`com.topdown.ui`）

- `LoadingScreen`：Enter 持久 Canvas，订阅 `GameModeChanged` / `LoadingProgressChanged`
- `ModeButton`：通用模式切换按钮（开始游戏 / 进入副本 / 退出战斗）
- `AutoFont`：uGUI Text 中文动态字体兜底

### 构建

`Tools/Scenes/Build Scene Set` 一键生成/刷新四个场景与 Build Settings。

## 11. 非目标

- 相机/场景美术参数打磨
- 联网、商业化系统
- 美术资源替换（先灰盒）
