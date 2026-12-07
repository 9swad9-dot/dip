using System.Text.Json;
using Kii.Core;

internal static class PracticeDemo
{
    internal static void Run(string parent)
    {
        var root = Directory.CreateDirectory(Path.Combine(Path.GetFullPath(parent), "pp-demo-" + Guid.NewGuid().ToString("N"))).FullName;
        Console.WriteLine(root);
        var store = new Store(Path.Combine(root, "workspace"));
        store.Author = "Учебный специалист";
        ReferenceCatalogs.Ensure(store);
        var org = Workflow.New("organizations", store);
        org.Name = "Учебная организация ПП";
        Workflow.Save(store, org);
        Organizations.Select(store, org.Id);
        var profiles = new List<object>();
        Record? transition = null;
        Record? initial = null;
        foreach (var (name, category, pd, level, mark) in new[] {
            ("А — диспетчеризация", "III", "Нет", "", "Да"),
            ("Б — учёт ресурсов", "II", "Нет", "", "Да"),
            ("В — учебная ИСПДн", "Без категории", "Да", "3", "Нет"),
            ("Г — неполная карточка", "", "Да", "", "Требует определения"),
            ("Д — пересечение режимов", "III", "Да", "2", "Да"),
            ("Е — решение без категории", "Без категории", "Нет", "", "Да")
        })
        {
            var obj = Workflow.New("systems", store);
            obj.Name = name;
            obj.Owner = store.Author;
            obj.Category = category;
            obj.Fields["isKii"] = mark;
            obj.Fields["regGis"] = "Нет";
            obj.Fields["regPd"] = pd;
            obj.Fields["regPdLevel"] = level;
            foreach (var key in new[] { "regAsutp", "regCrypto", "regAttestation", "regSopkaTools" })
                obj.Fields[key] = "Нет";
            obj.Fields["regRationale"] = "Синтетические исходные данные испытания ПП";
            obj.Fields["regAdditionalScope"] = "В учебной задаче дополнительные основания отсутствуют";
            Workflow.Save(store, obj);
            var assessment = Workflow.New("compliance", store, obj.Id);
            Workflow.Save(store, assessment);
            var decisions = ComplianceSelection.Snapshot(obj, assessment);
            profiles.Add(new { name, category, pd, level, mark, Checks = assessment.Controls.Count,
                Clauses = assessment.Controls.Sum(c => c.Requirements.Count),
                Included = decisions.Where(d => d.Ready && d.Selected).Select(d => d.SourceId).ToArray(),
                Pending = decisions.Where(d => !d.Ready).Select(d => d.SourceId).ToArray() });
            if (name.StartsWith("Д")) { transition = obj; initial = assessment; }
        }

        var system = transition!;
        var before = initial!;
        foreach (var control in before.Controls)
        {
            control.State = "Реализовано";
            control.Evidence = "Синтетическая запись для проверки переноса результатов";
        }
        var gap = before.Controls.First(c => c.Requirements.Any(r => r.SourceId == "239" && r.Code == "ИАФ.1"));
        gap.State = "Частично";
        gap.Recommendation = "Дополнить учебный протокол проверки";
        var proof = Workflow.New("evidence", store);
        proof.Name = "Учебный протокол ПП";
        proof.Status = "Действует";
        proof.Fields["evidenceScope"] = "Выбранные системы";
        proof.Fields["systemIds"] = system.Id;
        var file = Path.Combine(root, "synthetic-proof.txt");
        File.WriteAllText(file, "Синтетическое подтверждение. Версия 1.");
        proof.Attachments.Add(store.AddFile(file));
        Workflow.Save(store, proof);
        EvidenceLibrary.Link(store, before, [gap], proof);
        Workflow.Save(store, before);
        var tasksFirst = Workflow.CreateRemediationTasks(store, before);
        var tasksRepeat = Workflow.CreateRemediationTasks(store, before);

        system.Category = "II";
        Workflow.Save(store, system);
        var after = store.Find(before.Id)!;
        var byId = before.Controls.ToDictionary(c => c.Id);
        var retained = after.Controls.Where(c => byId.ContainsKey(c.Id)).ToList();
        var linked = after.Controls.Single(c => c.Id == gap.Id);
        proof.Fields["version"] = "2";
        proof.Fields["validUntil"] = DateTime.Today.AddDays(-1).ToString("yyyy-MM-dd");
        Workflow.Save(store, proof);
        var versionIssues = EvidenceLibrary.Issues(store, after, linked);
        // Modify only the newly created synthetic file and restore it before opening the demo.
        var path = store.ResolveFile(proof.Attachments.Single());
        var bytes = File.ReadAllBytes(path);
        List<string> hashIssues;
        try { File.AppendAllText(path, "Учебное изменение"); hashIssues = EvidenceLibrary.Issues(store, after, linked); }
        finally { File.WriteAllBytes(path, bytes); }
        var reopened = new Store(store.Root).Find(after.Id)!;
        var rows = new List<object>();
        foreach (var (source, code) in new[] { ("239","ИАФ.0"), ("239","ИАФ.1"), ("239","УПД.3"), ("239","УПД.9"), ("239","ИАФ.6"), ("547","п.1") })
        {
            Control? Match(Record a) => a.Controls.SingleOrDefault(c => c.Requirements.Any(r => r.SourceId == source && r.Code == code));
            var old = Match(before);
            var now = Match(reopened);
            rows.Add(new { source, code, Before = old?.State, After = now?.State,
                PreservedText = old != null && now != null && old.Evidence == now.Evidence });
        }
        Reports.Docx(Path.Combine(root, "registry.docx"), Reports.Build(store, null, "Перечень объектов КИИ"));
        var result = new { profiles, tasksFirst, tasksRepeat, BeforeChecks = before.Controls.Count, AfterChecks = after.Controls.Count,
            RetainedIds = retained.Count, PreservedStates = retained.Count(c => c.State == byId[c.Id].State),
            Recheck = retained.Count(c => c.State == "Не оценено"), Added = after.Controls.Count - retained.Count,
            Removed = before.Controls.Count - retained.Count, SameAfterReopen = JsonSerializer.Serialize(after) == JsonSerializer.Serialize(reopened),
            versionIssues, hashIssues, rows };
        File.WriteAllText(Path.Combine(root, "observations.json"), JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.Create(System.Text.Unicode.UnicodeRanges.All) }));
    }
}
