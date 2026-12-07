using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.IO;

namespace Kii.Core;

// SQLite is supplied by Windows 10/11. No service, browser or NuGet dependency.
internal sealed class Sqlite : IDisposable
{
    private IntPtr db;
    public Sqlite(string path)
    {
        Check(Native.sqlite3_open_v2(Utf8(path), out db, 0x00000002 | 0x00000004 | 0x00010000, IntPtr.Zero));
        Native.sqlite3_busy_timeout(db, 5000);
    }
    internal static byte[] Utf8(string v) => Encoding.UTF8.GetBytes(v + "\0");
    void Check(int rc) { if (rc != 0 && rc != 100 && rc != 101) throw new IOException("Ошибка базы SQLite: " + Marshal.PtrToStringUTF8(Native.sqlite3_errmsg(db))); }
    public List<string[]> Query(string sql, params string[] args)
    {
        Check(Native.sqlite3_prepare_v2(db, Utf8(sql), -1, out var stmt, IntPtr.Zero));
        try {
            for (var i = 0; i < args.Length; i++) { var b = Encoding.UTF8.GetBytes(args[i]); Check(Native.sqlite3_bind_text(stmt, i + 1, b, b.Length, new IntPtr(-1))); }
            var rows = new List<string[]>();
            int rc;
            while ((rc = Native.sqlite3_step(stmt)) == 100) {
                var row = new string[Native.sqlite3_column_count(stmt)];
                for (int i = 0; i < row.Length; i++) row[i] = Marshal.PtrToStringUTF8(Native.sqlite3_column_text(stmt, i)) ?? "";
                rows.Add(row);
            }
            Check(rc);
            return rows;
        } finally { Native.sqlite3_finalize(stmt); }
    }
    public void Dispose() { if (db != IntPtr.Zero) { Native.sqlite3_close_v2(db); db = IntPtr.Zero; } }
    private static class Native
    {
        const string Dll = "winsqlite3.dll";
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] internal static extern int sqlite3_open_v2(byte[] path, out IntPtr db, int flags, IntPtr vfs);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] internal static extern int sqlite3_close_v2(IntPtr db);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] internal static extern IntPtr sqlite3_errmsg(IntPtr db);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] internal static extern int sqlite3_busy_timeout(IntPtr db, int ms);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] internal static extern int sqlite3_prepare_v2(IntPtr db, byte[] sql, int n, out IntPtr stmt, IntPtr tail);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] internal static extern int sqlite3_bind_text(IntPtr stmt, int index, byte[] data, int length, IntPtr free);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] internal static extern int sqlite3_step(IntPtr stmt);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] internal static extern int sqlite3_column_count(IntPtr stmt);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] internal static extern IntPtr sqlite3_column_text(IntPtr stmt, int index);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] internal static extern int sqlite3_finalize(IntPtr stmt);
    }
}

