using Row = System.Collections.Generic.Dictionary<string,object?>;
static class Sales
{
    public static List<Row> Cart(Db d,long uid)=>d.Rows("""
        SELECT p.*,i.qty FROM dbo.Carts c JOIN dbo.CartItems i ON i.cartId=c.id
        JOIN dbo.Products p ON p.id=i.productId WHERE c.userId=@p0
        """,uid);
    public static void Check(Db d,long id,long n){
        if(n is <1 or >10000 || d.Number("SELECT COUNT(*) FROM dbo.Products WHERE id=@p0 AND active=1 AND stock>=@p1",id,n)==0)
            throw new Problem("Товар недоступен или недостаточно остатка",409);
    }
    public static object Buy(long uid,Purchase input){
        using var d=new Db();
        // При прямой покупке корзину не меняем.
        List<Row> lines=input.ProductId is int product
            ? [d.One("SELECT id,price,@p1 AS qty FROM dbo.Products WHERE id=@p0",product,input.Qty)]
            : Cart(d,uid);
        if(lines.Count==0)throw new Problem("Корзина пуста");
        long total=0;
        foreach(var x in lines){
            long n=Convert.ToInt64(x["qty"]);
            Check(d,Convert.ToInt64(x["id"]),n);
            total=checked(total+n*Convert.ToInt64(x["price"]));
        }
        if(total!=input.ExpectedTotal)throw new Problem("Сумма изменилась. Обновите товары",409);
        string? address=input.Address?.Trim();
        if(input.PointId is int point){
            if(!string.IsNullOrEmpty(address) || d.Number("SELECT COUNT(*) FROM dbo.PickupPoints WHERE id=@p0 AND active=1",point)==0)
                throw new Problem("Выберите действующий ПВЗ");
            address=null;
        }else{
            if(total<60000)throw new Problem("До 600 ₽ доступен только самовывоз");
            if(string.IsNullOrWhiteSpace(address) || address.Length>300)throw new Problem("Укажите адрес доставки");
        }
        long order=d.Number("INSERT INTO dbo.Orders(userId,total,method,address,pointId) OUTPUT INSERTED.id VALUES(@p0,@p1,@p2,@p3,@p4)",
            uid,total,input.PointId==null?"Доставка":"Самовывоз",address,input.PointId);

        foreach(var x in lines){
            d.Run("INSERT INTO dbo.OrderItems(orderId,productId,qty,unitPrice) VALUES(@p0,@p1,@p2,@p3)",order,x["id"],x["qty"],x["price"]);
            if(d.Run("UPDATE dbo.Products SET stock=stock-@p0 WHERE id=@p1 AND active=1 AND stock>=@p0",x["qty"],x["id"])!=1)
                throw new Problem("Остаток изменился",409);
        }
        if(input.ProductId==null)d.Run("DELETE FROM dbo.CartItems WHERE cartId=(SELECT id FROM dbo.Carts WHERE userId=@p0)",uid);
        d.Commit();return new{id=order,total};
    }
}
