using Forms=System.Windows.Forms;
using System.Windows;

static class Tray
{

    internal static bool Paused { get; private set; }
    public static int Run(bool background)
    {
        using var mutex=new Mutex(true,@"Local\LanguageFix.Desktop",out bool first);
        if (!first) { if(!background) MessageBox.Show("TypeShift уже работает в трее."); return 0; }
        var app=new Application { ShutdownMode=ShutdownMode.OnExplicitShutdown };
        Personal.Load();
        using var fix=new BackgroundFix();
        using var menu=new Forms.ContextMenuStrip();
        using var active=System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!) ?? (System.Drawing.Icon)System.Drawing.SystemIcons.Application.Clone();
        using var icon=new Forms.NotifyIcon {
            Icon=active,
            Text="TypeShift 3.0.0 · RU ⇄ EN", ContextMenuStrip=menu, Visible=true
        };
        Editor? editor=null;
        void Open()
        {
            if (editor==null) {
                editor=new Editor();
                editor.Closed+=(_,_)=>editor=null;
                editor.Show();
            }
            editor.WindowState=WindowState.Normal;
            editor.Activate();
        }
        Home? home=null;
        var startup=StartupShortcut.Current;
        void Refresh()=>home?.Refresh(Paused,startup);
        var pause=menu.Items.Add("Приостановить");
        var symbols=new Forms.ToolStripMenuItem("Исправлять знаки") {CheckOnClick=true};
        var shiftFive=new Forms.ToolStripMenuItem("Shift+5 → ? после русского слова") {CheckOnClick=true};
        void Toggle()
        {
            Paused=fix.Paused=!fix.Paused;
            Refresh();
            pause.Text=fix.Paused?"Возобновить":"Приостановить";
            icon.Text=fix.Paused?"TypeShift 3.0.0 · Пауза":"TypeShift 3.0.0 · RU ⇄ EN";
            icon.Icon=fix.Paused?System.Drawing.SystemIcons.Warning:active;
        }
        pause.Click+=(_,_)=>Toggle();
        using var hotkeys=new Hotkeys(action=>{
            if(action==ActionKey.Pause) Toggle();
            else if(editor is {IsActive:true} && !Paused) editor.Shortcut(action);
            else fix.Manual(action);
        });
        void Sync()
        {
            Refresh();
            symbols.Checked=Symbols.Enabled;
            shiftFive.Checked=Symbols.ShiftFive;
            shiftFive.Enabled=symbols.Checked;
        }
        void Apply(Preferences config)
        {
            hotkeys.Apply(config.Keys);
            try { config.Save(Preferences.FileName); }
            catch { hotkeys.Apply(Preferences.Current.Keys); throw; }
            fix.Paused=Paused;
            config.Activate();
            Sync();
        }
        var config=Preferences.Defaults();
        try { config=Preferences.Read(Preferences.FileName); }
        catch(Exception ex)
        {
            MessageBox.Show("Не удалось загрузить настройки. До сохранения действуют стандартные правила.\n"+ex.Message,"TypeShift");
        }
        var activeKeys=new[]{"","",""};
        var unavailable=new List<string>();
        for(int i=0;i<activeKeys.Length;i++)
        {
            activeKeys[i]=config.Keys[i];
            try { hotkeys.Apply(activeKeys); }
            catch(ArgumentException) { unavailable.Add(activeKeys[i]); activeKeys[i]=""; }
        }
        (config with {Keys=activeKeys}).Activate();
        Sync();
        void SaveSymbols()
        {
            try { Apply(Preferences.Current with {Punctuation=symbols.Checked,ShiftFive=shiftFive.Checked}); }
            catch(Exception ex) { Sync(); MessageBox.Show(ex.Message,"TypeShift"); }
        }
        symbols.Click+=(_,_)=>SaveSymbols();
        shiftFive.Click+=(_,_)=>SaveSymbols();
        void Settings()
        {
            new PreferencesWindow(Apply).ShowDialog();
            Refresh();
        }
        void ShowHome()
        {
            if(home==null)
            {
                var panel=home=new Home();
                panel.Closed+=(_,_)=>home=null;
                panel.PauseButton.Click+=(_,_)=>Toggle();
                panel.Settings.Click+=(_,_)=>Settings();
                panel.Edit.Click+=(_,_)=>Open();
                panel.Dictionary.Click+=(_,_)=>Personal.Edit();
                panel.Launch.Click+=(_,_)=>{
                    try { startup.Set(panel.Launch.IsChecked==true); }
                    catch(Exception ex) { MessageBox.Show(panel,ex.Message,"Автозапуск"); }
                    Refresh();
                };
                panel.Learn.Click+=(_,_)=>{
                    try {
                        Apply(Preferences.Current with { Learning=panel.Learn.IsChecked==true });
                        if(Feedback.Local.Error!=null) MessageBox.Show(panel,Feedback.Local.Error,"TypeShift");
                    }
                    catch(Exception ex) { MessageBox.Show(panel,ex.Message,"TypeShift"); }
                    Refresh();
                };
                Refresh();
                panel.Show();
            }
            home.WindowState=WindowState.Normal;
            home.Activate();
        }
        menu.Items.Insert(0,new Forms.ToolStripMenuItem("Открыть TypeShift",null,(_,_)=>ShowHome()));
        menu.Items.Add("Настройки…",null,(_,_)=>Settings());
        var launch=new Forms.ToolStripMenuItem("Запускать при входе в Windows");
        menu.Opening+=(_,_)=>{
            try { launch.Checked=startup.Enabled; }
            catch { launch.Checked=false; }
        };
        launch.Click+=(_,_)=>{
            try { startup.Set(!launch.Checked); launch.Checked=startup.Enabled; Refresh(); }
            catch(Exception ex) { MessageBox.Show("Не удалось изменить автозапуск. "+ex.Message,"TypeShift"); }
        };
        menu.Items.Add(launch);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(symbols);
        menu.Items.Add(shiftFive);
        menu.Items.Add("Личный словарь…",null,(_,_)=>Personal.Edit());
        menu.Items.Add("Открыть редактор",null,(_,_)=>Open());
        menu.Items.Add("Выход",null,(_,_)=>app.Shutdown());
        icon.DoubleClick+=(_,_)=>ShowHome();
        if(!background) ShowHome();
        if(unavailable.Count!=0) icon.ShowBalloonTip(4000,"TypeShift 3.0.0",
            "Не удалось назначить "+string.Join(", ",unavailable)+". Откройте настройки TypeShift.",
            Forms.ToolTipIcon.Warning);
        return app.Run();
    }
}