public sealed partial class Store
{
    public string Root { get; }
    public string DatabasePath => Path.Combine(Root, "workspace.db");
    public string Author { get => Session?.Name??Setting("author", Environment.UserName); set {if(AccountsEnabled)throw new InvalidOperationException("Имя журнала определяется учётной записью");SetSetting("author", value);} }
    public Store(string root)
    {
        Root = Path.GetFullPath(root);
        Directory.CreateDirectory(Root);
        Directory.CreateDirectory(Path.Combine(Root, "files"));
        using var db = Open();
        db.Query("PRAGMA journal_mode=DELETE");
        db.Query("CREATE TABLE IF NOT EXISTS records(id TEXT PRIMARY KEY, module TEXT NOT NULL, payload TEXT NOT NULL)");
        db.Query("CREATE INDEX IF NOT EXISTS ix_module ON records(module)");
        db.Query("CREATE TABLE IF NOT EXISTS audit(id INTEGER PRIMARY KEY AUTOINCREMENT, record_id TEXT, module TEXT, name TEXT, action TEXT, author TEXT, date TEXT, details TEXT)");
        db.Query("CREATE TABLE IF NOT EXISTS settings(key TEXT PRIMARY KEY, value TEXT NOT NULL)");
        InitializeAccounts();
        if (db.Query("PRAGMA quick_check").First()[0] != "ok") throw new IOException("Нарушена целостность базы. Восстановите резервную копию.");
    }
    private Sqlite Open() => new(DatabasePath);
    public List<Record> All(string? module = null)
    {
        if(module=="systems")module="objects";
        using var db = Open();
        var records = (module == null ? db.Query("SELECT payload FROM records") : db.Query("SELECT payload FROM records WHERE module=?", module))
            .Select(r => JsonSerializer.Deserialize<Record>(r[0]) ?? throw new IOException("Некорректная запись базы")).Where(CanSee).OrderByDescending(r => r.Updated).ToList();
        if(records.Any(r=>r.Module=="objects")){var processes=module==null?records.Where(r=>r.Module=="processes").ToList():All("processes");foreach(var o in records.Where(r=>r.Module=="objects"))InformationSystems.Refresh(o,processes);}return records;
    }
    public Record? Find(string id) { using var db = Open();var record=db.Query("SELECT payload FROM records WHERE id=?", id).Select(r => JsonSerializer.Deserialize<Record>(r[0])).FirstOrDefault();if(record?.Module=="objects")InformationSystems.Refresh(record,All("processes"));return record!=null&&CanSee(record)?record:null; }
    public string NameOf(string id) => Find(id)?.Name ?? "—";
    public List<Record> Visible(string? module=null) { var active=Organizations.ActiveId(this);var result=All(module).Where(r=>Modules.Available(r.Module)&&(active.Length==0||!Organizations.IsBusiness(r)||r.OrganizationId==active));if(module=="objects"){var processes=All("processes");result=result.Where(o=>InformationSystems.Reasons(o,processes).Count>0);}return result.ToList(); }
    public string Setting(string key, string fallback = "") { if(PersonalPreference(key))key=PreferenceKey(key);using var db = Open(); return db.Query("SELECT value FROM settings WHERE key=?", key).FirstOrDefault()?[0] ?? fallback; }
    public void SetSetting(string key, string value) { if(AccountsEnabled&&systemWork==0){RequireSession();if(!PersonalPreference(key))RequireAdministrator();}if(PersonalPreference(key))key=PreferenceKey(key);using var db = Open(); db.Query("INSERT INTO settings(key,value) VALUES(?,?) ON CONFLICT(key) DO UPDATE SET value=excluded.value", key, value); }
    public void Save(Record record, string action = "Изменено") => SaveMany([record], action);
    public void SaveMany(IEnumerable<Record> records, string action) => SaveManyAndSettings(records,action,new());
    public void SaveManyAndSettings(IEnumerable<Record> records, string action, Dictionary<string,string> settings, bool preserveUpdated=false)
    {
        var items = records.ToList();foreach(var r in items){RequireWrite(r);if(systemWork==0&&(AccountsEnabled||r.Module=="documents"))Organizations.Validate(r,this);}if(settings.Count>0&&AccountsEnabled&&systemWork==0)RequireAdministrator();
        using var db = Open();
        db.Query("BEGIN IMMEDIATE");
        try {
            foreach (var r in items) {
                if(!preserveUpdated)r.Updated = DateTime.Now;
                var before = db.Query("SELECT payload FROM records WHERE id=?", r.Id).FirstOrDefault()?[0];
                if(AccountsEnabled&&systemWork==0&&before!=null){var prior=JsonSerializer.Deserialize<Record>(before)!;RequireWrite(prior);if(prior.Module!=r.Module||prior.OrganizationId!=r.OrganizationId)throw new InvalidOperationException("Перенос записи между организациями через сохранение запрещён");}
                if(r.Module=="documents"&&systemWork==0)DocumentFlow.ValidateSave(this,before==null?null:JsonSerializer.Deserialize<Record>(before),r,documentWork>0);
                var payload = JsonSerializer.Serialize(r);
                db.Query("INSERT INTO records(id,module,payload) VALUES(?,?,?) ON CONFLICT(id) DO UPDATE SET module=excluded.module,payload=excluded.payload", r.Id, r.Module, payload);
                AddAudit(db, r.Id, r.Module, r.Name, before == null ? "Создано" : action, JsonSerializer.Serialize(new { Before = before == null ? null : JsonSerializer.Deserialize<Record>(before), After = r }));
            }
            foreach(var setting in settings)db.Query("INSERT INTO settings(key,value) VALUES(?,?) ON CONFLICT(key) DO UPDATE SET value=excluded.value",setting.Key,setting.Value);
            db.Query("COMMIT");
        } catch { db.Query("ROLLBACK"); throw; }
    }
    public void Delete(Record r)
    {
        RequireWrite(r);
        if(r.Module=="documents")throw new InvalidOperationException("Сформированные документы сохраняются в истории. Для исправления подготовьте новую версию");
        var dependents = All().Where(x => x.Id != r.Id && (x.ObjectId == r.Id || x.OrganizationId == r.Id || x.Get("processIds").Split(',').Contains(r.Id) || x.Get("sourceId") == r.Id || x.Get("categoryProcessId") == r.Id || x.Scenarios.Any(s => s.AssetId == r.Id) || x.Links.Any(l=>l.TargetId==r.Id)
            || x.Controls.Concat(x.ComplianceArchive.Select(h => h.Control)).Any(c => c.EvidenceFiles.Any(e => e.EvidenceId == r.Id))
            || x.Get("systemIds").Split(',').Contains(r.Id))).ToList();
        if (dependents.Count > 0) throw new InvalidOperationException("Запись используется: " + string.Join(", ", dependents.Take(4).Select(x => x.Name)) + ". Сначала измените связи либо переведите запись в архив.");
        using var db = Open(); db.Query("BEGIN IMMEDIATE");
        try {
            db.Query("DELETE FROM records WHERE id=?", r.Id);
            AddAudit(db, r.Id, r.Module, r.Name, "Удалено", JsonSerializer.Serialize(r));
            db.Query("COMMIT");
        } catch { db.Query("ROLLBACK"); throw; }
        // Files remain available in the audit/backup, even after a record is deleted.
    }
    void AddAudit(Sqlite db, string id, string module, string name, string action, string details)
    {
        // Read settings on the current transaction: a second connection can be blocked
        // once a large catalogue transaction spills the SQLite page cache.
        var author=Session?.Name??db.Query("SELECT value FROM settings WHERE key='author'").FirstOrDefault()?[0]??Environment.UserName;
        if(Session!=null){JsonElement change;try{using var parsed=JsonDocument.Parse(details);change=parsed.RootElement.ValueKind==JsonValueKind.Object?parsed.RootElement.Clone():JsonSerializer.SerializeToElement(new{Text=details});}catch(JsonException){change=JsonSerializer.SerializeToElement(new{Text=details});}details=JsonSerializer.Serialize(new{Actor=new{Session.Id,Session.Login,Session.Name,Session.Role},Change=change});}
        db.Query("INSERT INTO audit(record_id,module,name,action,author,date,details) VALUES(?,?,?,?,?,?,?)",id,module,name,action,author,DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),details);
    }
    public void Log(string action, string details) { using var db = Open(); AddAudit(db, "", "system", "Рабочее пространство", action, details); }
    public List<Audit> History(string? id = null)
    {
        RequireSession();if(id!=null&&Find(id)==null&&!IsAdministrator)return [];
        using var db = Open();
        return (id == null ? db.Query("SELECT * FROM audit ORDER BY id DESC LIMIT 2000") : db.Query("SELECT * FROM audit WHERE record_id=? ORDER BY id DESC", id))
            .Select(r => new Audit(long.Parse(r[0]), r[1], r[2], r[3], r[4], r[5], r[6], r[7])).Where(a=>IsAdministrator||(a.RecordId.Length>0&&Find(a.RecordId)!=null)).ToList();
    }
    public Attachment AddFile(string path)
    {
        RequireSession();if(AccountsEnabled&&!CanEdit&&!CanReview)throw new InvalidOperationException("Загрузка файлов недоступна наблюдателю");
        var fi = new FileInfo(path);
        if (fi.Length > 100 * 1024 * 1024) throw new IOException("Размер одного вложения ограничен 100 МБ.");
        var a = new Attachment { Name = fi.Name, Size = fi.Length };
        a.RelativePath = "files/" + a.Id + ".bin";
        File.Copy(path, ResolveFile(a), false);
        using var stream = File.OpenRead(ResolveFile(a));
        a.Hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(stream));
        return a;
    }
    public string ResolveFile(Attachment a)
    {
        var full = Path.GetFullPath(Path.Combine(Root, a.RelativePath));
        if (!full.StartsWith(Path.Combine(Root, "files") + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) throw new IOException("Недопустимый путь вложения.");
        return full;
    }
    public void VerifyFile(Attachment a)
    {
        using var stream = File.OpenRead(ResolveFile(a));
        if (Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(stream)) != a.Hash) throw new IOException("Контрольная сумма вложения не совпадает. Файл был изменён.");
    }
}
