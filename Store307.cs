using System.Globalization;
using System.IO;
using System.Net;
using System.Text.RegularExpressions;
using HtmlAgilityPack;
namespace SteamCardProfitScanner;

internal static class Store307
{
    static string Clean(string s)=>Regex.Replace(WebUtility.HtmlDecode(s),@"\s+"," ").Trim();
    // Compare the entire title, not just the game prefix. Region and edition words remain significant.
    static string Tokens(string s)=>Regex.Replace(Store306.Undecorate(Clean(s)).ToUpperInvariant(),@"[^\p{L}\p{N}]+"," ").Trim();
    internal static bool SameTitle(string actual,string expected){var t=Tokens(actual);return t.Length>0&&t==Tokens(expected);}
    internal static string? KupiKind(string label){var parts=Regex.Replace(Clean(label).Replace('—','-').Replace('–','-'),@"\s*-\s*"," - ").Split(" - ");if(parts.Length!=2||!(parts[0].Equals("Standard Edition",StringComparison.OrdinalIgnoreCase)||parts[0].Equals("Базовое издание",StringComparison.OrdinalIgnoreCase)||parts[0].Equals("Стандартное издание",StringComparison.OrdinalIgnoreCase)))return null;return parts[1].ToUpperInvariant() switch{"STEAM GIFT"=>"Подарок Steam","КЛЮЧ STEAM" or "STEAM KEY"=>"Ключ Steam",_=>null};}
    internal static (string Product,decimal Price,string Currency)? ProductMeta(string html,string expected)
    {
        var doc=new HtmlDocument();doc.LoadHtml(html);var heads=doc.DocumentNode.SelectNodes("//h1")?.ToArray()??Array.Empty<HtmlNode>();if(heads.Length!=1)return null;var name=Clean(heads[0].InnerText);if(!SameTitle(name,expected))return null;
        var meta=doc.DocumentNode.SelectNodes("//head/meta[@property and @content]")?.ToArray()??Array.Empty<HtmlNode>();
        string? Get(string property){var values=meta.Where(m=>m.GetAttributeValue("property","").Equals(property,StringComparison.OrdinalIgnoreCase)).Select(m=>Clean(m.GetAttributeValue("content",""))).Distinct(StringComparer.Ordinal).ToArray();return values.Length==1?values[0]:null;}
        if(Get("og:type")!="product"||Get("og:title") is not string title||!SameTitle(title,expected))return null;
        // Do not infer stock or price from recommendations, discount badges or arbitrary numbers.
        if(Get("product:availability") is not ("in stock" or "instock" or "InStock" or "https://schema.org/InStock"))return null;
        var currency=Get("product:price:currency");var raw=Get("product:price:amount");if(currency==null||!StoreCompare221.Currencies.Contains(currency)||raw==null||!Regex.IsMatch(raw,@"\A[0-9]+(?:\.[0-9]{1,2})?\z")||!decimal.TryParse(raw,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var price)||price<=0||price>1_000_000_000m)return null;
        return(name,price,currency);
    }
    internal static int CatalogSeconds(string shop)=>shop=="GabeStore"?24:40;
    internal static void Tests(){
        if(KupiKind("Базовое издание — Steam Gift")!="Подарок Steam"||KupiKind("Standard Edition — Steam Key")!="Ключ Steam"||KupiKind("Deluxe Edition — Steam Gift")!=null||KupiKind("Standard Edition — Ключ Xbox One/Series")!=null)throw new Exception("Kupi edition aliases");
        var k=StoreCompare221.Shops.Single(s=>s.Name=="KupiKod");const string url="https://steam.kupikod.com/ru-ru/games/game";const string html="<h1>Game</h1><p>Steam App ID 42</p><h2>Базовое издание — Steam Gift</h2><table><tr><th>Регион</th><th>Цена</th><th>Наличие</th></tr><tr><td>Казахстан</td><td>500 ₽</td><td>В наличии</td></tr></table>";if(Store304.KupiTable(k,42,"Game",html,url,"KZ").Single().Price!=500||Store304.KupiTable(k,42,"Game",html,url,"RU").Length!=0)throw new Exception("Kupi base edition / wrong region");
        const string expected="Game Steam KEY RU";const string meta="<html><head><meta property='og:type' content='product'><meta property='og:title' content='Game Steam KEY RU'><meta property='product:price:amount' content='300.50'><meta property='product:price:currency' content='RUB'><meta property='product:availability' content='in stock'></head><body><h1>🔥Game | Steam KEY | RU🔥</h1></body></html>";
        if(StoreCompare221.ParseProduct(meta,expected,true).Price!=300.50m||ProductMeta(meta,expected)?.Price!=300.50m||ProductMeta(meta.Replace("in stock","out of stock"),expected)!=null||ProductMeta(meta.Replace("300.50","300,50"),expected)!=null||ProductMeta(meta.Replace("</head>","<meta property='product:price:amount' content='1'></head>"),expected)!=null||ProductMeta(meta,expected+" Deluxe")!=null||SameTitle("Game Steam KEY KZ",expected))throw new Exception("Product metadata ambiguity / title / stock");
        var unavailable=meta.Replace("</head>","<script type='application/ld+json'>{\"@type\":\"Product\",\"name\":\"Game Steam KEY RU\",\"offers\":{\"@type\":\"Offer\",\"price\":\"300.50\",\"priceCurrency\":\"RUB\",\"availability\":\"OutOfStock\"}}</script></head>");bool blocked=false;try{StoreCompare221.ParseProduct(unavailable,expected,true);}catch(InvalidDataException){blocked=true;}if(!blocked)throw new Exception("Explicit unavailable offer must not fall back to metadata");
        if(StoreLive222.MarketKind("Game","Game | STEAM KEY | AUTO DELIVERY [CIS / CIS COUNTRIES]")!="Ключ Steam"||StoreLive222.MarketKind("Game","Game Steam KEY 11 countries")!=null||StoreLive222.MarketKind("Game","Game Steam KEY Deluxe AUTO DELIVERY")!=null||CatalogSeconds("GabeStore")>=40)throw new Exception("Marketplace delivery tokens / deadline");
    }
}
