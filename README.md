# FreeClicks

Let a local agent click a Windows app while you keep using your mouse. A WinForms dashboard lets you choose the windows. A command-line client talks to it over a named pipe. No browser extension, Computer Use session, screenshot service, driver or API key is required.

## Try it

On Windows 10 22H2 or Windows 11 with .NET Framework 4.8, extract the [portable release](https://github.com/ryantheribosome/FreeClicks/releases/latest) and open **FreeClicks.exe** as a standard user. The binaries are unsigned.

1. Open a harmless test window, choose it in FreeClicks and press **Enable window**. Use **Refresh** if needed.
2. Give your local agent the path to **fc-agent.exe** and the task. Run these commands from the extracted directory, replacing the sample ID and coordinates with your own.
3. Use **Remove selected**, **Stop all**, or close the dashboard to revoke access. Each launch starts empty. Already posted messages cannot be recalled.

```powershell
.\fc-agent.exe list
.\fc-agent.exe controls a123456789
.\fc-agent.exe move a123456789 Beeber 80 42
.\fc-agent.exe click a123456789 Beeber 80 42 left
.\fc-agent.exe click a123456789 Geeber 150 70 right
```

Use physical pixels from the upper-left corner of the client area, excluding the title bar and frame. The controls command reports native child window rectangles clipped to the client area. Custom-drawn interfaces may have no useful child windows. Inspect the intended target before acting. A rectangle alone cannot identify what a button does.

Each name (1–16 ASCII letters, numbers, hyphens or underscores) gets a labeled, click-through marker for two seconds. A covered point hides the marker. Move only displays the marker. Click posts move, button-down and button-up to the resolved control. Requests are serialized. An omitted button defaults to left. Exit codes are 0 for success, 1 for rejected commands and 2 for connection failures.

## Boundaries

- Any local process running as your user in this session can issue commands to enabled windows. Agent names are labels. Only enable windows where every client-area action is acceptable. Access follows the window even if its document changes.
- The engine uses Win32 window messages. It never moves the hardware pointer or requests foreground focus. A receiving app can still activate itself, open dialogs, or ignore posted input. Success confirms dispatch only. Check the resulting state before retrying.
- Covered windows can work. Minimized windows, non-client areas and disabled controls are excluded. Elevated apps, games, raw input, browser content, and custom controls may reject or misinterpret messages. There is no physical input fallback. Slow targets can temporarily stall the dashboard.
- This version provides left and right clicks. It does not implement dragging, keyboard input or an MCP server. Agents need local command execution.

## Build and test

From Windows PowerShell in this checkout, run `.\build.ps1` to compile both executables into `bin` with the Windows .NET Framework compiler. Run `.\tests\Smoke.ps1` on an interactive desktop to rebuild and test. Close running copies from that output directory before rebuilding.

The smoke test launches a separate WinForms fixture, covers it with another window, enables it in the dashboard, checks nested control geometry, posts clicks through the CLI, verifies received coordinates, reports foreground stability and checks rejection after Stop all. It only clicks the fixture.
