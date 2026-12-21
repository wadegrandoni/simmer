# Split Second end-to-end tests

Runs simmer's real generator, keystroke provider, simulator, parser and scorer against the installed
Split Second National FIS. Run after installing a new Split Second version:

```powershell
$env:SIMMER_SPLITSECOND_E2E = '1'
dotnet test tests/Simmer.SplitSecond.Tests --logger "console;verbosity=detailed"
```

Takes about a minute. Close Split Second first (it is single-instance) and keep off the keyboard and
mouse: simmer sends real keystrokes, so the desktop must be unlocked and focus will move. Without the
variable the tests are skipped. Set `SPLITSECOND_EXE` if it is installed somewhere unusual.

Race files and screenshots from each run are kept in `%TEMP%\simmer-e2e`.

## How Split Second behaves

- It is a Delphi app. Menus, dialogs and the status bar can all be driven with window messages.
- It ignores command line arguments and reopens the last race, so races are loaded with File > Open.
- F11/F12 only work in **practice mode**, which needs *no timer configured* in Timing > Setup and Test.
  With one selected, even if disconnected, it uses demo mode: the keys do nothing and the timing window
  closes after 2 minutes. The harness clears the timer for the run and then restores the settings.
- Its settings are in `National FIS Defaults.NatFIS` in its data folder. That is `Documents\Split Second\National FIS`
  unless it has been moved, in which case the registry value `HKCU\Software\Split Second\National FIS\Data Folder`
  says where (for example `C:\timing`). Older copies elsewhere, such as in `%LOCALAPPDATA%\VirtualStore`, are not used.
- The red *Practice Start [F11]* and *Practice Finish [F12]* labels have no window handles, so they can't be read
  from outside. The saved settings are the only way to tell practice mode from demo mode.
- After the last forerunner it offers FD, FE, ... until the operator keys in bib 1.
- Its race file reader works line by line. XML comments and `<X />` are rejected, and `<X></X>` on one
  line loads but silently drops every competitor. Empty elements need `<X>` and `</X>` on separate lines.
- It declares race files as UTF-8 but saves them in the Windows ANSI code page, so accented names are not valid UTF-8.
- It re-creates the race file on every save, and saves the old race when another is opened. Creation time is
  therefore not a reliable way to find the newest race.
