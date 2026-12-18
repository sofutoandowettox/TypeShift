using System.IO;

// This shortcut is the source of truth. No registration on normal launches.
sealed class StartupShortcut(string folder,string executable)
{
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
        link.Arguments="";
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
