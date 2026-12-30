using System;
using System.Drawing;
using System.Windows.Forms;
using CodexGlass;
using System.Threading;
class Smoke {
    static void Check(bool ok,string name) {
        if(!ok) { Console.Error.WriteLine("FAIL "+name); throw new Exception(name); }
        Console.WriteLine("PASS "+name);
    }
    static void Pump() { for(int i=0;i<8;i++) { Application.DoEvents(); Thread.Sleep(10); } }
    static bool FocusForm(Form form) {
        var pending=WindowState.Confirm(form.Handle,delegate { return !form.IsDisposed; });
        while(!pending.IsCompleted) { Application.DoEvents(); Thread.Sleep(1); }
        return pending.Result && Win.HasFocus(form.Handle);
    }
    [STAThread]
    static void Main() {
        Win.SetProcessDpiAwarenessContext(new IntPtr(-4));
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        using(var request=new EventWaitHandle(false,EventResetMode.AutoReset))
        using(var panel=new CodexGlass.Panel(request)) {
            IntPtr before=panel.Handle;
            panel.Show(); Pump();
            using(var bmp=new Bitmap(panel.Width,panel.Height)) {
                panel.DrawToBitmap(bmp,new Rectangle(0,0,panel.Width,panel.Height));
                bmp.Save(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Panel.png"));
            }
            panel.Hide(); Pump();
            Check(panel.Handle==before,"panel handle stable across tray cycle");
            panel.Close();
        }
        var g=new RightGesture();
        var p=new Point(-120,200);
        bool t;
        Check(!g.Intercept(true,p,false,out t) && !g.Intercept(false,p,false,out t) && !t,"outside / shift-right intact");
        Check(g.Intercept(true,p,true,out t) && !t && g.Intercept(false,p,false,out t) && t && !g.Intercept(false,p,false,out t),"once per right click");
        Check(g.Intercept(true,p,true,out t) && g.Intercept(false,new Point(20,30),false,out t) && !t,"right drag cancelled");
        Check(WindowState.Alpha(85)==217 && WindowState.Alpha(30)==77 && WindowState.Alpha(100)==255,"opacity conversion");
        Check(WindowState.Alpha(0)==0,"unobscured pass-through");
        CheckMask();
        using(var back=new Form()) using(var other=new Form()) using(var front=new Form()) {
            back.Text=other.Text=front.Text="Codex Glass test";
            foreach(var f in new[]{back,other,front}) {
                f.StartPosition=FormStartPosition.Manual;
                f.Bounds=new Rectangle(30,30,240,180);
                f.Show();
            }
            other.Left=270; front.Width=480;
            // Keep unrelated desktop windows from interleaving with the test stack.
            back.TopMost=true; other.TopMost=true;
            Pump();
            var a=new Point(140,100); var b=new Point(350,100);
            int old=Win.GetWindowLong(front.Handle,Win.ExStyle);
            var w=new WindowState(front.Handle);
            try {
                w.Apply(false,85); Pump();
                byte alpha; uint flags,key;
                Check(Win.GetLayeredWindowAttributes(front.Handle,out key,out alpha,out flags) && alpha==217,"normal alpha 85%");
                Check(w.Covers(a) && w.Covers(b) && !w.Covers(new Point(-400,-400)),"Codex hit-test and scope");
                w.Apply(true,30); Pump();
                Check(Win.GetLayeredWindowAttributes(front.Handle,out key,out alpha,out flags) && alpha==77,"pass-through alpha 30%");
                Check(w.Covers(a) && w.Covers(b),"reverse gesture available");
                Check(w.TargetBelow(a)==back.Handle && w.TargetBelow(b)==other.Handle,"two independent lower windows");
                w.Apply(true,0);
                Check(w.FastHit(a) && w.Covers(a) && w.TargetBelow(b)==other.Handle && Win.GetLayeredWindowAttributes(front.Handle,out key,out alpha,out flags) && alpha==0,"0% remains reversible");
                Check(FocusForm(back),"focus lower window");
                w.Apply(false,85); Pump();
                Check(FocusForm(front),"return to upper window");
                for(int i=0;i<100;i++) {
                    w.Apply(true,18); if(w.TargetBelow(a)!=back.Handle) throw new Exception("pass "+i);
                    w.Apply(false,92); if(!w.Covers(b)) throw new Exception("return "+i);
                }
                Check(true,"100 round trips");
            } finally { w.Restore(); }
            Check(Win.GetWindowLong(front.Handle,Win.ExStyle)==old,"restore original style and pin");
        }
    }
    static unsafe void CheckMask() {
        var src=new uint[130*130]; var dst=new uint[src.Length];
        foreach(var paper in new uint[]{0xffffffff,0xff121212}) {
            for(int i=0;i<src.Length;i++) src[i]=paper;
            src[2]=paper==0xffffffff ? 0xff101010 : 0xfffafafa;
            src[3]=0xff1688ff;
            fixed(uint* a=src,b=dst) {
                Clarity.Mask((IntPtr)a,520,130,130,(IntPtr)b,new int[256]);
            }
            Check(dst[0]==0 && dst[2]==src[2] && dst[3]==src[3],"clear paper, retain text and button pixels");
        }
    }
}
