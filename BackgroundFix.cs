using System.Runtime.InteropServices;
using System.Windows.Automation;
using System.Windows.Automation.Text;

using static Native;

sealed class BackgroundFix : IDisposable
{
    readonly Hook callback;
    readonly bool testing;
    internal string Stage = "";
    internal bool TestAddress;
    internal AutomationElement? SampleField;
    internal Action<int,string>? SampleEdit;
    internal Mode? TestMode;
    internal void Manual(ActionKey action)
    {
        if(paused || action==ActionKey.Pause) return;
        Reset();
        undo=null;
        long now=Environment.TickCount64;
        request=new Request(GetForegroundWindow(),default,now,now+35,ManualAction:action);
        timer.Change(35,-1);
    }
    internal void Probe(string input)
    {
        Reset();
        foreach(var c in input) Schedule(c==' ',Symbols.IsMark(c));
    }
    internal void Schedule(bool space,bool mark=false)
    {
        if(paused) return;
        undo=null;
        long now=Environment.TickCount64;
        bool fast=now-last is >0 and <85;
        last=now;
        burst=burst.Add(space,mark);
        var delay=space || mark ? 22 : fast ? 96 : 60;
        request=new Request(GetForegroundWindow(),burst,now,now+delay);
        if (burst.Ready) timer.Change(delay,-1);
    }
    // A worker can only commit the same immutable snapshot that scheduled it.
    sealed record Request(nint Window,Burst Keys,long Started,long Due,int SwitchChecks=0,
        nint Target=0, int[]? Field=null, int TextHash=0,ActionKey? ManualAction=null);
    volatile Request? request;
    (nint Window,long At,int Hash,string? Ticket)? undo;
    readonly nint hook;
    readonly System.Threading.Timer timer;
    volatile bool paused;
    int busy;
    nint foreground;
    long last;
    Burst burst;
    readonly System.Windows.Threading.Dispatcher dispatcher=System.Windows.Threading.Dispatcher.CurrentDispatcher;

    readonly Hook mouseCallback;
    readonly nint mouse;

    public bool Paused {
        get => paused;
        set { paused=value; undo=null; Reset(); }
    }

    public BackgroundFix(bool testing=false)
    {
        this.testing=testing;
        Live.WarmUp();
        timer = new(_ => Check(),null,-1,-1);
        callback = OnEvent;
        mouseCallback = (code,msg,data) => {
            if (code>=0 && msg is 0x201 or 0x204 or 0x207 or 0x20A) { undo=null; Reset(); }
            return CallNextHookEx(0,code,msg,data);
        };
        if(testing) return;
        hook = SetWindowsHookEx(13,callback,GetModuleHandle(null),0);
        mouse=SetWindowsHookEx(14,mouseCallback,GetModuleHandle(null),0);
        if (hook==0 || mouse==0) { Dispose(); throw new System.ComponentModel.Win32Exception(); }
    }

    void Reset()
    {
        request=null;
        burst=default;
        timer.Change(-1,-1);
    }

    // Only schedule a check. No character stream is collected by the hook.
    nint OnEvent(int code,nint message,nint data)
    {
        if (code>=0 && !paused && (message==0x100 || message==0x104))
        {
            int vk=Marshal.ReadInt32(data);
            bool injected=(Marshal.ReadInt32(data,8)&16)!=0;
            if (!injected)
            {
                var hwnd=GetForegroundWindow();
                if (foreground!=hwnd || Environment.TickCount64-last>3500) Reset();
                foreground=hwnd;
                if(vk==90 && Down(17) && !Down(16) && !Down(18) &&
                    undo is { } recent && recent.Window==hwnd && Environment.TickCount64-recent.At<4000)
                {
                    Personal.Reject(recent.Hash);
                    if(recent.Ticket!=null) dispatcher.BeginInvoke(new Action(()=>Feedback.Local.Record(recent.Ticket,false)));
                }
                if(vk is not (17 or 162 or 163)) undo=null;
                bool mark=vk==191 || (Down(16) && vk is 222 or 49 or 50 or 51 or 52 or 53 or 54 or 55);
                if ((mark || vk is 32 or >=65 and <=90 or 186 or 188 or 190 or 192 or 219 or 221 or 222)
                    && !Modified())
                {
                    Schedule(vk==32,mark);
                }
                else if (vk is not (16 or 160 or 161)) Reset();
            }
        }
        return CallNextHookEx(0,code,message,data);
    }

    static bool Modified() => Down(17)||Down(18)||Down(91)||Down(92)||Down(1)||Down(2);
    static bool Down(int key) => GetAsyncKeyState(key)<0;

