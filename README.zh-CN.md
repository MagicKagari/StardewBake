# StardewBake

**0.5.0-alpha.2 测试版 · Windows 64 位 · 单人模式** · [English](README.md)

给装了很多 mod 的星露谷物语缩短启动和读档时间。各个 mod 会让 SMAPI 反复解码同一批 PNG 图片，StardewBake 把解码好的像素留下来，再要的时候直接给一份副本。默认存在内存里，也可以选择存到硬盘，这样以后每次启动都能跳过大部分解码。

[**下载测试版**](https://github.com/MagicKagari/StardewBake/releases/tag/v0.5.0-alpha.2) · [怎么测试](docs/TESTING.zh-CN.md) · [提交反馈](https://github.com/MagicKagari/StardewBake/issues/new/choose)

> 这是早期测试版。试用前请先备份存档。

## 需要什么

- 64 位 Windows，单人模式。联机和分屏时本 mod 会自动让开，不起作用。
- 星露谷物语 **1.6.15 build 24356**。Steam 版的游戏文件和测试用的一致，GOG 版和 Xbox 版还没确认。
- SMAPI **4.4.0 或更新**。实际测过 4.4.0 和 4.5.2。

版本不支持时，本 mod 只在日志里写一条警告，然后什么都不做，游戏照常加载。

## 安装

1. 关闭游戏，把 `%APPDATA%\StardewValley\Saves` 复制一份到别处。
2. 把 ZIP 里的 `StardewBake` 文件夹放进游戏的 `Mods` 文件夹。装过旧版的，先删掉旧的 `StardewBake` 文件夹，不要同时留两份。
3. 用 SMAPI 启动游戏。日志里应该能看到 `[StardewBake] PNG reuse active.`

## 打开硬盘缓存

内存缓存默认开启。**硬盘缓存还在实验阶段，默认关闭。** 想打开的话，任选一种方式，然后重启游戏：

- 在 [Generic Mod Config Menu](https://www.nexusmods.com/stardewvalley/mods/5098) 里勾选 **把解码好的图片存到硬盘**。
- 关闭游戏，把 `Mods/StardewBake/config.json` 里的 `BakeImages` 改成 `true`。

打开后的第一次启动要生成缓存，所以快不快请看再下一次。缓存放在 `Mods/StardewBake/cache`，占用空间和你的 mod 里 PNG 的总大小差不多，下面的测试里是 852 MiB。

## 实测结果

一台电脑、一个存档，**144 个代码 mod 加 629 个内容包**。用 0.5.0-alpha.1 每种模式启动三次，取中位数：

| 模式 | 从启动到第一个剧情提示 |
| --- | ---: |
| 关闭 StardewBake | 273.7 秒 |
| 内存缓存（默认） | 176.4 秒 |
| 硬盘缓存 | 152.8 秒 |

生成硬盘缓存的那两次分别是 188 秒和 190 秒。mod 较少的情况没有测过，可能提升很小，甚至没有提升。

## 设置

关闭游戏后编辑 `Mods/StardewBake/config.json`，开关类的设置也可以在 Generic Mod Config Menu 里改。重启后生效。

| 设置 | 默认值 | 作用 |
| --- | --- | --- |
| `Enabled` | `true` | 改成 `false` 会关闭整个 mod。 |
| `EnableStartup` | `true` | 改成 `false` 则只加快读档。 |
| `BakeImages` | `false` | 改成 `true` 会把解码好的图片存到硬盘，过夜时也会用到。 |
| `RebuildBakedImagesAtNextLaunch` | `false` | 改成 `true` 会在下次启动时重建一次硬盘缓存。 |
| `CacheSizeMiB` | `64` | 每个加载阶段的内存缓存上限，可填 1 到 256。 |
| `LogStats` | `false` | 改成 `true` 会在 SMAPI 控制台显示缓存统计。 |

**卸载**：关闭游戏，删掉 `Mods/StardewBake`。它不会改动存档、其他 mod 或它们的图片。

## 遇到问题

- **图片看起来还是旧的**：在 SMAPI 控制台输入 `stardewbake_rebuild` 再重启，或者关闭游戏后删掉 `cache` 文件夹。
- **日志里有 `Skipped PNG reuse`**：游戏或 SMAPI 版本不支持，请告诉我们你用的是哪个版本。
- **日志里有 `PNG reuse disabled`**：有别的 mod 改了同一段加载代码，或者出了意外。请把日志里提到 StardewBake 的几行发给我们。

## 许可证

[MIT](LICENSE)。星露谷物语、SMAPI 和其他 mod 各自遵循自己的许可。这是非官方的玩家项目。
