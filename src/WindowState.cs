using System;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace CodexGlass {
internal sealed class WindowState {
    internal readonly IntPtr Handle;
    internal readonly int Pid;
    readonly bool wasTop;
    readonly bool wasLayer;
    readonly uint oldKey, oldFlags;
    readonly byte oldAlpha;
    internal volatile bool Through;
    internal bool Alive { get { return Win.IsWindow(Handle) && Win.Pid(Handle)==Pid; } }
    internal bool Usable { get { return Alive && Win.IsWindowEnabled(Handle) && Win.Visible(Handle); } }

    internal WindowState(IntPtr h) {
        Handle=h; Pid=Win.Pid(h);
        int style=Win.GetWindowLong(h,Win.ExStyle);
        wasTop=(style & Win.Topmost)!=0;
        wasLayer=(style & Win.Layered)!=0;
        if(!Usable || (style & (Win.Transparent|Win.NoActivate))!=0)
            throw new InvalidOperationException("请先显示 Codex 主窗口，关闭弹窗或其他穿透工具。");
        if(wasLayer && (!Win.GetLayeredWindowAttributes(h,out oldKey,out oldAlpha,out oldFlags) || oldFlags==0))
            throw new InvalidOperationException("无法读取窗口原有的分层属性，已取消启用。");
    }
    WindowState(string[] argv) {
        Handle=new IntPtr(long.Parse(argv[2])); Pid=int.Parse(argv[3]);
        wasTop=argv[4]=="1"; wasLayer=argv[5]=="1";
        oldKey=uint.Parse(argv[6]); oldAlpha=byte.Parse(argv[7]); oldFlags=uint.Parse(argv[8]);
    }
    internal static byte Alpha(int percent) {
        return (byte)((Math.Max(0,Math.Min(percent,100))*255+50)/100);
    }
    bool Style(int bits) {
        if(!Alive) return false;
        int current=Win.GetWindowLong(Handle,Win.ExStyle);
        int next=(current & ~Win.Managed) | bits;
        if(current!=next) Win.SetWindowLong(Handle,Win.ExStyle,next);
        return (Win.GetWindowLong(Handle,Win.ExStyle)&Win.Managed)==bits;
    }
    bool Pin(bool top) {
        if(!Alive) return false;
        if(((Win.GetWindowLong(Handle,Win.ExStyle)&Win.Topmost)!=0)==top) return true;
        // Keep position, size, owner order and keyboard activation unchanged.
        return Win.SetWindowPos(Handle,new IntPtr(top ? -1 : -2),0,0,0,0,0x213);
    }
    internal void Apply(bool pass,int opacity) {
        if(!Style(Win.Layered | (pass ? Win.Transparent | Win.NoActivate : 0)) ||
           !Win.SetLayeredWindowAttributes(Handle,oldKey,Alpha(pass ? opacity : Math.Max(10,opacity)),oldFlags|2) || !Pin(true))
            throw new InvalidOperationException("Windows 拒绝调整窗口。请检查 Codex 与助手是否以相同权限运行。");
        Through=pass;
    }
    internal bool Restore() {
        if(!Alive) return true;
        bool style=Style(wasLayer ? Win.Layered : 0);
        bool alpha=!wasLayer || Win.SetLayeredWindowAttributes(Handle,oldKey,oldAlpha,oldFlags);
        bool pin=Pin(wasTop);
        Through=false;
        return style && alpha && pin;
    }
    // Check the real topmost band. WindowFromPoint alone skips our window in pass-through mode.
    internal bool FastHit(Point pt) {
        Win.RECT r;
        if(!Alive || !Win.IsWindowVisible(Handle) || Win.IsIconic(Handle) || !Win.IsWindowEnabled(Handle) ||
           !Win.GetWindowRect(Handle,out r) || !r.Area.Contains(pt)) return false;
        if(!Through) return Win.GetAncestor(Win.WindowFromPoint(pt),2)==Handle;
        // No DWM calls in the hook for ordinary movement or windows outside the point.
        IntPtr above=Win.GetWindow(Handle,3);
        for(int n=0;above!=IntPtr.Zero && n<128;n++,above=Win.GetWindow(above,3)) {
            if(!Win.IsWindowVisible(above) || !Win.GetWindowRect(above,out r) || !r.Area.Contains(pt)) continue;
            if((Win.GetWindowLong(above,Win.ExStyle)&Win.Transparent)==0 && Win.Visible(above)) return false;
        }
        return above==IntPtr.Zero && Win.Visible(Handle);
    }
    internal bool Covers(Point pt) {
        if(!Usable || !Win.Bounds(Handle).Contains(pt)) return false;
        if(!Through) return Win.GetAncestor(Win.WindowFromPoint(pt),2)==Handle;
        IntPtr above=Win.GetWindow(Handle,3); // GW_HWNDPREV
        for(int i=0;above!=IntPtr.Zero && i<128;i++,above=Win.GetWindow(above,3)) {
            if(!Win.IsWindowVisible(above) || (Win.GetWindowLong(above,Win.ExStyle)&Win.Transparent)!=0) continue;
            if(Win.Bounds(above).Contains(pt) && Win.Visible(above)) return false;
        }
        return above==IntPtr.Zero;
    }
    internal IntPtr TargetBelow(Point pt) {
        IntPtr h=Win.GetAncestor(Win.WindowFromPoint(pt),2);
        if(h==IntPtr.Zero || h==Handle || Win.GetAncestor(h,3)==Handle || !Win.Visible(h)) return IntPtr.Zero;
        return h;
    }
    internal static bool Focus(IntPtr h) {
        if(h==IntPtr.Zero || !Win.IsWindowEnabled(h)) return false;
        IntPtr before=Win.GetForegroundWindow();
        if(before==h && Win.HasFocus(h)) return true;
        if(Win.IsHungAppWindow(h)) return false;
        if(!Win.SetForegroundWindow(h) && before!=IntPtr.Zero && Win.GetForegroundWindow()==before &&
           !Win.IsHungAppWindow(before)) {
            // Only share focus state for this explicit switch. Do not synthesize clicks or keystrokes.
            int pid;
            uint other=Win.GetWindowThreadProcessId(before,out pid), mine=Win.GetCurrentThreadId();
            uint dest=Win.GetWindowThreadProcessId(h,out pid);
            bool linked=other!=0 && other!=mine && Win.AttachThreadInput(mine,other,true);
            bool receiving=false;
            try {
                if(Win.GetForegroundWindow()==before && !Win.SetForegroundWindow(h) && Win.GetForegroundWindow()==before) {
                    receiving=dest!=0 && dest!=mine && dest!=other && Win.AttachThreadInput(mine,dest,true);
                    Win.SetForegroundWindow(h);
                    if(Win.GetForegroundWindow()!=h && (receiving || dest==mine)) Win.SetActiveWindow(h);
                }
            } finally {
                if(receiving) Win.AttachThreadInput(mine,dest,false);
                if(linked) Win.AttachThreadInput(mine,other,false);
            }
        }
        return Win.HasFocus(h);
    }
    internal static async Task<bool> Confirm(IntPtr h,Func<bool> current) {
        if(h==IntPtr.Zero || !Win.IsWindowEnabled(h) || Win.IsHungAppWindow(h)) return false;
        int pid=Win.Pid(h);
        var from=Win.GetForegroundWindow();
        if(Focus(h)) return true;
        // Foreground handoff is asynchronous. Never block the input pump or reclaim focus
        // if a third application has been activated while we were waiting.
        for(int i=0;i<10;i++) {
            await Task.Delay(i<3 ? 5 : 16);
            if(!current() || Win.Pid(h)!=pid || !Win.IsWindowEnabled(h)) return false;
            if(Win.HasFocus(h)) return true;
            var fg=Win.GetForegroundWindow();
            if(fg!=IntPtr.Zero && fg!=from && fg!=h) return false;
            if(fg==IntPtr.Zero) Win.SetForegroundWindow(h);
            else if(i==2 && fg==from && Focus(h)) return true;
        }
        return Win.HasFocus(h);
    }

    // The guard owns only a snapshot, never an input hook. It repairs the original window on parent failure.
    internal EventWaitHandle StartGuard() {
        string name=@"Local\CodexGlass_"+Guid.NewGuid().ToString("N");
        var stop=new EventWaitHandle(false,EventResetMode.ManualReset,name);
        try {
            using(var ready=new EventWaitHandle(false,EventResetMode.ManualReset,name+"_ready")) {
                var args=String.Format(CultureInfo.InvariantCulture,"--guard {0} {1} {2} {3} {4} {5} {6} {7} {8}",
                    Process.GetCurrentProcess().Id,Handle.ToInt64(),Pid,wasTop ? 1 : 0,wasLayer ? 1 : 0,oldKey,oldAlpha,oldFlags,name);
                using(var guard=Process.Start(new ProcessStartInfo(Application.ExecutablePath,args) { UseShellExecute=false,CreateNoWindow=true })) {
                    if(!ready.WaitOne(4000)) throw new InvalidOperationException("未能启动恢复助手，窗口保持原状。");
                }
            }
            return stop;
        } catch { stop.Set(); stop.Dispose(); throw; }
    }
    internal static void Guard(string[] argv) {
        try {
            if(argv.Length!=10) return;
            var state=new WindowState(argv);
            if(!state.Alive || !Win.IsCodex(state.Pid)) return;
            using(var parent=Process.GetProcessById(int.Parse(argv[1])))
            using(var stop=EventWaitHandle.OpenExisting(argv[9]))
            using(var ready=EventWaitHandle.OpenExisting(argv[9]+"_ready")) {
                if(!String.Equals(parent.MainModule.FileName,Application.ExecutablePath,StringComparison.OrdinalIgnoreCase)) return;
                ready.Set();
                while(!stop.WaitOne(250)) {
                    if(parent.HasExited) { state.Restore(); return; }
                }
            }
        } catch(Exception) { /* A closed parent or a cancelled startup needs no dialog. */ }
    }
}
}