    internal static string? Word(AutomationElement field) => Read(field,null,false,out _,out _,out _,out _);
    static string? Read(AutomationElement field,Burst? expected,bool address,out int context,out bool whole,out int fingerprint,out Phrase phrase)
    {
        phrase=default;
        context=0;
        whole=false;
        fingerprint=0;
        if(field.GetCurrentPropertyValue(AutomationElement.IsPasswordProperty,true) is not false ||
           !field.Current.HasKeyboardFocus || !field.Current.IsEnabled) return null;
        string? before;
        if(address && expected is Burst keys)
        {
            before=FirefoxBar.Read(field,keys,out whole,out fingerprint);
            if(before==null) return null;
        }
        else
        {
            if((field.Current.ControlType!=ControlType.Edit && field.Current.ControlType!=ControlType.Document) ||
               !field.TryGetCurrentPattern(TextPattern.Pattern,out var pattern)) return null;
            var selection=((TextPattern)pattern).GetSelection();
            if (selection.Length!=1) return null;
            var r=selection[0];
            const TextPatternRangeEndpoint start=TextPatternRangeEndpoint.Start, end=TextPatternRangeEndpoint.End;
            if (r.CompareEndpoints(start,r,end)!=0 ||
                r.GetAttributeValue(TextPattern.IsReadOnlyAttribute) is true) return null;
            var after=r.Clone();
            after.MoveEndpointByUnit(end,TextUnit.Character,1);
            var next=after.GetText(2);
            if (next.Length!=0 && !char.IsWhiteSpace(next[0])) return null;
            r.MoveEndpointByUnit(start,TextUnit.Character,-(Burst.Limit+48));
            before=r.GetText(192);
        }
        if(expected is Burst pending) return MatchBefore(before,pending,address,out context,out phrase);
        int i=before.Length;
        while(i>0 && !char.IsWhiteSpace(before[i-1])) i--;
        return before[i..];
    }

    internal static string? MatchBefore(string before,Burst pending,bool address,out int context,out Phrase phrase)
    {
        context=0;
        phrase=default;
        if(InputGuard.CodeLine(before)) return null;
        var suffix=pending.Match(before);
        if(suffix!=null)
        {
            var prior=before[..^suffix.Length];
            int extra=address || suffix.Length==0 ? 0 : LeadingWord.Offset(prior);
            if(extra>0 && extra+suffix.Length<=Burst.Limit)
            {
                suffix=prior[^extra..]+suffix;
                prior=prior[..^extra];
            }
            if(InputGuard.InsideCode(prior)) return null;
            if(prior.Length>0 && !char.IsWhiteSpace(prior[^1]))
            {
                int start=prior.LastIndexOfAny([' ', '\n', '\r', '\t'])+1;
                if(InputGuard.Token(prior[start..]+suffix)) return null;
            }
            context=Hybrid.Context(prior);
            phrase=Phrase.From(prior);
            if(suffix.Length>0 && Symbols.IsMark(suffix[0]) && prior.Length>0 && !char.IsWhiteSpace(prior[^1]))
            {
                if(!char.IsLetter(prior[^1])) context=0;
                else if(prior[^1]>='Ё') context=Symbols.AttachedToRussian;
                else if(context<2) context=0;
            }
        }
        return suffix;
    }

