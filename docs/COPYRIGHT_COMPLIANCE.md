# Copyright compliance / Соблюдение авторских прав

Status: public distribution not yet cleared. This review is not a legal opinion or a guarantee against DMCA claims.

Project author: **karlexsei-sketch aka Pzynex**. This attribution concerns the project, not authorship of third-party code or assets. Third-party attribution remains in the source files and [THIRD_PARTY_NOTICES.md](../THIRD_PARTY_NOTICES.md).

## Required before public distribution

| Subject | Requirement | Status |
| --- | --- | --- |
| Idle Master Extended | Preserve original copyright and license notices and mark modified files. Retain the GPL-2.0 text. | Existing notices present; installer preservation test added. |
| Combined project | Resolve GPL-2.0-only versus current top-level GPL-3.0. GPL-2.0 is a possible choice only if all applicable code and dependency rights permit it. The maintainer must authorize licensing of project-owned code. | Unresolved; no license changed. |
| Recipients' rights | GPL distribution must allow recipients to use, modify and redistribute under the applicable license. Publicly visible source without these rights is not a substitute. | Requires owner's decision. |
| Corresponding source | Provide the exact release's corresponding source, including required build scripts and modifications, in accordance with GPL section 3; do not rely on an unrelated repository revision. | Must be checked at publication. |
| SteamKit2 | LGPL-2.1 obligations, exact dependency source and applicable relinking/replacement rights. | License copy included; release obligations still to verify. |
| Steamworks.NET.MonoGame | MIT wrapper attribution and exact upstream copyright notice; the native steam_api64.dll is a separate Valve component. | Verify actual package terms, Valve redistribution authorization and GPL compatibility. |
| Microsoft WebView2 | Verify exact SDK package and runtime license and applicable redistribution conditions. | Unresolved. |
| Remaining direct/transitive packages | Inventory exact restored versions, preserve required copyright/license texts and verify compatibility, including bundled native binaries and self-contained .NET runtime. | Unresolved. |
| Branding and images | Verify rights to logos, artwork, screenshots and game/store imagery; do not imply official Valve affiliation. | Review required. |

The installer smoke test now checks the archive and installed copies of the existing GPL/LGPL texts and third-party notices against the source bytes. This is a packaging check, not a finding of legal compatibility.

No additional permission was requested, no original code was removed, and no new distribution license is granted by this document.

## Русский

Автор проекта — **karlexsei-sketch aka Pzynex**. Авторство сторонних компонентов сохраняется отдельно. Для законного публичного распространения необходимо согласовать лицензию собственного кода и совместимость всего приложения с GPL-2.0, предоставить соответствующий исходный код, проверить условия Valve, Microsoft и всех фактически распространяемых зависимостей, сохранить обязательные уведомления и проверить права на изображения. GPL предусматривает право получателей распространять и изменять программу на условиях лицензии. Без этого нельзя обещать отсутствие претензий. Репозиторий до разрешения вопросов остаётся закрытым.

## Primary references

