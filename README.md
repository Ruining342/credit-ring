# Credit Ring

English | [Chinese](README.zh-CN.md)

Credit Ring shows your remaining personal credit next to the composer in Mira Desktop on Windows. The ring is a separate window that leaves the keyboard focus in the chat. Based on the [Mira plugin template](https://github.com/mirasim-ai/mira-plugins).

## Using the ring

Open Apps → Personal credit → Show overlay. Confirm the local action in Mira, then return to a chat. Hover for details, click to refresh and right-click to close. The overlay needs a visible composer with enough toolbar space. After a Mira restart, reopen it from the page or run pro.mira/CreditRing.exe from this package. No startup task is installed.

The ring refreshes about every 10 seconds while visible. Mira determines when new usage data becomes available. The ring tracks personal credit only. Space credit and usage limits on your own model accounts are separate. A gray dash indicates missing or stale data.

## Permissions and privacy

- `host:run` lets Mira start the included Windows executable. The overlay uses Windows UI Automation to locate the composer and buttons. It samples the brightness of a single adjacent pixel to select light or dark colors.
- `host:service` lets the plugin page read the balance and control the overlay through the bundled local service. Showing or hiding the overlay from the page can prompt for confirmation.

The helper calls only `getRelay` and `contribGet` through Mira's local CLI. It uses `MIRASIM_HOST_PORT` or desktop port 4970. The page checks the account ID before displaying the balance. The local overlay displays the desktop account's balance to anyone who sees that screen. Use only on a personal Windows computer. The plugin does not read message text, persist usage or send it to any external service.

## Building and testing

The package includes `pro.mira/CreditRing.exe` and its source in `src/CreditRing.cs`. To rebuild, run the following in Windows PowerShell with .NET Framework 4.8 installed. Close the ring and pause the plugin before replacing an installed executable on Windows.

```powershell
.\build.ps1
.\tests\check.ps1
& "$HOME\.mirasim\bin\mirasim-publish.exe" plugin check .
```
