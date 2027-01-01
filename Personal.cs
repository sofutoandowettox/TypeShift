using System.IO;
using System.Windows;
using System.Windows.Controls;

static class Personal
{
    static readonly string path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"LanguageFix","exceptions.txt");
    static readonly HashSet<int> session=new();
    static volatile HashSet<string> prefixes=new(StringComparer.OrdinalIgnoreCase);
    static string words="";
    internal static void Load()
    {
        if(!File.Exists(path)) return;
        try { Set(File.ReadAllText(path)); }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException)
        { MessageBox.Show("Не удалось прочитать исключения. "+ex.Message); }
    }
    internal static void Set(string list)
    {
        var next=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var word in list.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries))
            for(int n=Math.Min(3,word.Length);n<=Math.Min(32,word.Length);n++) next.Add(word[..n]);
        words=list;
        prefixes=next;
    }
    internal static string Source(string token)
    {
        var stem=token.Trim(' ', '"', '!', '?', '.', ',', ':', ';', '/', '&', '%');
        return stem.Length>=3 && stem.All(char.IsLetter) ? stem : token;
    }
    internal static void Reject(int hash) { lock(session) session.Add(hash); }
    internal static bool Forget(string word)
    {
        lock(session) return session.Remove(StringComparer.OrdinalIgnoreCase.GetHashCode(word));
    }
    internal static void ClearSession() { lock(session) session.Clear(); }
    internal static bool Protected(string word)
    {
        if(prefixes.Contains(word)) return true;
        lock(session)
        {
            if(session.Count==0) return false;
            for(int n=Math.Min(3,word.Length);n<=word.Length;n++)
                if(session.Contains(string.GetHashCode(word.AsSpan(0,n),StringComparison.OrdinalIgnoreCase))) return true;
        }
        return false;
    }
    internal static void Edit()
    {
        var panel=new DockPanel {Margin=new Thickness(18)};
        var note=new TextBlock {Text="Какие слова оставлять как есть? Введите по одному на строку.\nСписок хранится только на этом компьютере.",Margin=new Thickness(0,0,0,12)};
        DockPanel.SetDock(note,Dock.Top);
        panel.Children.Add(note);
        var save=new Button {Content="Сохранить",Padding=new Thickness(16,7,16,7),HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,12,0,0)};
        DockPanel.SetDock(save,Dock.Bottom);
        panel.Children.Add(save);
        var input=new TextBox {Text=words,AcceptsReturn=true,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Padding=new Thickness(8)};
        panel.Children.Add(input);
        var dialog=new Window {Title="TypeShift 3.0.0 · Исключения",Width=540,Height=410,FontSize=15,Content=panel,WindowStartupLocation=WindowStartupLocation.CenterScreen};
        save.Click+=(_,_)=>{
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllText(path+".tmp",input.Text);
                File.Move(path+".tmp",path,true);
                Set(input.Text);
                dialog.Close();
            }
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException)
            { MessageBox.Show(dialog,ex.Message); }
        };
        dialog.ShowDialog();
    }
}