    void Check()
    {
        if (paused) return;
        if (Interlocked.Exchange(ref busy,1)!=0)
        {
            if (!paused) try { timer.Change(35,-1); } catch(ObjectDisposedException) { }
            return;
        }
        try
        {

            var current=request;
            if(current==null) return;
            bool manual=current.ManualAction!=null;
            if(!manual && !current.Keys.Ready) return;
            var pending=current.Keys;
            nint hwnd=current.Window;
            bool simulated=testing && SampleField!=null;
            bool Valid() => !paused && ReferenceEquals(current,request) &&
                (simulated || hwnd!=0 && hwnd==GetForegroundWindow() && !Modified() && !Down(16)) &&
                Environment.TickCount64-current.Started<(manual?1500:600);
            if(manual && !simulated && (Modified() || Down(16)) && Environment.TickCount64-current.Started<1400)
            {
                timer.Change(25,-1);
                return;
            }
            if(!simulated && pending.Marks!=0 && Down(16) && ReferenceEquals(request,current) &&
                !paused && Environment.TickCount64-current.Started<520)
            {
                timer.Change(18,-1);
                return;
            }
            if(!Valid()) return;
            long wait=current.Due-Environment.TickCount64;
            if(wait>0) { timer.Change((int)wait,-1); return; }
            uint thread=GetWindowThreadProcessId(hwnd,out uint pid);
            Stage="pid";
            if (!simulated && (pid==Environment.ProcessId)!=testing) return;
            var profile=testing ? TestMode??Mode.Auto : Preferences.Current.ForProcess(pid);
            if(profile==Mode.Off || (!manual && profile==Mode.Manual)) return;
            if(!manual && profile==Mode.Careful && (pending.Spaces&1)==0) return;
            // Windows 11 Notepad hosts the focused editor on a separate input thread.
            var target=simulated?0:GetFocusHandle(thread);
            if(testing) Stage="focus";
            uint focusThread=simulated?0:GetWindowThreadProcessId(target,out _);
            if (!simulated && (target==0 || focusThread==0 ||
                (GetKeyboardLayout(focusThread).ToInt64()&65535) is not (1033 or 1049))) return;
            if(testing) Stage="field";
            var field=simulated?SampleField:AutomationElement.FocusedElement;

            if (field==null || field.Current.ProcessId!=(simulated?Environment.ProcessId:pid)) return;
            Stage="provider";
            bool address=!manual && (testing ? TestAddress : FirefoxBar.IsAddress(field));
            Phrase phrase=default;
            int context=0,fingerprint=0;
            bool whole=false;
            var word=manual ? ManualEdit.Read(field,current.ManualAction!.Value)
                : Read(field,pending,address,out context,out whole,out fingerprint,out phrase);
            if (word==null || !Valid()) return;
            if (current.SwitchChecks>0 && (current.Target!=target || current.TextHash!=HashCode.Combine(word,fingerprint) ||
                !field.GetRuntimeId().SequenceEqual(current.Field!))) return;
            var identity=simulated?null:field.GetRuntimeId();
            var (replacement,language)=manual ? ManualEdit.Convert(word)
                : profile==Mode.Careful ? ManualEdit.Careful(word) : Burst.WithContext(word,context,phrase,pending.Prefix,!address);
            if (replacement==word || !Valid()) return;
            int keep=0;
            // Leave at least one original and one output character in the edit.
            while(!manual && !whole && keep+1<Math.Min(word.Length,replacement.Length) && replacement[keep]==word[keep]) keep++;
            int remove=word.Length-keep;
            var tail=replacement[keep..];
            Stage="verify";
            if(!simulated && (target!=GetFocusHandle(thread) || !Automation.Compare(field,AutomationElement.FocusedElement))) return;
            if(manual)
            {
                if(ManualEdit.Read(field,current.ManualAction!.Value)!=word) return;
            }
            else if(Read(field,pending,address,out _,out bool sameMode,out int again,out var confirmed)!=word || confirmed!=phrase ||
                    whole!=sameMode || fingerprint!=again) return;
            if(!Valid()) return;
            var source=word.Split(' ').Zip(replacement.Split(' ')).First(pair=>pair.First!=pair.Second).First;
            source=Personal.Source(source);
            int hash=StringComparer.OrdinalIgnoreCase.GetHashCode(source);
            var ticket=testing || address || profile!=Mode.Auto || current.ManualAction==ActionKey.Selection
                ? null : Feedback.Local.Ticket(manual?Personal.Source(word):source);
            dispatcher.BeginInvoke(new Action(()=>{
                if (!Valid() || (!simulated && target!=GetFocusHandle(thread))) return;
                var layout=simulated?0:GetKeyboardLayout(focusThread);
                if (!simulated && language!=0 && (layout.ToInt64()&65535)!=language)
                {
                    // Switching is asynchronous. A fresh read must confirm both
                    // the target field and the text before we select anything.
                    if(current.SwitchChecks>=4) { Reset(); return; }
                    if(current.SwitchChecks==0) Switch(target,language);
                    request=current with {Due=Environment.TickCount64+20,SwitchChecks=current.SwitchChecks+1,
                        Target=target,Field=identity,TextHash=HashCode.Combine(word,fingerprint)};
                    timer.Change(20,-1);
                    return;
                }
                request=null;
                if (simulated) SampleEdit?.Invoke(remove,tail);
                else if (!Replace(remove,tail,layout,whole,current.ManualAction==ActionKey.Selection)) { Reset(); return; }
                Stage="sent";
                undo=(hwnd,Environment.TickCount64,hash,ticket);
                if(manual)
                {
                    burst=default;
                    if(ticket!=null) Feedback.Local.Record(ticket,true);
                    return;
                }
                var lastWord=replacement[(replacement.LastIndexOf(' ')+1)..];
                int count=lastWord.Length;
                var prefix=word[(word.LastIndexOf(' ')+1)..]!=lastWord ? ConvertedPrefix.Of(lastWord) : default;
                burst=new Burst(count,0,pending.Marks & ((1UL<<count)-1),prefix);
            }));
        }
        // External UI providers can disappear or deny access between any two calls.
        catch (Exception ex) when (ex is not OutOfMemoryException) { Stage=ex.GetType().Name; }
        finally { Volatile.Write(ref busy,0); }
    }

    public void Dispose()
    {
        paused=true;
        request=null;
        if(hook!=0) UnhookWindowsHookEx(hook);
        if(mouse!=0) UnhookWindowsHookEx(mouse);
        timer.Dispose();
    }
}






