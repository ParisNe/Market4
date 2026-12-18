using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using System.Security.Cryptography;
using System.Collections.Concurrent;

var builder=WebApplication.CreateBuilder(args);
var app=builder.Build();
Db.ConnectionString=app.Configuration.GetConnectionString("Market")
    ?? throw new InvalidOperationException("Проверьте ConnectionStrings:Market");
var passwords=new PasswordHasher<string>();
var sessions=new ConcurrentDictionary<string,Session>();
using(var db=new Db()){
    if(db.Number("SELECT COUNT(*) FROM sys.tables WHERE schema_id=SCHEMA_ID('dbo') AND name IN ('Roles','Users','Categories','Products','Carts','CartItems','Favorites','PickupPoints','Orders','OrderItems','Reviews')")!=11)
        throw new InvalidOperationException("Выполните Market4.sql в SSMS на том же сервере.");
    if(db.Number("SELECT COUNT(*) FROM dbo.Users WHERE roleId=2")==0){
        string pass=Environment.GetEnvironmentVariable("MARKET_ADMIN_PASSWORD")
            ?? (app.Environment.IsDevelopment()?"MarketDemo!42":throw new Exception("Задайте MARKET_ADMIN_PASSWORD"));
        db.Run("INSERT INTO dbo.Users(login,hash,roleId) VALUES('admin',@p0,2)",passwords.HashPassword("admin",pass));
        db.Run("INSERT INTO dbo.Carts(userId) SELECT id FROM dbo.Users WHERE login='admin'");
    }
    db.Commit();
}
Session Who(HttpContext ctx,bool admin=false){
    string h=ctx.Request.Headers.Authorization.ToString();
    if(!h.StartsWith("Bearer ") || !sessions.TryGetValue(h[7..],out var s) || s.Expires<=DateTime.UtcNow)
        throw new Problem("Войдите в аккаунт",401);
    if(admin && !s.Admin) throw new Problem("Нужны права администратора",403);
    return s;
}
app.Use(async (ctx,next)=>{
    try {await next();}
    catch(Problem e){ctx.Response.StatusCode=e.Code;await ctx.Response.WriteAsJsonAsync(new{error=e.Message});}
    catch(SqlException e) when(e.Number is 2601 or 2627 or 547){
        ctx.Response.StatusCode=409;
        await ctx.Response.WriteAsJsonAsync(new{error="Проверьте уникальность и связи данных"});
    }
});
app.MapGet("/",()=>new{message="Маркетплейс запущен"});
app.MapPost("/register",(Credentials input)=>{
    var name=(input.Login??"").Trim().ToLowerInvariant();
    if(name.Length is <3 or >40 || string.IsNullOrWhiteSpace(input.Password) || input.Password.Length is <8 or >128)
        throw new Problem("Логин 3–40 символов, пароль 8–128");
    if(input.Password!=input.Repeat)throw new Problem("Пароли не совпадают");
    using var db=new Db();
    long newId=db.Number("INSERT INTO dbo.Users(login,hash,roleId) OUTPUT INSERTED.id VALUES(@p0,@p1,1)",name,passwords.HashPassword(name,input.Password));
    db.Run("INSERT INTO dbo.Carts(userId) VALUES(@p0)",newId);
    db.Commit();
    return new{ok=true};

});
app.MapPost("/login",(Credentials input)=>{
    var name=(input.Login??"").Trim().ToLowerInvariant();
    using var db=new Db();
    var u=db.Rows("SELECT * FROM dbo.Users WHERE login=@p0",name).FirstOrDefault();
    if (u == null || string.IsNullOrEmpty(input.Password) || input.Password.Length > 128 ||
       passwords.VerifyHashedPassword(name, (string)u["hash"]!, input.Password) == PasswordVerificationResult.Failed)
        throw new Problem("Проверьте логин и пароль", 401);
    var token=Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    bool admin=Convert.ToInt64(u["roleId"]) ==2;
    sessions[token]=new(Convert.ToInt64(u["id"]),admin,DateTime.UtcNow.AddHours(4));
    return new{token,admin,name};
});
app.MapPost("/logout",(HttpContext c)=>{
    Who(c);sessions.TryRemove(c.Request.Headers.Authorization.ToString()[7..],out _);
    return new{ok=true};
});
app.MapGet("/products",(string? search,int? category,long? min,long? max)=>{
    if(min<0 || max<0 || min>max)throw new Problem("Проверьте диапазон цен");
    using var db=new Db();
    return db.Rows("""
      SELECT p.*,c.name AS category, (SELECT CAST(AVG(CAST(rating AS decimal(9,3))) AS decimal(3,1)) FROM dbo.Reviews WHERE productId=p.id) AS rating
      FROM dbo.Products p JOIN dbo.Categories c ON c.id=p.categoryId
      WHERE (@p0 IS NULL OR categoryId=@p0) AND price BETWEEN @p1 AND @p2 ORDER BY p.id
      """,category,min??0,max??long.MaxValue).Where(x=>x["title"]!.ToString()!.Contains(search?.Trim()??"",StringComparison.OrdinalIgnoreCase)).ToList();
});
app.MapGet("/categories",()=>{using var d=new Db();return d.Rows("SELECT * FROM dbo.Categories");});
app.MapGet("/points",()=>{using var d=new Db();return d.Rows("SELECT * FROM dbo.PickupPoints WHERE active=1");});
app.MapGet("/reviews/{id:int}",(int id)=>{
    using var d=new Db();
    return d.Rows("SELECT r.id,r.rating,r.body,r.created,u.login FROM dbo.Reviews r JOIN dbo.Users u ON u.id=r.userId WHERE productId=@p0 ORDER BY r.id DESC",id);
});
app.MapPost("/reviews/{id:int}",(HttpContext c,int id,Review r)=>{
    long uid=Who(c).Id;
    if(r.Rating is <1 or >5 || string.IsNullOrWhiteSpace(r.Body) || r.Body.Length>1500)throw new Problem("Нужна оценка 1–5 и текст до 1500 символов");
    using var d=new Db();
    d.Run("INSERT INTO dbo.Reviews(userId,productId,rating,body) VALUES(@p0,@p1,@p2,@p3)",uid,id,r.Rating,r.Body.Trim());
    d.Commit();return new{ok=true};
});
app.MapGet("/favorites",(HttpContext c)=>{
    long uid=Who(c).Id;using var d=new Db();
    return d.Rows("SELECT p.* FROM dbo.Favorites f JOIN dbo.Products p ON p.id=f.productId WHERE f.userId=@p0",uid);
});
app.MapPut("/favorites/{id:int}",(HttpContext c,int id)=>{
    long uid=Who(c).Id;using var d=new Db();
    d.Run("IF NOT EXISTS (SELECT 1 FROM dbo.Favorites WITH (UPDLOCK,HOLDLOCK) WHERE userId=@p0 AND productId=@p1) INSERT INTO dbo.Favorites(userId,productId) VALUES(@p0,@p1)",uid,id);d.Commit();return new{ok=true};
});
app.MapDelete("/favorites/{id:int}",(HttpContext c,int id)=>{
    long uid=Who(c).Id;using var d=new Db();
    d.Run("DELETE FROM dbo.Favorites WHERE userId=@p0 AND productId=@p1",uid,id);d.Commit();return new{ok=true};
});
app.MapGet("/cart",(HttpContext c)=>{
    long uid=Who(c).Id;using var d=new Db();return Sales.Cart(d,uid);
});
app.MapPut("/cart/{id:int}",(HttpContext c,int id,Quantity q)=>{
    long uid=Who(c).Id;using var d=new Db();
    long cart=d.Number("SELECT id FROM dbo.Carts WHERE userId=@p0",uid);
    if(q.Qty is <0 or >10000 || (q.Add && q.Qty==0))throw new Problem("Неверное количество");
    long n=q.Qty;
    if(q.Add)n+=d.Number("SELECT qty FROM dbo.CartItems WHERE cartId=@p0 AND productId=@p1",cart,id);
    if(n==0)d.Run("DELETE FROM dbo.CartItems WHERE cartId=@p0 AND productId=@p1",cart,id);
    else{
        Sales.Check(d,id,n);
        d.Run("UPDATE dbo.CartItems SET qty=@p2 WHERE cartId=@p0 AND productId=@p1; IF @@ROWCOUNT=0 INSERT INTO dbo.CartItems(cartId,productId,qty) VALUES(@p0,@p1,@p2)",cart,id,n);
        if(q.Move)d.Run("DELETE FROM dbo.Favorites WHERE userId=@p0 AND productId=@p1",uid,id);
    }
    d.Commit();return new{ok=true};
});
app.MapPost("/orders",(HttpContext c,Purchase input)=>Sales.Buy(Who(c).Id,input));
app.MapGet("/orders",(HttpContext c,bool? oldest,bool? all)=>{
    var s=Who(c,all==true);
    using var d=new Db();
    return d.Rows("""
      SELECT o.*,u.login,p.name AS point FROM dbo.Orders o JOIN dbo.Users u ON u.id=o.userId
      LEFT JOIN dbo.PickupPoints p ON p.id=o.pointId WHERE @p0=1 OR o.userId=@p1 ORDER BY o.id
      """+(oldest==true?" ASC":" DESC"),all==true?1:0,s.Id);
});
app.MapGet("/orders/{id:int}",(HttpContext c,int id)=>{
    var s=Who(c);using var d=new Db();
    d.One("SELECT id FROM dbo.Orders WHERE id=@p0 AND (userId=@p1 OR @p2=1)",id,s.Id,s.Admin?1:0);
    return d.Rows("SELECT p.title,i.qty,i.unitPrice FROM dbo.OrderItems i JOIN dbo.Products p ON p.id=i.productId WHERE orderId=@p0",id);
});
app.MapGroup("/admin").MapManagement(c=>Who(c,true));
app.Run();

record Session(long Id,bool Admin,DateTime Expires);
record Credentials(string? Login,string? Password,string? Repeat);
record Review(int Rating,string? Body);
record Quantity(int Qty,bool Add=false,bool Move=false);
record Purchase(int? ProductId,int Qty,string? Address,int? PointId,long ExpectedTotal);
