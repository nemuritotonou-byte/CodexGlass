using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace CodexGlass {
// Optional local foreground enhancement. No screen capture, file output or access to other HWND images.
internal sealed class Clarity : NativeWindow, IDisposable {
    [StructLayout(LayoutKind.Sequential)]
    struct Header { public uint size; public int w,h; public ushort planes,bits; public uint compression,bytes,x,y,used,important; }
    [DllImport("gdi32")] static extern IntPtr CreateCompatibleDC(IntPtr d);
    [DllImport("gdi32")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32")] static extern IntPtr CreateDIBSection(IntPtr dc,ref Header info,int usage,out IntPtr bits,IntPtr section,uint offset);
    [DllImport("gdi32")] static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
    [DllImport("gdi32")] static extern bool DeleteObject(IntPtr obj);
    [DllImport("user32")] static extern bool UpdateLayeredWindow(IntPtr h,IntPtr dst,ref Point pos,ref Size size,IntPtr src,ref Point origin,uint key,ref uint blend,int flags);
    [DllImport("user32")] static extern bool ShowWindow(IntPtr h,int cmd);
    readonly WindowState target;
    readonly WindowFrames source=new WindowFrames();
    readonly int[] histogram=new int[256];
    IntPtr dc,dib,prev,pixels;
    Size dimensions;
    Rectangle last;
    volatile bool stopping;
    internal volatile bool Failed;
    internal volatile int Frames;
    internal volatile int Opacity;
    internal volatile int InkPercent;
    internal Clarity(WindowState state,int opacity) {
        target=state; Opacity=opacity;
        var t=new Thread(Worker) { IsBackground=true,Name="Codex Glass foreground" };
        t.SetApartmentState(ApartmentState.MTA); t.Start();
    }
    void Worker() {
        try {
            if(!target.Usable || stopping) return;
            CreateHandle(new CreateParams { Style=unchecked((int)0x80000000),
                ExStyle=Win.Layered|Win.Transparent|Win.NoActivate|Win.Topmost|0x80 });
            dc=CreateCompatibleDC(IntPtr.Zero);
            if(dc==IntPtr.Zero) throw new InvalidOperationException();
            source.Open(target.Handle);
            int empty=0;
            while(!stopping && target.Alive) {
                Application.DoEvents();
                int op=Opacity;
                if(op==0 || op==100 || !target.Usable) {
                    HideLayer(); Thread.Sleep(45); continue;
                }
                var bounds=Win.Bounds(target.Handle);
                if(bounds!=last) HideLayer();
                if(source.Read(Paint) && !last.IsEmpty) empty=0;
                else if(++empty>100 && Frames==0) throw new TimeoutException();
                if(!stopping && !last.IsEmpty && Win.GetWindow(target.Handle,3)!=Handle) Align();
                Thread.Sleep(29);
            }
        } catch(Exception) { Failed=!stopping; }
        finally {
            HideLayer();
            if(Handle!=IntPtr.Zero) DestroyHandle();
            FreeBitmap();
            if(dc!=IntPtr.Zero) DeleteDC(dc);
            try { source.Dispose(); } catch(Exception) {}
        }
    }
    void HideLayer() {
        if(Handle!=IntPtr.Zero && !last.IsEmpty) ShowWindow(Handle,0);
        last=Rectangle.Empty;
    }
    void Align() {
        var above=Win.GetWindow(target.Handle,3);
        if(above==Handle) return;
        if(above==IntPtr.Zero || (Win.GetWindowLong(above,Win.ExStyle)&Win.Topmost)==0) above=new IntPtr(-1);
        Win.SetWindowPos(Handle,above,0,0,0,0,0x213);
    }
    void FreeBitmap() {
        if(dib!=IntPtr.Zero) { SelectObject(dc,prev); DeleteObject(dib); dib=IntPtr.Zero; pixels=IntPtr.Zero; }
    }
    void Paint(IntPtr data,int pitch,int width,int height) {
        if(stopping || !target.Usable) return;
        Rectangle bounds=Win.Bounds(target.Handle);
        if(bounds.Width!=width || bounds.Height!=height) { HideLayer(); return; }
        if(dimensions!=bounds.Size) {
            FreeBitmap(); dimensions=bounds.Size;
            var info=new Header { size=40,w=width,h=-height,planes=1,bits=32 };
            dib=CreateDIBSection(dc,ref info,0,out pixels,IntPtr.Zero,0);
            if(dib==IntPtr.Zero || pixels==IntPtr.Zero) throw new OutOfMemoryException();
            prev=SelectObject(dc,dib);
            if(prev==IntPtr.Zero) throw new InvalidOperationException();
        }
        int percent=Mask(data,pitch,width,height,pixels,histogram);
        InkPercent=percent;
        if(percent<0 || percent>65 || stopping || !target.Usable || Opacity==0 || Opacity==100) { HideLayer(); return; }
        var pos=bounds.Location; var origin=Point.Empty; uint blend=0x01ff0000;
        if(!UpdateLayeredWindow(Handle,IntPtr.Zero,ref pos,ref dimensions,dc,ref origin,0,ref blend,2))
            throw new InvalidOperationException();
        if(last.IsEmpty) { ShowWindow(Handle,4); Align(); }
        last=bounds;
        Frames++;
    }
    // Estimate the dominant neutral paper tone, retain colored controls and ink.
    // Binary alpha avoids a second blend on the interior of letters. No OCR or content classification.
    internal static unsafe int Mask(IntPtr src,int pitch,int w,int h,IntPtr output,int[] bins) {
        Array.Clear(bins,0,bins.Length);
        int best=0, samples=0;
        for(int y=3;y<h;y+=13) {
            uint* row=(uint*)((byte*)src+y*pitch);
            for(int x=4;x<w;x+=13) {
                uint v=row[x];
                if(v<0xe0000000) continue;
                int g=(int)((v>>8)&255);
                if(Math.Abs((int)(v&255)-g)>25 || Math.Abs((int)((v>>16)&255)-g)>25) continue;
                samples++;
                if(++bins[g]>bins[best]) best=g;
            }
        }
        if(samples<10 || (best>95 && best<160)) return -1;
        int low=Math.Max(0,best-31), high=Math.Min(255,best+31);
        int count=0; uint* dst=(uint*)output;
        for(int y=0;y<h;y++) {
            uint* row=(uint*)((byte*)src+y*pitch);
            for(int x=0;x<w;x++) {
                uint v=row[x];
                int b=(int)(v&255),g=(int)((v>>8)&255),r=(int)((v>>16)&255);
                if(v<0xe0000000 || (g>=low && g<=high && b>=low && b<=high && r>=low && r<=high))
                    *dst++=0;
                else { *dst++=v|0xff000000; count++; }
            }
        }
        return count*100/(w*h);
    }
    public void Dispose() {
        stopping=true;
        var h=Handle;
        if(h!=IntPtr.Zero) Win.PostMessage(h,0x8002,IntPtr.Zero,IntPtr.Zero);
    }
    protected override void WndProc(ref Message m) {
        if(m.Msg==0x8002 && stopping) { HideLayer(); return; }
        base.WndProc(ref m);
    }
}
}
