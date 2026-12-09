using System.IO;
using System.Text.Json;
namespace SteamCardProfitScanner;

// Only logged-in user fields on first-party Steam pages. Never use the profile
// being viewed or arbitrary SteamIDs found in HTML. A separate browser-side fallback
// checks a server-rendered signed-in header and the current host session identity.
internal sealed class SteamIdentityUnavailable142Exception(string message):InvalidOperationException(message) {}

internal static class SteamIdentity142
{
    internal const string Script = """
        (() => {
            const base = 76561197960265728n, max = base + 4294967295n;
            const ids = new Set();
            let guest = false;
            function full(v) {
                if (typeof v !== 'string' || !/^\d{17}$/.test(v)) return;
                const n = BigInt(v);
                if (n > base && n <= max) ids.add(v);
            }
            function account(v) {
                if (typeof v === 'number' && !Number.isSafeInteger(v)) return;
                if (typeof v !== 'number' && typeof v !== 'string') return;
                const s = String(v);
                if (!/^\d{1,10}$/.test(s)) return;
                const n = BigInt(s);
                if (n === 0n) { guest = true; return; }
                if (n <= 4294967295n) ids.add(String(base + n));
            }
            if (location.protocol !== 'https:' || !['store.steampowered.com','steamcommunity.com'].includes(location.hostname))
                return {status:'missing',id:''};
            if (/\/login(?:\/|$)/i.test(location.pathname || '')) guest = true;
            if (typeof g_steamID !== 'undefined') {
                if (g_steamID === false || g_steamID === 0 || g_steamID === '0') guest = true;
                else full(g_steamID);
            }
            if (typeof g_AccountID !== 'undefined') account(g_AccountID);
            const el = document.getElementById('application_config');
            if (el) {
                try {
                    const user = JSON.parse(el.getAttribute('data-userinfo') || 'null');
                    if (user && typeof user === 'object') {
                        if (user.logged_in === false || user.logged_in === 0) guest = true;
                        full(user.steamid);
                        account(user.accountid);
                    }
                } catch (_) { /* format unknown: never assume the expected ID */ }
            }
            if (typeof document.querySelectorAll === 'function') {
                for (const a of document.querySelectorAll('#global_actions a.user_avatar, #global_actions a.playerAvatar, #global_actions a[href*="/profiles/"], #account_dropdown a[href*="/profiles/"]')) {
                    try { const u = new URL(a.href, location.href); const m = u.pathname.match(/^\/profiles\/(\d{17})\/?$/); if (u.protocol === 'https:' && u.hostname === 'steamcommunity.com' && m) full(m[1]); } catch (_) {}
                }
            }
            if (ids.size > 1 || (guest && ids.size > 0)) return {status:'conflict',id:''};
            if (guest || ids.size === 0) return {status:'missing',id:''};
            return {status:'ok',id:[...ids][0]};
        })()
        """;
    internal const string HeaderScript = """
        (() => {
            if (!['steamcommunity.com','store.steampowered.com'].includes(location.hostname) || location.protocol !== 'https:') return false;
            if (typeof g_AccountID !== 'undefined' && (g_AccountID === 0 || g_AccountID === '0')) return false;
            if (typeof g_steamID !== 'undefined' && (g_steamID === false || g_steamID === '0' || g_steamID === 0)) return false;
            try { const config = JSON.parse(document.getElementById('application_config')?.getAttribute('data-userinfo') || 'null'); if (config && (config.logged_in === false || config.logged_in === 0)) return false; } catch (_) {}
            if (/\/login(?:\/|$)/i.test(location.pathname)) return false;
            if (document.querySelector('#global_actions a[href*="/login"], #login_form, #loginForm')) return false;
            return !!document.querySelector('#global_actions #account_pulldown, #global_actions a.user_avatar, #global_actions a.playerAvatar, #global_actions #header_wallet_balance');
        })()
        """;
    internal const string GuestScript154 = """
        (() => {
            if (!['steamcommunity.com','store.steampowered.com'].includes(location.hostname) || location.protocol !== 'https:') return true;
            if (/\/login(?:\/|$)/i.test(location.pathname)) return true;
            if (typeof g_AccountID !== 'undefined' && (g_AccountID === 0 || g_AccountID === '0')) return true;
            if (typeof g_steamID !== 'undefined' && (g_steamID === false || g_steamID === '0' || g_steamID === 0)) return true;
            try { const cfg=JSON.parse(document.getElementById('application_config')?.getAttribute('data-userinfo')||'null'); if(cfg&&(cfg.logged_in===false||cfg.logged_in===0))return true; } catch (_) {}
            return !!document.querySelector('#global_actions a[href*="/login"], #login_form, #loginForm');
        })()
        """;
    internal static string? CookieId152(string value)
    {
        if(value.Length<=19)return null;
        if(!Valid(value[..17]))return null;
        int separator=value.AsSpan(17).StartsWith("||",StringComparison.Ordinal)?2:value.AsSpan(17).StartsWith("%7C%7C",StringComparison.OrdinalIgnoreCase)?6:0;
        return separator>0&&value.Length>17+separator?value[..17]:null;
    }
    internal static bool Trusted(string? url)=>SteamWebPages.Allowed(url)&&Uri.TryCreate(url,UriKind.Absolute,out var u)&&(u.IdnHost=="store.steampowered.com"||u.IdnHost=="steamcommunity.com");
    internal static bool Valid(string? id)=>IdleWorker104.IsSteamId(id)&&ulong.TryParse(id,out var n)&&n>76561197960265728UL&&n<=76561202255233023UL;
    internal static string? Check(JsonElement value,string expected)
    {
        if(!Valid(expected))throw new InvalidDataException("Некорректный выбранный SteamID.");
        if(value.ValueKind!=JsonValueKind.Object||!value.TryGetProperty("status",out var state)||state.ValueKind!=JsonValueKind.String)return null;
        if(state.GetString()=="conflict")throw new InvalidOperationException("Steam вернул противоречивые идентификаторы входа. Повторно авторизуйтесь.");
        if(state.GetString()!="ok"||!value.TryGetProperty("id",out var field)||field.ValueKind!=JsonValueKind.String||!Valid(field.GetString()))return null;
        var actual=field.GetString()!;
        if(actual!=expected)throw new InvalidOperationException($"В браузере другой аккаунт Steam (SteamID {actual}, выбран {expected}). Войдите в нужный аккаунт.");
        return actual;
    }
}
