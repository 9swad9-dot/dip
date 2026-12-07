using System.Windows;
using System.Windows.Controls;
using Kii.Core;

namespace Kii.UI;

public sealed class QuestionWindow:Window
{
    public QuestionWindow(Question q,SectorIndicator? sector=null,IReadOnlyList<SectorAct>? acts=null,IReadOnlyList<SectorAct>? calculationActs=null)
    {
        Title=q.Code+" · Показатель ПП №127";MinWidth=860;MinHeight=600;Ui.Fit(this,1120,820);WindowStartupLocation=WindowStartupLocation.CenterOwner;
        var root=new DockPanel{Margin=new Thickness(22)};var title=Ui.Text(q.Code+" · "+q.Group,20,bold:true);title.Margin=new Thickness(0,0,0,15);DockPanel.SetDock(title,Dock.Top);root.Children.Add(title);
        var value=new TextBox{Text=q.Value};var answer=new ComboBox{ItemsSource=Modules.Answers,SelectedItem=q.Answer};var rationale=new TextBox{Text=q.Rationale,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,Height=120,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};var overridden=new TextBox{Text=q.OverrideRationale,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,Height=85,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        var suggestion=Ui.Text("",13,"#168B7D",true);
        void Calculate(){var sample=new Question{Value=value.Text,NumericIII=q.NumericIII,NumericII=q.NumericII,NumericI=q.NumericI};var result=CategoryCalculator.Suggest(sample);suggestion.Text=result==null?"Категория выбирается экспертом по критерию.":"По числовому критерию: "+result;}
        value.TextChanged+=(_,_)=>Calculate();Calculate();
        var left=Ui.Stack(Ui.Text(q.Indicator,14,bold:true),Ui.Gap(18),Ui.Text("III категория",13,bold:true),Ui.Gap(7),Ui.Text(q.CriterionIII,13),Ui.Gap(17),Ui.Text("II категория",13,bold:true),Ui.Gap(7),Ui.Text(q.CriterionII,13),Ui.Gap(17),Ui.Text("I категория",13,bold:true),Ui.Gap(7),Ui.Text(q.CriterionI,13),Ui.Gap(18),Ui.Text("Редакция: "+q.Edition,11,"#81979D"),Ui.Gap(12),Ui.Text(q.Notes,11,"#81979D"));
        var right=Ui.Stack(Ui.Field("Фактическое значение в единицах показателя",value),suggestion,Ui.Gap(12),Ui.Button("Применить числовой результат",()=>{var sample=new Question{Value=value.Text,NumericIII=q.NumericIII,NumericII=q.NumericII,NumericI=q.NumericI};answer.SelectedItem=CategoryCalculator.Suggest(sample)??throw new InvalidOperationException("Введите число для числового критерия; качественные критерии оцениваются экспертом.");}),Ui.Gap(18),Ui.Field("Категория по показателю",answer),Ui.Field("Обоснование решения / неприменимости",rationale),Ui.Field("Отраслевое основание отклонения от числового результата",overridden));
        foreach(var act in acts??[]){left.Children.Add(Ui.Gap(8));left.Children.Add(Ui.Button("Текст и формулы · №"+act.Id,()=>new SectorActWindow(act){Owner=this}.ShowDialog()));}
        var sectorData=new TextBox{Text=q.SectorData,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,Height=100,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        var sectorCalculation=new TextBox{Text=q.SectorCalculation,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,Height=130,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        var sectorExclusion=new TextBox{Text=q.SectorExclusionBasis,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,Height=85,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        var reviewed=new CheckBox{Content="Расчёт и подтверждения повторно проверены по текущему отраслевому профилю",IsChecked=!q.SectorNeedsReview,Margin=new Thickness(0,10,0,10)};
        if(sector!=null&&(sector.Basis.Length>0||q.SectorData.Length>0||q.SectorNeedsReview)){left.Children.Add(Ui.Gap(20));left.Children.Add(Ui.Text("Отраслевые особенности",16,bold:true));left.Children.Add(Ui.Gap(8));left.Children.Add(Ui.Text(sector.State+"\n"+sector.Basis,13));left.Children.Add(Ui.Gap(12));left.Children.Add(Ui.Text(sector.Method,12));right.Children.Add(Ui.Field("Отраслевые исходные данные: величины, единицы, периоды и документы",sectorData));right.Children.Add(Ui.Field("Расчёт по отраслевому пункту / экспертная оценка: метод, шаги, результат",sectorCalculation));right.Children.Add(Ui.Field("Неприменимость после отраслевого подбора: пункт акта и обоснование",sectorExclusion));right.Children.Add(reviewed);}
        UnsavedChanges? guard=null;void Apply(){q.Value=value.Text.Trim();q.Answer=answer.SelectedItem?.ToString()??"Не оценено";q.Rationale=rationale.Text.Trim();q.OverrideRationale=overridden.Text.Trim();q.SectorExclusionBasis=sectorExclusion.Text.Trim();q.SectorData=sectorData.Text.Trim();q.SectorCalculation=sectorCalculation.Text.Trim();q.SectorNeedsReview=reviewed.IsChecked!=true;if(q.Answer!="Не применимо")q.SectorAutoExcluded=false;guard?.Accept();DialogResult=true;}
        var formulas=IndicatorCalculations.For(q.Code,calculationActs??acts??[]);CalculationTrace? calculation=q.Calculation;
        if(formulas.Count>0){var calc=Ui.Button("Рассчитать по отраслевой формуле…",()=>{var d=new CalculationWindow(new Question{Code=q.Code,Calculation=calculation},formulas){Owner=this};if(d.ShowDialog()!=true)return;calculation=d.Result;value.Text=calculation!.Number;sectorCalculation.Text=calculation.Trace;sectorData.Text=string.Join("\n",calculation.Inputs.Select(i=>i.Key+" = "+i.Values+" "+i.Unit+" · период: "+i.Period+" · источник: "+i.Source));reviewed.IsChecked=false;});right.Children.Insert(0,calc);right.Children.Insert(1,Ui.Gap(12));}
        void ApplyWithCalculation(){if(q.Calculation!=null&&q.Calculation!=calculation)q.CalculationHistory.Add(q.Calculation);q.Calculation=calculation;if(calculation!=null&&value.Text.Trim().Replace(',','.')!=calculation.Number){q.CalculationHistory.Add(calculation);q.Calculation=null;sectorCalculation.Text="Ранее выполненный расчёт (фактическое значение изменено вручную):\n"+sectorCalculation.Text;reviewed.IsChecked=false;}Apply();}
        var save=Ui.Button("Применить к опросному листу",ApplyWithCalculation,true);
        var buttons=Ui.Row(save,Ui.Button("Отмена",()=>Close()));buttons.Margin=new Thickness(0,16,0,0);DockPanel.SetDock(buttons,Dock.Bottom);root.Children.Add(buttons);root.Children.Add(Ui.Scroll(Ui.Columns(Ui.Card(left),Ui.Card(right))));Content=root;guard=new UnsavedChanges(this,()=>UnsavedChanges.FormSnapshot(root),ApplyWithCalculation);
    }
}
