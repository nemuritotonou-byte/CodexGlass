using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;
using System.Threading;
using System.Web.Script.Serialization;
using System.Collections.Generic;

namespace CodexGlass {
internal sealed class Preferences {
    public int Normal { get; set; }
    public int Pass { get; set; }
    public bool Clear { get; set; }
    public Preferences() { Normal=85; Pass=30; }
    internal static readonly string FilePath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"CodexGlass","settings.json");
    internal static Preferences Load() {
        try {
            string path=File.Exists(FilePath) ? FilePath : Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"settings.json");
            if(new FileInfo(path).Length>4096) return new Preferences();
            var p=new JavaScriptSerializer().Deserialize<Preferences>(File.ReadAllText(path));
            if(p!=null && p.Normal>=10 && p.Normal<=100 && p.Pass>=0 && p.Pass<=100) return p;
        } catch(Exception) {}
        return new Preferences();
    }
}
internal sealed class Level : Control {
    public int Value;
    public int Minimum;
    public Color Accent;
    public event Action Changed;
    public Level() {
        DoubleBuffered=true; TabStop=true; Cursor=Cursors.Hand; AccessibleRole=AccessibleRole.Slider;
        SetStyle(ControlStyles.Selectable,true);
    }
    void Change(int v) {
        v=Math.Max(Minimum,Math.Min(100,v));
        if(Value==v) return;
        Value=v; Invalidate(); if(Changed!=null) Changed();
    }
    void SetPosition(int x) {
        int r=Height/2;
        Change(Minimum+(int)Math.Round((x-r)*(100.0-Minimum)/(Width-2*r)));
    }
    protected override void OnMouseDown(MouseEventArgs e) {
        if(e.Button==MouseButtons.Left) { Focus(); Capture=true; SetPosition(e.X); }
    }
    protected override void OnMouseMove(MouseEventArgs e) { if(Capture && e.Button==MouseButtons.Left) SetPosition(e.X); }
    protected override bool IsInputKey(Keys k) { return k==Keys.Left || k==Keys.Right || base.IsInputKey(k); }
    protected override void OnKeyDown(KeyEventArgs e) {
        if(e.KeyCode==Keys.Left || e.KeyCode==Keys.Right) Change(Value+(e.KeyCode==Keys.Left ? -1 : 1));
        base.OnKeyDown(e);
    }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override void OnPaint(PaintEventArgs e) {
        int r=Height/2; float x=r+(Width-2*r)*(Value-Minimum)/(100f-Minimum);
        var g=e.Graphics; g.SmoothingMode=SmoothingMode.AntiAlias;
        using(var track=new Pen(Color.FromArgb(222,229,237),r*.38f))
        using(var ink=new SolidBrush(Accent)) {
            track.StartCap=track.EndCap=LineCap.Round;
            g.DrawLine(track,r,r,Width-r,r);
            track.Color=Accent; g.DrawLine(track,r,r,x,r);
            if(Focused) using(var b=new SolidBrush(Color.FromArgb(35,Accent))) g.FillEllipse(b,x-r,0,2*r,2*r);
            float d=r*.72f;
            g.FillEllipse(ink,x-d,r-d,2*d,2*d);
            g.FillEllipse(Brushes.White,x-d*.52f,r-d*.52f,d*1.04f,d*1.04f);
        }
    }
}

internal sealed class Notice : Form {
    readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer();
    readonly Label text=new Label();
    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams {
        get { var cp=base.CreateParams; cp.ExStyle|=Win.NoActivate | Win.Layered | Win.Transparent | 0x80; return cp; }
    }
    internal Notice() {
        FormBorderStyle=FormBorderStyle.None; ShowInTaskbar=false; TopMost=true;
        StartPosition=FormStartPosition.Manual;
        text.Dock=DockStyle.Fill; text.TextAlign=ContentAlignment.MiddleCenter; text.ForeColor=Color.White;
        text.Font=new Font("Microsoft YaHei UI",10,FontStyle.Bold); Controls.Add(text);
        timer.Tick+=delegate { timer.Stop(); Hide(); };
    }
    internal void Flash(IntPtr h,string caption,Color color,int ms) {
        var area=Rectangle.Intersect(Win.Bounds(h),Screen.FromHandle(h).WorkingArea);
        if(area.IsEmpty) return;
        var size=TextRenderer.MeasureText(caption,text.Font);
        int w=size.Width+48;
        BackColor=color; text.Text=caption;
        Bounds=new Rectangle(area.Left+(area.Width-w)/2,area.Top+44,w,size.Height+18);
        Show();
        Win.SetLayeredWindowAttributes(Handle,0,246,2);
        timer.Stop(); timer.Interval=ms; timer.Start();
    }
    protected override void Dispose(bool disposing) { if(disposing) timer.Dispose(); base.Dispose(disposing); }
}

