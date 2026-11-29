# AutoCombat

A small combat assist for Hollow Knight. Enemies inside your nail range get hit automatically

## What it does

- An enemy in front of you, within nail range, triggers a normal slash.
- An enemy above you triggers an upward slash.
- An enemy below you triggers a downward slash.
- Only enemies are targeted. Terrain, spikes, breakables, geo, and corpses are ignored.
- It never changes attack speed or damage. It uses the game's own CanAttack check, so attacks are blocked while dashing or during any state the game disallows attacking.

## Range

Range follows your charms automatically:

- No range charm: base reach
- Mark of Pride: x1.25
- Longnail: x1.15
- Both: x1.40

Equip or unequip charms and the mod adjusts.

## Install

Requires BepInEx 5.x.

Copy AutoCombat.dll into BepInEx/plugins. The config file is created at BepInEx/config/com.autocombat.hk.cfg.

Press F8 in game to turn the mod on or off.

## Config

- Enabled - master switch, on by default
