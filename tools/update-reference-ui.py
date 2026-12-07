from pathlib import Path
p=Path(__file__).resolve().parent.parent/'Kii.Desktop/UI/EditorWindow.cs'
s=p.read_text(encoding='utf-8-sig')
def change(a,b):
 global s
 if s.count(a)!=1:raise ValueError((a[:80],s.count(a)))
 s=s.replace(a,b)
change('right.Children.Add(F("Владелец / администратор","admin"));','right.Children.Add(F("Владелец / администратор","admin"));right.Children.Add(AssetBduFields());')
change('left.Children.Add(F("Негативные последствия *","consequences",true));','left.Children.Add(F("Негативные последствия *","consequences",true));left.Children.Add(ModelBduFields());')
change('right.Children.Add(Ui.Text("Проверка проводится по редактируемому рабочему набору мер. Укажите актуальное нормативное основание, подтвердите состав и применимость набора до использования результатов.",12,"#7B9298"));','right.Children.Add(Ui.Text("Базовый набор формируется по категории объекта и приложению к приказу №239. Адаптацию, дополнение и компенсирующие меры обосновывает эксперт.",12,"#7B9298"));right.Children.Add(BaselineActions());')
change('Рабочий шаблон редактируется в справочниках. Полноту показателей и действующие критерии проверяет комиссия.','ПП №127, редакция 07.11.2025: 30 строк показателей и подстрок. Точные значения III/II/I доступны в подробной форме. Учитывайте отраслевые особенности категорирования.')
change('["Мера защиты","Показатель","Угроза","Компонент","Нарушитель","Последствие","Способ реализации"],record.Type','ReferenceCatalogs.CatalogTypes,record.Type')
change('var grid=EditGrid();grid.Columns.Add(Ui.Column("ГРУППА","Group",180));','var grid=EditGrid();grid.Columns.Add(Ui.Column("КОД","Code",110));grid.Columns.Add(Ui.Column("ГРУППА","Group",180));')
change('grid.ItemsSource=record.Questions;','grid.ItemsSource=record.Questions;grid.Columns[0].IsReadOnly=true;grid.Columns[1].IsReadOnly=true;grid.Columns[2].IsReadOnly=true;')
change('var d=new DetailWindow("Показатель категорирования",','if(q.Code.Length>0){EditNormativeQuestion(q,grid);return;}var d=new DetailWindow("Показатель категорирования",')
change('Сформировать по активам','Сформировать по связям БДУ')
change('Генерация создаёт комбинации активов объекта и активных угроз справочника. Повторный запуск добавляет только отсутствующие комбинации.','Кандидаты строятся по связям объект → компонент → угроза → способ → уровень нарушителя → меры. БДУ2 получен из публичной копии и требует сверки. Актуальность определяет эксперт.')
change('grid.Columns.Add(Ui.Column("КОМПОНЕНТ","Component",130));','grid.Columns.Add(Ui.Column("КОД КОМП.","ComponentCode",110));grid.Columns.Add(Ui.Column("КОМПОНЕНТ","Component",150));grid.Columns.Add(Ui.Column("КОД УГРОЗЫ","ThreatCode",110));grid.Columns.Add(Ui.Column("КОД СПОСОБА","MethodCode",110));grid.Columns.Add(Ui.Column("НАРУШИТЕЛЬ","AdversaryCode",110));')
change('right.Children.Add(F("Взаимодействие с сетями связи","network",true));','right.Children.Add(F("Взаимодействие с сетями связи","network",true));right.Children.Add(F("Типовой отраслевой объект и основание включения","industryObjectType",true));right.Children.Add(F("Применимые отраслевые особенности категорирования","industryFeatures",true));')
p.write_text(s,encoding='utf-8')
