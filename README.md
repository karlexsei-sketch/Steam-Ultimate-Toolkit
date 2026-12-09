<p align="center"><img src="docs/assets/banner.svg" alt="Steam Ultimate Toolkit" width="100%"></p>

<p align="center"><strong>English</strong> · <a href="README.ru.md">Русский</a></p>

# Make more sense of your Steam collection

Steam Ultimate Toolkit brings card-value estimates, market tools, library analysis and inventory management into one independent Windows desktop application. Find potential opportunities, compare prices, and keep track of your collection without juggling a dozen browser tabs.

**Version 4.0.0-RC4 — release candidate.** Windows compilation, offline test groups and privacy scanning of the previous RC4 CLEAN package passed according to the Windows build output. This repository preparation adds installer and screenshot tooling; it needs its own Windows build. Not all 82 acceptance requirements, live Steam scenarios or long-running stability tests are confirmed.

## Download and get started

[**Windows downloads — GitHub Releases**](../../releases) · [**Full user guide**](USER_GUIDE.md) · [**Русская инструкция**](USER_GUIDE.ru.md)

Once release assets exist, download the Windows x64 graphical setup for the matching version, or use the verified ZIP with `Install.cmd`. Do not download binaries from unofficial mirrors. The desktop application is self-contained; Microsoft Edge WebView2 Runtime is required for embedded Steam pages. Windows 10/11 x64 is the target platform; compatibility on every Windows build has not been established. No .NET SDK or Node.js is needed to run a self-contained release. These are development dependencies only.

## Explore the toolkit

| Area | What you can do |
|---|---|
| Card scanner | Compare game price with estimated proceeds from card drops; filter discounts and owned games. |
| Market terminal | Open official market listings and operations; review local quote history, risk and liquidity estimates. |
| Inventory PRO | Review items, card duplicates, collection completion and value estimates. |
| Library PRO | Search your library, inspect local games and DLC, explore library statistics. |
| Steam Store PRO | Compare supported public shop listings and Steam offers by region and currency; results can be incomplete. |
| Finance | Record purchases and sales, import supported records, reconcile and view budget and portfolio estimates. |
| Achievements & levels | Explore achievements, card sets, badges and XP estimates. |
| Account tools | Manage separate account profiles, session checks and selected Steam tools. |
| Cloud, backups & extensions | Access supported save-management tools, local backups and developer/plugin tools. |
| Monitoring | Review alerts, price history, activity and request status. |

The navigation also exposes experimental card farming, activity/playtime and achievement-management tools. Their presence in the interface is not a guarantee that every operation works with current Steam protocols; review Valve's rules before use. No automatic purchase or sale is implied by a positive estimate.

## Screenshots

Actual Windows CI captures (signed-out, isolated profile).

![Home](docs/assets/screenshots/screen-01.png)

![Inventory PRO](docs/assets/screenshots/screen-04.png)

![Library PRO](docs/assets/screenshots/screen-05.png)

![Finance](docs/assets/screenshots/screen-14.png)

[**View all 17 screenshots**](docs/GALLERY.md)

## Designed around local data

The installer distributes application files, not the developer's account. Steam sign-in is performed by the user. Existing local profiles remain on the computer when updating or uninstalling the app. Some modules make external requests to Steam, supported retail shops and an exchange-rate provider; see [Privacy](PRIVACY.md). A signed update channel is supported but not enabled by default. The publisher must establish a trusted signing key and a compatible HTTPS endpoint.

## Development and support

- [Build and release instructions](docs/RELEASING.md)
- [FAQ](FAQ.md) · [Security reporting](SECURITY.md) · [Changelog](CHANGELOG.md)
- [Third-party notices](THIRD_PARTY_NOTICES.md) · [GPL notice and distribution requirements](LICENSE-NOTICE.md)
- [Report an issue](../../issues) — provide your version and sanitized details, never passwords, cookies or Steam Guard codes.

### Important

Steam Ultimate Toolkit is an independent project, not affiliated with or endorsed by Valve. Steam and associated marks belong to their respective owners. Market prices and liquidity change; estimates are not guaranteed earnings. Verify the final item, currency, region, commission and transaction on Steam before committing. The presence of a module does not establish full live compatibility.
