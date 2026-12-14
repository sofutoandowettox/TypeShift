using System.IO;
using System.Windows;

static class ProfileTests
{
    internal static string Run()
    {
        int count=0;
        void Require(bool ok,string name)
        {
            if(!ok) throw new Exception("Profile: "+name);
            count++;
        }
        var config=Preferences.Defaults();
        Require(config.For("FIREFOX.EXE")==Mode.Auto,"auto");
        Require(config.For("Code.exe")==Mode.Manual,"code");
        Require(config.For(@"C:\Windows\System32\cmd.exe")==Mode.Off,"terminal");
        config.Rules["firefox"]=Mode.Careful;
        config=config with {Punctuation=false,Keys=["Ctrl+Shift+F8","","Alt+Pause"]};
        string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".json");
        try
        {
            config.Save(path);
            var saved=Preferences.Read(path);
            Require(!saved.Punctuation && saved.For("Firefox")==Mode.Careful && saved.Keys.SequenceEqual(config.Keys),"settings");
            saved.Rules.Remove("firefox");
            saved.Save(path);
            Require(Preferences.Read(path).For("firefox")==Mode.Auto,"delete");
        }
        finally { File.Delete(path); }
        Require(ManualEdit.Last("hello ghbdtn  ")=="ghbdtn  ","last word");
        Require(ManualEdit.Flip("ghbdtn, rfr ltkf?")=="привет, как дела?","selection");
        Require(ManualEdit.Careful("ghbdtn ").Text=="привет ","careful");
        foreach(var sample in new[]{"ghbdtn","ghbdtn& ","ghbd ","hello ","git checkout ghbdtn ","как дела& "})
            Require(ManualEdit.Careful(sample).Text==sample,"guard "+sample);
        foreach(var chord in new[]{"A","Ctrl+Ctrl+X+Z","Ctrl+Alt+F12","bad"})
        {
            try { Hotkeys.Parse(chord); throw new Exception("Accepted "+chord); }
            catch(ArgumentException) { count++; }
        }
        try {Hotkeys.Validate(["Pause","Shift+Pause","Pause"]);throw new Exception("duplicate");}
        catch(ArgumentException) { count++; }
        var dialog=new PreferencesWindow(_=>{}) {Opacity=0,ShowActivated=false,ShowInTaskbar=false};
        dialog.Show();
        dialog.UpdateLayout();
        Require(dialog.IsLoaded,"settings window");
        dialog.Exe.Text="lf-test.exe";
        dialog.Policy.SelectedIndex=(int)Mode.Careful;
        dialog.AddRule.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
        dialog.WordKey.Text="Ctrl+Alt+W";
        Require(dialog.Draft().For("LF-TEST")==Mode.Careful &&
            dialog.Draft().Keys[1]=="Ctrl+Alt+W" && Preferences.Current.For("lf-test")==Mode.Auto,"independent draft");
        dialog.LearningTab.IsSelected=true;
        dialog.UpdateLayout();
        Require(dialog.Learn.IsChecked==false && dialog.Contextual.IsChecked==true,"opt in");
        Require(dialog.Typos.IsChecked==true,"typos default");
        dialog.Typos.IsChecked=false;
        Require(!dialog.Draft().Typos,"typos off");
        dialog.Learn.IsChecked=true;
        dialog.Contextual.IsChecked=false;
        Require(dialog.Draft().Learning && !dialog.Draft().Contextual,"learning draft");
        dialog.Close();
        using var keys=new Hotkeys(_=>{});
        var available=new[]{"","",""};
        for(int i=0;i<3;i++)
        {
            available[i]=Preferences.Defaults().Keys[i];
            try { keys.Apply(available); }
            catch(ArgumentException) { available[i]=""; }
        }
        if(available.Any(k=>k!=""))
        {
            using var second=new Hotkeys(_=>{});
            try { second.Apply(available); throw new Exception("hotkey collision"); }
            catch(ArgumentException) { count++; }
        }
        return count+" profile checks, registered ["+string.Join(", ",available)+"]";
    }
}
