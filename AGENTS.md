# Instructions for AI agents

MC3000 Recharged is an unofficial app for the SkyRC MC3000 battery charger, written in C# for .NET 11. It is meant to replace the official Windows software for monitoring and settings on Windows, Linux and macOS.

Read [CONTRIBUTING.md](CONTRIBUTING.md) and [docs/coding-style.md](docs/coding-style.md) before you change anything. They hold the complete rules. This file only adds what an agent needs to know first.

Keep this file up to date. If a change adds a project, a command or a rule, or makes a sentence here wrong, update this file in the same commit.

## Safety comes first

Wrong charging values can damage batteries and cause fires. These rules have no exceptions:

- Never send, add or prepare commands that write firmware (`0x88`). Firmware updates are out of scope.
- Never bypass, weaken or remove the checks before sending: `CommandGuard`, `SettingsValidator`, `BatteryLimits`, and the write sequence and the checks before starting and stopping in `Mc3000Client`. Everything that is sent goes through `Mc3000Client`.
- Never raise a limit or allow a new value without a source for it and tests for both sides of the limit. If the source is missing, ask.
- Use the simulated charger. Do not connect to a real charger unless the person you work for has asked for it. Even then, only read (`0x55`, `0x5A`, `0x5F`). Writing settings, starting and stopping each need their explicit approval first.
- Automated tests, and any run in which you operate the app yourself (for example by clicking through it), only ever use the simulated charger: start the app with `--simulate`. Never run them against a real charger, not even read-only. Only a person operates the app with a real charger.
- Do not claim that something works on a real charger if only the simulator was used.

## Projects

| Path | Content |
| --- | --- |
| `src/Mc3000Recharged.Core` | Protocol, limits, USB connection, client and simulated charger. No dependency on a user interface |
| `src/Mc3000Recharged.Cli` | Command line program, which connects read-only |
| `src/Mc3000Recharged.App` | Desktop app with Avalonia, which shows the live values and changes settings. With a real charger, writing, starting and stopping need the test mode (`--allow-writing`) |
| `tests/Mc3000Recharged.Core.Tests` | Tests of the library |
| `tests/Mc3000Recharged.Cli.Tests` | Tests of the command line program |
| `tests/Mc3000Recharged.App.Tests` | Tests of the app, which run its windows without a screen |
| `tests/Mc3000Recharged.App.ChartTests` | The same for everything about the charts, and for the page with the recordings |
| `tests/Mc3000Recharged.App.SlotTests` | The same for the settings of the slots, and for starting and stopping |
| `tests/Mc3000Recharged.App.TestSupport` | `TestApp`, the simulated connection and other helpers for the three projects with tests of the app. Contains no tests |
| `build/Create-Package.ps1` | Builds, tries out and packs the app (`mc3000`) and the command line program (`mc3000-cli`) for one system. `Info.plist` describes the app for macOS |
| `build/Sign-WindowsPackages.ps1` | Creates the signed Windows packages of a release from the `-unsigned` ones in its draft. Only the maintainer can run it, because it needs the certificate |
| `build/Check-Coverage.ps1` | Runs all tests and checks how much of the code they reach |
| `build/Show-MutationReport.ps1` | Lists the changes that no test noticed, from the report of Stryker, and checks the score |
| `build/Inspect-Code.ps1` | Checks the code with the inspections of Rider, using InspectCode from `.config/dotnet-tools.json` |
| `docs/coding-style.md` | Rules for code and tests |
| `licenses` | License texts of the packages, fonts and icons that are part of the released programs: `app` and `cli` for one of them, `shared` for both |
| `.github/workflows` | `ci.yml` builds and tests every pull request, and `main` after each merge, `check-code.yml` checks the format and the inspections in every pull request and before packages are built, `mutation.yml` checks the tests of the library with Stryker once a week, `package.yml` builds the packages, also for ARM64 and also when started by hand, `release.yml` turns a version tag into a release draft |
| `.github/dependabot.yml` | Lets Dependabot open pull requests with updates of NuGet packages, tools and actions once a week |

Inside `Core`:

- `Protocol` turns bytes into values and back. Byte positions are named in `Protocol/Layouts`.
- `Transport` sends and receives packets of 64 bytes, one request at a time.
- `Client` is the public way to use a charger.
- The charger sends and stores temperatures in the unit that is set in its menu, °C or °F. Temperatures in `LiveData` are always in °C. The cut temperature in `SlotSettings` stays in the unit of the charger and is only valid together with `TemperatureUnit`. Never write it without that unit, convert it only with `SlotSettings.ConvertTo`, and take its limits from `BatteryLimits.CutTemperatureFor`. If the unit is changed at the charger, it resets the settings of all slots. The app then does not start a slot with a battery before the user has seen its settings again.
- `Simulation` behaves like a charger and speaks the same protocol.

