# WinGlance — User Manual

WinGlance is a portable, always-on-top floating panel for Windows 10 and Windows 11 that displays **live thumbnail previews** of your monitored application windows. It enables instant **one-click window switching**, making it ideal for power users who work with multiple instances of the same application (e.g., several VS Code editors, Chrome windows, or terminals), and shows at a glance which coding agent is working, done, or waiting for you.

<img src="images/preview.png" alt="The WinGlance panel showing two groups of live window thumbnails, Windows PowerShell and Command Prompt, with colored borders and coding agent badges" width="1020">

In this example, WinGlance monitors two applications. In the **Windows PowerShell** group, Claude Code waits for a permission answer in `web-client` (red, with a blinking ring: it has waited longer than the reminder delay), has finished its turn in `docs-site` while you were elsewhere (orange), and is working in `api-server` (blue badge); OpenCode runs in `infra`. In the **Command Prompt** group, a confirmation dialog blocks `db-backup` (yellow). Next to each badge, the time since the window's status last changed.

---

## Table of Contents

1. [Getting Started](#1-getting-started)
2. [Interface Overview](#2-interface-overview)
3. [Preview View](#3-preview-view)
4. [Applications View](#4-applications-view)
5. [Settings View](#5-settings-view)
6. [LLM-Assisted Analysis](#6-llm-assisted-analysis)
7. [Global Hotkeys](#7-global-hotkeys)
8. [Keyboard Shortcuts Reference](#8-keyboard-shortcuts-reference)
9. [Configuration Files](#9-configuration-files)
10. [Default Settings Reference](#10-default-settings-reference)
11. [Troubleshooting / FAQ](#11-troubleshooting--faq)

---

## 1. Getting Started

### 1.1 System Requirements

- **Windows 10 or Windows 11** with Desktop Window Manager (DWM) enabled.
  DWM is enabled by default on all modern Windows systems. It may be disabled in some Remote Desktop sessions.
- No additional runtime or framework installation required (the executable is self-contained).
- No administrator privileges required.

### 1.2 Installation

WinGlance is a **portable single-file application**. There is no installer.

1. Download `WinGlance.exe`, or build it from source (see the [README](../README.md#build-from-source)).
2. Place it anywhere on your computer — your Desktop, a dedicated folder, or even a USB drive.
3. That's it. Double-click to run.

**To uninstall**: delete `WinGlance.exe` and, optionally, the `config.json` file located next to it, and the `%LOCALAPPDATA%\WinGlance\` folder (log file, and the configuration if the executable was in a read-only location).

### 1.3 First Launch

When you start WinGlance for the first time:

- A small floating panel appears near the top-left corner of your screen.
- The panel is **empty** because no applications are monitored yet.
- A **system tray icon** appears in your taskbar notification area.

### 1.4 Quick Start

1. **Launch** WinGlance by double-clicking `WinGlance.exe`.
2. **Right-click** anywhere on the panel to open the navigation menu.
3. Select **Applications**.
4. **Check** the applications you want to monitor in the list.
5. Click **Save Configuration**.
6. Click the **←** button in the title bar (or press **Esc**) to go back to the Preview view.
7. Live thumbnails of all windows from your selected applications now appear. **Click any thumbnail** to instantly switch to that window.

---

## 2. Interface Overview

### 2.1 The Floating Panel

WinGlance appears as a borderless window that stays **always on top** of other windows. Key characteristics:

- **Drag** the title bar to move the panel anywhere on screen.
- A **resize grip** at the bottom-right corner lets you resize the panel. In the **Fit to panel** layout (default), thumbnails grow and shrink with it.
- The panel's **transparency** is adjustable (default: 85% opaque).
- The panel automatically follows your **Windows dark/light theme** and adapts in real time if you change your system theme.

### 2.2 Navigation

WinGlance has four views: **Preview**, **Applications**, **Settings**, and **Prompt Editor**.

To switch between views, **right-click anywhere on the panel**. A context menu appears with the following options:

<img src="images/context-menu.png" alt="The panel's context menu with the items Preview, Applications, Settings, Prompt Editor and Exit" width="220">

| Menu Item         | Action                                         |
| ----------------- | ---------------------------------------------- |
| **Preview**       | Show live window thumbnails (default)          |
| **Applications**  | Choose which apps to monitor                   |
| **Settings**      | Configure WinGlance                            |
| **Prompt Editor** | Edit the LLM prompt and watch the analysis log |
| **Exit**          | Quit the application                           |

Outside Preview, the title bar shows the open view's name (e.g., "WinGlance · Settings") and a **←** button that brings you back to Preview; **Esc** does the same. The Settings view also opens from the **⚙ Options** panel (**All settings…**).

Window tracking continues while another view is open, so indicators are up to date when you come back to Preview.

### 2.3 Title Bar Buttons

- **Options** (⚙): opens the Options panel, a quick settings panel under the title bar. Changes apply at once and are saved when the panel closes. **All settings…** opens the full Settings view.
  - **Transparency**, from 0 % (opaque) to 70 %, applied as you move the slider.
  - **When switching to a window**: the blinking red frame and the side click played when you switch to a window (see [Section 3.5](#35-switching-windows)).
  - **Windows**: **Most urgent first** and **Only the windows that need me** (see [Section 3.10](#310-sorting-and-filtering)).
  - **Coding agents**: the notifications sent when an agent finishes or needs you (see [Section 3.8](#38-coding-agent-indicators)).
- **Minimize** (—): minimizes the panel to the Windows taskbar.
- **Full screen** (□): the panel covers its whole screen; in the Fit to panel layout the thumbnails grow to fill it. Click again (❐), press **F11** or **Esc**, or double-click the title bar to go back. When you click a thumbnail whose window is on the same screen, the panel stays full screen but goes behind that window so it does not hide it; on another screen, it stays in front. Click the panel, press the hotkey or double-click the tray icon to bring it back in front.
- **Close** (×): behavior depends on your settings:
  - If **Close to system tray** is enabled (default): hides the panel to the system tray.
  - If disabled: exits the application entirely.

<img src="images/options.png" alt="The Options panel with the Transparency slider, the switching options, the Most urgent first and Only the windows that need me options, the agent notification option and the All settings button" width="272">

### 2.4 System Tray

WinGlance places an icon in the Windows system tray (notification area) at launch.

| Action                    | Result                                  |
| ------------------------- | --------------------------------------- |
| **Double-click** the icon | Show or restore the panel               |
| **Right-click** the icon  | Context menu: Show/Hide, Settings, Exit |

The tray icon remains visible even when the panel is hidden, so you can always bring it back.

When coding agents need you, a **counter** appears on the tray icon: the number of agents waiting for your answer plus those whose finished turn you have not seen yet. It is red when at least one agent waits for an answer, orange otherwise. Hover the icon for the details, e.g. "WinGlance · 2 agents waiting for you, 1 finished".

---

## 3. Preview View

### 3.1 Overview

The Preview view is the main view of WinGlance (see the screenshot at the top of this manual). It displays **live thumbnail previews** of all windows from your monitored applications. Thumbnails are rendered in real time by the Windows Desktop Window Manager — they are not static screenshots and update continuously with zero CPU cost.

### 3.2 Thumbnail Grouping

Thumbnails are **grouped by application** (unless **Sort by urgency** is on, see [Section 3.10](#310-sorting-and-filtering)). Each group has a header showing:

- The application icon
- The application name
- The number of open windows in parentheses (e.g., "VS Code (3)")

### 3.3 Layout Modes

Four layout modes are available (configurable in Settings):

| Mode             | Description                                                                                                 |
| ---------------- | ----------------------------------------------------------------------------------------------------------- |
| **Fit to panel** | Thumbnails take the largest size the panel allows, spread over as many rows and columns as needed (default) |
| **Horizontal**   | Thumbnails arranged in a horizontal strip                                                                   |
| **Vertical**     | Thumbnails stacked top-to-bottom                                                                            |
| **Grid**         | Thumbnails arranged in a multi-column grid                                                                  |

### 3.4 Thumbnail Contents

Each thumbnail displays:

- A **live preview** of the window content, with the window's proportions kept (empty bands fill the rest).
- Below it, the **window title** (truncated with "..." if too long), preceded by any status badges (coding agent, **Not Responding**, **Awaiting Action**) and by the **time since the status last changed**, e.g. "12 min" or "1 h 05". Badges sit below the preview because Windows draws live previews above everything else. This row grows with the thumbnail (up to 2.5 times), so its text stays readable on large thumbnails.
- Hover over a thumbnail to see the **full window title** in a tooltip.

The time is shown for windows that have a status: a coding agent, or an attention state (not responding, dialog, flashing, awaiting action). For an agent, it counts from its last status change (for example since it stopped working), not from the moment you looked at the window. Turn it off in **Settings > Layout**.

Windows on another virtual desktop are not shown (their preview would be black); they appear when you switch to their desktop.

### 3.5 Switching Windows

**Left-click** on any thumbnail to instantly switch to that window:

- If the window is minimized, it is automatically restored first.
- WinGlance uses a workaround to reliably bring the window to the foreground, even when Windows would normally prevent focus stealing.
- A **red frame blinks three times** around the window, on whichever screen it is, so your eye finds it at once. The frame lets mouse clicks through. Turn it off in **Settings > General** or in the **⚙ Options** panel.
- A short, quiet **click** (a dry "tic", not a beep) tells you which screen the window is on: heard on the left for the leftmost screen, on the right for the rightmost one, in the center for a middle screen (with two screens: left and right; with one: center). Screens are ordered from left to right as Windows arranges them. Turn it off in **Settings > General** or in the **⚙ Options** panel.

### 3.6 Window State Indicators

Thumbnails display **color-coded borders** to communicate the state of each window. States are listed below in priority order (highest first):

| Border Color | State           | Meaning                                                                                                   |
| ------------ | --------------- | --------------------------------------------------------------------------------------------------------- |
| **Red**      | Not Responding  | The application has stopped responding. A red "Not Responding" badge also appears under the thumbnail.    |
| **Red**      | Agent waiting   | A coding agent in the window waits for your answer: a permission prompt or a question (see Section 3.8).  |
| **Orange**   | Flashing        | The window is requesting attention (e.g., a file transfer completed, a message was received).             |
| **Orange**   | Agent finished  | A coding agent finished its turn while you were in another window (see Section 3.8).                      |
| **Orange**   | Awaiting Action | The AI analysis found that the window needs you (see Section 3.7).                                        |
| **Yellow**   | Modal Dialog    | The window is blocked by a dialog box (e.g., "Save As", a confirmation prompt). Address the dialog first. |
| **Blue**     | Active          | This is the currently focused window.                                                                     |
| **Gray**     | Inactive        | Normal state — the window is running but not currently focused.                                           |

All indicators update automatically and clear when the condition resolves.

### 3.7 LLM Analysis Indicators

When LLM analysis is enabled (see [Section 6](#6-llm-assisted-analysis)), additional visual cues appear on thumbnails:

| Indicator                                            | Meaning                                                                                                           |
| ---------------------------------------------------- | ----------------------------------------------------------------------------------------------------------------- |
| Orange **"Awaiting Action"** badge and orange border | The AI detected that the window likely requires your attention (a dialog, error, prompt, or completed operation). |
| **Dimmed thumbnail** (reduced opacity)               | The AI classified the window as idle (no action needed).                                                          |

When an analysis fails (wrong key, endpoint unreachable, timeout), no indicator is shown: the error appears in the Prompt Editor's debug log and in the log file, and the analysis is retried a minute later.

### 3.8 Coding Agent Indicators

When **Claude Code** or **OpenCode** runs in a monitored window, a badge appears next to the window title, under the thumbnail:

<img src="images/agent-badges.png" alt="Four console thumbnails with the badges OpenCode · running in teal, Claude · idle in orange, Claude · permission prompt in red with a red border, and Claude · working in blue" width="1010">

| Badge                              | Meaning                                                                                  |
| ---------------------------------- | ---------------------------------------------------------------------------------------- |
| Blue **Claude · working**          | Claude is working on a turn.                                                             |
| Red **Claude · permission prompt** | Claude is blocked on you: a permission prompt, a question, an open dialog.               |
| Orange **Claude · idle**           | Claude finished its turn and waits for your next prompt: it needs you.                   |
| Teal **OpenCode · running**        | OpenCode runs in this window. OpenCode does not report whether it is working or waiting. |
| **+1**, **+2**… after the text     | Several agents run in the same window; the badge shows the most urgent one.              |

Hover the badge to see each session's name and folder.

A blue **Claude · 2 background tasks** badge means that Claude finished its turn but commands it started in the background (a server, a browser automation, a long build) are still running. Claude itself reports such a session as idle; WinGlance counts the commands its tools still run. When they all end, the badge turns orange, and so does the border until you look at the window. Background sub-agents that run no command are not detected.

While you are in another window, the thumbnail border turns **red** when an agent waits for your answer, and **orange** when an agent finishes a turn. The orange border clears as soon as you switch to the window; the red one comes back when you leave the window while the agent still waits.

It works with the Claude Code extension for VS Code, the `claude` command in a terminal, and agents started in the VS Code integrated terminal. In VS Code, WinGlance tells windows apart by the folder name in their title (`file - Folder - Visual Studio Code`). If two windows show the same folder name, their agents are not shown rather than shown on the wrong window. Windows Terminal runs all its windows in one process: there, WinGlance finds a session's window by its title when Claude Code shows the session name in it, as for the sessions BookFlow opens with `--name` (`✳ BookPublish BookPublish-43`). A session whose tab is not the active one in its window is found only if the window title shows its folder.

Badges refresh every 5 seconds. Turn them off in **Settings > Coding Agents**.

**BookFlow sessions.** BookFlow opens a Claude session on one BookTasks task in a Windows Terminal tab. For such a session, WinGlance shows the task instead of the session name under the thumbnail, e.g. "BookPublish - BookPublish-36 · cozy.t1 fr e3 : push". When the task goes **en attente**, the badge turns red and says what you must do (OTP code, CAPTCHA, a Publish click…); the notification says it too, and the **Next agent** hotkey takes you there. The session that holds the shared Amazon browser shows a small globe next to its badge. When the task is **faite** (or **abandonnée**), BookFlow closes the window: the badge goes away, usually without a "finished" notification (BookFlow is asked at most every 15 s, so a task closed just before Claude ends its turn can still give one). If `claude agents` does not list a BookFlow session, WinGlance still shows it from BookFlow's own list, and reads its state from the window title Claude Code sets: working while a spinner shows, idle once the turn is over, and a red **Claude · startup prompt** badge while the window only says "claude", which is Claude Code asking whether you trust the project folder. A new session is missing from `claude agents` for its first two minutes or so, and for as long as that question is not answered. Any Windows Terminal window running Claude Code whose title is still a bare "claude" gets that red badge too, with or without BookFlow. WinGlance reads the sessions with `python -m bookflow sessions --json`, run from the BookFlow folder, only while a Claude session bears a BookFlow name (`<Project> <Task>`) or a Python process started by Windows Terminal may be a BookFlow host. Turn this off, or change the folder, in **Settings > Coding Agents**.

**Notifications.** When an agent finishes its turn or starts waiting for you (permission prompt, question) while its window is not in front, WinGlance shows a Windows notification, e.g. "Claude finished · BookAmPlus" or "Claude needs you · BookAmPlus" with the reason. Click it to switch to the window. Agents already waiting when WinGlance starts are not notified. Turn notifications off in **Settings > Coding Agents** or in the **⚙ Options** panel; Windows' Do not disturb mode also silences them.

**Reminders.** When an agent has waited for your answer longer than the reminder delay (10 minutes by default) while you are in another window, a **red ring blinks** around its thumbnail and WinGlance shows a reminder notification ("Claude still needs you · BookAmPlus", with how long it has waited). The reminder is shown once per waiting period. Set the delay, or turn reminders off, in **Settings > Coding Agents**.

**Next agent hotkey.** Press **Ctrl+Alt+N** (configurable in **Settings > Global Hotkeys**) from anywhere to switch to the next window whose agent needs you: agents waiting for an answer first, then turns you have not seen yet, then idle agents. Press it again to go on to the next one; working agents are skipped.

### 3.9 Dynamic Window Tracking

- When a new window opens for a monitored application, its thumbnail appears automatically (within approximately one second).
- When a window is closed, its thumbnail is removed automatically.
- UWP / Microsoft Store applications (e.g., Calculator, Photos) are correctly identified by their real app name.

### 3.10 Sorting and Filtering

Two options change which thumbnails are shown and in what order. Both are in **Settings > Layout** and in the **⚙ Options** panel (**Windows**), and apply at once.

**Sort by urgency** (Options: **Most urgent first**) shows all the windows in one list, without application groups, the most urgent at the top left:

1. An agent waiting for your answer (permission prompt, question)
2. A window not responding, blocked by a dialog, flashing, or found awaiting action by the AI
3. An agent that finished its turn while you were elsewhere
4. An idle agent you have already seen
5. A working agent
6. Windows without agent or state

Within each level, the window in that status for the longest time comes first: the agent that has waited longest for you is at the top left.

<img src="images/sorted.png" alt="The panel sorted by urgency: the agent waiting for a permission answer at the top left, then the window blocked by a dialog, the agent that finished, the working agents and the quiet window last" width="1020">

**Show only the windows that need me** (Options: **Only the windows that need me**) hides working agents and windows without agent or state. When nothing needs you, the panel says so.

To keep the thumbnails from jumping under your cursor, they are rearranged **at most every 3 seconds**, and **never while the mouse is over them**: the new order applies when the mouse leaves the panel. New windows appear at their place right away.

---

## 4. Applications View

### 4.1 Overview

The Applications view lists all currently running applications that have visible windows. Use this view to choose which applications WinGlance should monitor. The list is scanned each time the view opens.

<img src="images/applications.png" alt="The Applications view listing running applications with a checkbox, an editable display name, the process name and the window count; Windows PowerShell and Terminal are checked" width="700">

### 4.2 Application List

Each entry in the list shows:

| Column           | Description                                                                |
| ---------------- | -------------------------------------------------------------------------- |
| **Checkbox**     | Check to monitor, uncheck to stop monitoring                               |
| **Display Name** | Name shown as the group header in Preview; click to edit (e.g., `VS Code`) |
| **Process**      | Executable process name (read-only)                                        |
| **Windows**      | Number of visible windows for this app                                     |

Applications already being monitored have their checkbox checked. Monitored applications that are not running right now are listed too, with 0 windows, so that saving keeps them.

### 4.3 Adding and Removing Applications

1. **Check** the checkbox next to an application to add it to your monitored set.
2. **Uncheck** to remove it.
3. Click **Save Configuration** to apply and persist your changes.
4. Switch back to the Preview view to see the updated thumbnails.

### 4.4 Refreshing the List

The list is scanned when the view opens. Click the **Refresh** button to re-scan, for example after launching a new application while the view is open.

---

## 5. Settings View

Open the Settings view by right-clicking the panel and selecting **Settings**, by clicking **All settings…** in the **⚙ Options** panel, or by right-clicking the tray icon and choosing **Settings**.

<img src="images/settings.png" alt="The Settings view with the Layout, Thumbnail Size, Panel Opacity, Polling Interval, General, Global Hotkeys, Coding Agents and LLM Analysis sections" width="600">

### 5.1 Layout

Choose between **Fit to panel** (default), **Horizontal**, **Vertical**, or **Grid** using radio buttons. Changes apply immediately to the Preview view.

Three options follow, also applied immediately:

| Option                                         | Default | Description                                                                              |
| ---------------------------------------------- | ------- | ---------------------------------------------------------------------------------------- |
| **Sort by urgency**                            | Off     | One list, most urgent first (see [Section 3.10](#310-sorting-and-filtering)).            |
| **Show only the windows that need me**         | Off     | Hides working agents and quiet windows (see [Section 3.10](#310-sorting-and-filtering)). |
| **Show the time since the last status change** | On      | The time under each thumbnail (see [Section 3.4](#34-thumbnail-contents)).               |

**Text under each thumbnail** sets what the thumbnails show next to their badges, from a template where these fields are replaced:

| Field        | Replaced by                                                                                                                                                        |
| ------------ | ------------------------------------------------------------------------------------------------------------------------------------------------------------------ |
| `{title}`    | The full window title                                                                                                                                              |
| `{project}`  | The project: the coding agent's folder, otherwise the title part before the application name (empty for a title of one or two parts, such as "Untitled - Notepad") |
| `{document}` | The first part of the title, usually the open file                                                                                                                 |
| `{app}`      | The application's display name                                                                                                                                     |

The default template is `{project} - {document}`: the project comes first, so that it stays readable when the text is cut. It turns "Readme.md - Claude4Business - Visual Studio Code" into "Claude4Business - Readme.md", and "Untitled - Notepad" into "Untitled". A document identical to the project is not repeated, and separators left alone at either end are removed. Type `{title}` to show the full window title instead. The full title always shows in the tooltip. The change applies immediately; **Save Configuration** keeps it (key `titleFormat` in `config.json`).

In **Fit to panel**, resize the panel with its grip: WinGlance tries every arrangement of rows and columns and keeps the one giving the largest thumbnails, taking the typical proportions of your windows. Each window keeps its own proportions inside its thumbnail. The panel size is remembered. In the other layouts the panel sizes itself to the thumbnails.

### 5.2 Thumbnail Size

| Setting    | Range        | Default | Increment |
| ---------- | ------------ | ------- | --------- |
| **Width**  | 100 – 500 px | 200 px  | 10 px     |
| **Height** | 75 – 400 px  | 150 px  | 10 px     |

Drag the sliders to resize thumbnails. The current value is displayed next to each slider. Changes apply immediately. The sliders apply to the Horizontal, Vertical and Grid layouts; in Fit to panel the size follows the panel.

### 5.3 Panel Opacity

Controls the transparency of the floating panel.

- **Range**: 30% (very transparent) to 100% (fully opaque)
- **Default**: 85%
- Changes apply immediately.

### 5.4 Polling Interval

How frequently WinGlance scans for window changes (new windows opened, windows closed, title changes).

- **Range**: 500 ms to 5000 ms
- **Default**: 1000 ms (one second)
- Lower values give faster detection but use slightly more CPU.
- Changes apply immediately.

### 5.5 General Options

| Option                                                                   | Default | Description                                                                     |
| ------------------------------------------------------------------------ | ------- | ------------------------------------------------------------------------------- |
| **Remember window position**                                             | On      | Saves the panel's position on screen and restores it on next launch.            |
| **Close to system tray**                                                 | On      | Clicking the close button (×) hides the panel to the tray instead of exiting.   |
| **Start with Windows**                                                   | Off     | WinGlance launches automatically when you log in to Windows.                    |
| **Outline the window with a blinking frame after switching to it**       | On      | After a thumbnail click, a red frame blinks around the window.                  |
| **Click sound on the side of the window's screen (left, center, right)** | On      | After a thumbnail click, a short click tells you which screen the window is on. |

### 5.6 Global Hotkeys

Two text fields hold the system-wide shortcuts:

| Field                                                 | Default      | Action                                                                            |
| ----------------------------------------------------- | ------------ | --------------------------------------------------------------------------------- |
| **Show / hide the panel**                             | `Ctrl+Alt+G` | Toggles the panel (see [Section 7](#7-global-hotkeys)).                           |
| **Go to the next agent that needs you (empty: none)** | `Ctrl+Alt+N` | Switches to the next window whose agent needs you; leave it empty to turn it off. |

- Type the desired key combination using the format: `Modifier+Modifier+Key`
- **Supported modifiers**: `Ctrl`, `Alt`, `Shift`, `Win`. At least one is required.
- **Supported keys**: letters `A`–`Z`, digits `0`–`9`, function keys `F1`–`F24`, and named keys such as `Space` or `Home`
- Examples: `Ctrl+Alt+G`, `Ctrl+Shift+F1`, `Win+Alt+W`

The hotkeys are applied when you click **Save Configuration**. If one cannot be registered (invalid, or already used by another application), a red message appears under its field and the previous hotkey stays active.

### 5.7 Coding Agents

| Option                                                           | Default                       | Description                                                                                                                |
| ---------------------------------------------------------------- | ----------------------------- | -------------------------------------------------------------------------------------------------------------------------- |
| **Show Claude Code / OpenCode status on thumbnails**             | On                            | Shows the agent badges described in [Section 3.8](#38-coding-agent-indicators).                                            |
| **Notify me when an agent finishes or needs me**                 | On                            | Shows a Windows notification when an agent finishes or starts waiting while you are elsewhere.                             |
| **Remind me when an agent has waited for an answer longer than** | 10 min                        | Blinking ring and reminder notification (see [Section 3.8](#38-coding-agent-indicators)); 0 to 60 minutes, **Never** at 0. |
| **Show the BookTasks task of BookFlow sessions**                 | On                            | Task, what to do while it waits, shared browser (see [Section 3.8](#38-coding-agent-indicators)).                          |
| **BookFlow folder**                                              | `D:\00SB\Books\Prod\BookFlow` | Where `python -m bookflow sessions --json` runs; nothing runs while the folder is absent.                                  |

The BookFlow options apply on **Save Configuration**; the others apply immediately. The refresh interval (`agentDetection.refreshIntervalMs`, default 5000 ms) can be changed in `config.json`.

### 5.8 LLM Analysis Settings

See [Section 6](#6-llm-assisted-analysis) for a detailed explanation.

### 5.9 Saving Settings

Click **Save Configuration** to persist all settings to `config.json`.

> **Note**: Layout, thumbnail size, opacity, and polling interval apply immediately as you adjust them. However, these changes will be lost on restart if you do not save.

---

## 6. LLM-Assisted Analysis

### 6.1 What It Does

LLM analysis is an **optional advanced feature** that uses an AI model with vision capabilities to detect when a monitored window may require your attention.

Here is how it works:

1. WinGlance periodically captures screenshots of each monitored window and compares them using perceptual hashing.
2. If a window's content has **not changed** for longer than the **stale threshold** (default: 30 seconds), WinGlance sends a single screenshot to the configured AI model.
3. The AI analyzes the screenshot and classifies the window as:
   - **awaiting_action** — the window needs your attention (a dialog, error, prompt, or completed operation).
   - **idle** — nothing to do, the window is showing normal or static content.
4. The result is displayed as a visual indicator on the thumbnail (see [Section 3.7](#37-llm-analysis-indicators)).
5. A new analysis is **only triggered** when the window content changes again and becomes stale again. It does not repeatedly call the AI for the same unchanged window.

### 6.2 Enabling LLM Analysis

1. Open the **Settings** view.
2. Check **Enable LLM analysis**: the provider settings appear below it.
3. Configure your preferred provider (see below). Choosing a provider fills in its default endpoint and model, unless you changed them.
4. Click **Save Configuration**. Analysis starts (or stops) right away; no restart is needed.

<img src="images/settings-llm.png" alt="The LLM Analysis section of the Settings view with the Provider, Endpoint, API Key, Model and Stale threshold fields, and the Edit Prompt and Debug Log button" width="598">

LLM analysis is **disabled by default**.

The API key is hidden in the Settings view and stored encrypted in `config.json` (Windows DPAPI). Only your Windows account on this computer can decrypt it: if you copy `config.json` to another computer or user, enter the key again.

### 6.3 Provider: OpenAI

| Setting      | Value                                                                                                         |
| ------------ | ------------------------------------------------------------------------------------------------------------- |
| **Provider** | openai                                                                                                        |
| **Endpoint** | `https://api.openai.com/v1` (pre-filled)                                                                      |
| **API Key**  | Your OpenAI API key (starts with `sk-...`). Obtain one at [platform.openai.com](https://platform.openai.com). |
| **Model**    | `gpt-4o-mini` (default) or `gpt-4o` for better accuracy. The model must support vision (image input).         |

Each LLM call consumes API credits on your OpenAI account.

### 6.4 Provider: Google Gemini

| Setting      | Value                                                                                            |
| ------------ | ------------------------------------------------------------------------------------------------ |
| **Provider** | google                                                                                           |
| **Endpoint** | `https://generativelanguage.googleapis.com/v1beta`                                               |
| **API Key**  | Your Google AI Studio API key. Obtain one at [aistudio.google.com](https://aistudio.google.com). |
| **Model**    | `gemini-2.0-flash` (recommended) or another vision-capable Gemini model.                         |

Each LLM call consumes API credits on your Google account.

### 6.5 Provider: Ollama (Local)

| Setting      | Value                                                               |
| ------------ | ------------------------------------------------------------------- |
| **Provider** | ollama                                                              |
| **Endpoint** | `http://localhost:11434` (default Ollama URL)                       |
| **API Key**  | Leave empty (Ollama runs locally).                                  |
| **Model**    | A vision-capable model such as `llava`, `llava:13b`, or `bakllava`. |

**Advantages**: fully local, no data leaves your machine, no API costs.

**Prerequisite**: Ollama must be installed and running on your machine. See [ollama.com](https://ollama.com).

### 6.6 Stale Threshold

Controls how long a window must remain visually unchanged before triggering an LLM analysis.

- **Range**: 10 seconds to 120 seconds
- **Default**: 30 seconds
- Lower values trigger analysis sooner but produce more LLM calls (and thus more API cost for cloud providers).

### 6.7 Editing the Prompt

Open the **Prompt Editor** view: right-click the panel and select **Prompt Editor**, or click **Edit Prompt & Debug Log** in the LLM settings section. The text area contains the instructions sent to the AI model, telling it how to classify windows.

<img src="images/prompt-editor.png" alt="The Prompt Editor view with the default LLM system prompt, the Save Prompt, Reset to Default and Run Analysis buttons, and the Enable Debug Log checkbox" width="700">

You can customize the classification rules — for example, to add application-specific patterns or change what counts as "awaiting action".

- **Save Prompt** stores the prompt in `config.json` and uses it from the next analysis on (no restart needed).
- **Reset to Default** restores the built-in prompt.
- **Enable Debug Log** lists each analysis below the buttons: window title, verdict (`awaiting_action`, `idle` or `error`) and the model's reason or the error.
- **Run Analysis** analyzes every monitored window now, to try a prompt without waiting for the stale threshold.

---

## 7. Global Hotkeys

### 7.1 Usage

Press **Ctrl+Alt+G** (default) from anywhere on your desktop to toggle the WinGlance panel:

- If the panel is **visible**, it hides with a short fade-out animation.
- If the panel is **hidden**, it appears with a fade-in animation.

Press **Ctrl+Alt+N** (default) to switch to the next window whose coding agent needs you (see [Section 3.8](#38-coding-agent-indicators)).

Both hotkeys work **system-wide**, regardless of which application currently has focus.

### 7.2 Changing the Hotkeys

1. Open the Settings view.
2. Edit the field under **Global Hotkeys** (e.g., type `Ctrl+Shift+W`). Leave the next agent field empty to turn that hotkey off.
3. Click **Save Configuration**.

The new hotkey takes effect immediately after saving.

If the combination is invalid or already used by another application, a red message appears under the field and the previous hotkey stays active. Try a different combination.

---

## 8. Keyboard Shortcuts Reference

| Shortcut                 | Context               | Action                                  |
| ------------------------ | --------------------- | --------------------------------------- |
| **Ctrl+Alt+G** (default) | System-wide           | Toggle panel visibility (show/hide)     |
| **Ctrl+Alt+N** (default) | System-wide           | Switch to the next agent that needs you |
| **Left-click** thumbnail | Preview view          | Switch to the clicked window            |
| **Right-click** panel    | Anywhere on the panel | Open navigation context menu            |
| **Esc**                  | Panel                 | Back to Preview, or leave full screen   |
| **F11**                  | Panel                 | Toggle full screen                      |
| **Drag** title bar       | Panel title bar       | Move the panel to a new position        |

---

## 9. Configuration Files

### 9.1 config.json

Stores all WinGlance settings: monitored apps, layout, thumbnail size, opacity, polling interval, hotkeys, general options, coding agent detection and notifications, and LLM configuration, including the LLM prompt.

- **Location**: next to `WinGlance.exe` by default.
- **Fallback**: `%LOCALAPPDATA%\WinGlance\config.json` if the executable's folder is not writable (e.g., `Program Files` or a read-only drive).
- The file is **created automatically** the first time you save your configuration, and the panel position is saved when you hide or exit WinGlance.
- If the file is missing or corrupted, WinGlance starts with default settings. Missing sections and out-of-range values are replaced by their defaults.
- The LLM API key is stored encrypted (`apiKeyProtected`). A plaintext `apiKey` typed in by hand is read, then encrypted at the next save.

### 9.2 winglance.log

Records startup, warnings and errors: hotkey registration failures, LLM analysis errors, agent notifications, unreadable configuration, unexpected exceptions.

- **Location**: `%LOCALAPPDATA%\WinGlance\winglance.log`; the previous megabyte is kept in `winglance.old.log`.
- Error dialogs show this path.

---

## 10. Default Settings Reference

| Setting                   | Default Value               |
| ------------------------- | --------------------------- |
| Layout                    | Fit to panel                |
| Thumbnail width           | 200 px                      |
| Thumbnail height          | 150 px                      |
| Panel opacity             | 85%                         |
| Polling interval          | 1000 ms                     |
| Remember position         | On                          |
| Close to tray             | On                          |
| Auto-start                | Off                         |
| Blinking frame on switch  | On                          |
| Side click on switch      | On                          |
| Show / hide hotkey        | Ctrl+Alt+G                  |
| Next agent hotkey         | Ctrl+Alt+N                  |
| Coding agent badges       | On                          |
| Agent notifications       | On                          |
| Agent reminder delay      | 10 minutes                  |
| Sort by urgency           | Off                         |
| Only windows that need me | Off                         |
| Time since status change  | On                          |
| Text under each thumbnail | `{project} - {document}`    |
| Agent refresh             | 5000 ms                     |
| LLM analysis              | Off                         |
| LLM provider              | openai                      |
| LLM endpoint              | `https://api.openai.com/v1` |
| LLM model                 | gpt-4o-mini                 |
| Stale threshold           | 30 seconds                  |

---

## 11. Troubleshooting / FAQ

**Q: WinGlance shows a "DWM desktop composition is not enabled" error and will not start.**

> DWM is required for live thumbnails. This error typically appears in Remote Desktop sessions where DWM is disabled. Ensure your RDP session has desktop composition enabled, or run WinGlance on the local machine directly.

**Q: I launch WinGlance and nothing new appears.**

> Only one instance of WinGlance can run at a time. Launching it again brings up the panel of the instance already running.

**Q: The panel disappeared and I cannot find it.**

> Try one of the following:
>
> - Double-click the WinGlance icon in the system tray.
> - Press the global hotkey (Ctrl+Alt+G by default).
> - Launch `WinGlance.exe` again: it shows the running instance's panel.
>
> A saved position that is no longer on any screen (monitor disconnected) is ignored at startup: the panel opens centered.

**Q: Thumbnails appear blank or black.**

> This can happen if the DWM session was reset (e.g., after a Remote Desktop connection). Restart WinGlance. Windows on other virtual desktops are not shown until you switch to their desktop.

**Q: Clicking a thumbnail does not bring the window to the foreground.**

> Windows has built-in focus-stealing prevention. WinGlance uses a workaround, but it may not work in all cases (e.g., full-screen games or elevated/administrator applications). If the target window is minimized, it should still be restored correctly.

**Q: A global hotkey does not work.**

> Another application may have registered the same key combination: Settings then shows a red message under the hotkey field, and `winglance.log` records it. Choose a different combination and click **Save Configuration**. Also verify the format: modifiers separated by `+`, ending with the key (e.g., `Ctrl+Alt+G`).

**Q: LLM analysis is enabled but no indicators appear.**

> Open the **Prompt Editor**, check **Enable Debug Log** and click **Run Analysis**: each window's verdict, or the error returned by the provider, is listed. Also check the following:
>
> - The provider, endpoint, API key, and model are correctly configured in Settings.
> - The stale threshold has elapsed (wait at least 30 seconds without interacting with the monitored window).
> - Your API key is valid and the chosen model supports vision (image) input.
> - For Ollama, ensure the Ollama service is running locally (`http://localhost:11434`).

**Q: Claude Code runs in a window but no badge appears.**

> Check the following:
>
> - **Settings > Coding Agents** is checked, and the window's application is monitored.
> - `claude agents --json` works in a terminal and lists the session (Claude Code v2.1.139 or later). WinGlance looks for `claude` on `PATH`, then in `%USERPROFILE%\.local\bin`.
> - A session that uses another account through `CLAUDE_CONFIG_DIR` is only listed by `claude agents` for that folder. WinGlance asks the default folder and every folder under `%USERPROFILE%\.claude-profiles` (where claudecode-switcher keeps its accounts); a configuration folder kept elsewhere is not seen.
> - For VS Code, the window title shows the project folder (the default title does). Two windows on folders with the same name cannot be told apart.
> - Background sessions started with `claude --bg` have no window, so they are not shown.

**Q: I do not get agent notifications.**

> Check that **Notify me when an agent finishes or needs me** is checked (Settings > Coding Agents, or the ⚙ Options panel) and that Windows' Do not disturb mode is off. No notification is shown for the window in front, nor for agents already waiting when WinGlance started.

**Q: The thumbnails do not reorder after an agent's status changed.**

> With **Sort by urgency** or **Show only the windows that need me**, thumbnails are rearranged at most every 3 seconds and never while the mouse is over the panel, so that they do not move while you aim at one. Move the mouse out of the panel: the new order applies at once.

**Q: Can I run WinGlance from a USB drive?**

> Yes. WinGlance is fully portable. Place the executable on any drive and run it. Configuration is saved next to the executable. If the drive is read-only, configuration falls back to `%LOCALAPPDATA%\WinGlance\`. The LLM API key, encrypted for your Windows account, must be entered again on another computer. If **Start with Windows** was on and you moved the executable, the startup entry is updated the next time you launch it.

**Q: How do I stop WinGlance from starting with Windows?**

> Open Settings, uncheck **Start with Windows**, and click **Save Configuration**.

**Q: How do I completely exit WinGlance (not just hide it)?**

> Right-click the panel or the system tray icon and select **Exit**. Alternatively, if "Close to system tray" is disabled in Settings, clicking the close button (×) will exit the application.
