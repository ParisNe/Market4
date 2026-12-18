using Microsoft.Data.SqlClient;
using Row = System.Collections.Generic.Dictionary<string,object?>;

// Одна транзакция на запрос. Любая ошибка до Commit отменяет изменения.
sealed class Db : IDisposable
{
    public static string ConnectionString {get;set;} = "";
    readonly SqlConnection connection = new(ConnectionString);
    readonly SqlTransaction transaction;
    public Db()
    {
        connection.Open();
        transaction = connection.BeginTransaction(System.Data.IsolationLevel.Serializable);
    }
    SqlCommand Command(string sql, object?[] values)
    {
        var c = connection.CreateCommand();
        c.Transaction = transaction;
        c.CommandText = sql;
        for(int i=0;i<values.Length;i++)
            c.Parameters.AddWithValue("@p"+i, values[i] ?? DBNull.Value);
        return c;
    }
    public int Run(string sql, params object?[] values)
    {
        using var c=Command(sql,values);
        return c.ExecuteNonQuery();
    }
    public long Number(string sql,params object?[] values)
    {
        using var c=Command(sql,values);
        return Convert.ToInt64(c.ExecuteScalar());
    }
    public List<Row> Rows(string sql,params object?[] values)
    {
        using var c=Command(sql,values);
        using var r=c.ExecuteReader();
        var rows=new List<Row>();
        while(r.Read()){
            Row row=new();
            for(int i=0;i<r.FieldCount;i++)
                row[r.GetName(i)]=r.IsDBNull(i)?null:r.GetValue(i);
            rows.Add(row);
        }
        return rows;
    }
    public Row One(string sql,params object?[] values) =>
        Rows(sql,values).FirstOrDefault() ?? throw new Problem("Запись не найдена",404);
    public void Commit()=>transaction.Commit();
    public void Dispose(){transaction.Dispose();connection.Dispose();}
}
class Problem(string message,int code=400):Exception(message)
{
    public int Code=>code;
}
