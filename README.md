# AddOns Menu

A [ChaosGate](https://github.com/dotChaosGate/ChaosGate) plugin for .hack//Epitaph. It adds an **AddOns** entry to the game's main menu, just above Log Out. Its page lists the plugins that support it, and you can change their options there without leaving the game.

Up and down pick a line, circle opens a plugin or changes an option, left and right change it too, and cross goes back.

These plugins support it: [Streamer Mode](https://github.com/Iziksquirel/StreamerMode), [Discord Status](https://github.com/Iziksquirel/DiscordStatus) 1.2.0, [Flash Mail](https://github.com/Iziksquirel/FlashMail) 1.3.0, [Notification Sounds](https://github.com/Iziksquirel/NotificationSounds) 1.3.0, [Party Chat Bubbles](https://github.com/Iziksquirel/PartyBubbles) 1.1.0 and [Gear Level Color](https://github.com/Iziksquirel/GearLevelColor) 1.1.0, each from that version on. Others are not on the page until their authors add it.

## With Custom HUD

The entry shows with Custom HUD 0.18.5 or newer. While that plugin draws the game's menus, the AddOns pages are drawn in its look and follow its colors. Without it they look like the game's own menus.

## For plugin authors

Any plugin can list its options on the page. Copy [`AddOnsEntry.cs`](AddOnsMenu/AddOnsEntry.cs) into it, then in `Initialize`:

```csharp
_entry = new AddOnsEntry("InternalName", "Shown name",
    () => [$"Option\t{AddOnsEntry.OnOff(_on)}\tone line about it"],
    (row, step) => { _on = !_on; });
```

and `_entry?.Dispose()` in `Dispose`. Neither plugin needs the other: without AddOns Menu nothing happens.

## How it works

- The entry is added to the list that the game makes for its main menu, and the page is drawn by the game's own functions.
- Nothing is sent or saved, nothing is automated, and no login data or server address is read.

Instructions are replaced with `GameMemory.PatchCode` by jumps to blocks written with `GameMemory.WriteCodeCave`. Turning the plugin off restores all of them. No game files are changed.

- [`addons_menu.asm`](dev/addons_menu.asm) is the source of the machine code in `Code.cs`. [`build.py`](dev/build.py) builds it with NASM.
- [`test_addons.py`](dev/test_addons.py) runs the game's own menu functions with it in an emulator.
- [`test`](test/Test.cs) checks the page: `dotnet run --project test`.

Made for client 0.1.825a as updated on December 31, 2026. It is added only if the game code it relies on is exactly as in that version. After a game update it does nothing until it is updated, and says so.

## Build

With the .NET 8 SDK, against a ChaosGate checkout or an install:

```
dotnet build AddOnsMenu -c Release -p:ChaosGateRepo=<full path to a ChaosGate checkout>
dotnet build AddOnsMenu -c Release -p:ChaosGateFramework=<ChaosGate install>\framework
```

Written with AI (Claude).

## License

[MIT](LICENSE)
