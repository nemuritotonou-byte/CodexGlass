---
name: glass
description: Open or restore the Codex Glass Windows desktop companion when the user asks to control their local Codex window transparency or right-click passthrough. Only for Windows desktop.
---

Use the installed copy of this skill. The PowerShell launcher is at `../../launch.ps1` relative to this SKILL.md. Resolve its absolute path from the skill location, never from the active project.

- To show settings, run `& '<absolute launcher path>' -Action Open` in the user's interactive Windows session. This opens the settings panel. The user chooses the opacity levels and activates the assistant with 开启并收起.
- To stop pass-through and restore the window, run `& '<absolute launcher path>' -Action Restore`. Report the returned status. This sends a request, not proof of focus or restoration.
- For instructions only, explain right-click to switch, Shift + right-click to pass the original gesture through, and Ctrl + Alt + R for recovery. Set the lower opacity to 0% to hide Codex while working underneath. Experimental clarity uses local Windows capture of the target Codex window.
- If the desktop is unavailable, tell the user where the installed executable is. Never enable capture automatically, change a security policy, add a startup task, or fetch binaries.
