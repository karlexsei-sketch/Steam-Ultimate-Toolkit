# Steam Ultimate Toolkit: user guide

[Русский](USER_GUIDE.ru.md) · [Home](README.md)

Windows x64, version 4.0.0-RC4. This guide describes navigation and workflows implemented in the source. Some operations require Steam access and separate compatibility validation. A missing or blocked result is neither a zero price nor proof of success.

## 1. Installation

1. Open Releases in the official repository. Check the version and release notes. For a release candidate, read the known limitations.
2. Download `SteamCardProfitScanner-v<version>-Setup-win-x64.exe`, if published, and its `.sha256` file. In PowerShell run `Get-FileHash -Algorithm SHA256 -LiteralPath "<file name>"`. The entire digest must match the published value.
3. Exit any previous version from its system-tray menu. Open Setup, choose English or Russian and follow the wizard. Installation is per user. Do not turn off Windows protection to run an unknown file. Without Authenticode signing, Windows may display an unknown-publisher warning; verify the source.
4. Alternative: download the matching ZIP, extract it completely and run `Install.cmd`. Do not run the app directly inside the archive.
5. If embedded Steam pages do not open, install Microsoft Edge WebView2 Runtime from Microsoft: https://developer.microsoft.com/microsoft-edge/webview2/.
6. Start from the Windows Start menu. The distribution must not include someone else's account. If reinstalling, your own saved profile may be restored.

## 2. First launch and Steam account

- Public price queries do not necessarily require login. Personal library, inventory, wallet and history require the appropriate account and permissions.
- Choose the Steam sign-in button at the top or Accounts → Account Manager. Add your own account or select a saved profile. Confirm authentication only on an official Steam page and through Steam Guard. Never share your password, login QR code or tokens.
- After signing in, verify the active account. Refresh your library; very large collections take time. If actual wallet currency is unknown, do not substitute the store-region currency in account financial calculations.
- Switch accounts through Account Manager. Verify the active profile before each operation. Separate Steam connections may require additional Steam Guard confirmation.
- Use Sign Out to end the session. To quit entirely, use Exit in the tray menu; the window's close button may just hide it.

## 3. Workspace

Home provides an overview and shortcuts. Use the quick-action configuration button to select visible tiles, rearrange them and save your layout. In Settings → Language and widgets, select the interface language. Some Steam text and module labels may remain untranslated. Treat account-specific statuses and figures as authoritative only after confirming the session.

## 4. Card scanner: from search to a verified opportunity

1. Open Scanner. Set the store country, scan limit and fee parameters if available. Price-browsing region and authenticated wallet currency are distinct.
2. Select discounts only, profitable only or hide games from my library as needed. Hiding owned titles requires a loaded library.
3. Choose Scan Steam. Monitor game and request counts. Stop scanning if Steam restricts access. Repeating every 60 minutes does not override Steam limits.
4. Review the AppID, name, game price, drop count, estimated proceeds, profit, listings and status. Open the game and market using their links, and verify the latest prices and restrictions. Do not buy solely on the basis of a positive estimate.
5. Export CSV with the export button. Keep exports locally and remove account information before sharing.

Example (fictional currency units, not a live quote): a game costs 1.00; three drops are available; estimated seller proceeds after fees are 0.40 per card. Estimated net result: 3 × 0.40 − 1.00 = 0.20. If cards do not drop, prices fall or no sale happens, the outcome is worse. Drop count and composition are not guaranteed. Check Steam's actual seller-receives figure, including minimum fees and rounding.

## 5. Market terminal and Market PRO

Open the Trading Terminal. The market and operations tab embeds the official Steam interface. Confirm the item, quantity, account, currency and price; personally approve transactions. In Quotes, reload local history or request a refresh. Timestamps matter: an old snapshot is not the current market. The Prices and trades tab exposes tools for estimated pricing, liquidity, risk and sales forecasts. Market PRO is a separate navigation item. Do not treat unavailable quotes as zero value. Do not repeat an uncertain purchase request without first checking Steam history.

## 6. Inventory PRO

Open Inventory PRO and choose the inventory viewer. Select the account and game context, then load data. Valuations depend on available prices; illiquid and non-marketable items may have no estimate. Card duplicates identifies repeated cards. Collections and Booster Packs expose set and booster tools; Gems exposes related tools. Verify the final outcome on Steam before trading, selling or converting items: these actions may be irreversible. An inventory snapshot is a point-in-time observation, not a future balance.

## 7. Library PRO

Open the game catalog, refresh the library and use search and available filters. Local Steam library helps review installed games and available local metadata; local import does not replace the full server-side list. Library PRO Plus exposes linked DLC and cover information when available. Analytics, reviews, free games, unusual discounts, favorites and allow/deny lists have dedicated tools. If a large-library load is interrupted, respect cooldowns before retrying once. Do not conclude a game is absent from an incomplete list.

## 8. Steam Store PRO: compare shops

