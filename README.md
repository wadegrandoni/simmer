# Simmer

**A practice partner for ski race timing operators who use Split Second.**

Simmer plays the rest of the crew. The starter, finish controller and jury talk to you over your speakers, you
answer out loud as you would on the radio, and Simmer sends start and finish pulses to Split Second while you run
the timing. It can throw in the things that go wrong on a real hill: no-shows, crashes, re-runs, false starts and
disqualifications. At the end it compares the race you recorded with the race it ran, and gives you a score.

![Simmer running a race](docs/images/simmer-simulation.png)

> [!IMPORTANT]
> **Simmer is not affiliated with Split Second in any way.** Split Second, Inc. did not make it, and does not
> endorse, sponsor or support it. Please don't contact them for help with Simmer. "Split Second" is their name and
> is used here only to say which program Simmer works with.
>
> Simmer is a simulator for practice, shared free for anyone to use at their own discretion and risk, with no
> warranty. **Never use it on a computer that is timing a real race.**

## Contents

- [What you need](#what-you-need)
- [Step 1: Install Split Second](#step-1-install-split-second)
- [Step 2: Install Simmer](#step-2-install-simmer)
- [Step 3: Turn on practice mode](#step-3-turn-on-practice-mode)
- [Step 4: Run your first race](#step-4-run-your-first-race)
- [Setting up race files](#setting-up-race-files)
- [What to say](#what-to-say)
- [Adding chaos](#adding-chaos)
- [Understanding your results](#understanding-your-results)
- [Troubleshooting](#troubleshooting)
- [Build from source](#build-from-source)
- [License and credits](#license-and-credits)

## What you need

- A 64-bit Windows 10 or 11 computer with 8 GB of memory (16 GB recommended) and 1.5 GB of free disk space
- A microphone, and speakers or a headset. A headset works best.
- Split Second National / FIS, version 27.02 or later. It is free to practice with, and **you don't need a license
  or key**.

Once both programs are installed you don't need the internet. Simmer recognizes your voice on your own computer and
never sends it anywhere.

## Step 1: Install Split Second

1. Go to the official download page, <https://splitsecond.com/software.php>.
2. Under **National / FIS Software**, download the latest installer. Choose this one, not *Ski Club Unleashed!*,
   which is a different program that Simmer has not been tested with.
3. Run the installer and accept the suggested settings.
4. Open **National FIS** from the Start menu. It may mention demo mode or a missing key. That's fine, carry on.

### You don't need a license key to practice

A Split Second license and key are for timing real races. Practicing is free, in the program's own **practice mode**:

| | Practice mode | Demo mode |
|---|---|---|
| When you get it | **No** timer is selected | A timer is selected, but you have no license |
| Time limit | **None**, "with or without a key" | Closes after 2 minutes |
| Works with Simmer | **Yes** | No |

Step 3 makes sure you're in practice mode.

## Step 2: Install Simmer

1. Download `Simmer-Setup-<version>.exe` from the [Releases page](https://github.com/wadegrandoni/simmer/releases).
   It is about 800 MB, because the voices and speech recognition are included.
2. Run it. You don't need an administrator password.
3. Windows may say **"Windows protected your PC"**, because the installer isn't signed with a paid certificate.
   Click **More info**, then **Run anyway**.

<details>
<summary>How to check that your download is genuine</summary>

Open PowerShell in your Downloads folder, run this, and compare the result with the `.sha256` file on the Releases page:

```powershell
Get-FileHash .\Simmer-Setup-1.1.1.exe
```
</details>

The installer also puts a sample race in your **Documents\Simmer** folder: a men's slalom with 30 made-up racers.
You'll use it in Step 4.

To uninstall, use **Settings > Apps**. Your race files in Documents, and your settings in `%LOCALAPPDATA%\Simmer`,
are left alone.

## Step 3: Turn on practice mode

You only do this once. **It is the most important step:** if a timer is selected in Split Second, even one that isn't
plugged in, Split Second ignores everything Simmer sends.

1. In Split Second, choose **Timing > Setup and Test**.
2. On the **Timer** tab, choose **Serial**, and set **Serial Port** to **none**.
3. Click **OK**.

![Split Second's Setup and Test screen with no timer selected](docs/images/splitsecond-timer.png)

> [!WARNING]
> If you also time real races on this computer, write down your timer settings first and put them back before race
> day. With your real timer selected, Split Second ignores Simmer, which also protects your real races.

## Step 4: Run your first race

### In Split Second

1. Choose **File > Open Race** and open `Documents\Simmer\Sample Slalom - 30 racers.NatFIS`. The bottom of the window
   should say **Alpine, Slalom, Men - 30 Comps**.
2. Choose **Timing > Time > 1st Run**.
3. This message tells you that practice mode is on. Click **OK**.

   ![Split Second's practice mode message](docs/images/splitsecond-practice.png)

4. Look for the red labels **Practice Start [F11]** and **Practice Finish [F12]** in the timing window. If you see
   them, you're ready. If you don't, go back to Step 3.

### In Simmer

![Simmer's setup screen](docs/images/simmer-setup.png)

1. Start Simmer from the Start menu. Scroll down to **Real-Time Scoring** and check that **Auto-detected** shows the
   same file you opened in Split Second.
2. Choose your **Microphone** and click **Test** beside it. The bar should move when you talk.
3. For your first race, drag every slider in the **Chaos** section to **0**.
4. Under **Split Second Connection**, click **Test Connection**. It should say **Connected**.
5. Click **Simulation** at the top, then **Start**.

### During the race

Arrange the two windows so that you can see both. Then do your job as the timing operator:

1. **Listen and repeat.** When the starter says "one five on, one six in", say the same back. You have about two and
   a half seconds to start answering after each call. Green means Simmer heard you correctly; red means it didn't.
2. **Watch Split Second.** Each racer should move from **Start** to **On Course** to **Finished** as they are called.
3. **After the last forerunner starts, type `1` and press Enter in Split Second.** It keeps offering more forerunners
   (FD, FE...) until you tell it that bib 1 is in the gate. This catches everyone the first time!

![Split Second's timing window during a practice race](docs/images/splitsecond-timing.png)

Simmer briefly brings Split Second to the front to send each pulse, so avoid typing in other programs during a race.

A 30-racer slalom takes 20 to 25 minutes. You can **Stop** at any time, or shorten **Avg Run Time** and **Start
Interval** for a quicker race. When it finishes, click **Results**.

## Setting up race files

This is the part that trips people up, so it's worth knowing how it works.

**Simmer and Split Second share one race file.** Simmer reads the start list from it. Split Second records your
timing into it. Simmer then reads it again to score you. So there are only two rules:

1. **Both programs must use the same file.**
2. **Start each practice with a file that has no first-run times in it.**

The files end in `.NatFIS`, and you can call them anything you like. Keep them together in one folder, such as
`Documents\Simmer`.

### Option A: use the sample

`Documents\Simmer\Sample Slalom - 30 racers.NatFIS` is ready to go. Split Second saves your times into it, so before
you practice with it again, replace it with the clean copy that came with Simmer. Paste this into File Explorer's
address bar to find it:

```
%LOCALAPPDATA%\Programs\Simmer\Samples
```

### Option B: let Simmer make one

This is the easiest way to get a fresh race every time.

1. On Simmer's **Setup** screen, choose the race name, type (slalom, giant slalom, super-G or downhill), gender and
   number of competitors. Tick **Random order** if you want bibs to start out of order.
2. Click **Generate NatFIS File** and save it in your practice folder. Simmer invents the racers, adds three
   forerunners, and selects the new file for you.
3. In Split Second, choose **File > Open Race**, open that file, then choose **Timing > Time > 1st Run**.

### Option C: practice with your own start list

Want to rehearse Saturday's race with the real bibs? You can, but **always work on a copy**, because practice times
are saved into the file.

1. Open your race in Split Second and choose **File > Save As**. Give the copy an obvious name, such as
   `PRACTICE Saturday SL`, and save it in your practice folder.
2. In the copy, check that:
   - every racer has a **bib** and a **start number**
   - the **gender** you want is the one showing (change it with **File > Change Gender**)
   - there are **no first-run times** yet
   - your forerunners are entered on the **Run Data** tab, if you want them. Simmer uses up to three.
3. In Simmer, under **Real-Time Scoring**, click **Browse File...** and choose the copy.
4. Set **Race Type** and **Gender** in Simmer to match. Simmer takes the racers from the file, but the pace and
   style of the starts come from its own settings.
5. Back in Split Second, with the copy still open, choose **Timing > Time > 1st Run**.

Simmer practices first runs only.

### Check you have the right file

Before you click **Start**, compare the two. The name after **Auto-detected** in Simmer must match the name in Split
Second's title bar.

When Simmer starts, or when you click **Refresh**, it picks the newest file in your practice folder. Split Second
re-saves files as you switch between races, so the newest one isn't always the one you want. If Simmer shows the wrong
name, click **Browse File...** and choose the right one.

To use a different folder, click **Browse Folder...** under **Real-Time Scoring**.

## What to say

Say bib numbers one digit at a time: bib 15 is "one five". Forerunners are "F one", "F two" and "F three".

| You hear | You say |
|---|---|
| **Starter:** "One five on, one six in" | "One five on, one six in" |
| **Finish:** "Sight one five" | "Sight one five" |
| **Finish:** "Finish one five" | "Finish one five" |
| **Starter:** "One five on, one six missing" | "One five on, one six missing" |
| **Jury:** "Bib one six DNS" | *Hold Ctrl:* "Timing confirms one six did not start" |
| **Jury:** "Racer one five has abandoned course" | *Hold Ctrl:* "Timing confirms one five will not finish" |
| **Jury:** "Skier one five missed gate 20, going to DSQ" | **Nothing.** Don't answer disqualifications. |

The **jury is on a separate radio**, so hold down the left **Ctrl** key while you answer, and let go when you finish.
You can change the key with **Jury Radio PTT** on the Setup screen.

For the full list of calls and what to do about each one, click **Print Cheat Sheet** on the Setup screen. **Print
Start List** and **Print Timing Worksheet** are there too. They open as PDFs that you can print or keep on a second
screen.

## Adding chaos

Once you're comfortable, turn up the sliders on the Setup screen.

| Setting | What happens | What you do in Split Second |
|---|---|---|
| **DNS Rate** | A racer isn't in the gate | Put the next racer in the start |
| **Provisional start** | A no-show turns up later and is allowed to start | Type their bib at the start, then check that the right racer is next |
| **DNF Rate** | A racer leaves the course | Click them under **On Course** and mark them DNF |
| **Re-Runs** | A racer is stopped by something on the course | Use **False Start** to put them back, and expect them again later |
| **Jury DSQ Rate** | A racer finishes but is disqualified | Keep their time. Apply the DSQ after the race, from Simmer's referee report |
| **False Pulses** | A pole hits the wand, or a bird crosses the beam | Ask "Starter report last skier started" or "Finisher report last skier finished", then use **False Start** or **False Finish** |

Try adding them one at a time.

You can also click **Request Hand Time** during a race to practice recording hand times.

## Understanding your results

![Simmer's results screen](docs/images/simmer-results.png)

- **Performance Score** compares the finishes in Split Second with the race that Simmer ran.
- **Missing Finishes** are racers who finished, but have no time in Split Second.
- **Spurious Times** are times given to someone who didn't finish.
- **Out of Order** usually means that times went to the wrong bibs.
- **Call History** shows each call, what Simmer heard you say, and whether it counted. This is separate from the
  Performance Score.

If anyone was disqualified, click **View Referee Report**, apply the DSQs in Split Second, and click **Verify NAT
File** to check your work.

## Troubleshooting

| Problem | Try this |
|---|---|
| **Racers never start or finish in Split Second** | A timer is selected. Repeat [Step 3](#step-3-turn-on-practice-mode), then look for the red **Practice Start [F11]** label. Simmer warns you about this on its Setup and Simulation screens. |
| **Simmer says another copy is running without a window** | An earlier copy didn't shut down properly. Click **Yes** to end it. Only one copy of Simmer runs at a time, since two would both send keys to Split Second. |
| **The timing window closes after 2 minutes** | That's demo mode, which has the same cause and the same fix. |
| **Test Connection says "Not Found"** | Open the timing window in Split Second: **Timing > Time > 1st Run**. The main window isn't enough. |
| **Bib 1's time went to "FD"** | Type `1` and press Enter at the start in Split Second after the last forerunner. |
| **"Bib in start already has a time for this run!"** | The file has times from an earlier practice. Start with a [fresh file](#setting-up-race-files). |
| **Simmer calls bibs that aren't in my race** | The two programs have different files open. See [Check you have the right file](#check-you-have-the-right-file). |
| **Simmer doesn't hear me** | Check the **Microphone** setting and click **Test**. Use a headset, and wait for each call to end before you answer. |
| **Split Second won't open the file** | Update Split Second, or make a new file with **Generate NatFIS File**. |

Still stuck? [Open an issue](https://github.com/wadegrandoni/simmer/issues) and describe what you did and what
happened. Logs are in `%LOCALAPPDATA%\Simmer\Logs`. They include what Simmer heard you say, so look through them
before you share them.

## Build from source

You need Windows and the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```powershell
./build/Get-SpeechModels.ps1                 # once; downloads about 800 MB
dotnet run --project src/Simmer.UI.Wpf       # run it
dotnet test                                  # run the tests
./build/Build-Installer.ps1                  # make dist/Simmer-Setup-<version>.exe
```

The tests in `tests/Simmer.SplitSecond.Tests` drive a real copy of Split Second and are skipped by default. See
[their README](tests/Simmer.SplitSecond.Tests/README.md).

## License and credits

Copyright (C) 2026 Wade Grandoni

Simmer is free software under the [GNU General Public License v3.0](LICENSE). You may use, change and share it. If you
share it, changed or not, you must pass on the source code under the same license. It comes with no warranty.

Speech recognition uses NVIDIA's Parakeet TDT 0.6B v2, and the voices are Kokoro. Both run on sherpa-onnx. See
[ThirdPartyNotices.txt](src/Simmer.UI.Wpf/Resources/ThirdPartyNotices.txt) for everything Simmer includes.
