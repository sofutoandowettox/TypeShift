using System.Runtime.InteropServices;
using System.Windows.Input;
using System.Windows.Interop;

sealed class Hotkeys : IDisposable
{
    [DllImport("user32.dll",SetLastError=true)] static extern bool RegisterHotKey(nint hwnd,int id,uint modifiers,uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(nint hwnd,int id);
    readonly HwndSource source=new(new HwndSourceParameters("TypeShift shortcuts") {ParentWindow=new IntPtr(-3),WindowStyle=0});
    readonly Dictionary<string,int> ids=new();
    readonly Action<ActionKey> execute;
    string[] bindings=["","",""];
    int nextId=10;

    internal static (uint mods,uint key) Parse(string chord)
    {
        var parts=chord.Split('+');
        uint mods=0;
        foreach(var part in parts[..^1])
            mods|=part switch { "Alt"=>1u,"Ctrl"=>2u,"Shift"=>4u,_=>throw new ArgumentException("Неизвестный модификатор.") };
        if(!Enum.TryParse<Key>(parts[^1],out var key) ||
            !(key is Key.Pause or >=Key.F1 and <=Key.F11 ||
              (mods&3)!=0 && (key is Key.Space or >=Key.A and <=Key.Z or >=Key.D0 and <=Key.D9)))
            throw new ArgumentException("Используйте Pause, F1–F11 или Ctrl/Alt вместе с буквой, цифрой либо пробелом.");
        return (mods,(uint)KeyInterop.VirtualKeyFromKey(key));
    }
    internal static void Validate(string[] keys)
    {
        if(keys.Length!=3 || keys.Any(k=>k==null)) throw new ArgumentException("Проверьте сочетания клавиш.");
        var used=keys.Where(k=>k.Length!=0).Select(Parse).ToArray();
        if(used.Distinct().Count()!=used.Length) throw new ArgumentException("Укажите разные сочетания для каждой команды.");
    }
    internal Hotkeys(Action<ActionKey> execute)
    {
        this.execute=execute;
        source.AddHook(Receive);
    }
    nint Receive(nint hwnd,int msg,nint id,nint value,ref bool handled)
    {
        if(msg==0x312)
            for(int i=0;i<bindings.Length;i++)
                if(ids.TryGetValue(bindings[i],out int active) && active==id)
                {
                    handled=true;
                    execute((ActionKey)i);
                    break;
                }
        return 0;
    }
    internal void Apply(string[] keys)
    {
        Validate(keys);
        var added=new List<string>();
        foreach(var chord in keys.Where(c=>c.Length>0 && !ids.ContainsKey(c)))
        {
            var (mods,key)=Parse(chord);
            if(!RegisterHotKey(source.Handle,++nextId,mods|0x4000,key))
            {
                foreach(var k in added) Remove(k);
                throw new ArgumentException($"Сочетание {chord} занято или недоступно. Выберите другое.");
            }
            added.Add(chord);
            ids[chord]=nextId;
        }
        foreach(var old in ids.Keys.Except(keys).ToArray()) Remove(old);
        bindings=(string[])keys.Clone();
    }
    void Remove(string key)
    {
        UnregisterHotKey(source.Handle,ids[key]);
        ids.Remove(key);
    }
    public void Dispose()
    {
        foreach(var key in ids.Keys.ToArray()) Remove(key);
        source.Dispose();
    }
}