Inside `App`:

- `SingleInstance` lets each user open the app only once, also with `--simulate`, by locking `app.lock` beside the settings. `Program` checks this before anything else. A second instance only shows `AlreadyOpenWindow`: it reads the language and the theme, and must never create an `AppSession`, use the charger or write a file. Tests use a lock in a temporary folder.
- `AppSession` creates and connects all parts. There is no package for dependency injection or MVVM.
- `Connection` connects to the charger and reads it in the background. `ChargerMonitor` is the only class that uses the charger, also for writing, starting and stopping. It keeps trying to connect while there is no charger or after the connection was lost.
- `IChargerConnector.Access` decides what a connection may change, and `CommandGuard` in the library enforces it. A real charger is read-only, unless the app was started with `--allow-writing`. Then, settings can be written, and the slots can be started and stopped. Never change that without the explicit approval of the person you work for.
- The charger does not answer requests to start and stop. `ProgramControlViewModel` watches the slots for the effect, and does not allow starting until the state is clear. Stopping must stay possible in case of doubt. Never repeat these requests automatically, because a second stop opens the setup menu of the charger.
- `Editing` holds the changes to the settings of the selected slots until they are written. Settings that differ between the slots are "mixed" and are only written if the user has set a new value. `SettingsWriter` is the only code that writes settings to several slots, for the sidebar and for the presets. Do not build a second way around its checks.
- `Settings` stores the settings of the app in a JSON file in the user's folder for application data. The user can reset all of them at once in the settings dialog, so every part of the app has to apply a changed setting while it is running. This never writes to the charger, and never starts or stops it. `ResetSettingsTests` checks this at the transport. Do not weaken this test.
- `Recordings` records every program of every slot by itself in an SQLite database, which is never beside the settings on Windows and Linux. `SlotRecorder` decides when a recording begins, goes on after a gap and ends, only from the readings. `Recorder` connects it with the charger, from which it only ever reads, and saves the changes every second. `RecordingStore` is the only class that uses the database, with a single connection that locks out all other programs, so everything in the app has to read through it. If another program was faster, `Recorder` keeps the values until the file is free. The live values must never wait for the file. Never call it on the thread of the user interface, except while the app is closing. A file that is damaged, comes from a newer version or belongs to another program must stay as it is. Raise `RecordingStore.CurrentVersion` if an older app would misunderstand the file, and convert the older ones. Never change the order of the columns in `ReadingBlock` or the numbers of `RecordingEnd`. The simulated charger has a database of its own, and recordings are never mixed with those of a real one. What the user adds to a recording (`RecordingRemark`) is saved separately, so a new reading never overwrites it. A recording that has not ended must never be deleted. All stored temperatures are in °C, and no value is thinned out, rounded or smoothed. Resetting the settings of the app never deletes recordings.
- `Presets` stores complete programs with a name in `presets.json`, beside the settings of the app. A preset keeps the unit of its cut temperature, and the app converts it to the unit of the charger before it shows, compares or writes it. Choosing, changing or deleting a preset never changes a slot. Only writing does, with the same locks as for all other settings. Resetting the settings of the app never deletes presets. Damaged presets are skipped, and the file is copied before it is overwritten. The file has a version (`PresetFormat.CurrentVersion`). Raise it if an older app would misunderstand the file, and keep reading the older ones. The app never uses or replaces a file with a newer version. Exported files have the same format, and `PresetFormat` reads both with the same checks, so an import never accepts more than the app loads itself. The import first shows what is in the file, never replaces a preset without the choice of the user, and never writes to a slot. `PresetTracker` reads the settings of the slots now and then, so that a card shows the name of a preset only while all values are the same. It only reads, and only if there are presets.
- `Localization` and `Resources` hold the texts, `Charts` the readings, the small curves on the cards and the large charts. The page of one slot, the overview and the page with the recordings use the same one, and for the chart, a recording is a slot: if a field only has the curves of one slot, each quantity has its color and all lines are solid. If it has those of several slots, each slot has its color, and the dashes show the quantity (`ChartFrame.GetDashes`). The curves below the mouse, of a button, of a card or of a column in the comparison of recordings stand out, while all others are pale (`ChartHighlight`). All curves either share one field or are stacked, with a field for each slot or for each quantity (`ChartGeometry`), so never use the whole plot for the height of a curve or an axis. The fields of the slots all have the same axes, so that their curves can be compared. All slots share a `TimeOrigin`, so that their curves fit on one time axis. Each recording has its own, so that all of them begin at 0. Compared recordings always have their names behind their curves, so the time axis leaves room for them (`ChartModel.KeepsSlotNames`). Recordings of the same slot also have their start in the name. The time of day (`ChartClock`) is only another label for the same axis. When the clocks are changed, an hour appears twice or is missing, but the curves must go on evenly (`ChartClockTests`). The large chart uses ScottPlot for its axes and grid, but draws the curves on its own. Curves that go up and down very often are drawn as triangles (`CurveMesh`), because normal lines would be too slow. This happens in another thread, so every access to `SlotHistory` outside of the user interface needs its lock. The shape of a curve must not depend on where it is or on fixed pixels, because it would tremble while the user zooms or moves it. It must go exactly through the values before and after a jump, and must not turn up or down where the readings do not. While readings arrive, the end of the curves is about one reading behind, so that they grow smoothly (`LiveMotion`). The readings and the values below the mouse are never smoothed. `SlotHistory` always holds °C, and only the axis and the values below the mouse are in the unit of the charger. `HistoryLimiter` keeps the readings of all slots below the limit from the settings. It thins out the oldest ones, so a reading in `SlotHistory` may only be part of a larger block.
- `ViewModels` hold the state of the `Views`. `Styles` hold colors, icons and the look of the controls.

