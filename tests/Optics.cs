using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using CodexGlass;

// Compare only synthetic black/white stripe samples. No image files or other app content.
class Optics {
    [DllImport("user32")] static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32")] static extern int ReleaseDC(IntPtr h,IntPtr dc);
    [DllImport("gdi32")] static extern uint GetPixel(IntPtr dc,int x,int y);
    static void Pump() { for(int n=0;n<32;n++) { Application.DoEvents(); Thread.Sleep(12); } }
    static uint[] Read(Form f) {
        var origin=f.PointToScreen(new Point(24,80));
        var a=new uint[32];
        IntPtr dc=GetDC(IntPtr.Zero);
        try {
            for(int i=0;i<a.Length;i++) {
                var pt=new Point(origin.X+i,origin.Y);
                if(Win.GetAncestor(Win.WindowFromPoint(pt),2)!=f.Handle) throw new Exception("Test pattern obstructed.");
                a[i]=GetPixel(dc,pt.X,pt.Y);
                if(a[i]==0xffffffff) throw new Exception("No display samples");
            }
        } finally { ReleaseDC(IntPtr.Zero,dc); }
        return a;
    }
    static int Matches(uint[] a, uint[] b) {
        int n=0; for(int i=0;i<a.Length;i++) if(a[i]==b[i]) n++;
        return n;
    }
    [STAThread] static int Main() {
        Win.SetProcessDpiAwarenessContext(new IntPtr(-4));
        using(var f=new Form()) using(var top=new Form()) {
            foreach(var form in new[]{f,top}) {
                form.Text="Codex Glass · 对比度测试";
                form.StartPosition=FormStartPosition.Manual;
                form.Bounds=new Rectangle(120,120,340,260);
            }
            f.BackColor=Color.White;
            f.Paint+=delegate(object sender,PaintEventArgs e) {
                for(int i=0;i<250;i+=2) e.Graphics.FillRectangle(Brushes.Black,i,0,1,150);
            };
            f.Show(); Pump();
            var baseline=Read(f);
            for(int n=0;n<32;n++) if(baseline[n]!=(n%2==0 ? 0u : 0xffffffu)) { Console.WriteLine("Pattern not ready"); return 2; }
            top.BackColor=Color.Gray; top.Show(); Pump();
            var state=new WindowState(top.Handle);
            try {
                state.Apply(true,30); Pump(); int mixed=Matches(baseline,Read(f));
                state.Apply(true,0); Pump(); int clear=Matches(baseline,Read(f));
                Console.WriteLine("identical samples at 30%: {0}/32, at 0%: {1}/32",mixed,clear);
                return clear==32 && mixed<32 ? 0 : 3;
            } finally { state.Restore(); }
        }
    }
}
