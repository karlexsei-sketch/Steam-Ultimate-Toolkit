using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
namespace SteamCardProfitScanner;
public static class SteamLogin
{
    const string Endpoint="https://steamcommunity.com/openid/login";
    public static async Task<string> SignIn(CancellationToken cancellation,Action<string,string>? open=null)
    {
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        timeout.CancelAfter(TimeSpan.FromMinutes(5)); var ct=timeout.Token;
        var probe=new TcpListener(IPAddress.Loopback,0); probe.Start(); int port=((IPEndPoint)probe.LocalEndpoint).Port; probe.Stop();
        string realm=$"http://127.0.0.1:{port}/";
        string state=Convert.ToHexString(RandomNumberGenerator.GetBytes(24)); string back=realm+"callback/"+state+"/";
        using var listener=new HttpListener(); listener.Prefixes.Add(realm); listener.Start();
        var query=new Dictionary<string,string>{{"openid.ns","http://specs.openid.net/auth/2.0"},{"openid.mode","checkid_setup"},{"openid.return_to",back},{"openid.realm",realm},{"openid.identity","http://specs.openid.net/auth/2.0/identifier_select"},{"openid.claimed_id","http://specs.openid.net/auth/2.0/identifier_select"}};
        string url=Endpoint+"?"+string.Join("&",query.Select(kv=>Uri.EscapeDataString(kv.Key)+"="+Uri.EscapeDataString(kv.Value)));
        if(open==null)Process.Start(new ProcessStartInfo(url){UseShellExecute=true});else open(url,back);
        while(true)
        {
            var ctx=await listener.GetContextAsync().WaitAsync(ct);
            if(ctx.Request.Url?.AbsolutePath!=new Uri(back).AbsolutePath) {ctx.Response.StatusCode=404;ctx.Response.Close();continue;}
            string? id=null;
            try
            {
                var q=ctx.Request.QueryString; string? claimed=q["openid.claimed_id"];
                if(q["openid.mode"]!="id_res" || q["openid.ns"]!="http://specs.openid.net/auth/2.0" || q["openid.return_to"]!=back || q["openid.op_endpoint"]!=Endpoint || q["openid.identity"]!=claimed || claimed==null) throw new InvalidOperationException("Steam не подтвердил вход.");
                var m=Regex.Match(claimed,@"^https?://steamcommunity\.com/openid/id/(\d{17})$"); if(!m.Success) throw new InvalidOperationException("Некорректный SteamID.");
                var signed=(q["openid.signed"]??"").Split(',').ToHashSet();
                if(!new[]{"op_endpoint","return_to","response_nonce","assoc_handle","claimed_id","identity"}.All(signed.Contains)) throw new InvalidOperationException("Не все поля подписаны.");
                var nonce=q["openid.response_nonce"]??"";
                if(nonce.Length<20 || !DateTimeOffset.TryParse(nonce[..20],out var stamp) || Math.Abs((DateTimeOffset.UtcNow-stamp).TotalMinutes)>5) throw new InvalidOperationException("Устаревший ответ Steam.");
                var fields=q.AllKeys.Where(k=>k!=null && k.StartsWith("openid.",StringComparison.Ordinal) && k!="openid.mode").ToDictionary(k=>k!,k=>q[k!]??""); fields["openid.mode"]="check_authentication";
                using var client=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false}); using var request=new HttpRequestMessage(HttpMethod.Post,Endpoint){Content=new FormUrlEncodedContent(fields)};using var res=await SteamLimits121.Send(client,request,ct); res.EnsureSuccessStatusCode();
                if(!(await res.Content.ReadAsStringAsync(ct)).Split('\n').Any(x=>x.Trim()=="is_valid:true")) throw new InvalidOperationException("Недействительная подпись Steam.");
                id=m.Groups[1].Value; return id;
            }
            finally { try { var bytes=Encoding.UTF8.GetBytes(id==null?"Steam sign-in failed. Return to the app.":"Steam sign-in successful. Return to the app."); ctx.Response.ContentType="text/plain; charset=utf-8"; ctx.Response.ContentLength64=bytes.Length; await ctx.Response.OutputStream.WriteAsync(bytes,CancellationToken.None);ctx.Response.Close(); } catch { } }
        }
    }
}
