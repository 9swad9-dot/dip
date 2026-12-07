namespace Kii.Core;

public static class Demo
{
    public static void Initialize(Store store)
    {
        if (store.Setting("initialized") == "yes") return;
        store.SetSetting("author", "Богдан Колодезный");
        store.SetSetting("organization", "АО «Северная инфраструктура»");
        store.SaveMany(Templates.Catalogs(), "Загружен рабочий справочник");
        Seed(store);
        store.SetSetting("demo", "yes"); store.SetSetting("initialized", "yes");
    }
    public static void Seed(Store store)
    {
        string org = store.Setting("organization"), owner = store.Author;
        var processes = new[] { "Управление железнодорожными перевозками", "Передача и распределение электроэнергии", "Планирование поставок", "Обслуживание производственных систем" }.Select((name, i) => new Record { Module = "processes", Name = name, Organization = org, Owner = owner, Status = "Активен", Category = "Критический", Type = "Производственный", Description = "", Fields = new() { ["impact"] = "Простой основного производства", ["rto"] = "4 часа" } }).ToList();
        var names = new[] { "АСУ железнодорожного узла К5", "Система диспетчерского управления", "Корпоративная ERP-система", "Система мониторинга подстанций", "Платформа управления поставками", "Сеть технологической связи" };
        var objects = names.Select((name, i) => new Record { Module = "objects", Name = name, Organization = org, Owner = owner, Status = i == 4 ? "Планируется" : "Активен", Type = i is 0 or 1 or 3 ? "АСУ" : i == 5 ? "ИТКС" : "ИС", Category = i is 0 or 3 ? "III" : i == 1 ? "II" : "", Fields = new() { ["isKii"] = "Да", ["sector"] = i is 1 or 3 ? "Энергетика" : "Транспорт", ["address"] = i % 2 == 0 ? "г. Красноярск, промышленная площадка № 1" : "г. Новосибирск, диспетчерский центр", ["architecture"] = "Распределённая система управления", ["purpose"] = "Управление и контроль технологических процессов", ["admin"] = "Александр Губанов", ["department"] = "Служба информационных технологий", ["commissionDate"] = "2024-06-10", ["rto"] = "4 часа", ["rpo"] = "1 час", ["processIds"] = processes[i % processes.Count].Id, ["nextReview"] = DateTime.Today.AddYears(2).ToString("yyyy-MM-dd"), ["external"] = "Нет", ["network"] = "Выделенная технологическая сеть" } }).ToList();
        var assets = new List<Record>();
        for (int i = 0; i < 6; i++) foreach (var type in new[] { "Сервер", "Рабочая станция", "Сетевое устройство" }) assets.Add(new Record { Module = "assets", Name = (type == "Сервер" ? "SRV" : type == "Рабочая станция" ? "WS" : "NET") + $"-{i + 1:00} · {objects[i].Name}", ObjectId = objects[i].Id, Organization = org, Owner = "Александр Губанов", Type = type, Status = "Активен", Fields = new() { ["inventory"] = $"ИНВ-{assets.Count + 1:0000}", ["ip"] = $"10.20.{i + 1}.{(type == "Сервер" ? 10 : type == "Рабочая станция" ? 20 : 1)}", ["os"] = type == "Сервер" ? "Astra Linux" : type == "Рабочая станция" ? "Windows 11 Pro" : "Встроенная ОС", ["vendor"] = "", ["location"] = "Площадка № " + (i + 1) } });
        store.SaveMany(processes.Concat(objects).Concat(assets), "Созданы записи");
        for (int i = 0; i < 3; i++) {
            var c = Workflow.New("categories", store, objects[i].Id);
            c.Name = "Категорирование · " + objects[i].Name;
            c.Fields["chair"] = "Дмитрий Пучков · генеральный директор"; c.Fields["members"] = "Богдан Колодезный · руководитель ИБ\nАлександр Губанов · начальник ИТ";
            c.Fields["orderNumber"] = $"38/{DateTime.Today.Year}"; c.Fields["orderDate"] = DateTime.Today.AddDays(-20).ToString("yyyy-MM-dd");
            c.Fields["actNumber"] = $"КИИ-{i + 1:00}";
            c.Status = i == 2 ? "В работе" : "Завершено";
            c.Questions.ForEach(q => { q.Answer = "Не применимо"; q.Rationale = "Требуется обоснование по результатам обследования объекта."; });
            if (i < 2) { c.Questions[2].Answer = i == 0 ? "III" : "II"; c.Questions[2].Value = "По решению комиссии"; c.Category = Workflow.SuggestedCategory(c); }
            else { c.Questions.Skip(10).ToList().ForEach(q => { q.Answer = "Не оценено"; q.Rationale = ""; }); }
            store.Save(c);
        }
        var model = Workflow.New("threats", store, objects[0].Id);
        model.Fields["adversary"] = "Внешний нарушитель; внутренний пользователь"; model.Fields["consequences"] = "Нарушение выполнения перевозок; потеря доступности диспетчеризации";
        model.Status = "Моделирование"; Workflow.GenerateScenarios(store, model);
        model.Scenarios.ForEach(s => { s.Relevance = "Актуальна"; s.Rationale = "Требует подтверждения экспертом при обследовании."; });
        store.Save(model);
        var assessment = Workflow.New("compliance", store, objects[0].Id);
        assessment.Status = "Устранение несоответствий";
        for (int i = 0; i < assessment.Controls.Count; i++) { var c = assessment.Controls[i]; c.State = i % 9 == 0 ? "Частично" : i % 13 == 0 ? "Не реализовано" : "Реализовано"; c.Evidence = c.State == "Реализовано" ? "Требуется подтверждение документами." : "Необходимо актуализировать процедуру и представить подтверждение."; }
        store.Save(assessment);
        var second = Workflow.New("compliance", store, objects[1].Id); second.Status = "Оценка"; store.Save(second);
        var taskNames = new[] { "Актуализировать модель угроз АСУ К5", "Утвердить состав комиссии по категорированию", "Проверить восстановление резервных копий", "Завершить инвентаризацию ERP-системы", "Подготовить подтверждения по управлению доступом", "Обновить перечень объектов КИИ" };
        for (int i = 0; i < taskNames.Length; i++) {
            var task = Workflow.New("tasks", store, objects[i % 3].Id);
            task.Name = taskNames[i]; task.Owner = i % 2 == 0 ? owner : "Александр Губанов"; task.Due = DateTime.Today.AddDays(i == 0 ? -2 : i + 1);
            task.Category = i < 2 ? "Высокая" : "Средняя"; task.Status = i % 3 == 0 ? "В работе" : i == 4 ? "На проверке" : "Новая";
            task.Description = "Уточните мероприятия, срок и результат выполнения.";
            store.Save(task);
        }
    }
}
