using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Runtime.InteropServices;
using System.Drawing;
using System.IO;

[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
[assembly: System.Reflection.AssemblyVersion("0.2.0.0")]
[assembly: System.Reflection.AssemblyProduct("Codex Glass")]
namespace CodexGlass {
internal static class Win {
    internal const int ExStyle = -20, Layered = 0x80000, Transparent = 0x20, Topmost = 8, NoActivate = 0x08000000;
    internal const int Managed = Layered | Transparent | NoActivate;
    internal static readonly IntPtr Zero = IntPtr.Zero;
    [StructLayout(LayoutKind.Sequential)]
    internal struct RECT {
        public int Left, Top, Right, Bottom;
        public Rectangle Area { get { return Rectangle.FromLTRB(Left, Top, Right, Bottom); } }
    }
    internal delegate bool Visitor(IntPtr h, IntPtr data);
    [StructLayout(LayoutKind.Sequential)]
    struct GuiInfo {
        internal uint size, flags;
        internal IntPtr active, focus, capture, menu, move, caret;
        internal RECT caretRect;
    }
    [DllImport("user32")] static extern bool GetGUIThreadInfo(uint thread,ref GuiInfo info);
    internal static bool HasFocus(IntPtr expected) {
        if(expected==Zero || GetForegroundWindow()!=expected) return false;
        GuiInfo info=new GuiInfo();
        info.size=(uint)Marshal.SizeOf(info);
        // Some applications have no focused control until the user selects a field.
        return GetGUIThreadInfo(0,ref info) && info.active==expected &&
            (info.focus==Zero || GetAncestor(info.focus,2)==expected);
    }
    internal delegate IntPtr MouseProc(int code, IntPtr msg, IntPtr data);
    [DllImport("user32")] internal static extern bool EnumWindows(Visitor callback, IntPtr data);
    [DllImport("user32")] internal static extern bool IsWindow(IntPtr h);
    [DllImport("user32")] internal static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32")] internal static extern bool IsIconic(IntPtr h);
    [DllImport("user32")] internal static extern bool IsWindowEnabled(IntPtr h);
    [DllImport("user32")] internal static extern bool GetWindowRect(IntPtr h, out RECT rect);
    [DllImport("user32")] internal static extern int GetWindowLong(IntPtr h, int index);
    [DllImport("user32", SetLastError=true)] internal static extern int SetWindowLong(IntPtr h, int index, int value);
    [DllImport("user32", SetLastError=true)] internal static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32", SetLastError=true)] internal static extern bool SetLayeredWindowAttributes(IntPtr h, uint key, byte alpha, uint flags);
    [DllImport("user32")] internal static extern bool GetLayeredWindowAttributes(IntPtr h, out uint key, out byte alpha, out uint flags);
    [DllImport("user32")] internal static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32")] internal static extern IntPtr SetActiveWindow(IntPtr h);
    [DllImport("user32")] internal static extern bool IsHungAppWindow(IntPtr h);
    [DllImport("user32")] internal static extern bool AttachThreadInput(uint source, uint target, bool attach);
    [DllImport("kernel32")] internal static extern uint GetCurrentThreadId();
    [DllImport("user32")] internal static extern IntPtr GetForegroundWindow();
    [DllImport("user32")] internal static extern IntPtr WindowFromPoint(Point pt);
    [DllImport("user32")] internal static extern IntPtr GetAncestor(IntPtr h, int type);
    [DllImport("user32")] internal static extern IntPtr GetWindow(IntPtr h, int cmd);
    [DllImport("user32")] internal static extern uint GetWindowThreadProcessId(IntPtr h, out int pid);
    [DllImport("user32",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder name, int n);
    [DllImport("user32")] internal static extern short GetAsyncKeyState(int vk);
    [DllImport("user32",SetLastError=true)] internal static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint vk);
    [DllImport("user32")] internal static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32",SetLastError=true)] internal static extern IntPtr SetWindowsHookEx(int type, MouseProc proc, IntPtr module, uint thread);
    [DllImport("user32")] internal static extern bool UnhookWindowsHookEx(IntPtr hook);
    [DllImport("user32")] internal static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr msg, IntPtr data);
    [DllImport("user32")] internal static extern bool PostMessage(IntPtr h, int msg, IntPtr a, IntPtr b);
    [DllImport("user32")] internal static extern bool PostThreadMessage(uint thread,int msg,IntPtr a,IntPtr b);
    [DllImport("kernel32",CharSet=CharSet.Unicode)] internal static extern IntPtr GetModuleHandle(string module);
    [DllImport("user32")] internal static extern bool SetProcessDpiAwarenessContext(IntPtr value);
    [DllImport("dwmapi")] static extern int DwmGetWindowAttribute(IntPtr h, int attr, out int val, int len);
    [DllImport("dwmapi")] static extern int DwmGetWindowAttribute(IntPtr h, int attr, out RECT val, int len);
    [DllImport("kernel32")] static extern IntPtr OpenProcess(int access,bool inherit,int pid);
    [DllImport("kernel32")] static extern bool CloseHandle(IntPtr handle);
    [DllImport("kernel32",CharSet=CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr p, int flags, StringBuilder path, ref int size);

    internal static int Pid(IntPtr h) { int pid; GetWindowThreadProcessId(h, out pid); return pid; }
    internal static string Class(IntPtr h) {
        var s = new StringBuilder(256); GetClassName(h,s,s.Capacity); return s.ToString();
    }
    internal static string ImagePath(int pid) {
        var p = OpenProcess(0x1000,false,pid);
        if(p == Zero) return "";
        try {
            var name = new StringBuilder(1024); int n = name.Capacity;
            return QueryFullProcessImageName(p,0,name,ref n) ? name.ToString() : "";
        } finally { CloseHandle(p); }
    }
    internal static Rectangle Bounds(IntPtr h) {
        RECT r;
        if(DwmGetWindowAttribute(h,9,out r,16) != 0 && !GetWindowRect(h,out r)) return Rectangle.Empty;
        return r.Area;
    }
    internal static bool Visible(IntPtr h) {
        int cloaked;
        return IsWindowVisible(h) && !IsIconic(h) && (DwmGetWindowAttribute(h,14,out cloaked,4) != 0 || cloaked == 0);
    }
    internal static bool IsCodex(int pid) {
        var path = ImagePath(pid);
        var file = Path.GetFileName(path);
        return path.IndexOf(@"\WindowsApps\OpenAI.Codex_",StringComparison.OrdinalIgnoreCase) >= 0 &&
            (String.Equals(file,"ChatGPT.exe",StringComparison.OrdinalIgnoreCase) ||
             String.Equals(file,"Codex.exe",StringComparison.OrdinalIgnoreCase));
    }
    internal static List<IntPtr> Candidates() {
        var result = new List<IntPtr>();
        var ids = new HashSet<int>();
        foreach(var name in new[]{"ChatGPT","Codex"})
            foreach(var p in Process.GetProcessesByName(name)) using(p) { if(IsCodex(p.Id)) ids.Add(p.Id); }
        EnumWindows(delegate(IntPtr h, IntPtr _) {
            if(IsWindowVisible(h) && ids.Contains(Pid(h)) && GetWindow(h,4)==Zero &&
               (GetWindowLong(h,ExStyle) & (0x80|NoActivate))==0 &&
               (GetWindowLong(h,-16) & 0x40000)!=0 && Class(h).StartsWith("Chrome_WidgetWin")) result.Add(h);
            return true;
        },Zero);
        return result;
    }
    internal static string Inspect() {
        var report = new StringBuilder();
        foreach(var h in Candidates()) {
            uint key,flags; byte a;
            bool has=GetLayeredWindowAttributes(h,out key,out a,out flags);
            report.AppendFormat("class={0} style={1:X} ex={2:X} bounds={3} layer={4} alpha={5} flags={6} visible={7}\r\n",
                Class(h),GetWindowLong(h,-16),GetWindowLong(h,ExStyle),Bounds(h),has,a,flags,Visible(h));
        }
        return report.Length==0 ? "No candidate" : report.ToString();
    }
}
}
