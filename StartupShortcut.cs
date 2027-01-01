using System.IO;

// This shortcut is the source of truth. No registration on normal launches.
sealed class StartupShortcut(string folder,string executable)
{
    internal static StartupShortcut Current=>new(Environment.GetFolderPath(Environment.SpecialFolder.Startup),Environment.ProcessPath!);
    const string Marker="TypeShift • RU / EN";
    readonly string file=Path.Combine(folder,"TypeShift.lnk");
    static dynamic Open(string path)
    {
        var type=Type.GetTypeFromProgID("WScript.Shell",true)!;
        dynamic shell=Activator.CreateInstance(type)!;
        return shell.CreateShortcut(path);
    }

    public bool Enabled => File.Exists(file) &&
        string.Equals((string)Open(file).TargetPath,executable,StringComparison.OrdinalIgnoreCase);

    public void Set(bool value)
    {
        if(string.IsNullOrEmpty(folder) || !Path.IsPathFullyQualified(executable))
            throw new InvalidOperationException("Не найден путь для автозапуска.");
        if(File.Exists(file) && (string)Open(file).Description!=Marker)
            throw new IOException("В папке автозагрузки уже есть другой ярлык TypeShift.lnk. Проверьте его в shell:startup.");
        if(!value) { File.Delete(file); return; }
        Directory.CreateDirectory(folder);
        dynamic link=Open(file);
        link.TargetPath=executable;
        link.WorkingDirectory=Path.GetDirectoryName(executable);
        link.Description=Marker;
        link.Arguments="--background";
        link.Save();
        if(!Enabled) throw new IOException("Не удалось проверить ярлык автозапуска.");
    }

    internal static void Test()
    {
        var folder=Directory.CreateTempSubdirectory("TypeShift startup ");
        var first=new StartupShortcut(folder.FullName,Environment.ProcessPath!);
        var moved=new StartupShortcut(folder.FullName,Path.Combine(folder.FullName,"TypeShift.exe"));
        try
        {
            var dialog=new PreferencesWindow(_=>{},first);
            void Click()=>dialog.LaunchToggle.RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            Click();
            if(!first.Enabled) throw new Exception("startup toggle on");
            if((string)Open(Path.Combine(folder.FullName,"TypeShift.lnk")).Arguments!="--background")
                throw new Exception("startup argument");
            var home=new Home {Opacity=0,ShowActivated=false,ShowInTaskbar=false};
            home.Show();
            home.UpdateLayout();
            home.Refresh(false,first);
            if(home.Launch.IsChecked!=true || home.PauseButton.Content.ToString()!="Приостановить" ||
                Home.Latest("{\"tag_name\":\"v3.0.1\"}")!=new Version(3,0,1)) throw new Exception("home status");
            home.Refresh(true,first);
            if(home.PauseButton.Content.ToString()!="Возобновить") throw new Exception("home pause");
            home.Close();
            Click();
            if(first.Enabled) throw new Exception("startup toggle off");
            dialog.Close();
            first.Set(true);
            if(!first.Enabled || moved.Enabled) throw new Exception("startup target");
            moved.Set(true);
            if(first.Enabled || !moved.Enabled) throw new Exception("startup move");
            moved.Set(false);
            if(moved.Enabled || folder.GetFiles().Length!=0) throw new Exception("startup remove");
        }
        finally { File.Delete(Path.Combine(folder.FullName,"TypeShift.lnk")); folder.Delete(); }
    }
}
