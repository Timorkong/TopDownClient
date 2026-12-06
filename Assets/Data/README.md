# Data 目录规范

游戏运行期资源统一放在 `Assets/Data` 下，按用途分类。每个分类对应 YooAsset 收集器的一个分组，打包时互不干扰。

| 目录 | 内容 | YooAsset 分组 | 收集规则 |
|---|---|---|---|
| `Table/` | Luban 生成的 JSON 配置表 | config | CollectAll / PackRawFile |
| `Character/` | 角色模型、Prefab、骨骼、动画 | character | CollectAll / PackDirectory |
| `Equipment/` | 武器、装备模型与 Prefab | equipment | CollectAll / PackDirectory |
| `UI/` | 界面 Prefab、图标、字体 | ui | CollectAll / PackDirectory |
| `Scenes/` | 可加载场景 | scenes | CollectScene / PackSeparately |
| `Audio/` | 音乐、音效 | audio | CollectAll / PackDirectory |
| `VFX/` | 特效、材质、粒子 | vfx | CollectAll / PackDirectory |
| `Textures/` | 共用贴图、图标 | textures | CollectAll / PackDirectory |
| `Localization/` | 多语言文本表 | localization | CollectAll / PackDirectory |

## 新增分类的步骤

1. 在 `Assets/Data/` 下建目录（例如 `Assets/Data/Shaders`）。
2. 打开 **YooAsset → AssetBundle Collector**，在 `DefaultPackage` 下新增分组，CollectPath 指向该目录。
3. 按内容选择规则：
   - 原始文件（json/bytes）→ `PackRawFile`
   - 成组的资源 → `PackDirectory`
   - 场景 → `CollectScene` + `PackSeparately`
4. 更新本表的分类清单。

## 相关约定

- **配置表源文件**放在工程外的 `Luban/Datas`，生成结果写入本目录的 `Table/`；不要手改生成物。
- **角色/装备的路径字段**（如 `prefab_path`）写 `Assets/Data/...` 的相对路径，加载时统一走资源服务。
- 新增资源时**不要**直接放进 `Assets/Resources`，避免绕过 YooAsset 造成包体膨胀。
- `Assets/Scripts/Generated/Config` 是 Luban 生成的代码，属于代码而非资源，不进收集器。
