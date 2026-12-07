using System.Windows;
using System.Windows.Controls;
using Kii.Core;

namespace Kii.UI;

public sealed class NormativeLibraryView : UserControl
{
    public NormativeLibraryView(Record? assessment=null,string initialArea="",string initialId="")
    {
        HorizontalContentAlignment=HorizontalAlignment.Stretch;VerticalContentAlignment=VerticalAlignment.Stretch;
        var root=new DockPanel();Content=root;
        var query=new TextBox{ToolTip="Номер, название, редакция или область применения",Tag="normative-search"};
        var area=new ComboBox{ItemsSource=new[]{"Все области применения"}.Concat(NormativeLibrary.Areas).ToList(),SelectedIndex=0,Tag="normative-area"};
        if(initialArea.Length>0&&area.Items.Contains(initialArea))area.SelectedItem=initialArea;
        var fullText=new CheckBox{Content="Искать также в текстах документов",Margin=new Thickness(0,0,0,12),Tag="normative-full-text"};
        var heading=Ui.Stack(Ui.Text("Нормативные документы",26,bold:true),Ui.Gap(7),
            Ui.Text($"{NormativeLibrary.Documents.Count} документа · Все нормативные источники, используемые приложением",12,"#748E95"),Ui.Gap(18),
            Ui.Columns(Ui.Field("Поиск документа",query),Ui.Field("Область применения",area),1.6,1),fullText);
        DockPanel.SetDock(heading,Dock.Top);root.Children.Add(heading);
        var body=new Grid();body.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(0.9,GridUnitType.Star),MinWidth=280});
        body.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(14)});body.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1.3,GridUnitType.Star),MinWidth=360});root.Children.Add(body);
        var grid=Ui.GridView();grid.FontWeight=FontWeights.Normal;grid.RowHeight=double.NaN;grid.MinRowHeight=72;grid.Tag="normative-documents";
        grid.Columns.Add(Ui.WrappedColumn("ДОКУМЕНТ / РЕДАКЦИЯ","ListLabel",-1));
        var count=Ui.Text("",12,"#748E95");count.Margin=new Thickness(12);var list=new DockPanel();DockPanel.SetDock(count,Dock.Bottom);list.Children.Add(count);list.Children.Add(grid);body.Children.Add(Ui.Card(list,0));
        var splitter=new GridSplitter{Width=6,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Stretch,ResizeBehavior=GridResizeBehavior.PreviousAndNext,ResizeDirection=GridResizeDirection.Columns};Grid.SetColumn(splitter,1);body.Children.Add(splitter);
        var detail=new ContentControl{HorizontalContentAlignment=HorizontalAlignment.Stretch,VerticalContentAlignment=VerticalAlignment.Stretch,Tag="normative-detail"};Grid.SetColumn(detail,2);body.Children.Add(detail);
        bool reading=false;
        void ReadingMode(){
            reading=!reading;heading.Visibility=reading?Visibility.Collapsed:Visibility.Visible;
            list.Visibility=splitter.Visibility=reading?Visibility.Collapsed:Visibility.Visible;
            body.ColumnDefinitions[0].MinWidth=reading?0:280;body.ColumnDefinitions[0].Width=reading?new GridLength(0):new GridLength(0.9,GridUnitType.Star);
            body.ColumnDefinitions[1].Width=new GridLength(reading?0:14);
        }
        void Filter(){
            var id=(grid.SelectedItem as NormativeDocument)?.Id??initialId;
            var found=NormativeLibrary.Documents.Where(d=>NormativeLibrary.Matches(d,query.Text,area.SelectedIndex>0?area.SelectedItem?.ToString()??"":"",fullText.IsChecked==true)).ToList();
            grid.ItemsSource=found;count.Text=$"Найдено: {found.Count} из {NormativeLibrary.Documents.Count}";
            grid.SelectedItem=found.FirstOrDefault(d=>d.Id==id)??found.FirstOrDefault();
            if(found.Count==0)detail.Content=Ui.Card(Ui.Text("Документы не найдены. Измените поиск или область применения.",14,"#748E95"));
        }
        grid.SelectionChanged+=(_,_)=>{if(grid.SelectedItem is NormativeDocument document){
            detail.Content=DocumentView(document,assessment,ReadingMode);
            grid.Dispatcher.BeginInvoke(new Action(()=>{if(grid.SelectedItem==document)grid.ScrollIntoView(document);}),System.Windows.Threading.DispatcherPriority.Loaded);
        }};
        query.TextChanged+=(_,_)=>Filter();area.SelectionChanged+=(_,_)=>Filter();fullText.Checked+=(_,_)=>Filter();fullText.Unchecked+=(_,_)=>Filter();Filter();
    }

    static UIElement DocumentView(NormativeDocument document,Record? assessment,Action readingMode)
    {
        var root=new DockPanel();
        var head=Ui.Stack(Ui.Text(document.Title,19,bold:true),Ui.Gap(8),Ui.Text("Редакция / основание: "+document.Edition,12,"#748E95"),Ui.Gap(10));
        if(assessment!=null)head.Children.Add(Ui.Text("Нормативных оснований в текущей оценке: "+NormativeLibrary.AssessmentReferences(document,assessment),12,bold:true));
        var reading=Ui.Button("Развернуть для чтения",()=>{});bool expanded=false;
        reading.Click+=(_,_)=>{expanded=!expanded;readingMode();reading.Content=expanded?"Вернуться к списку документов":"Развернуть для чтения";};
        head.Children.Add(reading);head.Children.Add(new Expander{Header="Применение документа",Margin=new Thickness(0,8,0,10),Content=Ui.Text(document.Usage+"\n\n"+string.Join(" · ",document.Areas),12,"#748E95")});
        DockPanel.SetDock(head,Dock.Top);root.Children.Add(head);
        root.Children.Add(new NormativeDocumentReader(document));return Ui.Card(root,16);
    }
}
