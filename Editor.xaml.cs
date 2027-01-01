using System.Windows;
using System.Windows.Input;
using System.IO;

public partial class Editor : Window
{
    [STAThread]
    public static int Main(string[] args)
    {
        if (args.Contains("--mapping")) { File.WriteAllText("bin/mapping.log",Native.Mapping()); return 0; }
        if (args.Contains("--audit"))
        {
            int total=0,correct=0,wrong=0,prefix=0;
            foreach(var w in Layout.Dictionary.Where(w=>w.Length is >=3 and <=24 && w.All(char.IsLetter) && w.All(Layout.IsKey)))
            {
                var input=Layout.Flip(w);
                total++;
                if(Live.Suggest(input,0,true)==w) correct++;
                if(Live.Suggest(w,0,true)!=w) wrong++;
                for(int n=3;n<w.Length;n++)
                    if(Live.Suggest(w[..n])!=w[..n]) {prefix++;break;}
            }
            File.WriteAllText("bin/audit.log",$"{total} correct={correct} changed={wrong} early={prefix}");
            return 0;
        }
        if (args.Contains("--probe")) return ProbeWindow.Run();
        if (args.Contains("--probe-pronoun")) return ProbeWindow.Run(true);
        if (args.Contains("--test"))
        {
            try
            {
                var app = new Application();
                var window = new Editor { Opacity = 0, ShowActivated = false, ShowInTaskbar = false };
                window.Show();
                StartupShortcut.Test();
                window.UpdateLayout();
                var cases = new Dictionary<string,string> {
                    ["ghbdtn"]="привет", ["Ghbdtn,"]="Привет,", ["руддщ"]="hello",
                    ["Руддщ!"]="Hello!", ["rfr"]="как", ["ltkf?"]="дела?",
                    ["ЦЩКДВ"]="WORLD", ["hello"]="hello", ["привет"]="привет",
                    ["example@ghbdtn.ru"]="example@ghbdtn.ru", ["https://руддщ"]="https://руддщ",
                    ["ghbdtn123"]="ghbdtn123", ["GitHub"]="GitHub", ["z"]="z",
                    ["test"]="test", ["vbh"]="мир", ["ghbdtn_"]="ghbdtn_", ["qzxqq"]="qzxqq"
                };
                foreach (var (word, expected) in cases)
                    if (Layout.Fix(word) != expected) throw new Exception(word+" -> "+Layout.Fix(word));
                foreach (var (word, expected) in new Dictionary<string,string> {
                    ["ghbd"]="прив", ["рудд"]="hell", ["ghbdtn"]="привет", ["руддщ"]="hello",
                    ["прив"]="прив", ["hell"]="hell", ["git"]="git", ["https"]="https",
                    ["ghbd1"]="ghbd1", ["user@ghbd"]="user@ghbd", ["gh"]="gh"
                }) if (Live.Suggest(word)!=expected) throw new Exception(word+" live -> "+Live.Suggest(word));
                if (Live.Suggest("привtn")!="привет" || Live.Suggest("hellщ")!="hello")
                    throw new Exception("continuation");
                window.Input.Text = "hello ghbdtn";
                window.Input.CaretIndex = window.Input.Text.Length;
                window.Change(false);
                if (window.Input.Text != "hello привет") throw new Exception("edit");
                window.Input.Undo();
                if (window.Input.Text != "hello ghbdtn") throw new Exception("undo: "+window.Input.Text+" "+window.Input.CanUndo);
                window.Input.Select(6,6);
                window.Change(true);
                if (window.Input.Text != "hello привет") throw new Exception("selection");
                window.Input.Clear();
                window.Input.Text="ghb";
                window.Input.CaretIndex=3;
                var key=new TextCompositionEventArgs(Keyboard.PrimaryDevice,new TextComposition(InputManager.Current,window.Input,"d")) { RoutedEvent=TextCompositionManager.PreviewTextInputEvent };
                window.Input.RaiseEvent(key);
                if (!key.Handled || window.Input.Text!="прив") throw new Exception("live editor");
                window.Input.AppendText("еу");
                window.Input.CaretIndex=6;
                window.Change(false);
                if(window.Input.Text!="привет") throw new Exception("live typo "+window.Input.Text);
                window.Input.Undo();
                if(window.Input.Text!="привеу") throw new Exception("typo undo");
                window.Input.Text="Z gbi";
                window.Input.CaretIndex=5;
                var endKey=new TextCompositionEventArgs(Keyboard.PrimaryDevice,new TextComposition(InputManager.Current,window.Input,"e")) { RoutedEvent=TextCompositionManager.PreviewTextInputEvent };
                window.Input.RaiseEvent(endKey);
                if(window.Input.Text!="Я пишу" || window.Input.CaretIndex!=6) throw new Exception("pronoun live "+window.Input.Text);
                window.Input.Undo();
                if(window.Input.Text!="Z gbi") throw new Exception("pronoun undo");
                foreach(var (input,expected) in new[]{("до ghbdn после","до привет после"),("до руддщщ после","до hello после")})
                {
                    window.Input.Text=input;
                    window.Input.CaretIndex=input.LastIndexOf(' ');
                    window.Change(false);
                    if(window.Input.Text!=expected || window.Input.CaretIndex!=expected.LastIndexOf(' ')) throw new Exception("resize caret");
                    window.Input.Undo();
                    if(window.Input.Text!=input) throw new Exception("resize undo");
                }
                File.WriteAllText("test.log", $"{LearningTests.Run()} learning + {ProfileTests.Run()} + {BurstTests.Run()} burst checks + {cases.Count} words + 11 live + edit, undo, selection + live editor OK");
                return 0;
            }
            catch(Exception e) { File.WriteAllText("test.log",e.ToString()); return 1; }
        }
        return Tray.Run(args.Contains("--background"));
    }


