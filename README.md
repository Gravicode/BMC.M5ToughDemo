# BMC.M5ToughDemo — TOUGH OS

Demo app for the **M5Stack Tough** (ESP32, ILI9342C 320x240, CHSC6540 touch) built with **.NET nanoFramework** (C#).

Made by **Gravicode Studios**, led by Kang Fadhil.

## Features
- **Dashboard**: real board sensors (AXP192 power, RTC, memory) with a demo mode when sensors are missing
- **Realtime Info**: weather, Indonesian and world news, quotes, crypto prices and exchange rates (needs WiFi)
- **Games**: TicTacToe, Reversi, FourRow, Memory, Snake, Bricks, SkyHop, StarDefender
- **My Pet**: original virtual pet "Mochi"
- **Gallery**: retro-style screensavers
- **Info**: board, memory and credits

## Structure
| Project | Contents |
|---|---|
| `BMC.M5ToughDemo.Core` | Config, rendering (Gfx, layered dirty-rect renderer, TextCache), hardware, networking |
| `BMC.M5ToughDemo.Games` | Games |
| `BMC.M5ToughDemo.Savers` | Screensavers |
| `BMC.M5ToughDemo` | App entry (`Program.cs`) and scenes |

The app is split into 4 assemblies because a single assembly hit the MDP "Byte code table overflow" limit.

## Setup
1. Copy `BMC.M5ToughDemo.Core/Secrets.example.cs.txt` to `BMC.M5ToughDemo.Core/Secrets.cs`, then fill in your WiFi SSID and password. `Secrets.cs` is git-ignored.
2. Restore packages: `tools\nuget.exe restore BMC.M5ToughDemo.sln`
3. Build: `msbuild BMC.M5ToughDemo.sln -p:Configuration=Release`
4. Flash the firmware once: `nanoff --target M5Core2 --serialport COM5 --update`
5. Deploy: `nanoff --nanodevice --serialport COM5 --deploy --image BMC.M5ToughDemo/bin/Release/BMC.M5ToughDemo.bin`

## Rendering performance
- **Static layer**: each scene's background is drawn once into an off-screen bitmap.
- **Dirty rectangles**: each frame, only the changed areas are restored from the static layer, redrawn and flushed (`Flush(x,y,w,h)`).
- **TextCache**: text is rendered once into a reusable strip bitmap, then blitted with a single native call.
- Every native call costs about 0.3 ms, so the per-frame call count is kept low.

## Privacy
With `Config.UseIpGeolocation = true`, the device's public IP is sent to ip-api.com to determine the city. Set it to `false` to use `DefaultCity` instead.
