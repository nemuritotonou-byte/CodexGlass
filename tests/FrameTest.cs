using CodexGlass;
using System;
using System.Windows.Forms;
using System.Drawing;
using System.Threading;
class FrameTest {
 [STAThread] static int Main(string[] args) {
    Win.SetProcessDpiAwarenessContext(new IntPtr(-4));
    try {
        using(var f=new Form()) {
            f.BackColor=Color.White; f.Width=500; f.Height=240;
            f.Text="Codex Glass · 图层测试";
            f.Paint+=delegate(object sender,PaintEventArgs e) {
                e.Graphics.FillRectangle(Brushes.Black,50,50,140,70);
                e.Graphics.FillRectangle(Brushes.Blue,250,50,140,70);
            };
            f.Show(); Application.DoEvents();
            var h=f.Handle;
            if(args.Length>0 && args[0]=="--codex") {
                f.Hide(); h=Win.Candidates().Find(Win.Visible); if(h==IntPtr.Zero) return 2;
            } else f.Opacity=.43;
            var r=Win.Bounds(h); Console.WriteLine("bounds "+r.Size);
            using(var source=new WindowFrames()) {
            source.Open(h);
            for(int i=0;i<90;i++) {
                Thread.Sleep(25); Application.DoEvents();
                if(source.Read(delegate(IntPtr bits,int pitch,int w,int height) {
                    Console.WriteLine("frame "+w+" x "+height);
                    if(args.Length==0) foreach(int x in new int[]{100,300,400}) Console.WriteLine(System.Runtime.InteropServices.Marshal.ReadInt32(bits,pitch*100+4*x).ToString("X8"));
                })) break;
                if(i==89) return 3;
            }
            }
            return CheckLayer(h);
        }
    } catch(Exception ex) { Console.WriteLine(ex.GetType()+" "+ex.Message+" "+ex.StackTrace); return 1; }
 }
 static int CheckLayer(IntPtr h) {
    using(var layer=new Clarity(new WindowState(h),43)) {
        for(int i=0;i<120 && layer.Frames<4 && !layer.Failed;i++) { Application.DoEvents(); Thread.Sleep(20); }
        Console.WriteLine("layer frames="+layer.Frames+" ink%="+layer.InkPercent+" failed="+layer.Failed+" hit="+(Win.GetAncestor(Win.WindowFromPoint(new Point(Win.Bounds(h).Left+110,Win.Bounds(h).Top+100)),2)==h));
        return layer.Frames>0 && !layer.Failed ? 0 : 4;
    }
 }
}
