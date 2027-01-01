# MC3000 Recharged

A modern monitoring and settings application for the SkyRC MC3000 battery charger.

> This is an unofficial project. It is not affiliated with, endorsed by, or supported by SkyRC. "SkyRC" and
> "MC3000" are used only to describe which charger the software works with. Use it at your own risk and never
> leave charging batteries unattended.

## Status

Early development. The desktop application shows the live values and the settings of a charger. With a real charger, it
only reads, unless you start it in the test mode, which can also write settings, and start and stop the slots.

**All tests with a real charger used the same one (firmware 1.27) and NiMH batteries. While it charged three of them for
a minute and a half, the live values of one slot matched its display. Writing settings, starting, and stopping by USB
have been tried only a few times.**

| Project | Purpose |
| --- | --- |
| `src/Mc3000Recharged.Core` | Protocol, USB connection, client, and simulated charger |
| `src/Mc3000Recharged.Cli` | Command line program that only reads |
| `src/Mc3000Recharged.App` | Desktop application that only reads from a real charger, except in its test mode |
| `tests/Mc3000Recharged.Core.Tests` | Tests of the library, which only use the simulated charger |
| `tests/Mc3000Recharged.Cli.Tests` | Tests of the command line program, also without a real charger |
| `tests/Mc3000Recharged.App.Tests` | Tests of the desktop application, also without a real charger |
| `tests/Mc3000Recharged.App.ChartTests` | Tests of its charts |
| `tests/Mc3000Recharged.App.SlotTests` | Tests of the settings of the slots, and of starting and stopping |
| `tests/Mc3000Recharged.App.TestSupport` | What the tests of the desktop application have in common |

## Download and start

Each release has two packages for each of these systems. They contain everything they need, so .NET does not have to be
installed.

| System | End of the package name |
| --- | --- |
| Windows, usual processors from Intel and AMD | `win-x64` |
| Windows, ARM processors | `win-arm64` |
| Linux, usual processors from Intel and AMD | `linux-x64` |
| Linux, ARM processors, for example a Raspberry Pi with a 64-bit system | `linux-arm64` |
| macOS, Apple chips | `osx-arm64` |

Versions up to 0.1.0-beta.4 have no packages for Windows and Linux with ARM processors.

