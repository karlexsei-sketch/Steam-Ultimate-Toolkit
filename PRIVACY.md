# Privacy / data handling

[Русский](PRIVACY.ru.md)

This notice describes the intended data handling of 4.0.0-RC4 and observed source structure; it is not a claim of completed network or security certification.

- **Local state:** application settings, account associations, snapshots, quotes, histories, notifications and backups can be stored locally, principally in the application-specific LocalAppData directory. WebView2 and Steam-related connections may have separate local session storage. Exports and backups can contain account information.
- **Authentication:** users authenticate with Steam; never send passwords, Steam Guard codes, cookies, private keys or login QR codes to the maintainer. Use official Steam pages and only your own account. Do not publish browser profile directories.
- **Network:** source includes Steam and its infrastructure, supported public retail endpoints, and `open.er-api.com` for conversion rates. Optional features such as Discord presence, selected plugins and an update channel have their own communication. Each external service has its own privacy policy and sees normal connection metadata; public store queries may include the requested title, region or currency. The complete runtime traffic has not been audited; no universal assertion of zero external transmission is made.
- **Update trust:** update files are fetched only from the configured channel. The current updater uses a cookie-free HTTP client and checks an independently pinned public-key fingerprint and RSA signatures. A channel is not configured by default. Never publish signing secrets.
- **Release package:** the existing build uses a pinned source manifest and scans staged and extracted payloads for known personal-data patterns. A pass is limited to those checks. No developer profile is needed to build a package.
- **Diagnostics:** raw logs stay local by design. Review sanitized reports before sharing; never share raw account data or entire profile directories.
- **Control:** users can sign out, disable optional features and remove their own local data. Standard uninstall retains personal data to avoid accidental loss. Refer to the user guide for safe removal.
- **Contact:** use the repository security reporting route for suspected data exposure. Do not put sensitive details in a public issue.
