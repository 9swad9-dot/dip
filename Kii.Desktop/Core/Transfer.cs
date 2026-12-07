using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Kii.Core;

public static class Transfer
{
    public static string CsvCell(string? value)
    {
        value ??= "";
        // Spreadsheet formula injection is neutralized on export, including leading whitespace.
        if (value.TrimStart().StartsWith('=') || value.TrimStart().StartsWith('+') || value.TrimStart().StartsWith('-') || value.TrimStart().StartsWith('@')) value = "'" + value;
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }
    public static void WriteCsv(string path, IEnumerable<IEnumerable<string>> rows)
    {
        var content = string.Join("\r\n", rows.Select(r => string.Join(";", r.Select(CsvCell))));
        AtomicWrite(path, new UTF8Encoding(true).GetPreamble().Concat(Encoding.UTF8.GetBytes(content)).ToArray());
    }
    public static void Export(string path, IEnumerable<Record> records, Store store)
    {
        var list=records.ToList();var assets=list.Any(r=>r.Module=="assets");var systems=list.Any(r=>r.Module=="objects");
        var headers=new[]{"Наименование","Статус","Организация","Ответственный","Тип","Категория","Срок","Описание","Объект КИИ","Код","Группа","Способ реализации","Меры защиты","Организация ID"};
        WriteCsv(path,new[]{assets?headers.Concat(new[]{"Свойства актива"}):systems?headers.Concat(new[]{"Свойства системы"}):headers.AsEnumerable()}.Concat(list.Select(r=>{
            var row=new[]{r.Name,r.Status,r.Organization,r.Owner,r.Type,r.Category,r.Due?.ToString("yyyy-MM-dd")??"",r.Description,store.NameOf(r.ObjectId),r.Get("code"),r.Category,r.Get("method"),r.Get("measure"),r.OrganizationId};
            return assets?row.Concat(new[]{r.Module=="assets"?JsonSerializer.Serialize(r.Fields):""}):systems?row.Concat(new[]{r.Module=="objects"?JsonSerializer.Serialize(r.Fields):""}):row.AsEnumerable();
        })));
    }
    public static List<List<string>> ParseCsv(string text)
    {
        text = text.TrimStart('\uFEFF');
        var firstLine = text.Split('\n')[0];
        char delimiter = firstLine.Count(c => c == ';') >= firstLine.Count(c => c == ',') ? ';' : ',';
        var rows = new List<List<string>>(); var row = new List<string>(); var cell = new StringBuilder(); bool quoted = false;
        for (int i = 0; i < text.Length; i++) {
            char c = text[i];
            if (c == '"') { if (quoted && i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; } else if (quoted || cell.Length == 0) quoted = !quoted; else cell.Append(c); }
            else if (!quoted && c == delimiter) { row.Add(cell.ToString()); cell.Clear(); }
            else if (!quoted && (c == '\r' || c == '\n')) { if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++; row.Add(cell.ToString()); cell.Clear(); if (row.Any(x => x.Length > 0)) rows.Add(row); row = new(); }
            else cell.Append(c);
        }
        if (quoted) throw new InvalidDataException("CSV содержит незакрытую кавычку.");
        row.Add(cell.ToString()); if (row.Any(x => x.Length > 0)) rows.Add(row);
        return rows;
    }
    public static List<Record> ReadCsv(string path, string module, Store store)
    {
        if (new FileInfo(path).Length > 20 * 1024 * 1024) throw new IOException("CSV превышает 20 МБ.");
        var rows = ParseCsv(File.ReadAllText(path, Encoding.UTF8));
        if (rows.Count < 2) throw new InvalidDataException("CSV не содержит строк данных.");
        var headers = rows[0].Select(s => s.Trim()).ToList();
        if (!headers.Contains("Наименование")) throw new InvalidDataException("В CSV нужна колонка «Наименование». Экспортируйте реестр для получения шаблона.");
        if (rows.Count > 10001) throw new InvalidDataException("За один раз можно импортировать не более 10 000 строк.");
        string Cell(List<string> row, string header) { int i = headers.IndexOf(header); return i >= 0 && i < row.Count ? row[i].Trim() : ""; }
        var records = new List<Record>();
        for (int i = 1; i < rows.Count; i++) {
            var row = rows[i]; var r = Workflow.New(module, store);
            r.Name = Cell(row, "Наименование");
            if(Organizations.IsBusiness(r)) {
                var orgName=Cell(row,"Организация");var orgId=Cell(row,"Организация ID");var companies=Organizations.List(store);
                var company=companies.FirstOrDefault(c=>c.Id==orgId)??companies.FirstOrDefault(c=>Organizations.Key(c.Name)==Organizations.Key(orgName));
                if(company!=null)Organizations.Assign(store,r,company.Id);
                else if(orgName.Length>0||orgId.Length>0)throw new InvalidDataException($"Строка {i+1}: организация не найдена. Сначала добавьте её карточку.");
                if(Organizations.ActiveId(store).Length>0&&r.OrganizationId!=Organizations.ActiveId(store))throw new InvalidDataException($"Строка {i+1}: организация отличается от выбранной. Для общего импорта выберите «Все организации».");
            }
            if(headers.Contains("Ответственный"))r.Owner = Cell(row, "Ответственный");
            r.Type = Cell(row, "Тип"); r.Category = Cell(row, "Категория"); r.Description = Cell(row, "Описание");
            var status = Cell(row, "Статус");
            if (status.Length > 0 && !Modules.Statuses(module).Contains(status)) throw new InvalidDataException($"Строка {i + 1}: неизвестный статус «{status}».");
            if (status.Length > 0) r.Status = status;
            var due = Cell(row, "Срок"); if (due.Length > 0) { if (!DateTime.TryParse(due, out var date)) throw new InvalidDataException($"Строка {i + 1}: неверная дата."); r.Due = date; }
            var objName = Cell(row, "Объект КИИ");
            if (objName.Length > 0 && objName != "—") { var matches = store.All("objects").Where(o => o.Name == objName && o.OrganizationId==r.OrganizationId).ToList(); if (matches.Count != 1) throw new InvalidDataException($"Строка {i + 1}: объект «{objName}» не найден однозначно."); r.ObjectId = matches[0].Id; }
            if (module == "catalogs") { r.Fields["code"] = Cell(row, "Код"); r.Category = Cell(row, "Группа"); r.Fields["method"] = Cell(row, "Способ реализации"); r.Fields["measure"] = Cell(row, "Меры защиты"); }
            if(module=="assets"&&Cell(row,"Свойства актива").Length>0){try{r.Fields=JsonSerializer.Deserialize<Dictionary<string,string>>(Cell(row,"Свойства актива"))??throw new JsonException();if(r.Fields.Any(p=>p.Value==null))throw new JsonException();}catch(JsonException){throw new InvalidDataException($"Строка {i+1}: неверный формат свойств актива.");}}
            if(r.Module=="objects"&&Cell(row,"Свойства системы").Length>0){try{r.Fields=JsonSerializer.Deserialize<Dictionary<string,string>>(Cell(row,"Свойства системы"))??throw new JsonException();if(r.Fields.Any(p=>p.Value==null))throw new JsonException();}catch(JsonException){throw new InvalidDataException($"Строка {i+1}: неверный формат свойств системы.");}ObjectCategorization.Resolve(store,r);}
            try { Workflow.Validate(r, store); } catch (Exception ex) { throw new InvalidDataException($"Строка {i + 1}: {ex.Message}"); }
            records.Add(r);
        }
        return records;
    }
    public static void AtomicWrite(string path, byte[] bytes)
    {
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try { File.WriteAllBytes(temp, bytes); File.Move(temp, path, true); }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
    public static void Backup(Store store, string path)
    {
        store.RequireAdministrator();
        var full = Path.GetFullPath(path);
        if (full.StartsWith(Path.Combine(store.Root, "files") + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) || full == store.DatabasePath) throw new IOException("Выберите папку вне хранилища вложений.");
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try {
            using (var zip = ZipFile.Open(temp, ZipArchiveMode.Create)) {
                zip.CreateEntryFromFile(store.DatabasePath, "workspace.db");
                foreach (var file in Directory.EnumerateFiles(Path.Combine(store.Root, "files"))) zip.CreateEntryFromFile(file, "files/" + Path.GetFileName(file));
                using var writer = new StreamWriter(zip.CreateEntry("manifest.json").Open());
                writer.Write(JsonSerializer.Serialize(new { Application = "Kii.Desktop", Version = 1, Created = DateTime.Now, Records = store.All().Count }));
            }
            File.Move(temp, path, true);
        } finally { if (File.Exists(temp)) File.Delete(temp); }
        store.Log("Создана резервная копия", Path.GetFileName(path));
    }
    public static void Restore(Store store, string path)
    {
        store.RequireAdministrator();
        string staging = Path.Combine(store.Root, "restore-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(staging);
        try {
            using (var zip = ZipFile.OpenRead(path)) {
                var manifestEntry = zip.GetEntry("manifest.json") ?? throw new InvalidDataException("Архив не является резервной копией КИИ.");
                using var reader = new StreamReader(manifestEntry.Open());
                using var manifest = JsonDocument.Parse(reader.ReadToEnd());
                if (manifest.RootElement.GetProperty("Application").GetString() != "Kii.Desktop" || manifest.RootElement.GetProperty("Version").GetInt32() != 1) throw new InvalidDataException("Неподдерживаемый формат резервной копии.");
                if (zip.Entries.Count > 50000 || zip.Entries.Sum(e => e.Length) > 2L * 1024 * 1024 * 1024) throw new InvalidDataException("Слишком большой архив.");
                var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var entry in zip.Entries) {
                    var target = Path.GetFullPath(Path.Combine(staging, entry.FullName));
                    if (!target.StartsWith(staging + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) || !paths.Add(target)) throw new InvalidDataException("Недопустимый или повторяющийся путь в архиве.");
                    if (entry.FullName != "workspace.db" && entry.FullName != "manifest.json" && !System.Text.RegularExpressions.Regex.IsMatch(entry.FullName,"^files/[a-f0-9]{32}\\.bin$")) throw new InvalidDataException("Посторонний файл в архиве.");
                    Directory.CreateDirectory(Path.GetDirectoryName(target)!); entry.ExtractToFile(target, false);
                }
            }
            if (!File.Exists(Path.Combine(staging, "workspace.db"))) throw new InvalidDataException("В архиве отсутствует база данных.");
            using (var db = new Sqlite(Path.Combine(staging, "workspace.db"))) if (db.Query("PRAGMA integrity_check").First()[0] != "ok") throw new InvalidDataException("База данных в архиве повреждена.");
            var candidate = new Store(staging);
            List<Record> records;using(candidate.SystemWork())records=candidate.All();
            foreach (var attachment in records.SelectMany(r => r.Attachments)) candidate.VerifyFile(attachment);
            // Validate everything before touching the active workspace. Keep a recoverable pre-restore copy.
            var recovery = Path.Combine(store.Root, "before-restore-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N")[..6] + ".zip");
            Backup(store, recovery);
            var files = Path.Combine(store.Root, "files");
            var oldFiles = Path.Combine(store.Root, "previous-files-" + Guid.NewGuid().ToString("N"));
            var oldDb = File.ReadAllBytes(store.DatabasePath);
            Directory.Move(files, oldFiles);
            try {
                Directory.Move(Path.Combine(staging, "files"), files);
                AtomicWrite(store.DatabasePath, File.ReadAllBytes(candidate.DatabasePath));
            } catch {
                if (Directory.Exists(files)) Directory.Delete(files, true);
                Directory.Move(oldFiles, files); AtomicWrite(store.DatabasePath, oldDb); throw;
            }
            Directory.Delete(oldFiles, true);
            store.Log("Восстановлена резервная копия", Path.GetFileName(path));
            store.ReloadAccounts();
        } finally { if (Directory.Exists(staging)) Directory.Delete(staging, true); }
    }
}