    (int Hash,string? Ticket,long At)? recentEdit;
    ConvertedPrefix converted;
    int convertedStart;
    public Editor()
    {
        InitializeComponent();
        Loaded += (_,_) => Input.Focus();
        Input.PreviewTextInput += (_,e) => {
            if (AutoFix.IsChecked!=true || e.Text.Length!=1 || (!Layout.IsKey(e.Text[0]) && !Symbols.IsMark(e.Text[0])) ||
                Input.SelectionLength!=0 || Tray.Paused) return;
            var (start,word)=Previous(false);
            if(start!=Input.CaretIndex-word.Length || (word.Length<2 && !Symbols.IsMark(e.Text[0]))) return;
            if(Input.CaretIndex<Input.Text.Length && !char.IsWhiteSpace(Input.Text[Input.CaretIndex])) return;
            var next=word+e.Text;
            if(Guarded(start,next)) return;
            var suggestion=SuggestAt(start,next,false);
            int wordStart=start;
            var wordSuggestion=suggestion;
            IncludePronoun(ref start,ref word,ref suggestion,next,false);
            if(suggestion==next) return;
            using(Input.DeclareChangeBlock())
            {
                Input.Select(start,word.Length);
                Input.SelectedText=suggestion;
                Input.CaretIndex=start+suggestion.Length;
            }
            Remember(start==wordStart?next:word[..word.IndexOf(' ')],false);
            converted=ConvertedPrefix.Of(wordSuggestion);
            convertedStart=wordStart;
            e.Handled=true;

            if (IsActive && Opacity>0 && (!Symbols.IsMark(e.Text[0]) || suggestion[..^1]!=word)) Native.Switch(new System.Windows.Interop.WindowInteropHelper(this).Handle,suggestion.TrimStart('"').FirstOrDefault()>='А'?1049:1033);
        };
        Input.SelectionChanged += (_,_) => {
            if(Input.SelectionLength!=0 || Input.CaretIndex<convertedStart+converted.Length ||
                Input.CaretIndex>convertedStart+14) converted=default;
            Status.Text = "RU ⇄ EN";
            if (Input.SelectionLength != 0 || AutoFix.IsChecked != true) return;
            var (start,word) = Previous(false);
            if(Guarded(start,word)) return;
            var candidate = SuggestAt(start,word,false);
            if (candidate != word) Status.Text = "→ " + candidate;
        };
    }

