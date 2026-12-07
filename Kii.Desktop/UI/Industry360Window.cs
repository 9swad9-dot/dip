using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Kii.Core;

namespace Kii.UI;

public sealed class Industry360Window:Window
{
    public Industry360Entry? SelectedEntry {get;private set;}
    public Industry360Window(bool select=false,int? selectedNumber=null)
    {
        Title=select?"Выбор типового объекта · №360-р":"Перечень типовых объектов · №360-р";
        MinWidth=980;MinHeight=640;Ui.Fit(this,1320,840);WindowStartupLocation=WindowStartupLocation.CenterOwner;
        var root=new DockPanel{Margin=new Thickness(22)};Content=root;
        var search=new TextBox{ToolTip="Номер пункта, название, функции, код или вид деятельности"};
        System.Windows.Automation.AutomationProperties.SetName(search,"Поиск по перечню №360-р");
        var sectors=new[]{"Все отрасли"}.Concat(Industry360Catalog.Entries.GroupBy(e=>e.SectorOrder).OrderBy(g=>g.Key).Select(g=>g.First().Sector)).ToList();
        var sector=new ComboBox{ItemsSource=sectors,SelectedIndex=0};System.Windows.Automation.AutomationProperties.SetName(sector,"Отрасль перечня №360-р");
        var excluded=new CheckBox{Content="Показать исключённые пункты",Margin=new Thickness(0,8,0,0)};
        var head=Ui.Stack(Ui.Text("Типовые отраслевые объекты КИИ",23,bold:true),Ui.Gap(6),Ui.Text("396 действующих позиций · 14 отраслей · редакция от "+Industry360Catalog.Pack.Edition,12,"#748E95"),Ui.Gap(14),Ui.Columns(Ui.Field("Поиск по пункту, названию, функциям и видам деятельности",search),Ui.Field("Отрасль",sector),1.6,1),excluded,Ui.Gap(14));DockPanel.SetDock(head,Dock.Top);root.Children.Add(head);
        var grid=Ui.GridView();grid.SelectionMode=DataGridSelectionMode.Single;grid.RowHeight=56;
        grid.Columns.Add(Ui.Column("ПУНКТ","Number",75));grid.Columns.Add(Ui.Column("ТИПОВОЙ ОБЪЕКТ","Name",-3));grid.Columns.Add(Ui.Column("ОТРАСЛЬ","Sector",175));
        var detail=new StackPanel();var detailScroll=Ui.Scroll(detail);
        var empty=Ui.Text("Выберите пункт, чтобы увидеть его полное наименование, типовые функции и виды деятельности.",13,"#748E95");detail.Children.Add(empty);
        var body=Ui.Columns(Ui.Card(grid,0),Ui.Card(detailScroll),1.35,1);root.Children.Add(body);
        var count=Ui.Text("",11,"#748E95");var accept=Ui.Button("Выбрать типовой объект",()=>{if(grid.SelectedItem is Industry360Entry {IsActive:true} entry){SelectedEntry=entry;DialogResult=true;}},true);accept.IsEnabled=false;
        var close=Ui.Button(select?"Отмена":"Закрыть",()=>DialogResult=false);var buttons=select?Ui.Row(accept,Ui.Gap(),close):Ui.Row(close);accept.Margin=new Thickness(0,0,10,0);buttons.HorizontalAlignment=HorizontalAlignment.Right;
        var bottom=Ui.Columns(count,buttons,1,1);bottom.Margin=new Thickness(0,14,0,0);DockPanel.SetDock(bottom,Dock.Bottom);root.Children.Remove(body);root.Children.Add(bottom);root.Children.Add(body);
        TextBox Read(string value)=>new(){Text=value,IsReadOnly=true,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,BorderThickness=new Thickness(0),Background=System.Windows.Media.Brushes.Transparent,Padding=new Thickness(0),MinHeight=30};
        void Show(){
            detail.Children.Clear();if(grid.SelectedItem is not Industry360Entry entry){detail.Children.Add(empty);accept.IsEnabled=false;return;}
            accept.IsEnabled=entry.IsActive;detail.Children.Add(Ui.Text("Пункт "+entry.Number+(entry.IsActive?"":" · исключён"),16,"#24796A",true));detail.Children.Add(Ui.Gap(10));detail.Children.Add(Read(entry.Name));detail.Children.Add(Ui.Gap(10));detail.Children.Add(Ui.Text(entry.Sector+(entry.Subsector.Length>0?" · "+entry.Subsector:""),12,"#748E95"));
            if(entry.IsActive){detail.Children.Add(Ui.Gap(18));detail.Children.Add(Ui.Text("Типовые процессы и функции",15,bold:true));detail.Children.Add(Ui.Gap(9));detail.Children.Add(Read(entry.Functions));detail.Children.Add(Ui.Gap(18));detail.Children.Add(Ui.Text("Виды деятельности",15,bold:true));detail.Children.Add(Ui.Gap(9));detail.Children.Add(Read(entry.Activities));}
            if(entry.Number is 98 or 99){detail.Children.Add(Ui.Gap(16));detail.Children.Add(Ui.Text(entry.Number==98?"Пункт приведён в редакции распоряжения №1237-р от 27.05.2026.":"Пункт исключён распоряжением №1237-р от 27.05.2026 и недоступен для выбора.",12,"#98723D"));}
            detail.Children.Add(Ui.Gap(20));detail.Children.Add(new Expander{Header="Примечание к видам деятельности и источник",Content=Ui.Stack(Ui.Gap(8),Ui.Text(Industry360Catalog.Pack.Footnote,11,"#748E95"),Ui.Gap(10),Ui.Text("Официальный портал правовой информации · редакция "+Industry360Catalog.Pack.Edition+" · сверено "+Industry360Catalog.Pack.CheckedOn,11,"#748E95"))});detailScroll.ScrollToTop();
        }
        void Refresh(){var previous=(grid.SelectedItem as Industry360Entry)?.Number??selectedNumber;var list=Industry360Catalog.Search(search.Text,sector.SelectedIndex<=0?"":sector.SelectedItem?.ToString()??"",excluded.IsChecked==true);grid.ItemsSource=list;grid.SelectedItem=list.FirstOrDefault(e=>e.Number==previous);count.Text="Найдено: "+list.Count+" · Исключённые пункты не применяются к объектам";Show();}
        grid.Loaded+=(_,_)=>{if(grid.SelectedItem!=null)grid.ScrollIntoView(grid.SelectedItem);};
        grid.SelectionChanged+=(_,_)=>Show();grid.MouseDoubleClick+=(_,e)=>{if(select&&grid.SelectedItem is Industry360Entry {IsActive:true}&&e.OriginalSource is DependencyObject source&&ParentRow(source)!=null){SelectedEntry=(Industry360Entry)grid.SelectedItem;DialogResult=true;}};
        grid.KeyDown+=(_,e)=>{if(select&&e.Key==Key.Enter&&grid.SelectedItem is Industry360Entry {IsActive:true} entry){SelectedEntry=entry;DialogResult=true;e.Handled=true;}};
        search.TextChanged+=(_,_)=>Refresh();sector.SelectionChanged+=(_,_)=>Refresh();excluded.Checked+=(_,_)=>Refresh();excluded.Unchecked+=(_,_)=>Refresh();Refresh();
    }
    static DataGridRow? ParentRow(DependencyObject child){while(child!=null){if(child is DataGridRow row)return row;child=System.Windows.Media.VisualTreeHelper.GetParent(child);}return null;}
}

