using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Web.WebView2.Core;

namespace SteamCardProfitScanner;

// Only a verified account-page wallet header, no cookies, region or IP inference.
internal sealed record WalletSnapshot390(string Currency,decimal Balance,DateTimeOffset At);
internal static class WalletCapture390
{
    internal static WalletSnapshot390? Parse(string text,DateTimeOffset at,string? explicitCurrency=null)
    {
        if(string.IsNullOrWhiteSpace(text)||text.Length>100)return null;
        var currencies=Currencies.Ids.Keys.Where(c=>Currencies.Matches(text,c)).ToArray();
        if(explicitCurrency!=null&&!Currencies.Ids.ContainsKey(explicitCurrency))return null;
        if(currencies.Length>1||(currencies.Length==1&&explicitCurrency!=null&&currencies[0]!=explicitCurrency))return null;
        var currency=currencies.Length==1?currencies[0]:explicitCurrency;
        if(currency==null)return null;
        if(currencies.Length==0){
            if(!Regex.IsMatch(text,@"^[\s$¥0-9.,\u00a0\u202f]+$"))return null;
            if(text.Contains('$')&&currency is not ("USD" or "CAD" or "AUD" or "NZD" or "SGD" or "HKD" or "TWD" or "MXN" or "CLP" or "COP" or "UYU"))return null;
            if(text.Contains('¥')&&currency is not ("JPY" or "CNY"))return null;
        }
        // Accept an unambiguous single amount with consistent thousands grouping.
        // A lone separator followed by three digits is rejected (decimal/grouping ambiguity).
        var m=Regex.Matches(text,@"[0-9]+(?:[., \u00a0\u202f][0-9]+)*");
        if(m.Count!=1||text.Contains('-'))return null;
        var amount=m[0].Value.Replace('\u00a0',' ').Replace('\u202f',' ');
        var pattern=@"^(?:[0-9]+|[0-9]{1,3}(?: [0-9]{3})+)(?:[.,][0-9]{1,2})?$";
        string normalized;
        if(Regex.IsMatch(amount,pattern))normalized=amount.Replace(" ","").Replace(',','.');
        else if(Regex.IsMatch(amount,@"^[0-9]{1,3}(?:\.[0-9]{3})+,[0-9]{1,2}$"))normalized=amount.Replace(".","").Replace(',','.');
        else if(Regex.IsMatch(amount,@"^[0-9]{1,3}(?:,[0-9]{3})+\.[0-9]{1,2}$"))normalized=amount.Replace(",","");
        else return null;
        if(!decimal.TryParse(normalized,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var balance)||balance<0)return null;
        return new(currency,balance,at);
    }
    internal static WalletSnapshot390? Read(string? id){if(id==null||!SteamIdentity142.Valid(id))return null;var value=LocalState.Read<WalletSnapshot390>(AccountData110.FileFor(id,"wallet-confirmed390"));return value!=null&&value.Currency!=null&&Currencies.Ids.ContainsKey(value.Currency)&&value.Balance>=0&&value.At<=DateTimeOffset.UtcNow?value:null;}
    internal static async Task Capture(CoreWebView2 core,string id,CancellationToken ct)
    {
        try{
            var source=core.Source;
            if(!Browser111.AccountPage154(source,"store.steampowered.com"))return;
            await Browser111.RequireId(core,id,ct);
            var raw=await core.ExecuteScriptAsync("(()=>({text:document.querySelector('#header_wallet_balance')?.innerText || document.querySelector('.accountBalance')?.innerText || '',currency:window.g_rgWalletInfo?.wallet_currency ?? null}))()").WaitAsync(ct);
            if(source!=core.Source)return;
            using var data=JsonDocument.Parse(raw);var obj=data.RootElement;
            if(obj.ValueKind!=JsonValueKind.Object||!obj.TryGetProperty("text",out var label)||label.ValueKind!=JsonValueKind.String)return;
            string? explicitCurrency=null;
            if(obj.TryGetProperty("currency",out var number)&&number.ValueKind!=JsonValueKind.Null){
                if(!int.TryParse(number.ToString(),NumberStyles.None,CultureInfo.InvariantCulture,out var code))return;
                explicitCurrency=Currencies.Ids.FirstOrDefault(x=>x.Value==code).Key;if(explicitCurrency==null)return;
            }
            var wallet=Parse(label.GetString()??"",DateTimeOffset.UtcNow,explicitCurrency);
            if(wallet==null)return;
            await Browser111.RequireId(core,id,ct);
            ct.ThrowIfCancellationRequested();
            if(source==core.Source)LocalState.Write(AccountData110.FileFor(id,"wallet-confirmed390"),wallet);
        }catch(OperationCanceledException)when(ct.IsCancellationRequested){throw;}
        catch(Exception){/* Wallet extraction must not invalidate a verified login. */}
    }
    internal static void Tests()
    {
        var now=DateTimeOffset.UtcNow;
        if(Parse("123,45₸",now) is not {Currency:"KZT",Balance:123.45m}||
           Parse("1 234,50 €",now) is not {Currency:"EUR",Balance:1234.50m}||
           Parse("$10.00",now)!=null||Parse("$10.00",now,"USD") is not {Currency:"USD",Balance:10m}||Parse("10 EUR",now,"KZT")!=null||Parse("10 KZT 20 EUR",now)!=null||
           Parse("1.234,56 €",now) is not {Currency:"EUR",Balance:1234.56m}||
           Parse("US$1,234.56",now) is not {Currency:"USD",Balance:1234.56m}||
           Parse("1,234 EUR",now)!=null||Parse("1.23.4 €",now)!=null)throw new Exception("Wallet currency/amount parsing");
    }
}