- [GitHub DMCA policy](https://docs.github.com/en/site-policy/content-removal-policies/dmca-takedown-policy)
- [GNU GPL v2, sections 1–3 and 6](https://www.gnu.org/licenses/old-licenses/gpl-2.0.html)
- [GNU GPL compatibility FAQ](https://www.gnu.org/licenses/gpl-faq.html#v2v3Compatibility)
- [Idle Master Extended](https://github.com/jonas-med-ett-s/idle_master_extended)
- [Valve guidance on open-source distribution](https://partner.steamgames.com/doc/sdk/uploading/distributing_opensource)
- [Steamworks.NET.MonoGame package](https://www.nuget.org/packages/Steamworks.NET.MonoGame/2026.6.12)
- [Microsoft WebView2 distribution guidance](https://learn.microsoft.com/en-us/microsoft-edge/webview2/concepts/distribution)

## Dependency evidence collection

The private dependency license inventory workflow restores the Windows x64 self-contained dependency graph and records exact package versions, declared licenses, copyright metadata and copies of readable license/notice files with SHA-256 hashes. Its artifact is for review only. Package metadata is not proof of redistribution rights; match the inventory against the final archive, review the actual license texts and investigate missing notices or proprietary binaries. Valve's Steamworks documentation explicitly warns about GPL and Steamworks SDK compatibility for distribution via Steam; this is a serious issue requiring separate analysis for GitHub distribution as well. Microsoft documents WebView2 deployment, but deployment guidance does not establish GPL compatibility. Neither issue is marked resolved.

The repository stays private until the owner authorizes applicable licensing and the remaining rights issues are resolved. No permission request, deletion, or change of top-level license is made here.

## Actual restored dependencies — 9 December 2026

[Private inventory run 48428960917](https://github.com/karlexsei-sketch/Steam-Ultimate-Toolkit/actions/runs/48428960917) succeeded. The restored win-x64 graph contains 15 packages. This is not a complete list of self-contained runtime packs or proof of the shipped binaries.

| Package | Version | Declared license |
| --- | --- | --- |
| HtmlAgilityPack | 1.13.1 | MIT |
| Microsoft.Data.Sqlite, Microsoft.Data.Sqlite.Core | 10.0.14 | MIT |
| Microsoft.Web.WebView2 | 1.0.4191.47 | BSD-3-Clause terms in actual LICENSE.txt; NOTICE.txt also supplied |
| protobuf-net, protobuf-net.Core | 3.4.30 | Apache-2.0 |
| QRCoder | 1.9.0 | MIT |
| SQLitePCLRaw.bundle_e_sqlite3, core, lib.e_sqlite3, provider.e_sqlite3 | 2.1.13 | Apache-2.0 |
| SteamKit2 | 3.5.0 | NuGet expression LGPL-2.1-only; actual license.txt permits 2.1 or later. Preserve both observations; verify exact source grant. |
| Steamworks.NET.MonoGame | 2026.6.12 | MIT wrapper; native Valve SDK binary separate |
| System.IO.Hashing | 10.0.12 | MIT |
| ZstdSharp.Port | 0.8.8 | MIT |

Four exact upstream notices (WebView2 LICENSE and NOTICE, QRCoder LICENSE, SteamKit2 copyright/permission statement) are now required at build time and verified after installation against the hashes from the actual inventory. No runtime files or code were changed. The existing GPL/LGPL texts remain included. The original System.IO.Hashing third-party notices and other packages' copyright/license texts still require complete packaging review; the .NET runtime packs need separate inventory.

Apache-2.0 is compatible with GPL-3.0, but not GPL-2.0-only according to [Apache Software Foundation](https://www.apache.org/licenses/GPL-compatibility.html). Do not simply switch the combined program to GPL-2.0. The actual Idle Master upstream source does not establish a later-version grant for the adapted portions; preserve its attribution and assess the exact borrowed expression and history before selecting a license. The separate [Valve SDK access agreement](https://partner.steamgames.com/documentation/sdk_access_agreement) must permit the intended use and distribution; an MIT wrapper does not establish permission for the native DLL. No public release is authorized by this report.

## Follow-up runtime and contractual checks

The inventory now also inspects exact .NET runtime and host packs from NuGet downloadDependencies. The original System.IO.Hashing third-party notice is pinned and included in the installer. Existing upstream notices are not replaced with summaries. The private license evidence workflow must confirm the new runtime inventory; public redistribution remains unapproved.

The [Valve SDK Access Agreement](https://partner.steamgames.com/documentation/sdk_access_agreement), sections 1.1 and 2.4, limits SDK redistribution to the designated redistributables with the licensee's compiled software, and imposes restrictions on direct interaction with Steamworks Services and replacement of SDK functionality. The current program includes both Steamworks.NET and a SteamKit2 direct-session path; do not infer that either a permissive wrapper license or changing the top-level GPL license resolves these restrictions. The exact applicability to this program, permissions of the publisher, and any separate Steam service terms require review before distributing. No functionality has been removed or replaced in this change.

## Source-to-binary evidence

Private Windows CI now creates a Git archive of the exact tracked source revision, checks every archived file against its Git blob hash and binds the resulting archive SHA-256 to the compiled ZIP and installer checksums. The source artifact includes build scripts and existing licenses. This is a private review artifact, not proof of full GPL corresponding source: third-party source, applicable relinking rights, legal compatibility and the separate privacy review must still be resolved before public distribution. It does not collect working-directory files or Git history.

## Self-contained runtime inventory results

[Private inventory run 48430065412](https://github.com/karlexsei-sketch/Steam-Ultimate-Toolkit/actions/runs/48430065412) succeeded: 17 packages, including Microsoft.NETCore.App.Runtime.win-x64 and Microsoft.WindowsDesktop.App.Runtime.win-x64, both at 10.0.15 (MIT declarations). The original NETCore LICENSE.TXT, THIRD-PARTY-NOTICES.TXT and WindowsDesktop LICENSE are required in the candidate packaging and verified after installation. The existing five original notice pins are retained. The copy stage recognizes exact restored runtime versions from downloadDependencies; a runtime update requires renewed notice review rather than silently accepting changed bytes. The inventory is not proof of legal clearance for the entire combined application. No application source or runtime implementation changed.

## Closeout of the constrained remediation stage

The owner instructed that no existing functionality may be removed, restricted or degraded, and that Valve must not be contacted or notified about the project. Where those constraints prevent further remediation, stop that part of the work and record the residual risks rather than changing behavior or claiming clearance.

Verified evidence:

- [Windows CI 48432201829](https://github.com/karlexsei-sketch/Steam-Ultimate-Toolkit/actions/runs/48432201829), revision f24ec8d2d2f0648665ba73953cc856b4bb8ebd78: success, including isolated build, regression fixtures, privacy-checked candidate, installer installation/removal, and private exact-source archive. These are offline checks, not proof of live functionality or legal permission.
- [Dependency inventory 48431759946](https://github.com/karlexsei-sketch/Steam-Ultimate-Toolkit/actions/runs/48431759946): success.
- [SteamKit source review 48431959201](https://github.com/karlexsei-sketch/Steam-Ultimate-Toolkit/actions/runs/48431959201): success, including the pinned Protobufs submodule.
- Application baseline comparison at 98b0831e345caad261aa72f17e753b4e30bbad05: 135 selected tracked application files match the pre-remediation baseline. This is a source-integrity result, not a guarantee of all live behavior.

Remaining unresolved: the precise licensing grant for previously adapted Idle Master expression, compatibility of the combined GPL and Apache-2.0 code, Valve native SDK redistribution authorization and applicable service conditions, exact third-party source and relinking obligations, and any unverified third-party notices and artwork rights. No rights-holder authorization has been obtained for these issues. No external contact with Valve was made in this remediation stage. The project remains private; no public redistribution clearance is asserted.

Status: **constrained licensing remediation stage closed with residual risks; public release remains uncleared.** This does not disable application features, revise the top-level license, remove third-party attribution, or authorize publication. A later legal resolution would require independently established rights and evidence consistent with the owner's constraints.