## Commands

```
dotnet build
dotnet format --verify-no-changes
dotnet test
pwsh build/Check-Coverage.ps1
pwsh build/Inspect-Code.ps1
dotnet run --project src/Mc3000Recharged.Cli -- monitor --simulate --speed 60
dotnet run --project src/Mc3000Recharged.App -- --simulate --speed 60
```

- Without `--simulate`, the command line program and the app connect to a real charger. The app does so by itself as soon as it finds one, so always start it with `--simulate` unless a real charger is wanted. Never use `--allow-writing` yourself without the explicit approval of the person you work for.
- Set the environment variable `AVALONIA_TELEMETRY_OPTOUT=1` before you build. Otherwise, the build tools of Avalonia send usage data.
- Run a single test class with `dotnet test --filter FullyQualifiedName~PacketParserTests`.
- `pwsh build/Create-Package.ps1 -Runtime win-x64` creates both release packages in `artifacts/packages`. For Windows, their names end with `-unsigned`. The runtime must match the system it runs on. The app appears for a few seconds with the simulated charger.
- The first three commands must succeed before you call a change finished. Report failures as they are.
- Run `pwsh build/Inspect-Code.ps1` before every commit. It finds warnings that the build does not know, and fails if there are any. InspectCode has its own license from JetBrains, so ask the person you work for before you download it for the first time.

## Coverage and mutation testing

- The tests must reach at least 95 % of the lines and 90 % of the branches of `Core`, otherwise the workflow fails. `Cli` and `App` have lower limits that only cause a warning. All limits are in `build/Check-Coverage.ps1`.
- The weekly run of Stryker causes a warning if the tests notice less than 95 % of the changes, and fails below 90 %. Both limits are the `thresholds` in `stryker-config.json`. `break` stays at 0, because Stryker would otherwise stop the run before the summary is written.
- Never lower a limit, leave out a class or change `stryker-config.json` to get a better result, unless the person you work for has approved it. Only the two classes that need a real charger are left out of the limit of `Core`.
- Do not run Stryker on the computer of the person you work for unless they have asked for it, because it keeps the computer busy for minutes. The workflow `mutation.yml` can be started by hand on GitHub.
- Do not aim for a perfect score. Add a test for a change that no test noticed only if it protects real behavior, and never change the product code for the score.
- Stryker does not change numbers, so it cannot find a wrong value in `BatteryLimits`. Only the tests for both sides of each limit do that.

## Code style that no tool checks

The build, `dotnet format`, the tests and the inspections find most violations. Do not switch off a rule, suppress a warning or weaken a test to get a clean build. Pay attention to the rules that nothing enforces:

- Put a blank line before `if`, `for`, `foreach`, `while`, `do`, `switch`, `try`, `lock`, `return`, `break`, `continue`, `throw` and before comments, but not directly after an opening brace or a `case` label.
- Do not write comments at the end of a line. Comments explain why, not what, and are in English.
- Keep everything as closed as possible: start with `private` and open a member only as far as needed.
- Put each member into the correct region. The tests only check the names and the order of the regions.
- Use `=>` only for members that fit on one line.
- Name every magic number.
- Avoid the null-forgiving operator `!`. If there is no other way, explain it in a comment.
- Document the public types of the library with XML comments.
- One type per file. Extensions for a type may be in the file of that type, all others belong in `Extensions`.
- Build tests in the order arrange, act, assert, with one blank line between the blocks and no comments that name them.
- Never write `data?.Slot.Should()` in a test, because it checks nothing if `data` is `null`. Write `(data?.Slot).Should()`.

## User interface

