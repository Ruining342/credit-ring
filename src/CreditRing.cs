using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Automation;
using System.Windows.Forms;
using Map = System.Collections.Generic.Dictionary<string,object>;

class CreditRing : Form {
    const string StopName = @"Local\CreditRing.Host.Stop.v1";
    static JavaScriptSerializer Json { get { return new JavaScriptSerializer { MaxJsonLength=8388608 }; } }
    static string Home = String.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("MIRASIM_HOME")) ?
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".mirasim") : Environment.GetEnvironmentVariable("MIRASIM_HOME");
    [ThreadStatic] static string problem;
    static object Get(object x,string k) {
        var m=x as Map; object v;
        return m!=null && m.TryGetValue(k,out v)?v:null;
    }
    static IEnumerable<object> Rows(object x,string k) {
        return (Get(x,k) as object[]) ?? new object[0];
    }
    static Map Read(string atom) {
        if(atom!="getRelay" && atom!="contribGet")throw new ArgumentException();
        // Plugin services do not inherit the agent session port. A bare CLI call would
        // create a temporary instance, rather than query the running desktop.
        int port;
        if(!Int32.TryParse(Environment.GetEnvironmentVariable("MIRASIM_HOST_PORT"),out port)
            || port<1 || port>65535)port=4970;
        var info=new ProcessStartInfo(Path.Combine(Home,"bin","mirasim.exe"),"ui-cli --port "+port+" call "+atom) {
            UseShellExecute=false, CreateNoWindow=true, RedirectStandardOutput=true,
            RedirectStandardError=true, StandardOutputEncoding=Encoding.UTF8
        };
        using(var p=Process.Start(info)) {
            var data=p.StandardOutput.ReadToEndAsync(); p.BeginErrorReadLine();
            if(!p.WaitForExit(6500)){try{p.Kill();}catch{} throw new TimeoutException();}
            if(p.ExitCode!=0 || !data.Wait(1000)){
                problem="CLI "+p.ExitCode;
                throw new IOException();
            }
            // Some desktop launches prefix the JSON with a launcher message.
            var raw=data.Result.TrimStart('\uFEFF').Trim();
            int begin=raw.IndexOf('{'),end=raw.LastIndexOf('}');
            if(begin<0 || end<begin){problem="无有效返回 ("+raw.Length+")";throw new IOException();}
            Map doc=null;
            try{doc=Json.DeserializeObject(raw.Substring(begin,end-begin+1)) as Map;}
            catch(ArgumentException){problem="无法解析额度 ("+begin+"/"+raw.Length+")";throw;}
            if(!true.Equals(Get(doc,"ok")))throw new IOException();
            return doc;
        }
    }
    static bool Active() {
        var f=Rows(Read("contribGet"),"frames").LastOrDefault(x=>"contributions".Equals(Get(x,"type")));
        if(f==null) throw new IOException();
        return Rows(f,"rows").Any(x=>Convert.ToString(Get(x,"key")).Contains("credit-ring@") &&
            "app".Equals(Get(x,"kind")) && "ready".Equals(Get(x,"state")));
    }
    static double Num(object obj,string k) {
        object x=Get(obj,k);
        return x is int || x is long || x is decimal || x is double ? Convert.ToDouble(x):double.NaN;
    }
    class Sample {
        public double percent,used,total,left;
        public string at;
        public string Brief(){return percent.ToString("0.#",CultureInfo.InvariantCulture)+"%";}
        public string Detail(){return String.Format("Mira 个人额度 · 剩余 {0}\n剩余 {1:0.00##}  /  总额 {2:0.00##}\n已用 {3:0.00##}  ·  {4:HH:mm:ss}",Brief(),left,total,used,DateTimeOffset.Parse(at).LocalDateTime);}
    }
    static Sample Parse(object relay) {
        var u=Get(relay,"usage");
        if(!true.Equals(Get(u,"ok")) || !"relay-limits".Equals(Get(u,"source")))return null;
        DateTimeOffset t;
        if(!DateTimeOffset.TryParse(Get(u,"capturedAt") as string,out t) || Math.Abs((DateTimeOffset.UtcNow-t).TotalSeconds)>180)return null;
        var windows=Rows(u,"windows");
        var w=windows.FirstOrDefault(x=>"30d".Equals(Get(x,"label"))) ?? windows.FirstOrDefault();
        double budget=Num(w,"budget"), used=Num(w,"used"), percent=Num(w,"remainingPercent");
        if(!(budget>=0 && used>=0))return null;
        double left=Math.Max(0,budget-used);
        if(double.IsNaN(percent))percent=budget==0?0:100*left/budget;
        // The relay amounts are hundredths of a credit. remainingPercent already uses 0..100.
        return new Sample{percent=Math.Round(Math.Max(0,Math.Min(100,percent)),1),used=used/100,total=budget/100,left=left/100,at=t.ToString("o")};
    }
    static Sample Balance(string owner,out bool localOnly) {
        localOnly=false;problem=null;
        try{
            var frames=Rows(Read("getRelay"),"frames").Where(x=>"relay".Equals(Get(x,"type"))).Select(x=>Get(x,"relay")).ToList();
            var relay=frames.LastOrDefault();
            var id=Get(Get(relay,"login"),"userId") as string;
            if(owner!=null && (String.IsNullOrEmpty(owner) || owner!=id)){
                problem=relay==null?"无额度响应":id==null?(Parse(relay)==null?"未取得本机额度":"仅本机可读"):
                        owner.Length==0?"缺少账户标识":"账户不一致";
                localOnly=true;return null;
            }
            var value=Parse(relay);
            if(value==null)problem="等待 Mira 更新额度";
            return value;
        }catch(Exception e){problem=problem??(e.GetType().Name+" · "+(e.TargetSite==null?"":e.TargetSite.Name));return null;}
    }
    static bool Running(bool stop=false) {
        EventWaitHandle h;
        if(!EventWaitHandle.TryOpenExisting(StopName,out h))return false;
        using(h){if(stop)h.Set();}
        return true;
    }
    static object Request(Map msg) {
        string method=Get(msg,"method") as string;var p=Get(msg,"params");
        if(method=="initialize")return new {protocolVersion=Get(p,"protocolVersion")??"2024-11-05",capabilities=new {tools=new {}},serverInfo=new {name="credit-ring-local",version="0.1.5"}};
        if(method=="ping")return new {};
        if(method=="tools/list")return new {tools=new[]{"ring_status","ring_show","ring_hide"}.Select(n=>new {name=n,description=n=="ring_status"?"Check local ring status":n=="ring_show"?"Show local credit ring":"Hide local credit ring",inputSchema=new {type="object",properties=new {owner=new {type="string"}},additionalProperties=false}}).ToArray()};
        if(method!="tools/call")return null;
        string name=Get(p,"name") as string;
        if(name!="ring_status" && name!="ring_show" && name!="ring_hide")return null;
        if(name=="ring_show" && !Running()){
            Process.Start(new ProcessStartInfo(Application.ExecutablePath,"--show"){UseShellExecute=false,CreateNoWindow=true}).Dispose();
            for(int i=0;i<40&&!Running();i++)Thread.Sleep(50);
        }
        if(name=="ring_hide" && Running(true))for(int i=0;i<40&&Running();i++)Thread.Sleep(50);
        bool localOnly;var data=Balance(Get(Get(p,"arguments"),"owner") as string ?? "",out localOnly);
        var value=new {running=Running(),data,localOnly,problem};
        return new {content=new[]{new {type="text",text=Json.Serialize(value)}},structuredContent=value};
    }
    static void Serve() {
        using(var input=new StreamReader(Console.OpenStandardInput(),Encoding.UTF8))
        using(var output=new StreamWriter(Console.OpenStandardOutput(),new UTF8Encoding(false)){AutoFlush=true}){
            string line;
            while((line=input.ReadLine())!=null){
                object id=null;
                try{
                    var msg=Json.DeserializeObject(line) as Map;
                    id=Get(msg,"id");if(id==null)continue;
                    object result=Request(msg);
                    if(result!=null)output.WriteLine(Json.Serialize(new {jsonrpc="2.0",id,result}));
                    else output.WriteLine(Json.Serialize(new {jsonrpc="2.0",id,error=new {code=-32601,message="Unknown method"}}));
                }catch{output.WriteLine(Json.Serialize(new {jsonrpc="2.0",id,error=new {code=-32603,message="Local service unavailable"}}));}
            }
        }
    }
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr w,IntPtr after,int x,int y,int width,int height,uint flags);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr w,out int pid);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr w);
    [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr mode);
    [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr w);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr w,out Box rect);
    [StructLayout(LayoutKind.Sequential)]struct Box {public int l,t,r,b;}
    static bool Mira(IntPtr w){
        int pid;GetWindowThreadProcessId(w,out pid);
        try{using(var proc=Process.GetProcessById(pid))return String.Equals(proc.ProcessName,"Mira",StringComparison.OrdinalIgnoreCase);}catch{return false;}
    }
    // Match the composer by its UI class. Do not request values, text patterns or chat messages.
    static Rectangle Locate(IntPtr w){
        if(w==IntPtr.Zero||IsIconic(w))return Rectangle.Empty;
        var root=AutomationElement.FromHandle(w);
        var edits=root.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Edit));
        double scale=GetDpiForWindow(w)/96.0;
        foreach(AutomationElement edit in edits){
            if(!edit.Current.ClassName.Contains("composer-ink"))continue;
            var r=edit.Current.BoundingRectangle;
            if(r.IsEmpty||r.Width<140*scale||edit.Current.IsOffscreen)continue;
            var parent=edit;
            for(int i=0;i<5;i++){
                parent=TreeWalker.RawViewWalker.GetParent(parent);
                if(parent==null)break;
                var bounds=parent.Current.BoundingRectangle;
                if(bounds.Bottom<r.Bottom+22*scale)continue;
                var buttons=parent.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button));
                var row=new List<System.Windows.Rect>();
                foreach(AutomationElement b in buttons){
                    var a=b.Current.BoundingRectangle;
                    if(!a.IsEmpty && a.Top>=r.Bottom-6*scale && a.Top<r.Bottom+28*scale && a.Left>=r.Left-4*scale && a.Right<=r.Right+5*scale)row.Add(a);
                }
                if(row.Count<2)continue;
                row.Sort((a,b)=>b.Left.CompareTo(a.Left));
                var end=row[0];
                if(r.Right-end.Right>45*scale)continue;
                double right=end.Left;
                foreach(var b in row.Skip(1)){
                    var gap=right-b.Right;
                    if(gap>=89*scale)return new Rectangle((int)(right-82*scale),(int)(end.Top+end.Height/2-12*scale),(int)(74*scale),(int)(24*scale));
                    right=b.Left;
                }
                return Rectangle.Empty;
            }
        }
        return Rectangle.Empty;
    }

    protected override bool ShowWithoutActivation {get{return true;}}
    protected override CreateParams CreateParams {get{var p=base.CreateParams;p.ExStyle|=0x08000080;return p;}}
    readonly ToolTip tip=new ToolTip{InitialDelay=180,ReshowDelay=120,AutoPopDelay=9000,ShowAlways=true};
    readonly System.Windows.Forms.Timer tick=new System.Windows.Forms.Timer{Interval=120};
    readonly EventWaitHandle stop;
    DateTime nextScan,nextRead,nextCheck;
    bool scanning,reading,checking;
    int failures;
    Sample sample;
    double displayed=-1;
    IntPtr target;
    Box box;
    Rectangle rect;
    bool dark;
    CreditRing(EventWaitHandle h){
        stop=h; FormBorderStyle=FormBorderStyle.None;TopMost=true;ShowInTaskbar=false;
        StartPosition=FormStartPosition.Manual;DoubleBuffered=true;Text="Mira 余额环";
        tip.SetToolTip(this,"正在读取个人额度…");
        MouseDown+=(s,e)=>{if(e.Button==MouseButtons.Right)Quit();else nextRead=DateTime.MinValue;};
        tick.Tick+=(s,e)=>UpdatePosition();
        var handle=Handle;tick.Start();
    }
    void Quit(){tick.Stop();tip.Dispose();Application.ExitThread();}
    async void Check(){
        checking=true;
        try{
            if(!await Task.Run(()=>Active())){Quit();return;}
            failures=0;
        }catch{if(++failures>=3)Quit();}
        finally{checking=false;}
    }
    async void RefreshBalance(){
        reading=true;
        try{
            var result=await Task.Run(()=>{bool unused;return Balance(null,out unused);});
            if(!tick.Enabled)return;
            sample=result;
            tip.SetToolTip(this,sample==null?"暂时无法读取个人额度，单击重试":sample.Detail()+"\n单击刷新 · 右键关闭");
            if(displayed<0 && sample!=null)displayed=sample.percent;
            Invalidate();
        }finally{reading=false;}
    }
    async void Scan(IntPtr w,Box pos){
        scanning=true;
        try{
            var found=await Task.Run(()=>Locate(w));
            if(target!=w||!tick.Enabled)return;
            box=pos;rect=found;
        }catch{rect=Rectangle.Empty;}
        finally{scanning=false;}
    }
    void UpdatePosition(){
        DateTime now=DateTime.UtcNow;
        if(stop.WaitOne(0)){Quit();return;}
        if(now>=nextCheck&&!checking){
            nextCheck=now.AddSeconds(15);
            var list=Process.GetProcessesByName("Mira");bool alive=list.Length>0;
            foreach(var proc in list)proc.Dispose();
            if(!alive){Quit();return;}
            Check();
        }
        var w=GetForegroundWindow();Box pos;
        if(w!=target){
            rect=Rectangle.Empty;target=IntPtr.Zero;
            if(w!=IntPtr.Zero && Mira(w)){
                target=w;nextScan=DateTime.MinValue;
                if(now>=nextRead){sample=null;displayed=-1;tip.SetToolTip(this,"正在读取个人额度…");}
            }
            Hide();
        }
        if(target==IntPtr.Zero||IsIconic(w)||!GetWindowRect(w,out pos)){if(Visible)Hide();return;}
        if(!rect.IsEmpty && ((pos.r-pos.l)!=(box.r-box.l)||(pos.b-pos.t)!=(box.b-box.t))){
            rect=Rectangle.Empty;nextScan=DateTime.MinValue;Hide();
        }
        if(now>=nextScan&&!scanning){nextScan=now.AddMilliseconds(950);Scan(w,pos);}
        if(rect.IsEmpty){if(Visible)Hide();return;}
        var dest=rect;dest.Offset(pos.l-box.l,pos.t-box.t);
        if(Bounds!=dest||!Visible){
            Bounds=dest;
            using(var path=new GraphicsPath()){
                path.AddArc(0,0,Width>0?Height:1,Height,90,180);
                path.AddArc(Width-Height,0,Height,Height,270,180);path.CloseFigure();
                var previous=Region;Region=new Region(path);if(previous!=null)previous.Dispose();
            }
            Show();
            // Restore topmost after a no-activation show, without stealing keyboard focus.
            SetWindowPos(Handle,new IntPtr(-1),0,0,0,0,0x0013);
        }
        if(now>=nextRead&&!reading){
            nextRead=now.AddSeconds(10);
            try{
                using(var px=new Bitmap(1,1)){
                    using(var g=Graphics.FromImage(px))g.CopyFromScreen(Left-2,Top+Height/2,0,0,px.Size);
                    dark=px.GetPixel(0,0).GetBrightness()<.48f;
                }
            }catch{}
            RefreshBalance();
        }
        if(sample!=null && displayed!=sample.percent){
            displayed=Math.Abs(sample.percent-displayed)<.08?sample.percent:displayed+(sample.percent-displayed)*.52;Invalidate();
        }
    }
    static Color Ink(double pct,bool night){
        if(pct<=10)return ColorTranslator.FromHtml(night?"#FF8986":"#CA3436");
        if(pct<=20)return ColorTranslator.FromHtml(night?"#FFAE65":"#BF5615");
        if(pct<=50)return ColorTranslator.FromHtml(night?"#F8CF62":"#916808");
        return ColorTranslator.FromHtml(night?"#51DCB7":"#08795E");
    }
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;float k=Height/24f;
        g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        g.Clear(ColorTranslator.FromHtml(dark?"#272A30":"#F4F5F6"));
        Color ink=sample==null?Color.Gray:Ink(sample.percent,dark);
        using(var track=new Pen(Color.FromArgb(48,ink),2.4f*k))
        using(var arc=new Pen(ink,2.4f*k))
        using(var text=new SolidBrush(ink))
        using(var font=new Font("Segoe UI",12*k,FontStyle.Bold,GraphicsUnit.Pixel))
        using(var align=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center}){
            var ring=new RectangleF(6*k,4*k,16*k,16*k);
            g.DrawEllipse(track,ring);
            if(sample!=null && displayed>0){
                arc.StartCap=arc.EndCap=LineCap.Round;
                g.DrawArc(arc,ring,-90,(float)(3.6*displayed));
            }
            g.DrawString(sample==null?"—":sample.Brief(),font,text,new RectangleF(23*k,0,Width-26*k,Height),align);
        }
    }
    [STAThread]static int Main(string[] args){
        try{
            if(args.Contains("--mcp")){Serve();return 0;}
            SetProcessDpiAwarenessContext((IntPtr)(-4));
            if(args.Contains("--stop")){Running(true);return 0;}
            if(args.Contains("--probe")){
                var w=Process.GetProcessesByName("Mira").Select(x=>x.MainWindowHandle).FirstOrDefault(x=>x!=IntPtr.Zero);
                var r=Locate(w);bool unused;
                using(var o=new StreamWriter(Console.OpenStandardOutput(),new UTF8Encoding(false)))
                    o.WriteLine(Json.Serialize(new {active=Active(),running=Running(),front=w==GetForegroundWindow(),position=r.ToString(),data=Balance(null,out unused)}));
                return 0;
            }
            bool created;
            using(var h=new EventWaitHandle(false,EventResetMode.ManualReset,StopName,out created)){
                if(!created)return 0;
                Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
                using(var win=new CreditRing(h)){Application.Run();}
            }
            return 0;
        }catch{return 1;}
    }
}
