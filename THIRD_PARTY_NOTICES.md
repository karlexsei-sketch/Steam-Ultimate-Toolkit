# Third-party notices

## Idle Master Extended / Idle Master
Original authors: jshackles (Idle Master), based on work by Stumpokapow; Jonas Nilson and contributors (Idle Master Extended).
Source: https://github.com/jonas-med-ett-s/idle_master_extended (branch develop, archived repository).
Relevant original source: `steam-idle Source/steam-idle/Program.cs`, `Source/IdleMasterExtended/Badge.cs`, `Source/IdleMasterExtended/frmMain.cs`.
License: GNU GPL v2, see `LICENSES/IdleMaster-GPL-2.0.txt` and upstream `LICENSE` at https://github.com/jonas-med-ett-s/idle_master_extended/blob/develop/LICENSE .
Changes: Steamworks initialisation pattern adapted in IdleWorker104.cs; native WPF UI, authenticated badge reading via WebView2 without cookie export, account/ownership checks, bounded navigation timeouts, cancellation and automatic sequential queue in Farm104.cs. No original Idle Master EXE or native binary from its release is bundled. This is not an official Idle Master release. GPL obligations apply to redistribution of a derivative combined work; distribute corresponding source and preserve notices as required.

## Steamworks.NET.MonoGame 2026.6.12
Steamworks.NET by Riley Labrecque; MonoGame fork maintained by CartBlanche. MIT wrapper, see https://github.com/CartBlanche/Steamworks.NET and https://www.nuget.org/packages/Steamworks.NET.MonoGame/2026.6.12 . Native Steamworks redistributables are subject to Valve's own terms. NuGet restores this dependency, not a third-party runtime service. No Valve endorsement is implied.

## Microsoft WebView2
Existing Microsoft WebView2 SDK dependency. See https://developer.microsoft.com/microsoft-edge/webview2/ for runtime information and applicable licensing.


## SteamKit2 3.5.0
Ryan Stecker & SteamRE Team; LGPL-2.1-or-later. Source: https://github.com/SteamRE/SteamKit/tree/3.5.0 . License: https://github.com/SteamRE/SteamKit/blob/3.5.0/SteamKit2/SteamKit2/license.txt . See LICENSES/SteamKit2-LGPL-2.1.txt. Restored unmodified via NuGet. The direct status session uses the documented QR sample flow and client protocol.

## QRCoder 1.9.0
MIT licensed; https://github.com/codebude/QRCoder and https://www.nuget.org/packages/QRCoder/1.9.0 . Restored unmodified via NuGet; QR encoding happens locally.

Protocol reference for non-Steam activity: https://github.com/DoctorMcKay/node-steam-user/blob/master/components/apps.js . No node-steam-user code or runtime bundled.

## v1.5 — изученные проекты (справочные материалы, код не включён)

- https://github.com/JustArchiNET/ArchiSteamFarm (Apache-2.0)
- https://github.com/Fldicoahkiin/SteamCloudFileManager (GPL-3.0)
- https://github.com/bukson/steampy (MIT)
- https://github.com/Revadike/InternalSteamWebAPI (MIT)
- https://github.com/Allyans3/steam-market-api-v2 (MIT)
- https://github.com/hjorslev/SteamPS (MIT)
- https://github.com/woctezuma/download-steam-reviews (MIT)
- https://github.com/SteamAchievementNotifier/SteamAchievementNotifier (лицензия не установлена в ходе обзора, код не использован)
- https://github.com/zevnda/steam-game-idler (лицензия не установлена в ходе обзора, код не использован)
- https://github.com/xPaw/SteamWebAPIDocumentation (код не использован)

API отзывов: https://partner.steamgames.com/doc/webapi/IUserReviewsService
Новые модули — самостоятельная реализация. Лицензии и уведомления ранее включённых зависимостей сохранены.

## Microsoft.Data.Sqlite 10.0.14
Microsoft ADO.NET provider; MIT, https://github.com/dotnet/efcore/blob/main/LICENSE.txt . Restored through NuGet: https://www.nuget.org/packages/Microsoft.Data.Sqlite/10.0.14 . Transitive SQLite native package and SQLitePCLRaw are restored by NuGet; see package license notices. SQLite itself is public domain: https://sqlite.org/copyright.html . No credentials in the history index.

## HtmlAgilityPack 1.13.1
HTML parsing dependency; restored unmodified through NuGet: https://www.nuget.org/packages/HtmlAgilityPack/1.13.1 . Project and license: https://github.com/zzzprojects/html-agility-pack .

Catalog endpoint and markup references (not bundled): https://greasyfork.org/en/scripts/543449-ultimate-game-finder/code . Independent C# adapters; no affiliate links copied.
