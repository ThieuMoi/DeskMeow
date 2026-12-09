# DeskCat

A lightweight, transparent WPF desktop pet cat that types and clicks along with your keyboard and mouse activity.

## Run & Build

Run from source (.NET 8 Windows):

```powershell
dotnet run
```

Publish a single-file executable:

```powershell
dotnet publish -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true
```

Output path:

```text
bin\Release\net8.0-windows\win-x64\publish\DeskCat.exe
```

Run built-in self-tests:

```powershell
DeskCat.exe --self-test
```

## Hotkeys & Controls

- **Lock / Click-through**: `Ctrl+Alt+L` (configurable in Settings -> Privacy)
- **Privacy Mode**: `Ctrl+Alt+P` (configurable in Settings -> Privacy)
- **Right-click** the cat or the **system tray icon** for Settings, Lock, Privacy Mode, Start with Windows, and Quit.
- **Drag** the cat anywhere on screen when unlocked; **click/pat** its head to wake or pet it.

## Privacy

- All keyboard and mouse hooks are processed strictly in memory to animate the cat's paws and keycaps.
- **No keystrokes are ever logged to disk or sent over the network.**
- When **Privacy Mode** is enabled, DeskCat discards specific key identities and only animates left/right paw taps.
