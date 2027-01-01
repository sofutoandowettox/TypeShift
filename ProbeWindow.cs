using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.IO;

static class ProbeWindow
{
    internal static int Run(bool pronounOnly=false)
    {
        var app=new Application();
        using var fix=new BackgroundFix(true);
        var box=new TextBox {FontSize=22};
        var password=new PasswordBox();
        var panel=new StackPanel();
        panel.Children.Add(box);
        panel.Children.Add(password);
        var w=new Window { Title="TypeShift · Проверка", Content=panel, Width=350,Height=140,WindowStartupLocation=WindowStartupLocation.CenterScreen };
        var log=new List<string>();
        w.ContentRendered+=async (_,_)=>{
            try
            {

                w.Activate();

                box.Focus();
                await Task.Delay(300);
                if(pronounOnly)
                {
                    var ownHandle=new System.Windows.Interop.WindowInteropHelper(w).Handle;
                    if(Native.GetForegroundWindow()!=ownHandle)
                    {
                        log.Add("SIMULATED own WPF field");
                        fix.SampleField=await Task.Run(()=>AutomationElement.FromHandle(ownHandle).FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Edit)));
                        if(fix.SampleField==null) throw new Exception("Test field not found");
                        fix.SampleEdit=(n,text)=>{
                            box.Select(box.CaretIndex-n,n);
                            box.SelectedText=text;
                            box.CaretIndex=box.Text.Length;
                        };
                    }
                    foreach(var (input,keys,expected) in new[]{
                        ("да/нет","да/нет","да/нет"),("я yt знаю","я yt знаю","я не знаю"),
                        ("\"новая версияЭ","версияЭ","\"новая версия\""),
                        ("ghbdtn/","ghbdtn/","привет/"),("да / нет","да / нет","да / нет"),
                        ("\"ghbdtn\"","\"ghbdtn\"","\"привет\""),("\"словоЭ","\"словоЭ","\"слово\""),
                        ("vs gbitv ","vs gbitv ","мы пишем "),("Ns [jxtim ","[jxtim ","Ты хочешь "),
                        ("vs code ","vs code ","vs code "),("z gbie ","z gbie ","я пишу "),("Z [jxe ","[jxe ","Я хочу "),("z index ","z index ","z index ")})
                    {
                        box.Text=input;
                        box.CaretIndex=input.Length;
                        if(!box.IsKeyboardFocused || !w.IsActive) throw new Exception("No focus");
                        fix.Stage="waiting";
                        fix.Probe(keys);
                        await Task.Delay(650);
                        bool ok=box.Text==expected && (expected==input || fix.Stage=="sent");
                        log.Add((ok?"OK":"FAIL")+" "+input+" "+fix.Stage);
                    }
                    File.WriteAllLines("pronoun.log",log);
                    app.Shutdown(log.Any(s=>s.StartsWith("FAIL"))?1:0);
                    return;
                }
                async Task Test(string input,string expected,bool select=false)
                {
                    box.Text=input;
                    box.Select(select?0:input.Length,select?input.Length:0);
                    await Task.Delay(100);
                    var handle=new System.Windows.Interop.WindowInteropHelper(w).Handle;
                    if (Native.GetForegroundWindow()!=handle) {
                        var token=await Task.Run(()=>BackgroundFix.Word(AutomationElement.FromHandle(handle).FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Edit))));
                        log.Add((select ? token==null : token==input.Split(' ')[^1])?"OK provider":"FAIL provider");
                        return;
                    }
                    fix.Stage="waiting";
                    fix.Probe(input);
                    await Task.Delay(520);
                    log.Add((box.Text==expected?"OK":"FAIL")+" "+input+" "+fix.Stage+" "+new System.Windows.Interop.WindowInteropHelper(w).Handle+" "+w.IsActive+" "+box.IsKeyboardFocused+" "+(Native.GetKeyboardLayout(0).ToInt64()&65535));
                }
                await Test("ghbd","прив");
                await Test("руддщ","hello");
                await Test("как дела&","как дела?");
                await Test("как дела%","как дела?");
                await Test("ghbdtn&","привет?");
                await Test("ghbdn ","привет ");
                await Test("z gbie ","я пишу ");
                await Test("руддщщ ","hello ");
                await Test("ghbd","ghbd",true);
                fix.TestMode=Mode.Off;
                await Test("ghbdtn","ghbdtn");
                fix.TestMode=Mode.Careful;
                await Test("ghbdtn","ghbdtn");
                await Test("ghbdtn ","привет ");
                fix.TestMode=Mode.Manual;
                await Test("ghbdtn","ghbdtn");
                async Task Manual(string text,int start,int length,ActionKey action,string expected)
                {
                    box.Text=text;
                    box.Select(start,length);
                    await Task.Delay(80);
                    if(Native.GetForegroundWindow()!=new System.Windows.Interop.WindowInteropHelper(w).Handle)
                    {
                        log.Add("SKIP manual without focus");
                        return;
                    }
                    fix.Stage="waiting";
                    fix.Manual(action);
                    await Task.Delay(440);
                    log.Add((box.Text==expected?"OK":"FAIL")+" manual "+action+" "+fix.Stage);
                }
                await Manual("a ghbdtn ",9,0,ActionKey.Word,"a привет ");
                await Manual("a ghbdtn rfr!",2,10,ActionKey.Selection,"a привет как!");
                await Manual("ghbdtn",6,0,ActionKey.Selection,"ghbdtn");
                fix.TestMode=Mode.Off;
                await Manual("ghbdtn",6,0,ActionKey.Word,"ghbdtn");
                fix.TestMode=null;
                fix.Paused=true;
                await Test("ghbd","ghbd");
                fix.Paused=false;
                var sampleHandle=new System.Windows.Interop.WindowInteropHelper(w).Handle;
                fix.SampleField=await Task.Run(()=>AutomationElement.FromHandle(sampleHandle).FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Edit)));
                if(fix.SampleField==null) throw new Exception("Test field not found");
                fix.TestAddress=true;
                var sampleKeys=new Burst(6,0);
                box.Text="ghbdtn.example";
                box.Select(6,8);
                async Task<int> ReadCompletion() => await Task.Run(()=>{
                    var value=FirefoxBar.Read(fix.SampleField,sampleKeys,out bool all,out int hash);
                    if(value!="ghbdtn" || !all) throw new Exception("completion read");
                    return hash;
                });
                int first=await ReadCompletion();
                box.Text="ghbdtn.invalid";
                box.Select(6,8);
                if(first==await ReadCompletion()) throw new Exception("stale suggestion");
                log.Add("OK address completion changed");
                if(Native.GetForegroundWindow()==sampleHandle)
                {
                    fix.SampleField=null;
                    fix.Probe("ghbdtn");
                    await Task.Delay(550);
                    log.Add((box.Text=="привет"?"OK":"FAIL")+" address replacement "+fix.Stage);
                    fix.SampleField=await Task.Run(()=>AutomationElement.FromHandle(sampleHandle).FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Edit)));
                }
                fix.TestAddress=false;
                fix.SampleEdit=(n,text)=>{
                    box.Select(box.CaretIndex-n,n);
                    box.SelectedText=text;
                    box.CaretIndex=box.Text.Length;
                };
                box.Text="z gbie";
                box.CaretIndex=box.Text.Length;
                fix.Probe("gbie");
                await Task.Delay(400);
                log.Add((box.Text=="я пишу"?"OK":"FAIL")+" delayed pronoun");
                // Only the suffix is new. The rest of the line predates the key burst.
                foreach(var (prior,typed,result) in new[]{
                    ("git checkout ","ghbdtn","ghbdtn"),
                    ("const ","ghbdtn","ghbdtn"),
                    ("user@","ghbdtn","ghbdtn"),
                    ("https://example.org/","ghbdtn","ghbdtn"),
                    ("example.org ","ghbdtn","привет"),
                    ("текст `foo ","ghbdtn","ghbdtn"),
                    ("текст `foo` ","ghbdtn","привет"),
                    ("дай мне ","here ","руку "),
                    ("дай мне ","рeкe, ","руку, "),
                    ("come ","hуrу?! ","here?! "),
                    ("как ","дела&!","дела?!"),
                    ("come ","руку ","here "),
                    ("come ","here ","here "),
                    ("дай мне ","here","here"),
                    ("дай мне. ","here ","here "),
                    ("","привеn, ","привет, ")})
                {
                    box.Text=prior+typed;
                    box.CaretIndex=box.Text.Length;
                    fix.Probe(typed);
                    await Task.Delay(350);
                    log.Add((box.Text==prior+result?"OK":"FAIL")+" context "+prior);
                }
                foreach(var (source,expected) in new[]{
                    ("ghbdtn rfr ltkf ","привет как дела "),
                    ("ghbdte ","привет "),
                    ("z gbie ","я пишу "),
                    ("Z [jxe ","Я хочу "),
                    ("z index ","z index "),
                    ("текст ghbdn ","текст привет "),
                    ("ghbbdtn!","привет!"),
                    ("руддщщ ","hello "),
                    ("руддш!","hello!"),
                    ("привет я использую операционную систему цштвщцы","привет я использую операционную систему windows"),
                    ("hello vbh hello ","hello мир hello "),
                    ("как дела& ","как дела? "),
                    ("ghbdtn&","привет?"),
                    ("git checkout ghbdtn ","git checkout ghbdtn "),
                    ("пhиdеn, ","привет, "),
                    ("скидка 50%","скидка 50%")})
                foreach(int delay in new[]{8,35,90})
                {
                    fix.Paused=true;
                    box.Clear();
                    fix.Paused=false;
                    foreach(char c in source)
                    {
                        fix.Schedule(c==' ',Symbols.IsMark(c));
                        box.AppendText(c.ToString());
                        box.CaretIndex=box.Text.Length;
                        await Task.Delay(delay);
                    }
                    await Task.Delay(450);
                    log.Add((box.Text==expected?"OK":"FAIL")+" simulated "+delay+" ms "+fix.Stage);
                }
                fix.Paused=true;
                fix.SampleField=null;
                fix.SampleEdit=null;
                fix.Paused=false;
                password.Focus();
                password.Password="ghbd";
                await Task.Delay(100);
                var windowHandle=new System.Windows.Interop.WindowInteropHelper(w).Handle;
                var blocked=await Task.Run(()=>BackgroundFix.Word(AutomationElement.FromHandle(windowHandle).FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.IsPasswordProperty,true))));
                if(blocked!=null) log.Add("FAIL password provider");
                if(Native.GetForegroundWindow()==windowHandle) fix.Probe("ghbd");
                await Task.Delay(500);
                log.Add(password.Password=="ghbd"?"OK password":"FAIL password");
            }
            catch(Exception e) { log.Add("FAIL "+e.GetType().Name); }
            if(pronounOnly) { File.WriteAllLines("pronoun.log",log); app.Shutdown(1); return; }
            File.WriteAllLines("probe.log",log);
            app.Shutdown(log.Any(s=>s.StartsWith("FAIL"))?1:0);
        };
        return app.Run(w);
    }
}