Since version 0.1.0-beta.5, each package for Windows also exists with `-unsigned` at the end of its name. **Use the one
without it.** The other one contains the same program without a signature, and is only there to
[check where it was built](#check-where-a-package-was-built).

| Package | Program |
| --- | --- |
| `mc3000-recharged-…` | `mc3000`, the desktop application. On macOS, it is called `MC3000 Recharged.app` |
| `mc3000-cli-…` | `mc3000-cli`, the command line program. In version 0.1.0-beta.1, it was still called `mc3000` |

Extract the package and start the program. **Starting has only been tried by hand on Windows with an x64 processor, and a
real charger has only been used there too.** On all other systems, only an automatic test starts the programs, with the
simulated charger. Nobody has tried them on a Raspberry Pi yet.

The system may warn when you start the programs for the first time. Only continue if the
[checksum of the package](#check-a-download) is correct.

- **Windows:** Since version 0.1.0-beta.5, the programs are signed. Windows can still warn, because it also considers how
  often a program has been downloaded. Choose "More info", check the publisher, and then choose "Run anyway".
- **macOS:** The app is not signed with a paid certificate. Try to open it once. Then open the system settings, go to
  "Privacy & Security", and choose "Open Anyway".
- **Linux:** Normal users may usually not access the charger by USB. This rule should allow it, but has not been tried yet.
  Save it as `/etc/udev/rules.d/70-mc3000.rules`, run `sudo udevadm control --reload`, and connect the charger again:

  ```
  KERNEL=="hidraw*", ATTRS{idVendor}=="0000", ATTRS{idProduct}=="0001", TAG+="uaccess"
  ```

The desktop application shows its version in the settings, and `mc3000-cli --version` prints it.

The commands in the following sections start the programs from the source code. With a downloaded package, write `mc3000`
instead of `dotnet run --project src/Mc3000Recharged.App --`, and `mc3000-cli` instead of
`dotnet run --project src/Mc3000Recharged.Cli --`. On macOS, use `open "MC3000 Recharged.app" --args` for the application.

### Check a download

`SHA256SUMS` contains the checksums of all packages of a release, and `SHA256SUMS.asc` its signature. To check them, you need
[GnuPG](https://gnupg.org/download/) and the [public keys of the maintainer](https://github.com/maki-chan.gpg). Save all files in
the same folder as the package, and the keys as `maki-chan.gpg`. Then run:

```
gpg --import maki-chan.gpg
gpg --verify SHA256SUMS.asc SHA256SUMS
```

The result must be a good signature, with this fingerprint of the primary key:

```
3E38 120D F5CE 37DE 9BEF  BB29 0B8B A5D2 0DDC 698D
```

GnuPG also warns that the key is not certified with a trusted signature. This is normal, as long as you have not certified
it yourself. Finally, check the package:

- **Windows (PowerShell):** `Get-FileHash <package>` must show the checksum that `SHA256SUMS` lists for the package. Upper and
  lower case do not matter.
- **Linux:** `sha256sum --check --ignore-missing SHA256SUMS` must report `OK`.
- **macOS:** `shasum -a 256 --check --ignore-missing SHA256SUMS` must report `OK`.

### Check where a package was built

Since version 0.1.0-beta.5, GitHub also records which source code and which workflow a package was built from. To check
this, you need the [GitHub CLI](https://cli.github.com/). Sign in with `gh auth login` and run:

```
gh attestation verify <package> --repo maki-chan/mc3000-recharged
```

For Windows, this only works with the `-unsigned` packages. The signed ones are created from them on the computer of the
maintainer, because the key for the signature must not be stored on GitHub.

If this succeeds, the package was built on GitHub by a workflow of this repository, and nobody has changed it since then.
The source code is the commit that the command shows with `--format json`. This does not prove that the source code has no
errors or that the program is safe.

For releases that GitHub shows as immutable, you can also check that a file is still the one that was published:

```
gh release verify <tag> --repo maki-chan/mc3000-recharged
gh release verify-asset <tag> <package> --repo maki-chan/mc3000-recharged
```

## Build and test

Requires the .NET 11 SDK (11.0.101 or newer).

```
dotnet build
dotnet test
```

The build tools of Avalonia send usage data. To prevent this, set the environment variable
`AVALONIA_TELEMETRY_OPTOUT` to `1` before you build.

## Desktop application

```
dotnet run --project src/Mc3000Recharged.App
dotnet run --project src/Mc3000Recharged.App -- --simulate --speed 60
```

The first command connects to a real charger by USB and only reads from it. Close the official software first. If there
is no charger, or if the connection is lost, the application keeps trying to connect. The last values stay visible until
then, but are dimmed. The battery type is the one that is set for the slot, because the charger does not detect it.

The application can only be open once for each user, also with the simulated charger. If you start it again, it only
tells you so. Close it before you use the command line program with the same charger, because both could receive
the answers.

The second command uses the simulated charger. `--speed` makes it run faster, and the time axis of the curves with it.
Language, appearance, polling rate, and time range are stored on this computer and kept after a restart.

If the charger aborts a program, it often reports the error only for a moment. The application therefore shows the last
error of each slot, and its time, until the slot runs again or you hide the notice. It is not kept after a restart. An
error shorter than a second can be missed at the standard polling rate. If the battery of a running slot is gone, the
application shows a connection break anyway.

### Recordings

The application records every program of every slot by itself, with all readings, the settings of the slot and the name of its
preset. They are stored on this computer, on Windows in
`%LOCALAPPDATA%\MC3000 Recharged\recordings.db`, and saved every second. Those of the simulated charger are in a file of their own.
While the application is open, no other program can open the file. If another one already has it open, for example a database tool,
the application says so, keeps the new values, and saves them as soon as the file is free.

While the application is closed, nothing is recorded, but a real charger goes on. The application therefore asks before you
close it while a slot is running. If the slot still runs the same program after the next start or after the connection was
lost, its recording goes on with a gap. Otherwise, it ends, and the next program gets a new one. The start is missing if a
program was already running before the application could read it.

A cycle is a single recording that is divided into steps. Whether a real charger counts capacity and time again for each
step has not been checked yet.

The page "Recordings" lists them, with the running ones at the top. Its capacity is the one of the last discharge, or of the last
charge if there was no discharge. Select one to see its curves, values, steps and the settings of its slot. Hold Ctrl, or use the
checkboxes, to compare up to four of them. Then, all curves begin at the same point, and each one has the name of its
slot at its end, with the start of the recording if the same slot appears more than once. Move the mouse over a column in the
sidebar to bring the curves of that recording to the front.

The time axis shows the time since the start, or the time of day for a single recording. If the clocks are changed in between, an
hour appears twice or is missing there, but the curves go on evenly.

You can add a note and mark recordings that you want to keep. Nothing is deleted automatically yet. Deleting a recording yourself
cannot be undone, and one that has not ended cannot be deleted.

### Test mode for writing, starting and stopping

```
dotnet run --project src/Mc3000Recharged.App -- --allow-writing
```

**Use the test mode at your own risk. Wrong settings can damage batteries and cause fires.** It is meant for testing, not for
everyday use. Stay with the charger, and be ready to stop it with its own buttons.

This allows the application to write settings to a real charger, and to start and stop its slots. Writing has been tried
only a few times so far: The application wrote settings for NiMH batteries to all four slots, they were correct when
read again later, and three slots were started at the charger. Starting and stopping with the application has been tried
only a few times too, with NiMH batteries, and both worked. A notice shows that the test mode is on, and it ends with the
application.

After each write, the application reads the settings back, compares every value, and lists those that differ. Also
compare them with the display of the charger before you start anything. According to firmware 1.27, the charger does not
check the voltages itself. If it refuses other values, it resets the slot to the factory settings, but still reports
success. **The default program of the charger is for Li-ion batteries and charges to 4.2 V, which is dangerous for NiMH
batteries. Never start before the battery type of every slot with a battery is correct.**

The charger does not answer the commands to start and stop. The application therefore watches the slots, and says so if
they do not report the effect within 10 seconds. It never repeats a command by itself. Until every slot has answered and
the effect is visible, the slots cannot be started, but always be stopped. The same applies after connecting and while
answers are missing. If no slot is running after all, stopping may then open the setup menu of the charger. **During the
first seconds after a start, the charger may not react to USB, and stopping has not been tried then. Use its own buttons in
this case.**

### Settings of the slots

Click one or more slots to see their settings at the side. If the slots differ, a setting is shown as mixed and stays
as it is until you enter a new value. With the simulated charger or in the test mode, the changes can be written to all
selected slots at once. Writing does not start anything. The charger can only start and stop all four slots together.

### Presets

A preset is a complete program with a name, for example for one type of battery. Create it on the page "Presets", or save
the settings of a slot with "Save as preset". At the side of the overview, a preset only fills in the settings, so that
you can check them before you write them. "Use for slots…" on the page "Presets" writes them directly, but never to a
running slot. **A preset does not know which battery is in the slot. Check the battery type before you start.**

A slot shows the name of a preset as long as all settings are the same. Changing or deleting a preset does not change any
slot. Presets are stored on this computer, and resetting the settings of the application does not delete them.

"Export" saves the selected preset or all of them as a JSON file, for example as a backup or for another computer.
"Import…" first shows what is in such a file. You select the presets, and decide for each name that already exists
whether to keep both or to replace yours. Presets with values that the charger does not allow are not imported.
**The application cannot know whether imported values fit your battery. Check them before you start.**

## Command line

```
dotnet run --project src/Mc3000Recharged.Cli -- monitor --simulate --speed 60
```

The commands are `info`, `slots`, `settings`, and `monitor`. Options follow the command, and `--help` lists them.
`--version` or `-V` shows the version.
On a terminal, results are shown as colored tables, and `monitor` updates its table in place. In files and pipes,
or if `NO_COLOR` is set, the output has no colors and `monitor` writes one line per reading. Errors and warnings go
to standard error. The exit code is 0 for success, 1 for problems with the charger, and 2 for wrong arguments.

`monitor` reads the four slots in turn. Two options make it poll faster than the official software:

| Option | One poll every | Values per slot and second |
| --- | --- | --- |
| none (Standard) | 250 ms | 1 |
| `-r`, `--high-res` (High Resolution) | 100 ms | 2.5 |
| `-R`, `--highest-res` (Highest Resolution) | 50 ms | 5 |

Highest Resolution is not recommended: according to firmware 1.27, the charger already averages its measurements over
about 1.3 seconds, so it mostly means more requests. In a test with a real charger, but only with empty slots, all
requests were answered at both faster rates.

Without `--simulate`, the program connects to a charger by USB. Close the official software first, and never use
both during a firmware update.

## Safety

- Only six known commands can be sent. Everything else, including firmware updates, is refused before it reaches
  the USB connection. The command line program, and the desktop application with a real charger,
  are further limited to the three commands that read data. Only the test mode of the desktop application
  adds the commands that write settings, start, and stop.
- Settings are checked against the limits of the battery type before they are written, and read back afterwards.
- Every write request is decoded and checked again directly before it is sent, even if it was not created by this
  library. Requests with values outside the limits never reach the USB connection.
- Before all slots are started, the settings of all four slots are read and checked. If one of them is outside the
  limits or cannot be checked, as with NiZn and RAM batteries, nothing is started. This also applies to empty slots.
- Nothing is started either if a slot with a battery has other settings than those that were last shown or written. The
  application only knows this for slots whose settings it has shown or written since it was started.
- Nothing is started if every slot is empty or already running. It is enough if one slot with a battery is not running.
- Nothing is started while a slot reports an error, because the charger would only clear the error.
- The command to stop is not sent if no slot is running, because the charger would open its setup menu. In case of doubt,
  the command is sent anyway: if a slot does not answer, and during the first 10 seconds after a start.
- If the charger reports a trickle time other than Off, End, or Rest, it is shown as unknown and not written back.
- Temperatures are shown and written in the unit that is set at the charger, °C or °F. The unit is read again before each
  write and each start, and nothing is written or started if it is unknown. A temperature that was entered in another unit is
  not written.
- The cut-off temperature can be 20 to 70 °C or 68 to 158 °F, like in the menu of the charger. Nothing is started if a slot has
  another one.
- Settings are not written while a slot is running, with firmware older than 1.12, or for NiZn and RAM batteries.

## Unconfirmed parts of the protocol

The live values were compared with the display of a real charger while it charged a NiMH battery. The voltage is the one
that the display calls "Voltage", not the "Average". The latter is in bytes 25 and 26, which are not used.

Tests with NiMH batteries have also shown:

- After a program was stopped with the key of its slot, the charger keeps sending the last voltage by USB, even if the
  battery is taken out. After all slots were stopped at once, the voltage stays current. The application shows a voltage
  that may be old as the last measurement, until it changes.
- Byte 27 of the live data contains the LEDs of all slots. The LED of an empty slot is off. This is how the application
  recognizes that there is no battery.
- While three slots were discharging with 500 mA, the current was reported without a sign. Capacity, energy, power, and run
  time matched what follows from current, voltage, and time during three and a half minutes. They have not been compared with
  the display.
- When a battery was taken out while its slot was discharging, the slot reported error 132 for about a second, with its LED
  off, and then standby. The display said "Connection Break" for a moment, and then "No Battery". After the battery was
  inserted again, the slot stayed in standby and reported the current voltage. The other slots were not affected. This was
  the same with two slots.
- When the contact to the battery was only lost for a moment, "Connection Break" stayed. It went away after the battery was
  taken out until the display said "No Battery". After the battery was inserted again, the slot could be started with the
  application. This was observed by a user at the charger. Presumably, the firmware takes only a longer interruption for a
  battery that was taken out, but this has not been checked.
- Error 133 went away by itself after about 16 seconds, and the slot was in standby again. This was measured once. Whether
  other errors do the same is unknown.
- The commands to start and stop work. The setup menu stayed closed when running slots were stopped. While all slots were
  running, the command to start had no visible effect. After a battery was inserted while other slots were running, the
  command to start also started its slot. Each of this was tried only once or twice.
- Opening the program menu of the charger can replace settings that were written by USB with its default program for
  Li-ion batteries. Check the settings before you start.
- When the temperature unit is changed in the menu of the charger, it resets the settings of all slots. The application reads
  them again, drops all changes that were not written yet, and does not start a slot with a battery before its settings were
  shown again. **Never change the unit while a slot is running, and check the settings afterwards.** The live values do not
  contain their unit. If the temperatures jump, the application therefore reads the unit again before it shows them. This has
  only been tested with the simulated charger.

Known from an analysis of firmware 1.27, but not checked with a real charger yet:

- Settings response: trickle time and rest after discharging (bytes 30 and 31), which were always 0 in the test
- The mode codes of NiZn and RAM batteries
- The names of the error codes, except 132 ("Connection Break") and 133. For the latter, the display said "Check Voltage" after
  starting with NiMH batteries in slots that were set to Li-ion.
- A capacity limit or restart voltage of 0 means off. The charger reports both values, but their effect is untested.
- Below 0 °C, the top bit of a temperature is its sign, for the battery and for the charger. The charger never reports less than
  -10.0 °C.
- If the charger is set to °F, all temperatures that it sends are in °F, and the cut-off temperature is too, both when it is
  read and written. Below 20 °C or 68 °F, the charger would not check the temperature of the battery at all.
- The command to stop opens the setup menu if no slot is running, and the command to start only clears the errors if there
  are any.

Still unknown:

- Whether the charger accepts the command to stop during the first seconds after a start, when it hardly answers

## Use of AI

Large parts of the code, the tests, and the documentation were written with Claude, an AI tool by Anthropic. The maintainer
decides what is built, and reviews the changes before they are committed. Each commit that an AI tool helped to create names it
in a `Co-Authored-By` line. The rules for contributions are in [CONTRIBUTING.md](CONTRIBUTING.md#use-of-ai).

## Security

Please report vulnerabilities privately, as described in [SECURITY.md](SECURITY.md).

## License

[MIT](LICENSE)
