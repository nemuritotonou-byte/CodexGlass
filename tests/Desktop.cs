using System;
using System.Drawing;
using System.Windows.Forms;
using System.Threading;
using System.Diagnostics;
using System.Runtime.InteropServices;
using CodexGlass;

// Opt-in integration check. No simulated user input, screenshots, or reading from application content.
class DesktopCheck {
    [DllImport("user32")] static extern bool SetProp(IntPtr h,string name,IntPtr val);
    [DllImport("user32")] static extern IntPtr GetProp(IntPtr h,string name);
    static string Toggle(Controller c, Point pt) {
        var watch=Stopwatch.StartNew();
        var job=c.Toggle(pt,false);
        while(!job.IsCompleted && watch.ElapsedMilliseconds<1500) { Application.DoEvents(); Thread.Sleep(1); }
        if(!job.IsCompleted) throw new TimeoutException();
        Console.WriteLine("transition ms "+watch.ElapsedMilliseconds);
        return job.Result;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Info {
        public uint size, flags;
        public IntPtr active,focus,capture,menu,move,caret;
        public Win.RECT caretRect;
    }
    [DllImport("user32")] static extern bool GetGUIThreadInfo(uint thread,ref Info info);
    static bool Keyboard(IntPtr expected) {
        Info v=new Info();
        v.size=(uint)Marshal.SizeOf(v);
        return GetGUIThreadInfo(0,ref v) && v.active==expected && Win.GetAncestor(v.focus,2)==expected;
    }
    static void Pump() { for(int i=0;i<5;i++) { Application.DoEvents(); Thread.Sleep(12); } }
    [STAThread]
    static int Main(string[] args) {
        Win.SetProcessDpiAwarenessContext(new IntPtr(-4));
        if(args.Length>0 && args[0]=="--guard") { WindowState.Guard(args); return 0; }
        if(args.Length==3 && args[0]=="--probe") {
            using(var sound=new SilentAudio()) using(var f=new Form()) {
                f.Text="Codex Glass 测试"; f.StartPosition=FormStartPosition.Manual;
                f.Bounds=new Rectangle(int.Parse(args[1])-120,int.Parse(args[2])-60,240,120);
                sound.Start();
                var meter=new System.Windows.Forms.Timer { Interval=25 };
                meter.Tick+=delegate {
                    SetProp(f.Handle,"CgTestTime",new IntPtr(sound.Position()));
                    SetProp(f.Handle,"CgTestStable",new IntPtr(sound.Stable() ? 1 : 0));
                }; meter.Start();
                var timeout=new System.Windows.Forms.Timer { Interval=12000 };
                timeout.Tick+=delegate { f.Close(); }; timeout.Start();
                Application.Run(f);
            }
            return 0;
        }
        if(args.Length!=1 || args[0]!="--test-codex") return 2;
        var target=Win.Candidates().Find(Win.Visible);
        if(target==IntPtr.Zero) return 3;
        var initial=Win.GetForegroundWindow();
        int style=Win.GetWindowLong(target,Win.ExStyle);
        var r=Win.Bounds(target);
        var p=new Point(r.Left+r.Width/2,r.Top+r.Height/2);
        using(var probe=Process.Start(new ProcessStartInfo(Application.ExecutablePath,"--probe "+p.X+" "+p.Y) { UseShellExecute=false, CreateNoWindow=true })) using(var host=new Form()) {
            var c=new Controller(host.Handle);
            try {
                for(int i=0;i<30 && probe.MainWindowHandle==IntPtr.Zero;i++) { Pump(); probe.Refresh(); }
                var bh=probe.MainWindowHandle;
                if(bh==IntPtr.Zero) return 8;
                int old=Win.GetWindowLong(bh,Win.ExStyle);
                Rectangle bounds=Win.Bounds(bh);
                c.Clear=true; c.Start(target);
                WindowState.Focus(target);
                Pump();
                Console.WriteLine("armed={0} hit={1} focused={2} backup={3}",c.Active,c.State.Covers(p),Win.GetForegroundWindow()==target,c.Backup);
                uint key,flags; byte alpha;
                Console.WriteLine("alphaOK={0}",Win.GetLayeredWindowAttributes(target,out key,out alpha,out flags) && alpha==217);
                c.State.Apply(true,30);
                Console.WriteLine("target is probe={0} hitClass={1} targetNull={2}",c.State.TargetBelow(p)==bh,Win.Class(Win.WindowFromPoint(p)),c.State.TargetBelow(p)==IntPtr.Zero);
                if(c.State.TargetBelow(p)!=bh) return 9;
                c.State.Apply(false,85);
                for(int i=0;i<6;i++) {
                    c.Pass=i<4 ? 30 : 0;
                    var result=Toggle(c,p); Pump();
                    var stamp=GetProp(bh,"CgTestTime").ToInt64(); Pump(); Pump();
                    Console.WriteLine("stream clock ms {0} -> {1}",stamp,GetProp(bh,"CgTestTime").ToInt64());
                    Console.WriteLine("audio advancing={0} volumeStable={1} geometryAndStyle={2} layerFailed={3}",GetProp(bh,"CgTestTime").ToInt64()>stamp,GetProp(bh,"CgTestStable").ToInt64()==1,Win.GetWindowLong(bh,Win.ExStyle)==old && Win.Bounds(bh)==bounds,c.LayerFailed);
                    Console.WriteLine("pass={0} below={1} focused={2} warning={3} returnHit={4} keyboard={5}",c.Through,c.State.TargetBelow(p)==bh,Win.GetForegroundWindow()==bh,result!=null,c.State.Covers(p),Keyboard(bh));
                    if(!c.Through || !Keyboard(bh)) return 4;
                    result=Toggle(c,p); Pump();
                    Console.WriteLine("normal={0} focused={1} warning={2} keyboard={3}",!c.Through,Win.GetForegroundWindow()==target,result!=null,Keyboard(target));
                    if(c.Through || !Keyboard(target)) return 7;
                }
                return !c.Through && Win.GetForegroundWindow()==target ? 0 : 5;
            } catch(Exception e) { Console.WriteLine(e.Message); return 6; }
            finally {
                Console.WriteLine("restored={0}",c.Stop() && style==Win.GetWindowLong(target,Win.ExStyle));
                if(!probe.HasExited) probe.CloseMainWindow();
                if(Win.IsWindow(initial)) Win.SetForegroundWindow(initial);
            }
        }
    }
}
