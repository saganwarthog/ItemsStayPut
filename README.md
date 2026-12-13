# Items Stay Put

Items on ship furniture stay where you left them when a save loads.

## Compatibility

Needs only BepInEx. Works in the base game and with any furniture mod.

| Mod | Notes |
|---|---|
| GeneralImprovements | Compatible. |
| Matty's Fixes | Set `[ItemClipping] enabled = false`. |
| JLL, Wesley's Interior Tools | Compatible. |
| Furniture packs, 2-story ship, wider ship | Compatible. |
| SmartItemSaving, BasedItemSaving, DawnLib item saving | Don't combine. |

## Config

`BepInEx/config/itemsstayput.cfg`:

```
[General]
Enabled = true
SpawnWindowSeconds = 3   # how long after an item appears it counts as loading
LiftOutOfFloor = true    # raise items saved partly inside a floor, table or shelf
```

## Building

Needs the .NET SDK. BepInEx and the game libraries come from NuGet.

```
./build.ps1
```

The Thunderstore package is written to `dist/`.

## License

MIT