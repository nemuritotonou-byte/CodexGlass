using System;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;

namespace CodexGlass {
// Capture only the selected HWND. Direct3D functions use x64 COM slot numbers from d3d11.h.
internal sealed class WindowFrames : IDisposable {
    [ComImport, Guid("3628E81B-3CAC-4C60-B7F4-23CE0E0C3356"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IItemInterop { IntPtr CreateForWindow(IntPtr h,ref Guid iid); }
    [ComImport, Guid("A9B3D012-3DF2-4EE3-B8D1-8695F457D3C1"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAccess { IntPtr GetInterface(ref Guid id); }
    [StructLayout(LayoutKind.Sequential)] struct Desc {
        internal uint width,height,levels,array,format,samples,quality,usage,bind,cpu,misc;
    }
    [StructLayout(LayoutKind.Sequential)] struct Mapped { internal IntPtr data; internal uint pitch,depth; }
    [DllImport("d3d11.dll")] static extern int D3D11CreateDevice(IntPtr adapter,int type,IntPtr module,
        uint flags,IntPtr levels,uint count,uint version,out IntPtr device,out int level,out IntPtr context);
    [DllImport("d3d11.dll")] static extern int CreateDirect3D11DeviceFromDXGIDevice(IntPtr dxgi,out IntPtr device);
    delegate void Describe(IntPtr tex,out Desc desc);
    delegate int Allocate(IntPtr dev,ref Desc desc,IntPtr init,out IntPtr tex);
    delegate void Copy(IntPtr ctx,IntPtr dst,IntPtr src);
    delegate int Map(IntPtr ctx,IntPtr tex,uint sub,uint mode,uint flags,out Mapped map);
    delegate void Unmap(IntPtr ctx,IntPtr tex,uint sub);
    static T Method<T>(IntPtr obj,int slot) where T:class {
        return (T)(object)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(Marshal.ReadIntPtr(obj),slot*IntPtr.Size),typeof(T));
    }
    static void Release(ref IntPtr p) { if(p!=IntPtr.Zero) { Marshal.Release(p); p=IntPtr.Zero; } }
    IntPtr device,context,readback;
    IDirect3DDevice runtime;
    Direct3D11CaptureFramePool pool;
    GraphicsCaptureSession session;
    GraphicsCaptureItem item;
    Windows.Graphics.SizeInt32 size;
    Copy copy; Map map; Unmap unmap;
    internal void Open(IntPtr window) {
        if(!GraphicsCaptureSession.IsSupported()) throw new NotSupportedException();
        int level;
        Marshal.ThrowExceptionForHR(D3D11CreateDevice(IntPtr.Zero,1,IntPtr.Zero,32,IntPtr.Zero,0,7,out device,out level,out context));
        copy=Method<Copy>(context,47); map=Method<Map>(context,14); unmap=Method<Unmap>(context,15);
        var iid=new Guid("54EC77FA-1377-44E6-8C32-88FD5F44C84C");
        IntPtr dxgi=IntPtr.Zero,wrapper=IntPtr.Zero,native=IntPtr.Zero;
        try {
            Marshal.ThrowExceptionForHR(Marshal.QueryInterface(device,ref iid,out dxgi));
            Marshal.ThrowExceptionForHR(CreateDirect3D11DeviceFromDXGIDevice(dxgi,out wrapper));
            runtime=(IDirect3DDevice)Marshal.GetObjectForIUnknown(wrapper);
            var factory=(IItemInterop)WindowsRuntimeMarshal.GetActivationFactory(typeof(GraphicsCaptureItem));
            var id=new Guid("79C3F95B-31F7-4EC2-A464-632EF5D30760");
            native=factory.CreateForWindow(window,ref id);
            item=(GraphicsCaptureItem)Marshal.GetObjectForIUnknown(native);
        } finally { Release(ref native); Release(ref wrapper); Release(ref dxgi); }
        size=item.Size;
        Validate(size);
        pool=Direct3D11CaptureFramePool.CreateFreeThreaded(runtime,DirectXPixelFormat.B8G8R8A8UIntNormalized,2,size);
        session=pool.CreateCaptureSession(item);
        session.IsCursorCaptureEnabled=false;
        session.StartCapture();
    }
    static void Validate(Windows.Graphics.SizeInt32 s) {
        if(s.Width<1 || s.Height<1 || s.Width>8192 || s.Height>8192 || (long)s.Width*s.Height>12000000)
            throw new NotSupportedException();
    }
    internal bool Read(Action<IntPtr,int,int,int> paint) {
        using(var frame=pool.TryGetNextFrame()) {
            if(frame==null) return false;
            var s=frame.ContentSize;
            if(s.Width<=0 || s.Height<=0) return false;
            if(s.Width!=size.Width || s.Height!=size.Height) {
                Validate(s); size=s; Release(ref readback);
            } else {
                var iid=new Guid("6F15AAF2-D208-4E89-9AB4-489535D34F9C");
                IntPtr tex=((IAccess)frame.Surface).GetInterface(ref iid);
                try {
                    if(readback==IntPtr.Zero) {
                        Desc d; Method<Describe>(tex,10)(tex,out d);
                        if(d.format!=87 || d.width!=size.Width || d.height!=size.Height || d.samples!=1) throw new NotSupportedException();
                        d.usage=3; d.bind=d.misc=0; d.cpu=0x20000;
                        Marshal.ThrowExceptionForHR(Method<Allocate>(device,5)(device,ref d,IntPtr.Zero,out readback));
                    }
                    copy(context,readback,tex);
                    Mapped data;
                    Marshal.ThrowExceptionForHR(map(context,readback,0,1,0,out data));
                    try {
                        if(data.data==IntPtr.Zero || data.pitch<size.Width*4 || data.pitch>131072) throw new InvalidOperationException();
                        paint(data.data,(int)data.pitch,size.Width,size.Height);
                    } finally { unmap(context,readback,0); }
                } finally { Release(ref tex); }
                return true;
            }
        }
        pool.Recreate(runtime,DirectXPixelFormat.B8G8R8A8UIntNormalized,2,size);
        return false;
    }
    public void Dispose() {
        try { if(session!=null) session.Dispose(); if(pool!=null) pool.Dispose(); if(runtime!=null) runtime.Dispose(); }
        finally { Release(ref readback); Release(ref context); Release(ref device); }
    }
}
}
