# AutoCombat

[中文](#中文) | [English](#english)

一个空洞骑士（Hollow Knight）轻量战斗辅助 Mod。当敌人进入骨钉范围时自动挥刀。

A small combat-assist mod for Hollow Knight. Enemies inside your nail range get hit automatically.

## 下载 / Download

Nexus Mods（N网）：[https://www.nexusmods.com/hollowknight/mods/334](https://www.nexusmods.com/hollowknight/mods/334)

---

## 中文

### 功能

- 面前的敌人进入骨钉范围：自动普通攻击
- 头顶的敌人：自动上劈
- 脚下的敌人：自动下劈
- 只针对敌人。地形、尖刺、易碎物、吉欧、尸体一律不理会
- 不改攻速和伤害。遵守游戏自身的 `CanAttack` 判定，冲刺等禁攻状态不会攻击

### 范围

检测范围自动跟随护符：

| 护符 | 倍率 |
|---|---|
| 无护符 | 基础范围 |
| 骄傲印记 | x1.25 |
| 修长之钉 | x1.15 |
| 两个都装 | x1.40 |

装/卸护符即可，mod 自动适配。

### 安装

需要 BepInEx 5.x。

1. 把 `AutoCombat.dll` 放进 `BepInEx/plugins`
2. 配置文件在 `BepInEx/config/com.autocombat.hk.cfg`
3. 游戏内按 `F8` 开关

### 配置

| 项 | 说明 |
|---|---|
| `Enabled` | 总开关，默认开 |
| `Debug` | 调试日志，默认关 |
| `IgnoreEnemies` | 永不攻击的敌人名单，逗号分隔，支持部分名称 |

### 从源码构建

源码为单个 C# 文件 `AutoCombat.cs`，依赖 BepInEx 5.x 与 UnityEngine。用 `csc` 或 Visual Studio 编译为 `AutoCombat.dll` 即可。

详细更新记录见 [CHANGELOG_CN.txt](CHANGELOG_CN.txt)，忽略名单备注见 [IgnoreEnemies_N网备注.txt](IgnoreEnemies_N网备注.txt)。

---

## English

### What it does

- An enemy in front of you, within nail range, triggers a normal slash.
- An enemy above you triggers an upward slash.
- An enemy below you triggers a downward slash.
- Only enemies are targeted. Terrain, spikes, breakables, geo, and corpses are ignored.
- It never changes attack speed or damage. It uses the game's own `CanAttack` check, so attacks are blocked while dashing or during any state the game disallows attacking.

### Range

Range follows your charms automatically:

| Charm | Multiplier |
|---|---|
| No range charm | base reach |
| Mark of Pride | x1.25 |
| Longnail | x1.15 |
| Both | x1.40 |

Equip or unequip charms and the mod adjusts.

### Install

Requires BepInEx 5.x.

1. Copy `AutoCombat.dll` into `BepInEx/plugins`.
2. Config file is created at `BepInEx/config/com.autocombat.hk.cfg`.
3. Press `F8` in game to turn the mod on or off.

### Config

| Key | Description |
|---|---|
| `Enabled` | Master switch, on by default |
| `Debug` | Debug logging, off by default |
| `IgnoreEnemies` | Comma-separated enemy names to never attack; partial names work |

### Build from source

The source is a single C# file `AutoCombat.cs`, depending on BepInEx 5.x and UnityEngine. Compile it to `AutoCombat.dll` with `csc` or Visual Studio.

See [CHANGELOG_EN.txt](CHANGELOG_EN.txt) for the full changelog.

---

## License

[MIT](LICENSE)