- Every text belongs in `Texts.resx` (English, the default), `Texts.de.resx` (German) and `TextKey`. The tests find missing translations. Use `{DynamicResource Text.<Key>}` in XAML, so that the language changes without a restart.
- Format numbers with the culture of `Localizer`, never with the one of the system.
- Take colors only from `Styles/Colors.axaml`, with `DynamicResource`, and define each one for light and dark.
- Never show a state by color alone. Add an icon or a text.
- Show a problem that concerns the whole app and lasts for a while as a `Notice`, which is a bar below the header. Add it to the list in `MainViewModel` with the condition under which it is visible. It stays until the condition ends, and does not pulse.
- The smallest window shows all four slot cards without scrolling, even with the sidebar and one notice. It must fit on a screen with 1280 x 720 pixels and a taskbar.
- Every icon stands for one thing only.
- Give content of variable height its own row of a `Grid` if buttons follow below it. In a `DockPanel`, the buttons can keep an old width.
- The charger can only start or stop all slots at once. Say so wherever the user could expect something else.
- Never let a control change a setting by itself. A `ComboBox`, for example, sets its selection again when its list changes. The fields ignore everything that is set while they refresh or while the settings can only be read.
- Give important actions a visible label, and every button with a label an icon from the start, also in dialogs. Only "Cancel", "Close", "Done", "OK" and links have none. The same action has the same icon everywhere. A button with only an icon needs a tooltip and `AutomationProperties.Name`.
- Icons come from [Lucide](https://lucide.dev). Copy only the paths of the icons that are used to `Styles/Icons.axaml`. Do not add an icon package. If Lucide has no matching icon, derive it from one of its icons in the same style, and add it to the list at the end of `licenses/app/Lucide.txt`. Fill a status icon with `IsFilled` if its shape is closed and can still be recognized.
- Every setting survives a restart. An unknown or damaged value falls back to its default and must not reset the others.
- Show values that are no longer updated differently from current ones.
- Move things only briefly when something changes, never all the time, and not at all if the system has switched off animations (`SystemMotion`). Numbers never wait for a movement.
- Tests of windows use `TestApp` and a temporary folder. They must never read or write the settings of the user. `TestApp` also decides whether animations are on and counts two clicks at the same position as a double-click, so that the tests do not depend on the system or the speed of the computer.
- All tests of windows in one project share one thread, so they run one after the other. Only different projects run at the same time. Therefore, the tests of the app are split into three projects that take about equally long. Keep it that way when you add tests. If a test needs the values of all slots, begin it with `TestApp.WaitForValuesAsync`, which is faster than waiting for them with the usual polling rate.
- Check a visible change in the running app, in light and dark and in both languages.

## Versions, workflows and releases

- The version comes from the Git tag through MinVer. Never write a version number into a project file or the code.
- Never create, move, delete or push a tag, and never publish a release, unless the person you work for has approved exactly that. A pushed version tag starts a release.
- Never store signing keys or other secrets in the repository or on GitHub. The maintainer signs the Windows programs and the checksums on their own device.
- Pin every action in a workflow to a full commit hash, with its version in a comment behind it. Give each job only the permissions it needs.
- The rules for `main` require the jobs of `ci.yml` and `check-code.yml` by name. If you rename one or change the systems, tell the person you work for, because the rules on GitHub have to change too.
- Tags belong on `main`. Only fixes for an older version are tagged on a branch such as `release/0.1`, after the same fix is on `main`.

## Dependencies and sources

- Ask before you add a NuGet package. Its license must be compatible with MIT. If it becomes part of the released program, add its license text to `app`, `cli` or `shared` in `licenses`.
- Keep the tools in `.config/dotnet-tools.json`, because Dependabot does not find the file in the root folder.
- An update of HidSharp needs a test with a real charger. Only the person you work for does that.
- Use only the parts of Avalonia under the MIT license. Do not add products of Avalonia that cost money or need an account.
- Do not add files, code or firmware from SkyRC, and do not copy code from projects under the GPL.
- Mark facts about the protocol as unconfirmed until they have been checked with a real charger. The list is in [README.md](README.md).

## Branches, commits and pull requests

- Never commit or push to `main` directly. Create a short-lived branch from the current `main`, named after its topic, for example `feature/recordings` or `fix/lost-connection`, and open a pull request.
- Commit, push or open a pull request only if the person you work for has approved it. They review the changes first.
- Never merge a pull request yourself, unless they have approved exactly that. Always use a merge commit, because squashing and rebasing on GitHub would replace the signed commits.
- Every commit must be signed, also in pull requests. Never skip signing, never try PINs and never force-push to `main` or `release/*`.
- Name the AI tool in a `Co-Authored-By` line.
- Keep each commit to one topic, with a message that says what changed and why.
