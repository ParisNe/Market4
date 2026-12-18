static class Management
{
    public static void MapManagement(this RouteGroupBuilder group,Action<HttpContext> authorize){
        group.AddEndpointFilter(async (ctx,next)=>{authorize(ctx.HttpContext);return await next(ctx);});
        group.MapPut("/products/{id:int}",(int id,Product p)=>{
            if(string.IsNullOrWhiteSpace(p.Title)||p.Title.Length>100||string.IsNullOrWhiteSpace(p.Description)
                ||p.Price is <=0 or >100000000 || p.Stock is <0 or >1000000 || p.Pack is <1 or >10000 ||
                string.IsNullOrWhiteSpace(p.Photo)||p.Photo.IndexOfAny(['/', '\\', ':'])>=0 ||
                !new[]{".jpg",".png",".jpeg"}.Contains(Path.GetExtension(p.Photo).ToLowerInvariant()))
                throw new Problem("Проверьте поля товара, цену, фото, остаток и упаковку");
            using var d=new Db();
            if(id==0)d.Run("INSERT INTO dbo.Products(title,description,price,categoryId,photo,stock,pack,active) VALUES(@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7)",
                p.Title,p.Description,p.Price,p.CategoryId,p.Photo,p.Stock,p.Pack,p.Active);
            else if(d.Run("UPDATE dbo.Products SET title=@p0,description=@p1,price=@p2,categoryId=@p3,photo=@p4,stock=@p5,pack=@p6,active=@p7 WHERE id=@p8",
                p.Title,p.Description,p.Price,p.CategoryId,p.Photo,p.Stock,p.Pack,p.Active,id)==0)throw new Problem("Товар не найден",404);
            d.Commit();return new{ok=true};
        });
        group.MapGet("/points",()=>{using var d=new Db();return d.Rows("SELECT * FROM dbo.PickupPoints");});
        group.MapPut("/points/{id:int}",(int id,Label x)=>{
            using var d=new Db();Validate(x);
            if(id==0)d.Run("INSERT INTO dbo.PickupPoints(name,active) VALUES(@p0,@p1)",x.Name,x.Active);
            else if(d.Run("UPDATE dbo.PickupPoints SET name=@p0,active=@p1 WHERE id=@p2",x.Name,x.Active,id)==0)throw new Problem("Нет ПВЗ",404);
            d.Commit();return new{ok=true};
        });
        group.MapPut("/categories/{id:int}",(int id,Label x)=>{
            using var d=new Db();Validate(x);
            if(id==0)d.Run("INSERT INTO dbo.Categories(name) VALUES(@p0)",x.Name);
            else if(d.Run("UPDATE dbo.Categories SET name=@p0 WHERE id=@p1",x.Name,id)==0)throw new Problem("Нет категории",404);
            d.Commit();return new{ok=true};
        });
        group.MapDelete("/reviews/{id:int}",(int id)=>{
            using var d=new Db();d.Run("DELETE FROM dbo.Reviews WHERE id=@p0",id);d.Commit();return new{ok=true};
        });
        group.MapPut("/orders/{id:int}",(int id,Label x)=>{
            string[] statuses=["Оформлен","В обработке","Передан в доставку","Готов к выдаче","Получен","Отменён"];
            if(!statuses.Contains(x.Name))throw new Problem("Неизвестный статус");
            using var d=new Db();
            var old=(string)d.One("SELECT status FROM dbo.Orders WHERE id=@p0",id)["status"]!;
            if(old==x.Name)return new{ok=true};
            if(old is "Получен" or "Отменён")throw new Problem("Заказ закрыт");
            if(x.Name=="Отменён")
                foreach(var line in d.Rows("SELECT * FROM dbo.OrderItems WHERE orderId=@p0",id))
                    d.Run("UPDATE dbo.Products SET stock=stock+@p0 WHERE id=@p1",line["qty"],line["productId"]);
            d.Run("UPDATE dbo.Orders SET status=@p0 WHERE id=@p1",x.Name,id);d.Commit();return new{ok=true};
        });
    }
    static void Validate(Label l){
        if(string.IsNullOrWhiteSpace(l.Name)||l.Name.Length>200)throw new Problem("Заполните название");
    }
}
record Product(string Title,string Description,long Price,int CategoryId,string Photo,int Stock,int Pack,bool Active);
record Label(string Name,bool Active=true);
