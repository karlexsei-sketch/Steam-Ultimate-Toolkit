using System.IO;
namespace SteamCardProfitScanner;

internal static class LibrarySize390
{
    internal sealed record Result(long Bytes,int Files,int SkippedLinks,bool Complete,string Status);
    internal static Result Measure(string path,CancellationToken ct,int limit=500000)
    {
        if(limit<1||limit>500000)throw new ArgumentOutOfRangeException(nameof(limit));
        var root=Path.GetFullPath(path);
        if(!Directory.Exists(root))throw new DirectoryNotFoundException("Папка игры отсутствует.");
        if((File.GetAttributes(root)&FileAttributes.ReparsePoint)!=0)
            return new(0,0,1,false,"Корневая папка является ссылкой.");
        long bytes=0;int count=0,links=0,visited=0;bool complete=true;
        var stack=new Stack<string>();stack.Push(root);
        while(stack.Count>0)
        {
            ct.ThrowIfCancellationRequested();
            var dir=stack.Pop();
            try
            {
                if((File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0){links++;complete=false;continue;}
                foreach(var entry in Directory.EnumerateFileSystemEntries(dir))
                {
                    ct.ThrowIfCancellationRequested();
                    if(++visited>limit)return new(bytes,count,links,false,"Достигнут предел обхода; сумма неполная.");
                    try
                    {
                        var attr=File.GetAttributes(entry);
                        if((attr&FileAttributes.ReparsePoint)!=0){links++;complete=false;continue;}
                        if((attr&FileAttributes.Directory)!=0)stack.Push(entry);
                        else {bytes=checked(bytes+new FileInfo(entry).Length);count++;}
                    }
                    catch(Exception ex)when(ex is IOException or UnauthorizedAccessException){complete=false;}
                }
            }
            catch(Exception ex)when(ex is IOException or UnauthorizedAccessException){complete=false;}
        }
        return new(bytes,count,links,complete,complete?"Обход завершён.":"Часть файлов недоступна или является ссылками.");
    }
    internal static void Tests()
    {
        var p=Path.Combine(Path.GetTempPath(),"scps-size390-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(p);
        try
        {
            File.WriteAllBytes(Path.Combine(p,"a"),new byte[3]);
            var nested=Directory.CreateDirectory(Path.Combine(p,"nested")).FullName;
            File.WriteAllBytes(Path.Combine(nested,"b"),new byte[5]);
            var r=Measure(p,CancellationToken.None);
            if(!r.Complete||r.Files!=2||r.Bytes!=8)throw new Exception("LibrarySize390 sum");
            if(Measure(p,CancellationToken.None,1).Complete)throw new Exception("LibrarySize390 bound");
            using var c=new CancellationTokenSource();c.Cancel();
            bool cancelled=false;try{Measure(p,c.Token);}catch(OperationCanceledException){cancelled=true;}
            if(!cancelled)throw new Exception("LibrarySize390 cancellation");
        }
        finally{Directory.Delete(p,true);}
    }
}
