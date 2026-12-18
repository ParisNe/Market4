using System.IO;
using System.Net.Http;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Globalization;
using J=System.Text.Json.Nodes.JsonNode;

namespace Market;
public partial class MainWindow : Window
{
    readonly Api api=new();
    string? user;
    bool admin;
    string search="",low="",high="";
    int category;
    bool oldest;
    public MainWindow(){
        InitializeComponent();
        Loaded+=async (_,_)=>await Safe(Catalog);
    }
    async Task Safe(Func<Task> action){
        IsEnabled=false;
        try{await action();}
        catch(HttpRequestException){MessageBox.Show("Запустите Server на порту 5184 и нажмите «Каталог».");}
        catch(Exception ex){MessageBox.Show(ex.Message,"Лист");}
        finally{IsEnabled=true;}
    }
    static string S(J j,string key)=>j[key]?.ToString()??"";
    static long N(J j,string key)=>long.Parse(S(j,key));
    static string Money(long n)=>(n/100m).ToString("N2")+" ₽";
    static int Int(string s)=>int.TryParse(s,out var n)?n:throw new Exception("Введите целое число");
    static long Price(string s){
        if(!decimal.TryParse(s.Trim().Replace(',','.'),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var n)
          || n>1000000 || n*100!=decimal.Truncate(n*100))throw new Exception("Цена должна быть от 0 до 1 000 000 ₽, до двух знаков после запятой");
        return (long)(n*100);
    }
    static T Add<T>(Panel p,T x) where T:UIElement {p.Children.Add(x);return x;}
    static TextBlock Text(Panel p,string s,int size=15)=>Add(p,new TextBlock{
        Text=s,FontSize=size,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(4,5,7,5),
        FontWeight=size>=18?FontWeights.SemiBold:FontWeights.Normal,VerticalAlignment=VerticalAlignment.Center});
    Button Btn(Panel p,string title,Func<Task> click,bool main=false){
        var b=Add(p,new Button{Content=title});
        if(main){b.Background=new SolidColorBrush(Color.FromRgb(32,81,66));b.Foreground=Brushes.White;}
        b.Click+=async (_,_)=>await Safe(click);return b;
    }
    static TextBox Field(Panel p,string caption,string value="",int width=320){
        var group=Add(p,new StackPanel{Width=width,HorizontalAlignment=HorizontalAlignment.Left});
        Text(group,caption,13);return Add(group,new TextBox{Text=value});
    }
    static ComboBox Select(Panel p,string[] names,int index=0,int width=240)=>
        Add(p,new ComboBox{ItemsSource=names,SelectedIndex=names.Length==0?-1:Math.Max(index,0),Width=width,
            HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Bottom});
    static StackPanel Card(Panel p,int width=0){
        var box=new Border{Background=Brushes.White,Padding=new Thickness(14),Margin=new Thickness(0,4,14,10),CornerRadius=new CornerRadius(10)};
        if(width>0)box.Width=width;
        var panel=new StackPanel();box.Child=panel;Add(p,box);return panel;
    }
    static WrapPanel Row(Panel p)=>Add(p,new WrapPanel());
    void Page(string title){
        Nav.Children.Clear();Body.Children.Clear();Scroll.ScrollToTop();
        Text(Nav,"ЛИСТ   ",22);Btn(Nav,"Каталог",Catalog);
        if(user==null)Btn(Nav,"Войти / Регистрация",Login,true);
        else{
            Btn(Nav,"Избранное",Favorites);Btn(Nav,"Корзина",Cart);Btn(Nav,"Мои заказы",()=>Orders(false));
            if(admin)Btn(Nav,"Управление",Manage,true);
            Btn(Nav,"Выйти · "+user,async ()=>{
                try{await api.Send("logout",new{},"POST");}
                finally{api.Token(null);user=null;admin=false;Page("Вы вышли");}
                await Catalog();
            });
        }
        Text(Body,title,28);
    }
    Task Login(){
        Page("Вход и регистрация");
        var p=Card(Body);var name=Field(p,"Логин");
        PasswordBox Password(string label){
            Text(p,label,13);return Add(p,new PasswordBox{Width=314,Padding=new Thickness(7),Margin=new Thickness(3),HorizontalAlignment=HorizontalAlignment.Left});
        }
        var pass=Password("Пароль");var again=Password("Повтор пароля при регистрации");
        async Task Enter(bool register){
            var input=new{login=name.Text,password=pass.Password,repeat=again.Password};
            if(register)await api.Send("register",input,"POST");
            var r=await api.Send("login",input,"POST");
            user=S(r,"name");admin=r["admin"]!.GetValue<bool>();api.Token(S(r,"token"));await Catalog();
        }
        var row=Row(p);Btn(row,"Войти",()=>Enter(false),true);Btn(row,"Зарегистрироваться",()=>Enter(true));
        return Task.CompletedTask;
    }
    static void Photo(Panel p,J x,int height){
        string path=Path.Combine(AppContext.BaseDirectory,"Photos",Path.GetFileName(S(x,"photo")));
        if(File.Exists(path))Add(p,new Image{Source=new BitmapImage(new Uri(path)),Height=height,Stretch=Stretch.UniformToFill,ClipToBounds=true});
        else Text(p,"Нет фотографии");
    }
    static bool Available(J x)=>N(x,"active")==1 && N(x,"stock")>0;
    async Task Catalog(){
        Page("Каталог");
        var cats=await api.List("categories");
        var filters=Row(Body);
        var query=Field(filters,"Название",search,200);
        var choices=Select(filters,["Все категории",..cats.Select(c=>S(c,"name"))],category,185);
        var from=Field(filters,"От, ₽",low,105);var to=Field(filters,"До, ₽",high,105);
        Btn(filters,"Найти",async ()=>{
            if(from.Text!="")Price(from.Text);if(to.Text!="")Price(to.Text);
            search=query.Text;low=from.Text;high=to.Text;category=choices.SelectedIndex;await Catalog();
        },true).VerticalAlignment=VerticalAlignment.Bottom;
        Btn(filters,"Сбросить",async ()=>{search=high=low="";category=0;await Catalog();}).VerticalAlignment=VerticalAlignment.Bottom;
        string url="products?search="+Uri.EscapeDataString(search);
        if(category>0 && category<=cats.Length)url+="&category="+N(cats[category-1],"id");
        if(low!="")url+="&min="+Price(low);if(high!="")url+="&max="+Price(high);
        var goods=await api.List(url);var cards=Row(Body);
        if(goods.Length==0)Text(Body,"Ничего не найдено");
        foreach(var x in goods){
            var p=Card(cards,318);Photo(p,x,154);Text(p,S(x,"category")+"   ·   "+(x["rating"]==null?"Без оценок":"★ "+S(x,"rating")),13);
            Text(p,S(x,"title"),19);Text(p,Money(N(x,"price"))+"   ·   "+(Available(x)?"Остаток "+S(x,"stock"):"Недоступно"));
            var row=Row(p);Btn(row,"Подробнее",()=>Details(x),true);
            if(user!=null)Btn(row,"В корзину",()=>AddCart(x,false)).IsEnabled=Available(x);
        }
    }
    async Task AddCart(J x,bool move){
        await api.Send("cart/"+S(x,"id"),new{qty=1,add=true,move},"PUT");
        if(move)await Favorites();else MessageBox.Show("Товар добавлен в корзину");
    }
    async Task Details(J x){
        string id=S(x,"id");x=(await api.List("products")).First(a=>S(a,"id")==id);
        Page(S(x,"title"));var p=Card(Body);var r=Row(p);
        var left=Add(r,new StackPanel{Width=315});Photo(left,x,200);
        var info=Add(r,new StackPanel{Width=380});
        Text(info,Money(N(x,"price")),24);Text(info,S(x,"description"));
        Text(info,S(x,"category")+"  ·  В упаковке "+S(x,"pack")+" шт.  ·  Остаток "+S(x,"stock"));
        Text(info,x["rating"]==null?"Нет оценок":"Средняя оценка "+S(x,"rating"));
        if(!Available(x))Text(info,"Покупка недоступна");
        if(user!=null){
            var actions=Row(p);
            Btn(actions,"Купить сейчас",()=>Checkout(x),true).IsEnabled=Available(x);
            Btn(actions,"В корзину",()=>AddCart(x,false)).IsEnabled=Available(x);
            Btn(actions,"♡ В избранное",async ()=>{await api.Send("favorites/"+id,null,"PUT");MessageBox.Show("Сохранено в избранном");});
        }else Btn(Row(p),"Войти для покупки",Login);
        Text(Body,"Отзывы",21);
        if(user!=null){
            var form=Row(Body);var review=Field(form,"Ваш отзыв","",390);var stars=Select(form,["1","2","3","4","5"],4,75);
            Btn(form,"Отправить",async ()=>{await api.Send("reviews/"+id,new{rating=stars.SelectedIndex+1,body=review.Text},"POST");await Details(x);}).VerticalAlignment=VerticalAlignment.Bottom;
        }
        foreach(var v in await api.List("reviews/"+id)){
            var line=Card(Body);Text(line,S(v,"login")+"   ·   ★ "+S(v,"rating")+"   ·   "+S(v,"created")+" UTC");
            Text(line,S(v,"body"));
            if(admin)Btn(Row(line),"Удалить отзыв",async ()=>{await api.Send("admin/reviews/"+S(v,"id"),null,"DELETE");await Details(x);});
        }
    }
    async Task Favorites(){
        Page("Избранное");var data=await api.List("favorites");
        if(data.Length==0)Text(Body,"Здесь пока нет товаров");
        foreach(var x in data){
            var row=Row(Card(Body));Text(row,S(x,"title")+"  ·  "+Money(N(x,"price")),18);
            Btn(row,"Подробнее",()=>Details(x));Btn(row,"Перенести в корзину",()=>AddCart(x,true)).IsEnabled=Available(x);
            Btn(row,"Удалить",async ()=>{await api.Send("favorites/"+S(x,"id"),null,"DELETE");await Favorites();});
        }
    }
    async Task Cart(){
        Page("Корзина");var data=await api.List("cart");
        if(data.Length==0){Text(Body,"Корзина пуста");return;}
        foreach(var x in data){
            var row=Row(Card(Body));long qty=N(x,"qty");long price=N(x,"price");
            Text(row,S(x,"title")+"   "+Money(price)+" × "+qty+" = "+Money(price*qty),18);
            async Task Set(long n){await api.Send("cart/"+S(x,"id"),new{qty=n},"PUT");await Cart();}
            Btn(row,"−",()=>Set(qty-1));Btn(row,"+",()=>Set(qty+1));Btn(row,"Удалить",()=>Set(0));
            if(!Available(x)||qty>N(x,"stock"))Text(row,"Проверьте доступность и остаток");
        }
        Text(Body,"Итого "+Money(data.Sum(x=>N(x,"price")*N(x,"qty"))),22);
        Btn(Row(Body),"Оформить всю корзину",()=>Checkout(null),true);
    }
    async Task Checkout(J? product){
        Page("Оформление заказа");var p=Card(Body);
        var points=await api.List("points");
        var lines=product==null?await api.List("cart"):new J[]{product};
        if(lines.Length==0){Text(p,"Корзина пуста");return;}
        long total=0;
        foreach(var x in lines){
            long qty=product==null?N(x,"qty"):1;
            total+=N(x,"price")*qty;Text(p,S(x,"title")+"  × "+qty+"     "+Money(N(x,"price")*qty));
        }
        Text(p,"К оплате "+Money(total),22);
        var way=Select(p,total>=60000?new[]{"Самовывоз","Доставка"}:new[]{"Самовывоз"});
        if(total<60000)Text(p,"Доставка доступна от 600 ₽");
        var pickup=Select(p,points.Select(x=>S(x,"name")).ToArray(),0,430);
        var box=Add(p,new StackPanel{Visibility=Visibility.Collapsed});
        var address=Field(box,"Адрес доставки","",430);
        way.SelectionChanged+=(_,_)=>{
            pickup.Visibility=way.SelectedIndex==0?Visibility.Visible:Visibility.Collapsed;
            box.Visibility=way.SelectedIndex==1?Visibility.Visible:Visibility.Collapsed;
        };
        Btn(Row(p),"Подтвердить заказ",async ()=>{
            bool delivery=way.SelectedIndex==1;
            if(!delivery && pickup.SelectedIndex<0)throw new Exception("Нет доступных ПВЗ");
            var result=await api.Send("orders",new{productId=product==null?(long?)null:N(product,"id"),qty=1,
                address=delivery?address.Text:null,pointId=delivery?(long?)null:N(points[pickup.SelectedIndex],"id"),expectedTotal=total},"POST");
            MessageBox.Show("Оформлен заказ № "+S(result,"id"));await Orders(false);
        },true);
    }
    async Task Orders(bool all){
        Page(all?"Все заказы":"Мои заказы");
        Btn(Row(Body),oldest?"Показать сначала новые":"Показать сначала старые",async ()=>{oldest=!oldest;await Orders(all);});
        var data=await api.List($"orders?oldest={oldest}&all={all}");
        if(data.Length==0)Text(Body,"Заказов пока нет");
        foreach(var o in data){
            var line=Row(Card(Body));Text(line,"№ "+S(o,"id")+"   "+S(o,"created")+" UTC   "+S(o,"status")+"   "+Money(N(o,"total")),17);
            if(all)Text(line,S(o,"login"));Btn(line,"Состав заказа",()=>Order(o,all));
        }
    }
    async Task Order(J o,bool all){
        string id=S(o,"id");Page("Заказ № "+id);var p=Card(Body);
        Text(p,S(o,"created")+" UTC   ·   "+S(o,"login")+"   ·   "+S(o,"status"));
        Text(p,S(o,"method")+"   "+S(o,"point")+S(o,"address"));
        foreach(var x in await api.List("orders/"+id))
            Text(p,S(x,"title")+"   "+Money(N(x,"unitPrice"))+" × "+S(x,"qty")+" = "+Money(N(x,"unitPrice")*N(x,"qty")));
        Text(p,"Итого "+Money(N(o,"total")),21);
        if(all){
            string[] names=["Оформлен","В обработке","Передан в доставку","Готов к выдаче","Получен","Отменён"];
            var row=Row(p);var choice=Select(row,names,Array.IndexOf(names,S(o,"status")));
            Btn(row,"Изменить статус",async ()=>{await api.Send("admin/orders/"+id,new{name=choice.SelectedItem},"PUT");await Orders(true);});
        }
        Btn(Row(p),"Назад к заказам",()=>Orders(all));
    }
}
