<p align="center"><img src="Assets/Icons/BlueAceIcon.png" width="128" alt="The Blue Ace icon: a top-down blue biplane"></p>

# The Blue Ace  (Unity 3D)

A biplane shoot-'em-up in the style of the C64 classic *Blue Max*, flown in true 3D from a chase camera:
low-poly planes, buildings, tanks and ships built from Unity primitives over a dithered, point-filtered
terrain, with a perspective horizon and fog. No art or audio assets are needed (apart from the app icon) -
models, textures and sound effects are all generated from code.

## Goal

The journey is not endless any more: fly about ten minutes to the town at the end, with its airfield, and land on the runway to complete the mission. Your 3000 rounds and 200 bombs are refilled (and the plane repaired) whenever you land on a runway.

## Pilots and difficulty

* **Pilot name:** before your first flight the game asks for a pilot name (type it, or on a controller change the letters with up/down and move with right). Your best scores and career stats are saved under that name on this PC. Press **L** (or **B** on a controller) on the title screen to switch pilot; Delete (or **X**) removes one.
* **Stats:** the pause window (**P** / Start) shows your pilot, the mode, this mission (score, planes, ground targets, shots, accuracy, bombs, landings, time) and your career totals.
* **Full screen:** press **F11** (or Alt+Enter) to toggle; the game remembers your choice.
* **Modes:** press left / right on the title screen to pick **Easy** (5 planes, fewer and slower enemies, less damage and fuel use, half score), **Normal**, or **Hard** (2 planes, more and faster enemies that shoot more, double damage, more fuel use, double score). Best scores are kept per mode.

## Open it

**In Unity** (6000.x - the project is set to 6000.6.12f1; Unity Hub will offer to upgrade/downgrade):

1. Unity Hub -> Add -> choose this `TheBlueAce` folder, then open it.
2. Controller support is already switched on (*Active Input Handling* = Both). If Unity ever offers to switch it, accept.
3. Press **Play**. The scene can be empty - `Bootstrap.cs` builds the whole game at runtime.

**In Visual Studio 2026:** open `TheBlueAce.sln`. It builds the game scripts against your Unity install
for IntelliSense and error checking. If Unity is not in
`C:\Program Files\Unity\Hub\Editor\6000.6.12f1`, edit `UnityEditorDir` at the top of the two `.csproj`
files. For debugging, set *Unity -> Preferences -> External Tools -> External Script Editor* to
Visual Studio 2026, double-click a script, and use *Attach to Unity*. (Unity regenerates its own
`.sln`/`.csproj` when it opens the project; that is expected.)

**Build an .exe:** menu *The Blue Ace -> Build Windows player*.

## Controls

| | Keyboard | Controller |
|---|---|---|
| Move plane | Arrow keys | Left stick / D-pad |
| Climb / dive | A / Z (or W / S) | RB / LB, or right stick up / down |
| Machine gun | Space or F | A or RT |
| Bombs | B or X | X or B |
| Pause | P or Esc | Start |
| Mute | M | Back |
| Controller setup | C, F2 or Tab (title / pause) | Y (title / pause) |

Land on an airfield (hold the plane at altitude 0 over the runway) to refuel and repair.
Fly low to strafe ground targets with the gun; bombs fall forward, so release a little early.

## Controller setup page

Open it from the title screen or the pause screen. It works with mouse, keyboard or the pad itself.

* **Rebind** - pick an action and a slot (primary / secondary), press **A / Enter** (or click), then press the
  new controller button. `Esc` cancels. **X / Del** clears a slot. Duplicate bindings are allowed.
* **Move plane with** left or right stick; the other stick's vertical axis can control altitude.
* **Stick dead zone**, **invert altitude**, **vibration** on/off and a **test vibration** button.
* **Live test panel** shows both sticks (with the dead-zone square) and lights up every button as you press it.
* Settings are saved automatically (PlayerPrefs) and load next time.

Button names are Xbox-style; on a PlayStation pad A = Cross, B = Circle, X = Square, Y = Triangle.

## Files

| File | What it does |
|---|---|
| `Assets/Scripts/Bootstrap.cs` | Creates the game when Play starts |
| `Assets/Scripts/Game.cs` | Game rules, camera, entities, HUD and menus |
| `Assets/Scripts/World.cs` | Endless procedural terrain (rivers, roads, runways) and object placement |
| `Assets/Scripts/Models.cs` | All 3D models built from primitives |
| `Assets/Scripts/Controls.cs` | Keyboard + controller input, bindings, saved settings, rumble |
| `Assets/Scripts/ControllerSetup.cs` | The controller setup page |
| `Assets/Scripts/Sfx.cs` | Synthesised sound effects |
| `Assets/Scripts/Ui.cs` | Small IMGUI helpers |
| `Assets/Editor/ProjectSetup.cs` | Input System switch + Windows build menu |

## Screenshots

![Title screen](docs/screenshots/title.png)
![Dogfight over the river](docs/screenshots/enemy.png)
![Flying over the river](docs/screenshots/flying.png)
![The blimp scrolling its banner in the sky](docs/screenshots/blimp.png)
![Controller setup page](docs/screenshots/controller-setup.png)

(Captured from the game itself: `TheBlueAce.exe -blueShots <folder>` runs an autopilot that saves the screenshots and quits.)

## Download

Get the Windows build (64-bit) or the Android app from the [Releases page](https://github.com/willowbrown/TheBlueAce/releases/latest):

* **Installer:** `TheBlueAce-Setup.zip` - unzip it and run `TheBlueAce-Setup.exe` (adds a Start menu entry and an uninstaller).
* **Portable:** `TheBlueAce-win-x64.zip` - unzip and run `TheBlueAce.exe`.
* **Android:** `TheBlueAce-android.apk` - copy it to your phone or tablet and open it (allow installs from this source when asked). Needs Android 8 or newer.

Game page: https://wilbrown.net/theblueace/

To rebuild the installer: build the Windows player (*The Blue Ace -> Build Windows player*), then run
`iscc installer\TheBlueAce.iss /DSourceDir=<build folder>` (needs [Inno Setup 6](https://jrsoftware.org/isinfo.php)).

## Android (phones and tablets)

Download `TheBlueAce-android.apk` from the Releases page, or make one yourself: a sideloadable build is made with **The Blue Ace > Build Android APK...** in the Unity editor (or `-executeMethod ProjectSetup.BuildAndroidCli`). On a touch screen the game shows a steering stick (drag anywhere on the left half), buttons for climb, dive, fire, bomb and pause on the right, and a tap-friendly pilot name keyboard. Install with `adb install TheBlueAce.apk` after turning on USB debugging.
