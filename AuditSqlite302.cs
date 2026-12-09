using System.IO;
using System.Text.Json;
using Microsoft.Data.Sqlite;
namespace SteamCardProfitScanner;
internal static class AuditSqlite302
{
    internal static void Run()
    {
        var results=new List<(string Name,bool Pass,string Error)>();
        void Check(string name,Action test){try{test();results.Add((name,true,""));}catch(Exception ex){results.Add((name,false,ex.GetType().Name+": "+ex.Message));}}
        Check("Ledger and history index: CSV, filtering, replacement, corrupt index recovery",LedgerSync170.Tests);
        Check("SQLite constraints and rollback",SchemaTests);
        bool pass=results.All(x=>x.Pass);
        File.WriteAllText(Audit301.PathFor("sqlite-smoke.json"),JsonSerializer.Serialize(new{pass,version=Stability130.Version154,tests=results.Select(x=>new{name=x.Name,pass=x.Pass,error=x.Error})},new JsonSerializerOptions{WriteIndented=true}));
        if(!pass)Environment.ExitCode=1;
    }
    static void SchemaTests()
    {
        using var db=new SqliteConnection("Data Source=:memory:");db.Open();
        void Execute(string sql,SqliteTransaction? tx=null){using var cmd=db.CreateCommand();cmd.Transaction=tx;cmd.CommandText=sql;cmd.ExecuteNonQuery();}
        object? Scalar(string sql){using var cmd=db.CreateCommand();cmd.CommandText=sql;return cmd.ExecuteScalar();}
        void Require(bool condition,string error){if(!condition)throw new InvalidDataException(error);}
        void Reject(string sql){try{Execute(sql);}catch(SqliteException e)when(e.SqliteErrorCode==19){return;}throw new InvalidDataException("Expected constraint violation");}
        Execute(HistoryIndex170.Schema);
        Execute("INSERT INTO history VALUES(0,10,'RUB','RU:730','{}'),(1,20,'USD','US:730','{}'),(2,30,'RUB','RU:440','{}'); INSERT INTO snapshot VALUES(1,'old');");
        Require(Convert.ToInt64(Scalar("SELECT ordinal FROM history WHERE currency='RUB' AND item='RU:730'"))==0,"Store region filter");
        Reject("INSERT INTO history VALUES(0,0,'EUR','x','{}')");Reject("INSERT INTO snapshot VALUES(2,'x')");
        using(var tx=db.BeginTransaction()){Execute("DELETE FROM history; DELETE FROM snapshot;",tx);tx.Rollback();}
        Require(Convert.ToInt64(Scalar("SELECT COUNT(*) FROM history"))==3,"Transaction rollback");
        Require(string.Equals(Scalar("SELECT digest FROM snapshot") as string,"old",StringComparison.Ordinal),"Digest rollback");
        Require(string.Equals(Scalar("PRAGMA integrity_check") as string,"ok",StringComparison.Ordinal),"SQLite integrity check");
        Require(Convert.ToInt64(Scalar("SELECT COUNT(*) FROM pragma_index_list('history') WHERE name='history_currency_item_order'"))==1,"Region/currency index");
    }
}
