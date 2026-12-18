using System.IO;
using System.Windows.Controls;
using J=System.Text.Json.Nodes.JsonNode;
namespace Market;
public partial class MainWindow
{
    async Task Manage(){
        Page("Управление");
        var tools=Row(Body);
        Btn(tools,"Новый товар",()=>Edit(null),true);
        Btn(tools,"Категории",()=>DirectoryPage(false));
        Btn(tools,"Пункты выдачи",()=>DirectoryPage(true));
        Btn(tools,"Все заказы",()=>Orders(true));
        foreach(var x in await api.List("products")){
            var line=Row(Card(Body));
            Text(line,S(x,"title")+"   ·   "+Money(N(x,"price"))+"   ·   "+S(x,"stock")+" шт.  "+(N(x,"active")==0?"Снят с продажи":""));
            Btn(line,"Изменить",()=>Edit(x));Btn(line,"Отзывы",()=>Details(x));
        }
    }
    async Task DirectoryPage(bool points){
        Page(points?"Пункты выдачи":"Категории");
        string path=points?"points":"categories";
        void Form(J? x){
            var row=Row(Card(Body));var field=Field(row,x==null?"Новая запись":"Название",x==null?"":S(x,"name"),370);
            var active=new CheckBox{Content="Открыт",IsChecked=x==null||!points||N(x,"active")==1,VerticalAlignment=System.Windows.VerticalAlignment.Center};
            if(points)Add(row,active);
            Btn(row,x==null?"Добавить":"Сохранить",async ()=>{
                await api.Send("admin/"+path+"/"+(x==null?"0":S(x,"id")),new{name=field.Text.Trim(),active=active.IsChecked==true},"PUT");
                await DirectoryPage(points);
            }).VerticalAlignment=System.Windows.VerticalAlignment.Bottom;
        }
        Form(null);foreach(var x in await api.List(points?"admin/points":"categories"))Form(x);
    }
    async Task Edit(J? x){
        Page(x==null?"Новый товар":"Редактирование товара");
        string Value(string key,string def="")=>x==null?def:S(x,key);
        var cats=await api.List("categories");
        var p=Card(Body);
        var title=Field(p,"Название",Value("title"),460);
        var desc=Field(p,"Описание",Value("description"),460);
        desc.TextWrapping=System.Windows.TextWrapping.Wrap;desc.AcceptsReturn=true;desc.MinHeight=64;
        var row=Row(p);
        var price=Field(row,"Цена, ₽",x==null?"":(N(x,"price")/100m).ToString(),150);
        var stock=Field(row,"На складе",Value("stock","0"),150);
        var pack=Field(row,"В упаковке",Value("pack","1"),150);
        Text(p,"Категория");var cat=Select(p,cats.Select(t=>S(t,"name")).ToArray(),Array.FindIndex(cats,t=>S(t,"id")==Value("categoryId")));
        var files=Directory.GetFiles(Path.Combine(AppContext.BaseDirectory,"Photos"))
            .Where(f=>new[]{".jpg",".png",".jpeg"}.Contains(Path.GetExtension(f).ToLowerInvariant())).Select(f=>Path.GetFileName(f)!).ToArray();
        Text(p,"Фотография из папки Photos");var image=Select(p,files,Array.IndexOf(files,Value("photo")));
        var active=Add(p,new CheckBox{Content="Доступен для покупки",IsChecked=Value("active","1")=="1",Margin=new System.Windows.Thickness(5,12,5,12)});
        Btn(Row(p),"Сохранить",async ()=>{
            if(cat.SelectedIndex<0||image.SelectedIndex<0)throw new Exception("Выберите категорию и фото");
            await api.Send("admin/products/"+Value("id","0"),new{title=title.Text.Trim(),description=desc.Text.Trim(),
                price=Price(price.Text),stock=Int(stock.Text),pack=Int(pack.Text),active=active.IsChecked==true,
                photo=image.SelectedItem,categoryId=N(cats[cat.SelectedIndex],"id")},"PUT");
            await Manage();
        },true);
    }
}