1. Open Steam Store PRO and locate the exact game and edition.
2. Choose country and display currency (RUB/UAH/KZT/USD in the comparison when rates are available).
3. Start comparing. Supported source list: SteamBuy, Zaka-Zaka, Steam-account.ru, IGM.GG, GabeStore, Playerok, SteamPay, KupiKod, GGsel and Plati.Market. A listed source does not guarantee a currently retrievable price.
4. Compare matching editions, platform, product type (key rather than account), availability, region and timestamp. Sellers may charge additional fees.
5. Open the selected offer and confirm the seller's final price. Do not enter your Steam password on a retail site. If region or price cannot be verified, leave the offer unrated.

## 9. Finance and reports

Open Finance → Purchases and sales. Record actual operations and verify currency. Steam transaction import uses supported records and formats; review the preview, dates, IDs, duplicates and amounts. Do not reimport without reconciliation. Reconciliation, Wallet budget, Portfolio, Analytics and Reports operate on local records. Do not mix currencies without a verified conversion rate or count estimated portfolio value as realized profit. Back up before imports or restoration.

## 10. Achievements, levels and experimental tools

Achievements exposes analytics, notifications and achievement-management tools. Start with read-only operations. External achievement changes may violate a game's rules, anti-cheat or platform terms; do not use them for competition or circumvention. Level up provides badge and XP calculators: check missing card costs, available sets and the final Steam confirmation. Card farming and playtime tools are experimental. Use only your own library and an appropriate session in compliance with Steam rules. Avoid conflicting sessions; stop a failing task rather than bypassing limits or anti-cheat.

## 11. Other modules

| Module | Workflow |
|---|---|
| Accounts | Confirm active profile, session and access. Approve gifts, keys and other actions separately. |
| Steam Cloud | Choose a game and available saves. Back up and exit the game before restoring; review Cloud conflicts. |
| Steam Workshop | Review subscriptions and collections; check creators and content before installing. |
| Steam Server | Use available SteamCMD/server tools only for servers you control; check each server's requirements. |
| Developer Center PRO | View VDF/ACF, API and plugins. Do not expose API keys or run unknown DLLs/scripts. See `PLUGIN_SDK_RU.md`. |
| Notifications | Configure conditions, review events and history. Do not use short intervals to bypass limits. |
| Settings | Appearance, language, diagnostics, backups and updates. Discord Rich Presence is a separate option. |
| Steam mini panel | Open the compact interface; full settings remain in the main window. |

## 12. Updates and rollback

Settings contains ZIP update and signed-channel tools. A channel requires an HTTPS directory URL ending in `/`, the public RSA key and an independently verified SHA-256 fingerprint. No channel is configured by default. Do not trust a key from an unknown source. Once configured, the app can check signed versions, run an offline self-test and activate a compatible update on next launch if enabled. Older versions are retained; rollback does not recover every possible data failure. GitHub Releases and the update file endpoint are distinct: the current client does not follow redirects. Use the publisher's documented compatible channel URL. Until it is available, update with the verified official installer.

## 13. Privacy, backup and removal

Application state resides in `%LOCALAPPDATA%\SteamCardProfitScanner`; sign-in data can also reside in separate local profiles. Never publish WebView2 folders, databases, cookies or raw logs. The release source package does not require account profiles, local prices or personal records. Use Settings → Backup and Steam Cloud's backup tools. Keep backups protected; before restoring verify the intended account and data version. Removing the app from Installed Apps (Setup) or the Uninstall shortcut (ZIP) keeps personal data. For full removal, sign out, exit from the tray, save any desired backup and delete only positively identified application-specific data folders. Do not delete shared Steam or Windows profiles. If you suspect compromise, revoke the affected sessions through Steam.

## 14. Troubleshooting

| Symptom | What to do |
|---|---|
| HTTP 429 / temporary limit | Stop repeated requests and respect the cooldown indicated by Steam or the app. Do not bypass restrictions. |
| HTTP 403 / session unconfirmed | Check Steam Guard, the official site and active profile; never use another person's session. |
| HTTP 503 / unavailable server | Retry later and check Steam status. |
| Missing price | Verify source, region, product type, freshness and availability. Missing is not free. |
| Missing library or inventory | Check sign-in, profile access, service status and whether loading finished. |
| Blank embedded page | Check WebView2 Runtime and network connectivity. |
| App will not quit | Exit from the tray; avoid killing a process during a write unless necessary. |
| Update rejected | Do not disable verification; check the version, fingerprint and source. |
| Setup reports an existing version | Close the app and uninstall only the corresponding installed version using its own uninstaller. Then retry. |

## 15. Reporting a problem

Include the version, Windows version, interface language, module, expected and actual result, error code and short reproduction steps. Before sharing screenshots, hide SteamID, account name, balance, Windows usernames, paths and notifications. Use the sanitized `safe-report.json` if generated, rather than raw logs. For vulnerabilities see [SECURITY](SECURITY.md). If a feature remains unverified, report it rather than repeatedly retrying operations.
