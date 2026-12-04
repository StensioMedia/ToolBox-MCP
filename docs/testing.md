# Windows release checks

Run these checks on a real Windows desktop before building and signing ToolBox 1.3.0. Record the commit, Windows version, display layout, per-monitor scaling, taskbar settings and the ToolBox language. Use a disposable catalog for editing and launch tests.

## Taskbar button and panel

- [ ] With taskbar embedding enabled, open and close the panel using the taskbar button, Ctrl+Alt+T and the notification area icon. Repeat with embedding disabled. The button should remain clickable in both modes and its placement should survive a restart.
- [ ] Move the button to a custom position. Restart Windows Explorer in Task Manager while the panel is open. Check that one button returns, the panel still responds and the chosen position is restored.
- [ ] Try automatic taskbar hiding and each edge supported by the Windows version. Open Start and switch between applications while the taskbar is shown and hidden. Check that the button stays accessible without covering unrelated windows.
- [ ] Use two monitors with different scaling. Move the button and open the panel on each display. Open Settings and the Add view. Check the panel bounds, hit targets, animation and the list position after returning.
- [ ] From a full-screen application, summon the panel and type in the search box. Press Escape, switch applications and repeat with the hotkey and the button. Check that the panel gets keyboard focus when requested and the previous application can regain it.
- [ ] Sleep and resume, then restart Windows. Check the tray icon, hotkey, button and autostart choice.

## Launch results and catalog

- [ ] Use a harmless test batch file that records a text argument and returns a known exit code. Pass a quoted literal percent expression, spaces and non-ASCII text. Check the recorded argument, first normally and then with **Run as administrator**. Accept the UAC prompt on the test machine. Cancel a separate prompt and verify the resulting status.
- [ ] Run entries returning 0 and a nonzero exit code. Verify success and failure respectively. When Windows reports a successful launch without an exit code, check that the card shows the neutral started state.
- [ ] Open HTTP, HTTPS and mailto entries from the panel. Try to save a local file as a URL entry and check that the editor explains the accepted schemes.
- [ ] Select English, Swedish and automatic language selection. Check the tray menu, settings, launcher, validation messages and tooltips. Existing favorites, categories, script names and paths should be preserved after each change.
- [ ] Connect an MCP client and call `search_catalog` against the same sample catalog with the panel open and closed. Check that the search returns the documented fields and that a subsequent search sees a catalog edit.

## Soak test and evidence

- [ ] Keep ToolBox running for at least 24 hours. Record CPU use, memory and handle count in Task Manager near startup, after repeated openings and at the end. Include periods with a full-screen application, with the button embedded and with the panel closed.
- [ ] After the long run, repeat the hotkey, Explorer restart, search and launch tests. If a check fails, record the time, expected and actual behavior, Windows build, number of displays and scaling. Review `error.log` and remove personal paths or commands before sharing relevant entries.
