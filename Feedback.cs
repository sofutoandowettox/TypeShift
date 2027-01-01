using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

// Only explicit one-word feedback is eligible. No sentences, app names or input history.
sealed class Feedback
{
    internal static readonly Feedback Local=new(Path.Combine(Path.GetDirectoryName(Preferences.FileName)!,"learning.dat"));
    const int Capacity=512;
    readonly string file;
    readonly object gate=new();
    Dictionary<string,int> rules=new();
    volatile bool enabled;
    bool loaded;
    internal string? Error { get; private set; }
    internal Feedback(string fileName) => file=fileName;
    internal bool Enabled=>enabled;
    internal (int flips,int blocked,int pending) Counts
    {
        get { lock(gate) return (rules.Values.Count(v=>v==2),rules.Values.Count(v=>v<0),rules.Values.Count(v=>v==1)); }
    }

    internal void Enable(bool value)
    {
        lock(gate)
        {
            enabled=false;
            if(!value) return;
            if(!loaded)
            {
                try
                {
                    if(File.Exists(file))
                    {
                        var data=ProtectedData.Unprotect(File.ReadAllBytes(file),null,DataProtectionScope.CurrentUser);
                        var saved=JsonSerializer.Deserialize<Dictionary<string,int>>(data);
                        if(saved==null || saved.Count>Capacity || saved.Any(p=>p.Key.Length!=64 || p.Value is not (-1 or 1 or 2)))
                            throw new InvalidDataException();
                        rules=saved;
                    }
                    loaded=true;
                    Error=null;
                }
                catch(Exception e) when(e is IOException or UnauthorizedAccessException or CryptographicException or JsonException or InvalidDataException)
                {
                    Error="Не удалось прочитать правила. Обучение приостановлено.";
                    return;
                }
            }
            enabled=true;
        }
    }

    static string Id(string word)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(word.ToLowerInvariant())));
    internal string? Ticket(string source)
    {
        if(!enabled) return null;
        source=source.TrimEnd(' ');
        if(source.Length is <3 or >32 || !source.All(char.IsLetter) || !source.All(Layout.IsKey) ||
            source.Any(c=>(c>='Ё')!=(source[0]>='Ё'))) return null;
        return Id(source);
    }

    internal void Record(string? id,bool accept)
    {
        if(!enabled || id==null) return;
        lock(gate)
        {
            if(!enabled) return;
            int old=rules.GetValueOrDefault(id);
            if(!rules.ContainsKey(id) && rules.Count>=Capacity) rules.Remove(rules.Keys.First());
            rules[id]=accept ? Math.Clamp(old+1,1,2) : -1;
            Save();
        }
    }

    internal bool Forget(string word)
    {
        lock(gate)
        {
            if(Ticket(word) is not string id || !rules.Remove(id)) return false;
            Save();
            return true;
        }
    }

    void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            byte[] blob=ProtectedData.Protect(JsonSerializer.SerializeToUtf8Bytes(rules),null,DataProtectionScope.CurrentUser);
            File.WriteAllBytes(file+".tmp",blob);
            File.Move(file+".tmp",file,true);
            Error=null;
        }
        catch(Exception e) when(e is IOException or UnauthorizedAccessException or CryptographicException)
        { Error="Правила действуют в памяти. Записать файл не удалось."; }
    }

    internal int Decision(string word)
    {
        if(!enabled || word.Length is <3 or >32) return 0;
        lock(gate)
        {
            if(!enabled || rules.Count==0) return 0;
            int value=rules.GetValueOrDefault(Id(word));
            if(value!=0) return value;
            for(int i=3;i<word.Length;i++)
                if(rules.GetValueOrDefault(Id(word[..i]))<0) return -1;
            return 0;
        }
    }

    internal void Clear()
    {
        lock(gate)
        {
            File.Delete(file+".tmp");
            File.Delete(file);
            rules.Clear();
            Error=null;
            loaded=true;
        }
    }
}
