using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

enum Mode { Auto, Careful, Manual, Off }
enum ActionKey { Pause, Word, Selection }

sealed record Preferences
{
    internal static readonly string FileName=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"LanguageFix","settings.json");
    static readonly JsonSerializerOptions Json=new() {WriteIndented=true, Converters={new JsonStringEnumConverter()}};
    public Dictionary<string,Mode> Rules {get;init;}=new(StringComparer.OrdinalIgnoreCase);
    public string[] Keys {get;init;}=["Ctrl+Alt+Space","Pause","Shift+Pause"];
    public bool Learning {get;init;}
    public bool Contextual {get;init;}=true;
    public bool Typos {get;init;}=true;
    public bool Punctuation {get;init;}=true;
    public bool ShiftFive {get;init;}=true;
    internal static volatile Preferences Current=new();
    internal static readonly string[] Names=["Обычный","Осторожный","Только вручную","Выключено"];
    internal static string Name(string input)
    {
        string name=Path.GetFileName(input.Trim().Trim('"'));
        if(name.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)) name=name[..^4];
        if(string.IsNullOrWhiteSpace(name) || name.IndexOfAny(Path.GetInvalidFileNameChars())>=0)
            throw new ArgumentException("Укажите имя приложения, например firefox.exe.");
        return name.ToLowerInvariant();
    }
    internal static Preferences Defaults()
    {
        var config=new Preferences();
        foreach(var name in "cmd powershell pwsh windowsterminal windowsterminalpreview conhost openconsole mintty wezterm-gui alacritty keepass keepassxc bitwarden 1password".Split())
            config.Rules[name]=Mode.Off;
        foreach(var name in "code code-insiders devenv rider64 idea64 pycharm64 webstorm64 clion64 goland64 cursor vim nvim".Split())
            config.Rules[name]=Mode.Manual;
        return config;
    }
    internal Mode For(string name)=>Rules.GetValueOrDefault(Name(name),Mode.Auto);
    internal Mode ForProcess(uint pid)
    {
        using var process=Process.GetProcessById((int)pid);
        return For(process.ProcessName);
    }
    internal static Preferences Read(string path)
    {
        if(!File.Exists(path)) return Defaults();
        var config=JsonSerializer.Deserialize<Preferences>(File.ReadAllText(path),Json);
        if(config?.Keys?.Length!=3 || config.Rules==null || config.Rules.Values.Any(v=>!Enum.IsDefined(v)))
            throw new InvalidDataException("Проверьте правила и клавиши в settings.json.");
        Hotkeys.Validate(config.Keys);
        return config with {Rules=config.Rules.ToDictionary(p=>Name(p.Key),p=>p.Value,StringComparer.OrdinalIgnoreCase)};
    }
    internal void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path+".tmp",JsonSerializer.Serialize(this,Json));
        File.Move(path+".tmp",path,true);
    }
    internal void Activate()
    {
        Feedback.Local.Enable(Learning);
        Current=this;
        Symbols.Enabled=Punctuation;
        Symbols.ShiftFive=ShiftFive;
    }
}