public sealed partial class EditorWindow
{
    UIElement Industry360Fields()
    {
        var match=new ComboBox{ItemsSource=new[]{"Требует определения","Да","Нет"},SelectedItem=record.Get("industry360Match","Требует определения")};
        TextBox Box(string text,double height=0,bool readOnly=false)=>new(){Text=text,IsReadOnly=readOnly,AcceptsReturn=height>0,TextWrapping=TextWrapping.Wrap,Height=height>0?height:double.NaN,VerticalScrollBarVisibility=height>0?ScrollBarVisibility.Auto:ScrollBarVisibility.Disabled};
        var number=Box(record.Get("industry360Item"),readOnly:true);var name=Box(record.Get("industryObjectType"),76,true);var basis=Box(record.Get("industry360Basis"),110);
        var functions=Box("",150,true);var activities=Box("",150,true);var current=Ui.Text("",12,"#748E95");
        readers.Add(()=>{record.Fields["industry360Match"]=match.SelectedItem?.ToString()??"Требует определения";record.Fields["industry360Item"]=number.Text;record.Fields["industryObjectType"]=name.Text;record.Fields["industry360Basis"]=basis.Text.Trim();});
        void Refresh(){number.Text=record.Get("industry360Item");name.Text=record.Get("industryObjectType");match.SelectedItem=record.Get("industry360Match","Требует определения");var entry=int.TryParse(number.Text,out var n)?Industry360Catalog.Find(n):null;functions.Text=entry?.Functions??"Выберите действующий типовой объект из перечня.";activities.Text=entry?.Activities??"";current.Text=entry==null?"Выберите пункт встроенного перечня. Его номер и наименование заполнятся автоматически.":record.Get("industry360SelectionNumber").Length>0?entry.Sector+(entry.Subsector.Length>0?" · "+entry.Subsector:"")+" · ред. "+entry.Edition:"Ранее введённые сведения сохранены. Выберите пункт из перечня, чтобы связать карточку с нормативной записью.";}
        var choose=Ui.Button("Выбрать из перечня №360-р",()=>Attempt(()=>{Pull();int? n=int.TryParse(number.Text,out var selected)?selected:null;var picker=new Industry360Window(true,n){Owner=this};if(picker.ShowDialog()!=true||picker.SelectedEntry==null)return;Industry360Catalog.Select(record,picker.SelectedEntry.Number);Refresh();}),true);
        var clear=Ui.Button("Очистить выбор",()=>Attempt(()=>{Pull();Industry360Catalog.Clear(record);Refresh();}));clear.Margin=new Thickness(10,0,0,0);
        var append=Ui.Button("Добавить признаки из перечня в основание",()=>Attempt(()=>{if(!int.TryParse(number.Text,out var n))throw new InvalidOperationException("Сначала выберите типовой объект.");basis.Text=Industry360Catalog.AddReference(basis.Text,n);}));
        var characteristics=new Expander{Header="Типовые функции и виды деятельности по выбранному пункту",Content=Ui.Stack(Ui.Gap(10),Ui.Columns(Ui.Field("Типовые процессы и функции",functions),Ui.Field("Виды деятельности",activities)))};
        var panel=Ui.Stack(Ui.Text("Соответствие типовому объекту по №360-р",17,bold:true),Ui.Gap(8),Ui.Text("Встроенный перечень · 396 действующих позиций · редакция "+Industry360Catalog.Pack.Edition,12,"#748E95"),Ui.Gap(14),Ui.Row(choose,clear),Ui.Gap(16),Ui.Columns(Ui.Field("Пункт перечня",number),Ui.Field("Соответствует перечню №360-р",match),1,3),Ui.Field("Наименование типового объекта",name),current,Ui.Gap(12),characteristics,Ui.Gap(16),Ui.Field("Основание соответствия: фактические функции системы, признаки и виды деятельности",basis),append,Ui.Gap(12),Ui.Text("Выбор пункта заполняет нормативные сведения. Укажите фактическое основание и подтвердите соответствие значением «Да». При смене типового объекта подтверждение снимается; введённое основание сохраняется для уточнения.",12,"#748E95"));Refresh();return Ui.Card(panel);
    }
}
