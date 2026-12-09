<p align="center"><img src="docs/assets/banner.svg" alt="Steam Ultimate Toolkit" width="100%"></p>

# Steam Ultimate Toolkit

**Автор проекта / Project author: karlexsei-sketch aka Pzynex**

<p align="center"><strong>Русский / English</strong><br><a href="README.ru.md">Полная русская версия</a> · <a href="#english">English description</a> · <a href="docs/GALLERY.ru.md">Галерея (RU)</a> · <a href="docs/GALLERY.md">Gallery (EN)</a></p>

## Вся коллекция Steam — под контролем

Steam Ultimate Toolkit объединяет оценку карточек, торговые инструменты, аналитику библиотеки и управление инвентарём в одном независимом приложении для Windows. Ищите потенциально выгодные предложения, сравнивайте цены и следите за коллекцией без десятков вкладок браузера.

**Версия 4.0.0-RC4 — кандидат на выпуск.** Windows CI успешно собрал приложение и графический установщик, выполнил автономные тесты и проверку конфиденциальности, проверил установку и удаление на изолированной Windows и получил 34 реальных скриншота (17 на каждом языке). Полная приёмка живых сценариев, длительная стабильность, лицензионные вопросы и доверенный канал обновлений ещё не подтверждены. [Результаты проверок](docs/RELEASE_EVIDENCE.md).

### Скачать и начать работу

[**Загрузки для Windows — GitHub Releases**](../../releases) · [**Подробная инструкция**](USER_GUIDE.ru.md) · [**English guide**](USER_GUIDE.md)

Когда файлы релиза будут опубликованы, скачайте графический установщик Windows x64 для нужной версии либо проверенный ZIP с `Install.cmd`. Не используйте сторонние зеркала. Приложение собирается автономно; для встроенных страниц Steam требуется Microsoft Edge WebView2 Runtime. Целевая платформа — Windows 10/11 x64; совместимость со всеми версиями Windows не подтверждена. .NET SDK и Node.js для запуска автономной сборки не требуются — они нужны разработчикам.

### Что можно делать

| Раздел | Возможности |
|---|---|
| Сканер карточек | Сравнение цены игры с оценкой выручки от выпадающих карточек; фильтры скидок и купленных игр. |
| Торговый терминал | Официальная торговая площадка и операции; локальная история котировок, оценка риска и ликвидности. |
| Инвентарь PRO | Просмотр предметов, дубликатов карточек, комплектов и ориентировочной стоимости. |
| Библиотека PRO | Поиск по библиотеке, локальные игры, DLC и аналитика библиотеки. |
| Steam Store PRO | Сравнение публичных предложений поддерживаемых магазинов и Steam по валюте и региону; результаты могут быть неполными. |
| Финансы | Учёт покупок и продаж, импорт поддерживаемых записей, сверка, бюджет и оценка портфеля. |
| Достижения и уровень | Достижения, наборы карточек, значки, расчёты XP. |
| Аккаунты | Раздельные профили, проверка сессий и отдельные инструменты Steam. |
| Cloud, резервные копии и расширения | Поддерживаемые средства работы с сохранениями, локальные копии, инструменты разработчика и плагинов. |
| Мониторинг | Оповещения, история цен, события и статус запросов. |

В меню также имеются инструменты фарма карточек, легального увеличения количества игровых часов и управления достижениями. Наличие кнопок не гарантирует работу всех операций с текущими протоколами Steam; перед использованием ознакомьтесь с правилами Valve. Положительная оценка не означает автоматическую покупку или продажу.

### Скриншоты

Реальные снимки Windows CI.

#### Главная

![Главная](docs/assets/screenshots/ru/screen-01.png)

#### Сканер карточек

![Сканер карточек](docs/assets/screenshots/ru/screen-02.png)

#### Торговый терминал

![Торговый терминал](docs/assets/screenshots/ru/screen-03.png)

#### Инвентарь PRO

