# TopDown Client

竖屏移动端 Unity 客户端。Unity 2021.3.23f1，Built-in 渲染管线。

## 目录

```
Assets/                 Unity 资源与脚本（场景、预制体、View、UI 场景）
Packages/               UPM 包（Data / Core / Managers / Logic / UI）
  com.topdown.data/     配置、DTO、协议生成代码
Tools/                  （Luban 已移到 Server 仓库）
docs/                   架构与场景说明
backup/                 本地备份（已 gitignore）
```

## 运行

1. Unity Hub 打开本目录（`Client/`）
2. 打开 `Assets/Data/Scenes/Enter.unity`，Play
3. Enter → Login → 本地模式 → MainMenu → Town → Battle

联网模式入口已存在，服务器/房间/锁步在 Server 仓库，客户端接入进行中。

## 导出

```bash
# 配置表（在 Client 根目录）
bash ../Server/Tools/Luban/gen_client.sh

# 协议（需要同级 Server 仓库，会同时写客户端和服务端）
bash ../Server/proto/gen.sh
```

Unity 菜单 `Tools ▸ TopDown ▸ 工具总览` 也提供「导出表格」「导出协议」。

## 分支

`main`；提交前确保 `Library/`、`Temp/`、`Logs/` 未被跟踪。
