using System.Windows;
using System.Windows.Controls;
using Kii.Core;

namespace Kii.UI;

public sealed partial class EditorWindow
{
    Action<Kii.Core.Control>? selectComplianceControl;
    sealed class ChangeRow(ComplianceRequirementChange entry,Record assessment)
    {
        public ComplianceRequirementChange Entry=>entry;
        public string Kind=>entry.Kind;
        public string Source=>entry.SourceTitle;
        public string Code=>entry.Code;
        public string Check=>entry.CheckCode;
        public string Evidence=>entry.EvidenceText;
        public string Reason=>entry.Reason;
        public Kii.Core.Control? Current=>assessment.Controls.FirstOrDefault(c=>c.Requirements.Any(r=>r.Id==entry.RequirementId));
        public string CurrentState=>Current?.State??"Вне текущего набора";
        public override string ToString()=>Kind+" · "+Source+" · "+Code;
    }
    UIElement ComplianceChangesTab()
    {
        var history=ComplianceChanges.History(record).OrderByDescending(h=>h.Date).ToList();
        if(history.Count==0)return Ui.Scroll(Ui.Card(Ui.Stack(Ui.Text("Изменения требований",20,bold:true),Ui.Gap(14),Ui.Text("История появится после изменения карточки объекта или состава нормативного набора. Здесь сохраняются добавленные и исключённые требования, причины повторной проверки и ранее заполненные подтверждения.",13),Ui.Gap(10),Ui.Text("Первоначальный подбор — исходная точка сравнения. Завершённые оценки автоматически не изменяются.",12,"#748E95"))));
        var panel=new DockPanel{LastChildFill=true};
        var top=Ui.Stack(Ui.Text("Изменения набора и сохранённые подтверждения",18,bold:true),Ui.Gap(6),Ui.Text("Выберите обновление. История сохраняет прежний результат; колонка «Сейчас» показывает состояние требования в текущем наборе.",12,"#748E95"),Ui.Gap(10));
        var revision=new ComboBox{ItemsSource=history,DisplayMemberPath="Label",SelectedIndex=0};top.Children.Add(Ui.Field("Обновление набора",revision));
        var context=Ui.Text("",12);var contextScroll=Ui.Scroll(context);contextScroll.MaxHeight=160;
        var changes=new Expander{Header="Изменения карточки и применимых документов",Content=contextScroll,Margin=new Thickness(0,0,0,12)};top.Children.Add(changes);
        var kind=new ComboBox{ItemsSource=new[]{"Все изменения","Добавлено","Исключено","Повторная проверка","Нужны сведения"},SelectedIndex=0,Width=210};
        var source=new ComboBox{Width=390,Margin=new Thickness(10,0,0,0)};var filters=Ui.Row(kind,source);filters.Margin=new Thickness(0,0,0,12);top.Children.Add(filters);DockPanel.SetDock(top,Dock.Top);panel.Children.Add(top);
        var grid=Ui.GridView();grid.SelectionMode=DataGridSelectionMode.Single;grid.RowHeight=34;grid.ColumnHeaderHeight=36;
        grid.Columns.Add(Ui.Column("ИЗМЕНЕНИЕ","Kind",165));grid.Columns.Add(Ui.Column("ДОКУМЕНТ","Source",220));grid.Columns.Add(Ui.Column("ПУНКТ / МЕРА","Code",110));grid.Columns.Add(Ui.Column("ОБЩАЯ ПРОВЕРКА","Check",145));grid.Columns.Add(Ui.Column("ПОДТВЕРЖДЕНИЕ","Evidence",130));grid.Columns.Add(Ui.Column("СЕЙЧАС","CurrentState",160));grid.Columns.Add(Ui.Column("ПРИЧИНА","Reason",-1));
        var count=Ui.Text("",11,"#748E95");
        void Detail(){if(grid.SelectedItem is ChangeRow selected)ShowComplianceChange(selected);else throw new InvalidOperationException("Выберите строку изменения.");}
        var detail=Ui.Button("Подробно и подтверждения…",()=>Attempt(Detail));
        var current=Ui.Button("Перейти к текущей проверке",()=>Attempt(()=>{if(grid.SelectedItem is not ChangeRow {Current:{} c})throw new InvalidOperationException("Требование не входит в текущий набор. Его прежнее подтверждение доступно через «Подробно».");selectComplianceControl?.Invoke(c);}));current.Margin=new Thickness(10,0,0,0);
        var bottom=Ui.Stack(Ui.Gap(10),count,Ui.Gap(8),Ui.Row(detail,current));DockPanel.SetDock(bottom,Dock.Bottom);panel.Children.Add(bottom);panel.Children.Add(grid);
        void Filter(){if(revision.SelectedItem is not ComplianceRevision h)return;var rows=h.Requirements.Where(r=>(kind.SelectedIndex==0||r.Kind==kind.SelectedItem?.ToString())&&(source.SelectedIndex<=0||r.SourceTitle==source.SelectedItem?.ToString())).Select(r=>new ChangeRow(r,record)).ToList();grid.ItemsSource=rows;count.Text=$"Показано: {rows.Count} из {h.Requirements.Count} нормативных требований. "+(h.Requirements.Count==0?"Состав набора не изменился; подтверждения сохранены.":"");}
        void Select(){if(revision.SelectedItem is not ComplianceRevision h)return;source.ItemsSource=new[]{"Все нормативные документы"}.Concat(h.Requirements.Select(r=>r.SourceTitle).Distinct().Order()).ToList();source.SelectedIndex=0;
            changes.Header=$"Документы: добавлено {h.Sources.Count(s=>s.Kind=="Добавлен")} · исключено {h.Sources.Count(s=>s.Kind=="Исключён")} · повторная проверка {h.Sources.Count(s=>s.Kind=="Повторная проверка")} · нужны сведения {h.Sources.Count(s=>s.Kind=="Нужны сведения")}. Подробности и изменения карточки"+(h.Sources.Any(s=>s.Kind=="Изменена применимость")?$" · уточнено решений: {h.Sources.Count(s=>s.Kind=="Изменена применимость")}":"");
            context.Text=string.Join("\n",h.Inputs.Select(i=>i.Name+": "+i.Before+" → "+i.After))+"\n\n"+string.Join("\n\n",h.Sources.Select(s=>s.Title+" · "+s.Kind+"\n"+s.Before+" → "+s.After+"\nБыло: "+s.BeforeFacts+"\nСтало: "+s.AfterFacts+"\n"+s.Reason));Filter();}
        revision.SelectionChanged+=(_,_)=>Select();kind.SelectionChanged+=(_,_)=>Filter();source.SelectionChanged+=(_,_)=>Filter();grid.MouseDoubleClick+=(_,_)=>Attempt(Detail);grid.IsVisibleChanged+=(_,_)=>grid.Items.Refresh();Select();return panel;
    }
    void ShowComplianceChange(ChangeRow row)
    {
        var change=row.Entry;var window=new Window{Title=change.Kind+" · "+change.SourceTitle+" · "+change.Code,Owner=this,MinWidth=720,MinHeight=560,WindowStartupLocation=WindowStartupLocation.CenterOwner};Ui.Fit(window,960,810);
        var panel=new DockPanel{Margin=new Thickness(24)};var close=Ui.Button("Закрыть",()=>window.Close());close.HorizontalAlignment=HorizontalAlignment.Right;close.Margin=new Thickness(0,12,0,0);DockPanel.SetDock(close,Dock.Bottom);panel.Children.Add(close);
        var body=Ui.Stack(Ui.Text(change.SourceTitle+" · "+change.Code,19,bold:true),Ui.Gap(10),Ui.Text(change.Kind+". "+change.Reason,13),Ui.Gap(12),Ui.Text("Общая проверка: "+change.CheckCode+" · "+change.CheckName,13,bold:true),Ui.Gap(12));
        void Field(string title,string text){var box=new TextBox{Text=text.Length>0?text:"Не заполнено",IsReadOnly=true,TextWrapping=TextWrapping.Wrap,AcceptsReturn=true,MinHeight=65,MaxHeight=160,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};body.Children.Add(Ui.Field(title,box));}
        Field("Прежний результат / результат сразу после обновления",(change.PreviousState.Length>0?change.PreviousState:"Не оценивалось")+" → "+change.StateAfterRefresh);
        Field("Подтверждение, сохранённое до изменения",change.PreviousEvidence);Field("Ранее запланированные мероприятия",change.PreviousRecommendation);
        Field("Текущее подтверждение · "+row.CurrentState,row.Current?.Evidence??change.RetainedEvidence);
        Field("Требование до изменения",change.Before==null?"В предыдущем наборе отсутствовало":change.Before.Text+"\n"+change.Before.Edition+"\n"+change.Before.Url);
        Field("Требование после изменения",change.After==null?"В этом обновлении не включено в набор":change.After.Text+"\n"+change.After.Edition+"\n"+change.After.Url);
        panel.Children.Add(Ui.Scroll(body));window.Content=panel;window.ShowDialog();
    }
}