internal sealed class Panel : Form {
    static readonly Color Ink=Color.FromArgb(23,37,57), Muted=Color.FromArgb(84,100,120),
        Blue=Color.FromArgb(32,87,197), Green=Color.FromArgb(7,118,96), Warning=Color.FromArgb(157,63,24);
    readonly Controller controller;
    readonly Preferences prefs=Preferences.Load();
    readonly Notice toast=new Notice();
    readonly NotifyIcon tray=new NotifyIcon();
    readonly Label status,help;
    readonly Button start;
    readonly CheckBox clarity=new CheckBox();
    readonly System.Windows.Forms.Timer pulse=new System.Windows.Forms.Timer(), save=new System.Windows.Forms.Timer();
    readonly EventWaitHandle request;
    readonly EventWaitHandle restore=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\CodexGlassRestore_v02");
    bool dirty;
    readonly float scale;
    int D(int v) { return (int)Math.Round(scale*v); }

    internal Panel(EventWaitHandle request) {
        this.request=request;
        AutoScaleMode=AutoScaleMode.None;
        using(var g=CreateGraphics()) scale=g.DpiX/96f;
        Text="Codex Glass   ·   0.2"; Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        BackColor=Color.FromArgb(248,250,253);
        FormBorderStyle=FormBorderStyle.FixedSingle; MaximizeBox=false;
        StartPosition=FormStartPosition.CenterScreen;
        ClientSize=new Size(D(440),D(560));
        TopMost=true;
        controller=new Controller(Handle) { Normal=prefs.Normal,Pass=prefs.Pass,Clear=prefs.Clear };
        LabelAt("Codex Glass",24,17,240,38,17,true,Ink);
        status=LabelAt("未启用",255,21,160,32,10,true,Muted);
        status.TextAlign=ContentAlignment.MiddleRight;
        LabelAt("右键切换操作对象。下层设为 0% 时，Codex 完全隐去。",25,60,397,26,9.5f,false,Muted);
        AddSlider("操作 Codex 时",102,Blue,true);
        AddSlider("操作下方窗口时",182,Green,false);
        var line=new Label { BackColor=Color.FromArgb(219,226,236) };
        Place(line,26,265,388,1);
        clarity.Text="增强文字、代码和按钮清晰度（实验）"; clarity.Checked=prefs.Clear;
        clarity.Font=new Font("Microsoft YaHei UI",10,FontStyle.Bold); clarity.ForeColor=Ink;
        Place(clarity,26,276,390,30);
        LabelAt("仅在本机内存处理 Codex 窗口画面，系统可能显示黄框。",25,307,398,27,9,false,Muted);
        Row("放行原应用右键",353,"Shift  +  右键");
        Row("备用切换",384,"Ctrl  +  Alt  +  T");
        Row("立即恢复并停用",415,"Ctrl  +  Alt  +  R");
        help=LabelAt("开启后收至托盘，双击托盘图标或再次运行可调节。",24,455,404,32,9,false,Muted);
        clarity.CheckedChanged+=delegate {
            controller.Clear=prefs.Clear=clarity.Checked; dirty=true; save.Stop(); save.Start();
            try { controller.Refresh(); } catch(Exception ex) { Disable(ex.Message); }
        };
        start=ButtonAt("开启并收起",25,498,252,Blue,Color.White);
        start.Click+=delegate {
            if(!controller.Active) StartGlass();
            else {
                Hide();
                if(!controller.Through && controller.State.Usable) CodexGlass.WindowState.Focus(controller.State.Handle);
            }
        };
        var quit=ButtonAt("恢复并退出",288,498,127,Color.FromArgb(227,233,242),Ink);
        quit.Click+=delegate { Close(); };
        var menu=new ContextMenuStrip();
        menu.Items.Add("打开透明度设置",null,delegate { OpenPanel(); });
        menu.Items.Add("恢复并停用",null,delegate { Disable(null); });
        menu.Items.Add("恢复并退出",null,delegate { Close(); });
        tray.Icon=Icon; tray.Text="Codex Glass"; tray.ContextMenuStrip=menu;
        tray.DoubleClick+=delegate { OpenPanel(); };
        tray.Visible=true;
        save.Interval=240; save.Tick+=delegate { SaveNow(); };
        pulse.Interval=300; pulse.Tick+=delegate {
            if(restore.WaitOne(0)) { Disable(null); return; }
            if(request.WaitOne(0)) OpenPanel();
            if(controller.Active && !controller.State.Alive) Disable("目标窗口已关闭。请打开 Codex 后重新启用。");
            else if(controller.Active && !Win.IsWindowEnabled(controller.State.Handle))
                Disable("Codex 出现模态窗口，已恢复。关闭弹窗后可重新启用。");
            else if(controller.LayerFailed) {
                clarity.Checked=false;
                if(controller.Active) UpdateMode("清晰图层不可用，已恢复整窗透明");
            }
            else if(!controller.Busy && controller.Through && Win.GetForegroundWindow()==controller.State.Handle) {
                try {
                    controller.Apply(false);
                    UpdateMode("Codex 重新获得焦点，已关闭穿透");
                } catch(Exception ex) { Disable(ex.Message); }
            }
        };
        pulse.Start();
    }
    void Place(Control c,int x,int y,int w,int h) {
        c.SetBounds(D(x),D(y),D(w),D(h)); Controls.Add(c);
    }
    Label LabelAt(string s,int x,int y,int w,int h,float size,bool bold,Color ink) {
        var c=new Label { Text=s, ForeColor=ink, TextAlign=ContentAlignment.MiddleLeft,
            Font=new Font("Microsoft YaHei UI",size,bold ? FontStyle.Bold : FontStyle.Regular) };
        Place(c,x,y,w,h); return c;
    }
    Button ButtonAt(string s,int x,int y,int w,Color bg,Color fg) {
        var c=new Button { Text=s,FlatStyle=FlatStyle.Flat,BackColor=bg,ForeColor=fg,Cursor=Cursors.Hand,
            Font=new Font("Microsoft YaHei UI",10,FontStyle.Bold) };
        c.FlatAppearance.BorderSize=0; Place(c,x,y,w,42); return c;
    }
    void Row(string s,int y,string key) {
        LabelAt(s,25,y,210,27,9.5f,false,Muted);
        LabelAt(key,228,y,186,27,9.5f,true,Ink).TextAlign=ContentAlignment.MiddleRight;
    }
    void AddSlider(string name,int y,Color color,bool normal) {
        LabelAt(name,25,y,263,30,10.5f,true,Ink);
        var current=LabelAt("",302,y,112,30,12,true,color);
        current.TextAlign=ContentAlignment.MiddleRight;
        var slider=new Level { Minimum=normal ? 10 : 0, Value=normal ? prefs.Normal : prefs.Pass, Accent=color, AccessibleName=name };
        current.Text=slider.Value+"%";
        slider.Changed+=delegate {
            current.Text=slider.Value+"%";
            if(normal) prefs.Normal=controller.Normal=slider.Value; else prefs.Pass=controller.Pass=slider.Value;
            dirty=true; save.Stop(); save.Start();
            try { if(controller.Active && normal!=controller.Through) controller.Refresh(); }
            catch(Exception e) { Disable(e.Message); }
        };
        Place(slider,17,y+33,406,26);
    }
    void SaveNow() {
        save.Stop(); if(!dirty) return;
        try {
            Directory.CreateDirectory(Path.GetDirectoryName(Preferences.FilePath));
            string tmp=Preferences.FilePath+".tmp";
            File.WriteAllText(tmp,new JavaScriptSerializer().Serialize(prefs));
            if(File.Exists(Preferences.FilePath)) File.Replace(tmp,Preferences.FilePath,null); else File.Move(tmp,Preferences.FilePath);
            dirty=false;
        }
        catch(Exception) { help.Text="当前目录不可写，本次设置只在运行期间有效。"; }
    }
    void OpenPanel() { WindowState=FormWindowState.Normal; Show(); CodexGlass.WindowState.Focus(Handle); BringToFront(); }
    async void StartGlass() {
        try {
            var list=Win.Candidates();
            IntPtr target=list.Find(Win.Visible);
            if(target==IntPtr.Zero) throw new InvalidOperationException("请打开并显示 Windows 版 Codex 主窗口，再重试。");
            controller.Start(target);
            Hide();
            var original=controller.State;
            var ok=await CodexGlass.WindowState.Confirm(target,delegate { return controller.State==original; });
            if(controller.State!=original) return;
            if(!ok) {
                Disable("Codex 没有获得焦点，请先激活主窗口后再试。");
                return;
            }
            UpdateMode(controller.Backup ? null : "已开启，备用键被占用。Ctrl + Alt + R 恢复");
        } catch(Exception e) { Disable(e.Message); }
    }
    void UpdateMode(string warning) {
        string mode=controller.Through ? "操作下方窗口" : "操作 Codex";
        Color c=controller.Through ? Green : Blue;
        status.Text=mode; status.ForeColor=c; tray.Text="Codex Glass · "+mode;
        start.Text="收起并继续"; help.ForeColor=Muted;
        help.Text="当前模式的调整立即生效。关闭面板会恢复并退出。";
        string note=mode+"   ·   "+(controller.Through ? controller.Pass : controller.Normal)+"%";
        if(warning==null && controller.Through && controller.Pass==0) toast.Hide();
        else toast.Flash(controller.State.Handle,warning ?? note,warning==null ? c : Warning,warning==null ? 650 : 2200);
    }
    internal void Disable(string error) {
        toast.Hide();
        if(!controller.Stop()) error="窗口未完全恢复，请退出助手并重启 Codex。";
        start.Text="开启并收起"; status.Text="未启用"; status.ForeColor=Muted; tray.Text="Codex Glass · 未启用";
        help.ForeColor=error==null ? Green : Warning;
        help.Text=error ?? "已恢复窗口。再次开启前，右键保持原有功能。";
        OpenPanel();
    }
    async void Switch(Point pt,bool hot) {
        if(controller.Busy) return;
        var session=controller.State;
        try {
            var warning=await controller.Toggle(pt,hot);
            if(controller.State==session) UpdateMode(warning);
        } catch(Exception e) { if(controller.State==session) Disable(e.Message); }
    }
    protected override void WndProc(ref Message m) {
        if(controller!=null && controller.Active && (m.Msg==Controller.SwitchMessage || m.Msg==0x312)) {
            if(m.Msg==0x312 && m.WParam.ToInt32()==Controller.Emergency) { Disable(null); return; }
            bool hot=m.Msg==0x312;
            Switch(hot ? Cursor.Position : new Point(m.WParam.ToInt32(),m.LParam.ToInt32()),hot);
            return;
        }
        base.WndProc(ref m);
    }
    protected override void OnFormClosing(FormClosingEventArgs e) {
        pulse.Stop(); restore.Dispose(); SaveNow(); controller.Stop();
        tray.Visible=false; tray.Dispose(); toast.Dispose(); pulse.Dispose(); save.Dispose();
        base.OnFormClosing(e);
    }
}

internal static class Program {
    [STAThread]
    static void Main(string[] args) {
        Win.SetProcessDpiAwarenessContext(new IntPtr(-4));
        if(args.Length>0 && args[0]=="--guard") { WindowState.Guard(args); return; }
        if(args.Length==1 && args[0]=="--restore") {
            EventWaitHandle restore;
            if(EventWaitHandle.TryOpenExisting(@"Local\CodexGlassRestore_v02",out restore)) {
                using(restore) restore.Set();
            } else Environment.ExitCode=2;
            return;
        }
        bool first;
        using(var signal=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\CodexGlassPanel_v01",out first)) {
            if(!first) { signal.Set(); return; }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            try { Application.Run(new Panel(signal)); }
            catch(Exception e) { MessageBox.Show(e.Message,"Codex Glass",MessageBoxButtons.OK,MessageBoxIcon.Error); }
        }
    }
}
}
