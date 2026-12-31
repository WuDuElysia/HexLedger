# HexLedger · 海克斯成长图鉴

[开发维护指南（GAS、添加海克斯、存档与联机）](维护指南.md)

适用于 Terraria tModLoader 的海克斯模组源码，版本 1.8.0。包含按进度解锁的海克斯选择、个人加成记录、锻造器、咒力系统和任务书界面。

## 源码范围

仓库包含 C# 代码、项目配置、中英文本地化和咒力条的 HLSL 着色器源码。未包含已编译模组、预览演示或游戏存档。

## 开发环境

将仓库克隆到 tModLoader 的 `ModSources/HexLedger` 目录，使用 .NET 8。工程从父目录引用 tModLoader 生成的 `tModLoader.targets`。

**此源码快照缺少运行资源，不能直接作为完整模组使用。** 构建可用版本前需自行补齐对应的贴图和音效，并将 `Assets/Effects/Tide.fx.hlsl` 编译为 `Assets/Effects/Tide.fxc`。下列路径是本地工程中未随源码发布的资源清单。

- `Assets/Effects/Tide.fxc`
- `Assets/Sounds/Heartsteel.ogg`
- `Assets/Textures/BlackFlash.png`
- `Assets/Textures/BlackFlashArc.png`
- `Assets/Textures/BlackFlashEmber.png`
- `Assets/Textures/CurseCollege.png`
- `Assets/Textures/CurseLiquid.png`
- `Assets/Textures/CurseSurface.png`
- `Assets/Textures/CurseVial.png`
- `Assets/Textures/DiceManiac.png`
- `Assets/Textures/GoldForge.png`
- `Assets/Textures/Heartsteel.png`
- `Assets/Textures/Hex.png`
- `Assets/Textures/PrismaticForge.png`
- `Assets/Textures/SilverForge.png`
- `Assets/Textures/SteelHeart.png`
