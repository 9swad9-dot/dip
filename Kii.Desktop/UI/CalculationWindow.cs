using System.Windows;
using System.Windows.Controls;
using Kii.Core;

namespace Kii.UI;
public sealed class CalculationWindow:Window
{
    public CalculationTrace? Result {get;private set;}
    public CalculationWindow(Question q,IReadOnlyList<FormulaDefinition> formulas)
    {
        Title="Расчёт показателя · "+q.Code;Width=990;Height=830;MinWidth=820;MinHeight=600;Ui.Fit(this,990,830);WindowStartupLocation=WindowStartupLocation.CenterOwner;
        var root=new DockPanel{Margin=new Thickness(22)};var selection=new ComboBox{ItemsSource=formulas,DisplayMemberPath="Title",SelectedItem=formulas.FirstOrDefault(f=>f.Id==q.Calculation?.FormulaId)??formulas.First()};var description=Ui.Text("",13);var fields=Ui.Stack();var output=new TextBox{IsReadOnly=true,TextWrapping=TextWrapping.Wrap,AcceptsReturn=true,MinHeight=100,MaxHeight=220,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        var readers=new List<Func<CalculationInput>>();var form=Ui.Stack(Ui.Field("Метод расчёта по применимому отраслевому акту",selection),description,Ui.Gap(16),fields,Ui.Gap(12),Ui.Field("Ход расчёта",output));var use=(Button?)null;UnsavedChanges? guard=null;
        void ClearResult(){Result=null;if(use!=null)use.IsEnabled=false;}
        void Inputs(){ClearResult();fields.Children.Clear();readers.Clear();var f=(FormulaDefinition)selection.SelectedItem;description.Text="ПП РФ №"+f.Act+" · "+f.Clause+"\n"+f.Expression+"\n"+f.Note;
            foreach(var spec in f.Inputs){var old=q.Calculation?.FormulaId==f.Id?q.Calculation.Inputs.FirstOrDefault(i=>i.Key==spec.Key):null;var value=new TextBox{Text=old?.Values??"",AcceptsReturn=spec.Count>1,Height=spec.Count>1?62:double.NaN,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};var period=new TextBox{Text=old?.Period??""};var source=new TextBox{Text=old?.Source??""};foreach(var b in new[]{value,period,source})b.TextChanged+=(_,_)=>ClearResult();
                fields.Children.Add(Ui.Card(Ui.Stack(Ui.Field(spec.Key+" · "+spec.Label+" · "+spec.Unit+(spec.Count>1?" · значения через ;":""),value),Ui.Columns(Ui.Field("Период / дата исходных данных *",period),Ui.Field("Документ, таблица, страница / источник *",source))),14));fields.Children.Add(Ui.Gap(10));readers.Add(()=>new(){Key=spec.Key,Values=value.Text,Unit=spec.Unit,Period=period.Text,Source=source.Text});}
        }
        var calculate=Ui.Button("Рассчитать",()=>{Result=IndicatorCalculations.Calculate(((FormulaDefinition)selection.SelectedItem).Id,readers.Select(r=>r()).ToList());output.Text=Result.Trace;use!.IsEnabled=true;},true);
        void Apply(){if(Result==null)throw new InvalidOperationException("Сначала выполните расчёт");guard?.Accept();DialogResult=true;}
        use=Ui.Button("Перенести результат в опросный лист",Apply);use.IsEnabled=false;var actions=Ui.Row(calculate,use,Ui.Button("Закрыть",()=>Close()));DockPanel.SetDock(actions,Dock.Bottom);root.Children.Add(actions);root.Children.Add(Ui.Scroll(form));Content=root;selection.SelectionChanged+=(_,_)=>Inputs();Inputs();guard=new UnsavedChanges(this,()=>UnsavedChanges.FormSnapshot(form),Apply);
    }
}
