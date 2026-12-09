# Maintainer release guide / Руководство издателя

Project author and release publisher / Автор проекта и издатель: **karlexsei-sketch aka Pzynex**. Preserve third-party author and license notices in each distribution.

## Repository preparation / Подготовка

Create a new repository named `Steam-Ultimate-Toolkit`. Keep it private until license and privacy checks, screenshots and acceptance are reviewed. Upload the source tree including hidden `.github`, `.gitignore` and `.gitattributes` entries, not a ZIP as the only tracked source. Preserve the exact source bytes referenced by `CleanSource400.json`. Do not upload your local application profile, build intermediates or diagnostic archives.

Создайте репозиторий `Steam-Ultimate-Toolkit`; до проверки лицензии, конфиденциальности и приёмки оставьте его закрытым. Загрузите дерево исходников со скрытыми файлами. Не включайте личный профиль, результаты сборки и сырые журналы. Хеши исходников должны соответствовать `CleanSource400.json`.

Suggested repository description: Independent Windows toolkit for Steam trading cards, market monitoring, inventory and library analytics. / Независимый Windows-инструментарий для карточек, рынка, инвентаря и библиотеки Steam.

Suggested topics: `steam`, `steam-market`, `trading-cards`, `windows`, `wpf`, `dotnet`, `inventory`, `price-monitor`, `game-library`.

## CI and setup / Сборка

Run the existing **Windows audit and offline regression** workflow on GitHub Actions. It runs the offline audit, verified clean publish, graphical installer build and isolated screenshot capture, with artifacts for review. It does not create a public release automatically.

The same steps can run locally on Windows with .NET 10 SDK, Node.js 22, Python 3, WebView2 Runtime and Inno Setup 6:

```powershell
./Build-Release.ps1
./Build-Setup.ps1
```

Use a fresh source directory. The expected artifacts under `dist` are the verified ZIP, graphical Setup EXE and their `.sha256` files. The setup embeds the exact verified candidate's `app` tree and release documentation. It installs for the current user into a version-specific directory and includes its own uninstaller. It does not remove account profiles. The existing ZIP `Install.cmd` remains the alternative. Do not mix the two installer methods for the same installed version. These commands do not establish full functional acceptance.

Запустите CI или указанные команды на Windows. После проверки сформируются ZIP, графический установщик и контрольные суммы. Установка выполняется для текущего пользователя в папку версии; удаление сохраняет профиль. Не используйте два метода установки для одной версии. Скриншоты проверяйте по [инструкции](SCREENSHOTS.md).

## Release gate / Условия выпуска

Before a stable public release, confirm:

1. Actual Windows CI and installer install/uninstall smoke test succeed; screenshots inspected.
2. All 82 requirements have appropriate evidence, including actual Steam account scenarios where necessary and long-running stability. A partial or blocked row is not PASS.
3. Runtime privacy and external connections reviewed; release archive and setup do not include personal data.
4. Project license and dependency redistribution rights resolved; corresponding source available.
5. Version and release notes match exact tested artifacts. Authenticode signing is desirable for Windows publisher identity and is separate from RSA update signatures.
6. Signed update channel tested against its actual HTTPS endpoint, including downgrade rejection and rollback.

До стабильного публичного выпуска необходимо подтвердить перечисленные условия. Сборка и офлайн-тесты не доказывают живую приёмку. Не переименовывайте RC в стабильную версию без выполнения условий. Если выпускается публичный тестовый кандидат, явно отмечайте pre-release и его известные ограничения; не публикуйте без решения лицензионного вопроса.

## GitHub Releases and signed updates / Обновления

When the approved artifacts exist, create a matching tag and GitHub Release with Setup EXE, ZIP, SHA-256 files, release notes, and corresponding source. For RC4 mark pre-release if distribution is approved. Do not publish test logs or signing secrets.

The updater supports an HTTPS directory with `latest.json`, `release.zip`, and `release.sig`. Generic channels reject redirects. The prefilled publisher URL is `https://github.com/karlexsei-sketch/Steam-Ultimate-Toolkit/releases/latest/download/`; only this exact repository's known assets may follow bounded HTTPS redirects to matching release-tag paths or GitHub's asset hosts, without cookies. RSA verification, version checks and isolated offline tests remain mandatory. The URL is not activated automatically and will not work anonymously while the repository is private or the assets are absent. Confirm the actual URLs and signed assets before enabling. Existing `PrepareUpdateChannel404.py` and `RELEASE_SIGNING_RU.md` define the accepted signed format and validation. Keep the RSA private key outside the repository, do not publish it or store it in this package. A public key and fingerprint need trusted provisioning. GitHub CI in this package does not have a signing secret and will not deploy a channel automatically.

После прохождения приёмки создайте тег и релиз с установщиком, ZIP, контрольными суммами и соответствующими исходниками. Для канала предусмотрен GitHub Releases с тремя файлами `latest.json`, `release.zip`, `release.sig`. Разрешены только ограниченные HTTPS-перенаправления официального репозитория и хостов файлов GitHub; сторонние каналы работают без перенаправлений. Адрес подставляется в настройках, но не активируется автоматически; закрытый репозиторий недоступен без авторизации. Закрытый ключ храните вне репозитория. Публичный ключ и отпечаток распространяйте доверенным способом. Проверка подписи обновления не заменяет подпись Authenticode.