    bool Guarded(int start,string word)
    {
        var before=Input.Text[Math.Max(0,start-96)..start];
        return InputGuard.CodeLine(before+word) || InputGuard.InsideCode(before) || InputGuard.Token(word);
    }

    string SuggestAt(int start,string word,bool complete)
    {
        var before=Input.Text[Math.Max(0,start-60)..start];
        return Phrase.From(before).Suggest(word,Hybrid.Context(before),complete,prefix:start==convertedStart?converted:default);
    }
    void Remember(string source,bool manual)
    {
        source=Personal.Source(source);
        var ticket=Feedback.Local.Ticket(source);
        recentEdit=(StringComparer.OrdinalIgnoreCase.GetHashCode(source),ticket,Environment.TickCount64);
        if(manual && ticket!=null) Feedback.Local.Record(ticket,true);
    }

    (int start, string word) Previous(bool skipSpaces)
    {
        string text = Input.Text;
        int end = Input.CaretIndex;
        if (end < text.Length && !char.IsWhiteSpace(text[end])) return (end,"");
        if (skipSpaces) while (end > 0 && char.IsWhiteSpace(text[end-1])) end--;
        int start = end;
        while (start > 0 && !char.IsWhiteSpace(text[start-1]) && end-start < 49) start--;
        return (start, end-start > 48 ? "" : text[start..end]);
    }

    void IncludePronoun(ref int start,ref string source,ref string result,string original,bool complete)
    {
        int offset=LeadingWord.Offset(Input.Text.AsSpan(0,start));
        if(offset==0 || offset+source.Length>Burst.Limit) return;
        var lead=Input.Text.Substring(start-offset,offset);
        if(!LeadingWord.ShouldFix(lead.TrimEnd(),original,ref result,complete)) return;
        start-=offset;
        source=lead+source;
        result=Layout.Flip(lead)+result;
    }

    void Change(bool manual)
    {
        bool selected = Input.SelectionLength > 0;
        if (!manual && (selected || AutoFix.IsChecked != true || Tray.Paused)) return;
        var (start, word) = selected ? (Input.SelectionStart, Input.SelectedText) : Previous(manual);
        if(!manual && Guarded(start,word)) return;
        var replacement = manual ? ManualEdit.Flip(word) : SuggestAt(start,word,true);
        int wordStart=start;
        if(!manual) IncludePronoun(ref start,ref word,ref replacement,word,true);
        converted=default;
        if (word == replacement) return;
        if(!selected) Remember(start==wordStart?word:word[..word.IndexOf(' ')],manual);
        int caret = Input.CaretIndex;
        using (Input.DeclareChangeBlock())
        {
            Input.Select(start,word.Length);
            Input.SelectedText = replacement;
            if (selected) Input.Select(start,replacement.Length);
            else Input.CaretIndex = caret+replacement.Length-word.Length;
        }
    }

    void OnKey(object sender, KeyEventArgs e)
    {
        if (e.Key==Key.Z && Keyboard.Modifiers==ModifierKeys.Control && recentEdit is { } recent &&
            Environment.TickCount64-recent.At<4000 && Input.CanUndo)
        {
            Personal.Reject(recent.Hash);
            Feedback.Local.Record(recent.Ticket,false);
        }
        if(e.Key is not (Key.LeftCtrl or Key.RightCtrl)) recentEdit=null;
        if (Keyboard.Modifiers != ModifierKeys.None) return;
        if (e.Key == Key.F2) { Change(true); e.Handled = true; }
        else if (e.Key is Key.Space or Key.Enter) Change(false);
    }

    internal void Shortcut(ActionKey action)
    {
        if((action==ActionKey.Selection)==(Input.SelectionLength>0)) Change(true);
    }

    void Manual(object sender, RoutedEventArgs e) { Change(true); Input.Focus(); }
    void CopyText(object sender, RoutedEventArgs e)
    {
        if (Input.Text.Length == 0) return;
        Change(false);
        try { Clipboard.SetText(Input.Text); Status.Text = "Скопировано"; }
        catch (System.Runtime.InteropServices.COMException) { Status.Text = "Буфер занят"; }
        Input.Focus();
    }
}








