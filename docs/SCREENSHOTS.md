# Real screenshots / Реальные скриншоты

The `--audit-screenshots` mode renders the actual WPF client area using a disposable GUID-scoped profile. It skips ordinary account restoration and startup monitoring using the existing Audit301 isolation. The screenshot job uses no user's Steam login, captures no desktop chrome, and does not invent prices, account names or transactions.

On Windows, after building the current source with `Build-Release.ps1`, run `Capture-Screenshots.ps1 -Exe <published executable> -OutputDirectory <new directory>`. Use `-Language ru` or `-Language en`. The CI artifact `scps-isolated-ui-screenshots` contains 17 actual PNGs and `ui-smoke.json` per language, under `ru/` and `en/` (34 PNGs total). A nonempty English `languageReview[].untranslated` is a publication blocker. The page order is the navigation audit order; the gallery should include only visually reviewed screens. WebView2 content may be blank in a WPF render; authenticated views require a separately authorized, disposable demonstration account or clearly labeled test fixture, not a user's personal profile.

На Windows скрипт `Capture-Screenshots.ps1` использует реальное приложение в изолированном профиле. CI сохраняет два набора по 17 PNG и отдельные отчёты; английские изображения с русскими надписями не публикуются. Не включайте неподтверждённые изображения, экраны с идентификаторами и личной информацией. Снимки торговых данных нельзя подменять вымышленными изображениями. Для отображения авторизованных разделов требуется отдельный демонстрационный профиль или явно обозначенная тестовая фикстура.

| PNG | Page / Экран |
|---|---|
| screen-01.png | Home / Главная |
| screen-02.png | Scanner / Сканер |
| screen-03.png | Trading terminal / Торговый терминал |
| screen-04.png | Inventory PRO / Инвентарь PRO |
| screen-05.png | Library PRO / Библиотека PRO |
| screen-06.png | Card farming / Фарм карточек |
| screen-07.png | Playtime / Игровые часы |
| screen-08.png | Achievements / Достижения |
| screen-09.png | Level / Уровень |
| screen-10.png | Accounts / Аккаунты |
| screen-11.png | Steam Cloud |
| screen-12.png | Steam Workshop |
| screen-13.png | Steam Server |
| screen-14.png | Finance / Финансы |
| screen-15.png | Developer Center PRO |
| screen-16.png | Notifications / Уведомления |
| screen-17.png | Settings / Настройки |

Review resolution, layout, text contrast and visible identifiers before copying approved images into `docs/assets/screenshots/`. Link only reviewed Russian images from Russian sections and only reviewed English images from English sections. This source package contains no generated screenshot files because WPF cannot run in the preparation environment.
