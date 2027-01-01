using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;

public partial class PreferencesWindow : Window
{
    readonly Action<Preferences> apply;
    readonly ComboBox[] keys;
    Dictionary<string,Mode> draft=new();
    sealed record Row(string File,string ModeName,Mode Policy);
    readonly StartupShortcut startup;
    internal PreferencesWindow(Action<Preferences> apply,StartupShortcut? shortcut=null)
    {
        this.apply=apply;
        startup=shortcut??StartupShortcut.Current;
        InitializeComponent();
        RefreshLaunch();
        keys=[PauseKey,WordKey,SelectionKey];
        Policy.ItemsSource=Preferences.Names;
        Policy.SelectedIndex=0;
        var names=new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var p in Process.GetProcesses())
        {
            using(p) try
            {
                if(p.Id!=Environment.ProcessId && p.MainWindowHandle!=0) names.Add(p.ProcessName+".exe");
            }
            catch(InvalidOperationException) {}
            catch(System.ComponentModel.Win32Exception) {}
        }
        Exe.ItemsSource=names;
        foreach(var box in keys)
            box.ItemsSource=new[]{"","Pause","Shift+Pause","Ctrl+Alt+Space","Ctrl+Alt+W","Ctrl+Alt+S","Ctrl+Shift+F8","Ctrl+Shift+F9","Ctrl+Shift+F10"};
        Populate(Preferences.Current);
    }
    void RefreshLaunch()
    {
        try { LaunchToggle.Content=startup.Enabled?"✓ Автозапуск включён · Отключить":"Включить автозапуск с Windows"; }
        catch(Exception ex) { LaunchToggle.Content="Автозапуск недоступен"; LaunchToggle.ToolTip=ex.Message; }
    }
    void ToggleLaunch(object sender,RoutedEventArgs e)
    {
        try { startup.Set(!startup.Enabled); }
        catch(Exception ex) { MessageBox.Show(this,ex.Message,"Автозапуск TypeShift"); }
        RefreshLaunch();
    }
    void Populate(Preferences config)
    {
        draft=new(config.Rules,StringComparer.OrdinalIgnoreCase);
        Learn.IsChecked=config.Learning;
        Contextual.IsChecked=config.Contextual;
        Typos.IsChecked=config.Typos;
        Forget.IsChecked=false;
        RefreshLearning();
        Exe.Text="";
        Policy.SelectedIndex=0;
        for(int i=0;i<keys.Length;i++) keys[i].Text=config.Keys[i];
        RefreshList();
    }
    void ForgetOne(object sender,RoutedEventArgs e)
    {
        string word=Original.Text.Trim();
        if(word.Length==0) return;
        bool removed=Feedback.Local.Forget(word) | Personal.Forget(word);
        ForgetStatus.Text=removed?"Правило снято.":"Активного правила для этого слова нет.";
        Original.Clear();
        RefreshLearning();
    }
    void RefreshLearning()
    {
        var (flips,blocked,pending)=Feedback.Local.Counts;
        LearnedCount.Text=Feedback.Local.Error ?? (Feedback.Local.Enabled
            ? $"Замен — {flips}    Исключений — {blocked}    Ждут повтора — {pending}"
            : "Персональное обучение выключено");
    }
    void RefreshList() => Rules.ItemsSource=draft.OrderBy(p=>p.Key).Select(p=>new Row(p.Key+".exe",Preferences.Names[(int)p.Value],p.Value)).ToArray();
    void Choose(object sender,SelectionChangedEventArgs e)
    {
        if(Rules.SelectedItem is Row r) {Exe.Text=r.File;Policy.SelectedIndex=(int)r.Policy;}
    }
    void Add(object sender,RoutedEventArgs e)
    {
        try {
            string name=Preferences.Name(Exe.Text);
            if(name is "languagefix" or "typeshift") throw new ArgumentException("Встроенный редактор управляется флажком «Автозамена».");
            draft[name]=(Mode)Policy.SelectedIndex;
            RefreshList();
            var row=Rules.Items.Cast<Row>().First(r=>r.File==name+".exe");
            Rules.SelectedItem=row;
            Rules.ScrollIntoView(row);
        }
        catch(ArgumentException ex) {MessageBox.Show(this,ex.Message);}
    }
    void Remove(object sender,RoutedEventArgs e)
    {
        if(Rules.SelectedItem is Row r) { draft.Remove(Preferences.Name(r.File)); RefreshList(); Exe.Text=""; }
    }
    void Reset(object sender,RoutedEventArgs e) => Populate(Preferences.Defaults());
    void Save(object sender,RoutedEventArgs e)
    {
        try
        {
            apply(Draft());
            if(Forget.IsChecked==true) { Feedback.Local.Clear(); Personal.ClearSession(); }
            if(Feedback.Local.Error!=null) MessageBox.Show(this,Feedback.Local.Error,"TypeShift");
            DialogResult=true;
        }
        catch(Exception ex) when(ex is ArgumentException or IOException or UnauthorizedAccessException)
        { MessageBox.Show(this,ex.Message,"TypeShift"); }
    }
    internal Preferences Draft() => Preferences.Current with
    {
        Rules=new(draft,StringComparer.OrdinalIgnoreCase),
        Learning=Learn.IsChecked==true,
        Contextual=Contextual.IsChecked==true,
        Typos=Typos.IsChecked==true,
        Keys=keys.Select(k=>k.Text.Trim()).ToArray()
    };
}

