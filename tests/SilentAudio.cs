using System;
using System.Runtime.InteropServices;
// Silent PCM only. No microphone, loopback recording, volume setters, or changes to defaults.
internal sealed class SilentAudio : IDisposable {
    [StructLayout(LayoutKind.Sequential,Pack=2)] struct Format {
        public ushort format,channels;
        public uint rate,bytes;
        public ushort align,bits,extra;
    }
    [StructLayout(LayoutKind.Sequential)] struct Header {
        public IntPtr data;
        public uint length,recorded;
        public IntPtr user;
        public uint flags,loops;
        public IntPtr next,reserved;
    }
    [StructLayout(LayoutKind.Sequential)] struct Clock { public uint type,position,pad; }
    [DllImport("winmm")] static extern int waveOutOpen(out IntPtr dev,int id,ref Format f,IntPtr callback,IntPtr arg,int flags);
    [DllImport("winmm")] static extern int waveOutGetVolume(IntPtr dev,out uint volume);
    [DllImport("winmm")] static extern int waveOutPrepareHeader(IntPtr dev,IntPtr header,int size);
    [DllImport("winmm")] static extern int waveOutWrite(IntPtr dev,IntPtr header,int size);
    [DllImport("winmm")] static extern int waveOutGetPosition(IntPtr dev,ref Clock c,int size);
    [DllImport("winmm")] static extern int waveOutReset(IntPtr dev);
    [DllImport("winmm")] static extern int waveOutUnprepareHeader(IntPtr dev,IntPtr header,int size);
    [DllImport("winmm")] static extern int waveOutClose(IntPtr dev);
    IntPtr dev,header;
    GCHandle bytes;
    readonly int size=Marshal.SizeOf(typeof(Header));
    uint initial;
    bool volume,playing;
    internal void Start() {
        var f=new Format { format=1,channels=1,rate=44100,bytes=88200,align=2,bits=16 };
        if(waveOutOpen(out dev,-1,ref f,IntPtr.Zero,IntPtr.Zero,0)!=0) return;
        bytes=GCHandle.Alloc(new byte[88200*15],GCHandleType.Pinned);
        header=Marshal.AllocHGlobal(size);
        Marshal.StructureToPtr(new Header { data=bytes.AddrOfPinnedObject(), length=88200*15 },header,false);
        volume=waveOutGetVolume(dev,out initial)==0;
        playing=waveOutPrepareHeader(dev,header,size)==0 && waveOutWrite(dev,header,size)==0;
    }
    internal uint Position() {
        var c=new Clock { type=1 };
        if(!playing || waveOutGetPosition(dev,ref c,12)!=0) return 0;
        if(c.type==2) return c.position/44;
        if(c.type==4) return c.position/88;
        if(c.type!=1) return 0;
        return c.position;
    }
    internal bool Stable() {
        uint v; return volume && waveOutGetVolume(dev,out v)==0 && initial==v;
    }
    public void Dispose() {
        if(dev==IntPtr.Zero) return;
        waveOutReset(dev);
        if(header!=IntPtr.Zero) { waveOutUnprepareHeader(dev,header,size); Marshal.FreeHGlobal(header); }
        waveOutClose(dev); if(bytes.IsAllocated) bytes.Free();
    }
}
