using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace CodexGlass {
internal sealed class RightGesture {
    bool held;
    internal Point Origin;
    internal bool Intercept(bool down,Point p,bool allowed,out bool toggle) {
        toggle=false;
        if(down) {
            if(!held && allowed) { held=true; Origin=p; }
            return held;
        }
        if(!held) return false;
        held=false;
        toggle=Math.Abs(Origin.X-p.X)<=6 && Math.Abs(Origin.Y-p.Y)<=6;
        return true;
    }
}

internal sealed class Controller {
    internal const int SwitchMessage=0x8001, Emergency=10, Shortcut=11;
    internal WindowState State { get; private set; }
    internal bool Active { get { return State!=null; } }
    internal bool Through { get { return Active && State.Through; } }
    internal bool Backup { get; private set; }
    internal int Normal=85, Pass=30;
    readonly IntPtr owner;
    InputLoop input;
    Clarity layer;
    internal bool Clear, Busy;
    internal bool LayerFailed { get { return layer!=null && layer.Failed; } }
    EventWaitHandle guard;
    internal Controller(IntPtr owner) { this.owner=owner; }

    internal void Start(IntPtr target) {
        if(Active) return;
        if(!Win.IsCodex(Win.Pid(target))) throw new InvalidOperationException("没有找到有效的 Codex 主窗口。");
        var state=new WindowState(target);
        if(!Win.RegisterHotKey(owner,Emergency,0x4003,0x52))
            throw new InvalidOperationException("恢复键 Ctrl + Alt + R 被占用。请先释放此快捷键，再开启穿透。");
        try {
            Backup=Win.RegisterHotKey(owner,Shortcut,0x4003,0x54);
            guard=state.StartGuard();
            State=state;
            Apply(false);
            input=new InputLoop(owner,state);
            input.Start();
        } catch { Stop(); throw; }
    }
    internal bool Stop() {
        Busy=false;
        if(input!=null) { input.Close(); input=null; }
        if(layer!=null) { layer.Dispose(); layer=null; }
        Win.UnregisterHotKey(owner,Emergency);
        if(Backup) Win.UnregisterHotKey(owner,Shortcut);
        Backup=false;
        bool ok=!Active || State.Restore();
        if(guard!=null) {
            if(ok) guard.Set();
            guard.Dispose(); guard=null;
        }
        State=null;
        return ok;
    }
    internal void Apply(bool pass) {
        if(!Active) return;
        int opacity=pass ? Pass : Normal;
        State.Apply(pass,opacity);
        if(Clear && opacity>0 && opacity<100) {
            if(layer==null) layer=new Clarity(State,opacity);
            else layer.Opacity=opacity;
        } else if(layer!=null) { layer.Dispose(); layer=null; }
    }
    internal void Refresh() { Apply(Through); }

    sealed class InputLoop {
    readonly IntPtr owner;
    readonly WindowState State;
    readonly RightGesture gesture=new RightGesture();
    readonly Win.MouseProc mouse;
    readonly Thread thread;
    readonly ManualResetEventSlim ready=new ManualResetEventSlim();
    IntPtr hook;
    uint id;
    volatile bool closed;
    internal InputLoop(IntPtr h,WindowState state) {
        owner=h; State=state; mouse=Mouse;
        thread=new Thread(Run) { IsBackground=true,Name="Codex Glass mouse" };
    }
    internal void Start() {
        thread.Start();
        if(!ready.Wait(1500) || hook==IntPtr.Zero) throw new InvalidOperationException("无法启用右键切换。");
    }
    void Run() {
        id=Win.GetCurrentThreadId();
        hook=Win.SetWindowsHookEx(14,mouse,Win.GetModuleHandle(null),0);
        ready.Set();
        try { if(!closed && hook!=IntPtr.Zero) Application.Run(); }
        finally { if(hook!=IntPtr.Zero) Win.UnhookWindowsHookEx(hook); }
    }
    internal void Close() {
        closed=true;
        if(id!=0 && thread.IsAlive) Win.PostThreadMessage(id,0x12,IntPtr.Zero,IntPtr.Zero);
    }
    static bool Pressed(int key) { return Win.GetAsyncKeyState(key)<0; }
    IntPtr Mouse(int code,IntPtr message,IntPtr data) {
        int msg=message.ToInt32();
        if(code>=0 && (msg==0x204 || msg==0x205) && !closed) {
            try {
                Point p=new Point(Marshal.ReadInt32(data),Marshal.ReadInt32(data,4));
                bool down=msg==0x204, toggle;
                bool allowed=down && !Pressed(0x10) && !Pressed(0x11) && !Pressed(0x12) &&
                    !Pressed(1) && !Pressed(4) && State.FastHit(p);
                if(gesture.Intercept(down,p,allowed,out toggle)) {
                    if(toggle) Win.PostMessage(owner,SwitchMessage,new IntPtr(gesture.Origin.X),new IntPtr(gesture.Origin.Y));
                    return new IntPtr(1);
                }
            } catch { /* Always let unrelated input through. */ }
        }
        return Win.CallNextHookEx(hook,code,message,data);
    }
    }

    // Called from the UI message loop after the complete right-button gesture.
    internal async Task<string> Toggle(Point pt,bool hotkey) {
        if(Busy) return null;
        if(!Active || !State.Usable) return "请先恢复 Codex 主窗口或关闭弹窗";
        if(!hotkey && !State.Covers(pt)) return null;
        bool toPass=!Through;
        if(toPass && !Win.Bounds(State.Handle).Contains(pt))
            return "请把鼠标移到 Codex 范围内";
        IntPtr previous=Win.GetForegroundWindow();
        var session=State;
        Busy=true;
        try {
        Apply(toPass);
        IntPtr dest=toPass ? State.TargetBelow(pt) : State.Handle;
        if(dest==IntPtr.Zero) {
            Apply(!toPass);
            return "此处没有可操作的下层窗口";
        }
        if(!await WindowState.Confirm(dest,delegate { return State==session; })) {
            if(State!=session) return null;
            Apply(!toPass);
            if(Win.GetForegroundWindow()==IntPtr.Zero || Win.GetForegroundWindow()==dest)
                WindowState.Focus(previous);
            return Backup ? "焦点切换未成功，已撤销。请试 Ctrl + Alt + T" : "焦点切换未成功，已撤销";
        }
        return null;
        } finally { if(State==session) Busy=false; }
    }
}
}