![Инвентарь PRO](docs/assets/screenshots/ru/screen-04.png)

#### Библиотека PRO

![Библиотека PRO](docs/assets/screenshots/ru/screen-05.png)

#### Фарм карточек

![Фарм карточек](docs/assets/screenshots/ru/screen-06.png)

#### Достижения

![Достижения](docs/assets/screenshots/ru/screen-08.png)

#### Аккаунты

![Аккаунты](docs/assets/screenshots/ru/screen-10.png)

#### Финансы

![Финансы](docs/assets/screenshots/ru/screen-14.png)

#### Уведомления

![Уведомления](docs/assets/screenshots/ru/screen-16.png)

#### Настройки

![Настройки](docs/assets/screenshots/ru/screen-17.png)

[**Смотреть все 17 скриншотов**](docs/GALLERY.ru.md)

[**Полное описание на русском**](README.ru.md) · [**Руководство пользователя**](USER_GUIDE.ru.md) · [**Конфиденциальность**](PRIVACY.ru.md)

---

<a name="english"></a>

## Make more sense of your Steam collection

Steam Ultimate Toolkit brings card-value estimates, market tools, library analysis and inventory management into one independent Windows desktop application. Find potential opportunities, compare prices, and keep track of your collection without juggling a dozen browser tabs.

**Version 4.0.0-RC4 — release candidate.** Windows CI has successfully built the application and graphical installer, passed the offline and privacy checks, verified installation and removal on an isolated Windows runner, and captured 34 real interface screenshots (17 per language). Full live acceptance, long-term stability, licensing and a trusted update channel remain outstanding. [Verified build results](docs/RELEASE_EVIDENCE.md).

### Download and get started

[**Windows downloads — GitHub Releases**](../../releases) · [**Full user guide**](USER_GUIDE.md) · [**Русская инструкция**](USER_GUIDE.ru.md)

Once release assets exist, download the Windows x64 graphical setup for the matching version, or use the verified ZIP with `Install.cmd`. Do not download binaries from unofficial mirrors. The desktop application is self-contained; Microsoft Edge WebView2 Runtime is required for embedded Steam pages. Windows 10/11 x64 is the target platform; compatibility on every Windows build has not been established. No .NET SDK or Node.js is needed to run a self-contained release. These are development dependencies only.

### Explore the toolkit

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

### Screenshots

Actual Windows CI captures (signed-out, isolated profile).

![Home](docs/assets/screenshots/en/screen-01.png)

![Inventory PRO](docs/assets/screenshots/en/screen-04.png)

![Library PRO](docs/assets/screenshots/en/screen-05.png)

![Finance](docs/assets/screenshots/en/screen-14.png)

[**View all 17 screenshots**](docs/GALLERY.md)

### Designed around local data

The installer distributes application files, not the developer's account. Steam sign-in is performed by the user. Existing local profiles remain on the computer when updating or uninstalling the app. Some modules make external requests to Steam, supported retail shops and an exchange-rate provider; see [Privacy](PRIVACY.md). A signed update channel is supported but not enabled by default. The publisher must establish a trusted signing key and a compatible HTTPS endpoint.

### Development and support

- [Build and release instructions](docs/RELEASING.md)
- [FAQ](FAQ.md) · [Security reporting](SECURITY.md) · [Changelog](CHANGELOG.md)
- [Third-party notices](THIRD_PARTY_NOTICES.md) · [GPL notice and distribution requirements](LICENSE-NOTICE.md)
- [Report an issue](../../issues) — provide your version and sanitized details, never passwords, cookies or Steam Guard codes.

### Important

Steam Ultimate Toolkit is an independent project, not affiliated with or endorsed by Valve. Steam and associated marks belong to their respective owners. Market prices and liquidity change; estimates are not guaranteed earnings. Verify the final item, currency, region, commission and transaction on Steam before committing. The presence of a module does not establish full live compatibility.
