using System.Runtime.InteropServices;
static class Native
{
    internal delegate nint Hook(int code,nint message,nint data);
    [DllImport("user32.dll",SetLastError=true)] internal static extern nint SetWindowsHookEx(int type,Hook callback,nint module,uint thread);
    [DllImport("kernel32.dll")] internal static extern nint GetModuleHandle(string? name);
    [DllImport("user32.dll")] internal static extern bool UnhookWindowsHookEx(nint hook);
    [DllImport("user32.dll")] internal static extern nint CallNextHookEx(nint hook,int code,nint message,nint data);
    [DllImport("user32.dll")] internal static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] internal static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] internal static extern uint GetWindowThreadProcessId(nint hwnd,out uint pid);
    [DllImport("user32.dll")] internal static extern nint GetKeyboardLayout(uint thread);
    [DllImport("user32.dll")] static extern int GetKeyboardLayoutList(int count,[Out] nint[] layouts);
    [DllImport("user32.dll")] static extern bool PostMessage(nint handle,int msg,nint arg,nint data);
    [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(uint thread,ref Gui info);
    [StructLayout(LayoutKind.Sequential)]
    struct Gui
    {
        public int size,flags;
        public nint active,focus,capture,menu,move,caret;
        public int left,top,right,bottom;
    }
    internal static nint GetFocusHandle(uint thread)
    {
        var info=new Gui {size=Marshal.SizeOf<Gui>()};
        return GetGUIThreadInfo(thread,ref info) ? info.focus : 0;
    }
    internal static void Switch(nint handle,int language)
    {
        nint[] layouts=new nint[64];
        int n=GetKeyboardLayoutList(layouts.Length,layouts);
        for(int i=0;i<n;i++)
            if ((layouts[i].ToInt64()&65535)==language)
            {
                PostMessage(handle,0x50,0,layouts[i]);
                break;
            }
    }

    // INPUT union is sized by MOUSEINPUT (32 bytes on x64, 24 on x86).
    [StructLayout(LayoutKind.Sequential)]
    struct Input { public int type; public Union u; }
    [StructLayout(LayoutKind.Explicit)]
    struct Union
    {
        [FieldOffset(0)] public ushort key;
        [FieldOffset(2)] public ushort scan;
        [FieldOffset(4)] public int flags;
        [FieldOffset(16)] public nint pad;
        [FieldOffset(24)] public nint pad64;
    }
    [DllImport("user32.dll")] static extern uint SendInput(int count,Input[] inputs,int size);
    [DllImport("user32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)] static extern short VkKeyScanExW(char c,nint layout);
    [DllImport("user32.dll")] static extern short GetKeyState(int key);
    internal static string Mapping()
    {
        var layouts=new nint[32];
        int n=GetKeyboardLayoutList(layouts.Length,layouts);
        return string.Join(" | ",layouts.Take(n).Select(h=>$"{h:x} "+
            string.Join(" ","%&?^$#@/".Select(c=>$"{c}={VkKeyScanExW(c,h):x}"))));
    }

    // Keep distinct VK codes for editors that coalesce successive VK_PACKET events.
    internal static bool Replace(int remove,string text,nint layout,bool whole=false,bool selected=false)
    {
        var events=new List<Input>();
        void Key(ushort key,int flags=0,ushort scan=0) =>
            events.Add(new Input {type=1,u=new Union {key=key,flags=flags,scan=scan}});
        bool caps=(GetKeyState(20)&1)!=0;
        // Select the validated suffix and replace it in one ordered input batch.
        // Shift+Left is an extended key. Never erase the source with Backspace.
          if(remove<=0 || text.Length==0 || remove>(selected?256:Burst.Limit)) return false;
          if((selected || whole) ? remove!=text.Length : Math.Abs(remove-text.Length)>Burst.Limit/6) return false;
        if(!selected)
        {
            // For a verified, single-line Firefox query, include its inline completion.
            if(whole) { Key(36,1); Key(36,3); }
            Key(16);
            if(whole) { Key(35,1); Key(35,3); }
            else for(int i=0;i<remove;i++) { Key(37,1); Key(37,3); }
            Key(16,2);
        }
        foreach(char c in text)
        {
            // These punctuation keys have different meanings in US and ЙЦУКЕН.
            int code=c is '/' or '"' ? -1 : VkKeyScanExW(c,layout);
            if(code is <0 or >=512) { Key(0,4,c); Key(0,6,c); continue; }
            ushort vk=(ushort)(code&255);
            bool shift=((code&256)!=0) ^ (char.IsLetter(c) && caps);
            if(shift) Key(16);
            Key(vk);
            Key(vk,2);
            if(shift) Key(16,2);
        }
        return SendInput(events.Count,events.ToArray(),Marshal.SizeOf<Input>())==events.Count;
    }
}
