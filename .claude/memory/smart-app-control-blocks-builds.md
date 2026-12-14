---
name: smart-app-control-blocks-builds
description: "Smart App Control, where it is on, blocks some freshly built WinGlance DLLs and published exes, depending on the build"
metadata:
  node_type: memory
  type: project
---

Smart App Control, on a PC where it is on, blocks some unsigned builds (seen 2026-11-15 and
2026-11-21): `WinGlance.Tests.dll` / `WinGlance.dll` fail to load ("An Application Control policy has
blocked this file", Code Integrity events 3077/3118), and on 2026-11-21 one published
`publish\WinGlance.exe` would not start while the one published 6 minutes earlier ran. The verdict
follows the file: rebuilding identical code gives the same verdict, a code change may pass.

**Why:** a blocked exe leaves the user without WinGlance, which also starts with Windows. The installed copy is
`%LOCALAPPDATA%\Programs\WinGlance\WinGlance.exe` on each PC (HKCU Run key and Start menu
shortcut point there, with its own `config.json`). Publish to a local temp folder, not
to the Syncthing-shared `publish\`, whose exe may be running or locked; `publish\` is only the build output, copied
there to install (exe, pdb, native DLLs; never overwrite its `config.json` unless asked). The user chose (2026-11-21) to republish later rather than disable Smart
App Control (it cannot be turned back on without reinstalling Windows) or sign the exe.

**How to apply:** before publishing, rename the running exe as a backup; after publishing, check
the new process starts, and restore the backup at once if it is blocked. When tests do not load,
say so plainly instead of reporting them green; retry after the next code change. Separately, the
full test suite in one run can hang (parallel WPF tests); run it namespace by namespace.
