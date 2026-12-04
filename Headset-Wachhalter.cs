using System;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

internal static class Program
{
    [STAThread] static int Main(string[] args)
    {
        if(args.Length>0 && args[0]=="--self-test") return Cycle.Check() && Updates.CheckParser()?0:4;
        if(args.Length>0 && args[0]=="--update-check") {
            try { return Updates.Latest().GetAwaiter().GetResult()==Updates.Current?0:30; }
            catch {return 31;}
        }
        if(args.Length>0 && args[0]=="--meter-check")
        {
            try { using(var meter=new HeadsetMeter()){float p=meter.Peak;return p>=0 && p<=1?0:6;} }
            catch(Exception e){return e.HResult==0?7:e.HResult;}
        }
        if(args.Length>0 && args[0]=="--meter-audio-check")
        {
            try {
                using(var meter=new HeadsetMeter()) {
                    var pulse=Task.Run(()=>Audio.Play(0.5m,0.18m,CancellationToken.None));
                    float peak=0; var watch=Stopwatch.StartNew();
                    while(!pulse.IsCompleted && watch.ElapsedMilliseconds<2500) {
                        peak=Math.Max(peak,meter.Peak);Thread.Sleep(10);
                    }
                    pulse.GetAwaiter().GetResult();
                    return peak>0.0003f?0:8;
                }
            } catch(Exception e){return e.HResult==0?7:e.HResult;}
        }
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        if(args.Length>0 && args[0]=="--ui-check")return MainForm.CheckOptions();
        bool first;
        using(var mutex=new Mutex(true,@"Local\Headset-Wachhalter",out first)) {
            if(!first){MessageBox.Show("Bitte zuerst den anderen Headset-Wachhalter schließen.");return 0;}
            using(var form=new MainForm()) Application.Run(form);
        }
        return 0;
    }
}

internal sealed class Cycle
{
    public const long Aftercare=315000;
    public const long QuietGrace=800;
    public enum Phase { Waiting, First, Repeat, Second, End }
    public Phase State { get; private set; }
    public long Due { get; private set; }
    long quietSince=-1;
    int sent;
    public int Sent {get {return sent;}}
    public void Begin(long now,bool audible,long interval)
    {
        State=audible?Phase.Waiting:Phase.First;
        quietSince=-1;sent=0;Due=now+interval;
    }
    public bool Tick(long now,bool audible,long interval,long repeat=285000,int count=1)
    {
        if(audible){Begin(now,true,interval);return false;}
        if(State==Phase.Waiting){
            if(quietSince<0)quietSince=now;
            if(now-quietSince<QuietGrace)return false;
            State=Phase.First;Due=quietSince+interval;
        }
        if((State==Phase.First || State==Phase.Repeat) && now>=Due){
            sent++;
            bool more=sent<count;
            State=more?Phase.Repeat:Phase.Second;
            Due=now+(more?repeat:Aftercare);
            return true;
        }
        if(State==Phase.Second && now>=Due)State=Phase.End;
        return false;
    }
    public static bool Check()
    {
        const long interval=285000;
        var c=new Cycle(); c.Begin(0,false,interval);
        if(c.Tick(284999,false,interval) || !c.Tick(285000,false,interval) ||
           c.State!=Phase.Second || c.Due!=600000 || c.Tick(599999,false,interval) ||
           c.Tick(600000,false,interval) || c.State!=Phase.End || c.Tick(900000,false,interval))return false;
        if(c.Tick(900100,true,interval) || c.State!=Phase.Waiting || c.Tick(901000,false,interval) ||
           c.Tick(901790,false,interval) || c.State!=Phase.Waiting || c.Tick(901800,false,interval) ||
           c.State!=Phase.First || c.Due!=1186000)return false;
        if(!c.Tick(1186000,false,interval) || c.Tick(1186500,true,interval) || c.State!=Phase.Waiting)return false;
        c.Begin(0,true,interval);
        if(c.Tick(500000,true,interval) || c.State!=Phase.Waiting)return false;
        c.Begin(0,false,interval);
        if(!c.Tick(285000,false,interval,10000,3) || c.Sent!=1 || c.State!=Phase.Repeat || c.Due!=295000 ||
            c.Tick(294999,false,interval,10000,3) || !c.Tick(295000,false,interval,10000,3) || c.Sent!=2 || c.Due!=305000 ||
            !c.Tick(305000,false,interval,10000,3) || c.Sent!=3 || c.State!=Phase.Second || c.Due!=620000 ||
            c.Tick(620000,false,interval,10000,3) || c.State!=Phase.End)return false;
        c.Begin(0,false,interval);
        if(!c.Tick(285000,false,interval,10000,3) || c.Tick(294999,true,interval,10000,3) ||
            c.Tick(295000,false,interval,10000,3) || c.Tick(295800,false,interval,10000,3) ||
            c.State!=Phase.First || c.Sent!=0 || c.Due!=580000)return false;
        return true;
    }
}

internal sealed class MainForm : Form
{
    readonly NumericUpDown min=Number(0,60,4), sec=Number(0,59,45), length=Number(0.5m,30,10), level=Number(0.03m,3,1.83m);
    readonly NumericUpDown repeatMin=Number(0,60,4), repeatSec=Number(0,59,45), signals=Number(1,10,1);
    readonly Button update=new Button();
    readonly CheckBox minimizeToTray=new CheckBox();
    readonly NotifyIcon tray=new NotifyIcon();
    readonly ContextMenuStrip trayMenu=new ContextMenuStrip();
    readonly ToolStripMenuItem trayOpen=new ToolStripMenuItem("Fenster anzeigen");
    readonly ToolStripMenuItem trayExit=new ToolStripMenuItem("Beenden");
    bool inTray;
    readonly CheckBox windowsStart=new CheckBox(), runOnOpen=new CheckBox();
    readonly string settingsPath, startupPath;
    bool restoringStartup;
    readonly ComboBox mode=new ComboBox();
    readonly Button start=new Button(), stop=new Button(), test=new Button();
    readonly Label state=new Label(), next=new Label();
    readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer();
    readonly Stopwatch clock=Stopwatch.StartNew();
    readonly Cycle flow=new Cycle();
    HeadsetMeter meter;
    CancellationTokenSource active;
    long due, ignoreThrough;
    bool running;
    string note="Bereit. Kein automatischer Ton vor Start.";
    long Gap { get {return ((long)min.Value*60+(long)sec.Value)*1000;} }
    long RepeatGap { get {return ((long)repeatMin.Value*60+(long)repeatSec.Value)*1000;} }
    bool Repeats { get {return !Auto || signals.Value>1;} }
    bool Auto { get {return mode.SelectedIndex==0;} }

    public MainForm() : this(Options.SettingsPath,Options.ShortcutPath) {}
    MainForm(string settings,string startup)
    {
        settingsPath=settings;startupPath=startup;
        Text="Headset-Wachhalter "+Updates.Current;
        Font=new Font("Segoe UI",10);
        AutoScaleMode=AutoScaleMode.Dpi;
        ClientSize=new Size(595,622);
        FormBorderStyle=FormBorderStyle.FixedSingle;
        StartPosition=FormStartPosition.CenterScreen;
        MaximizeBox=false;
        BackColor=Color.FromArgb(245,248,247); ForeColor=Color.FromArgb(23,43,37);
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? SystemIcons.Information;
        var heading=Label("Headset-Wachhalter",24,15,510,37);
        heading.Font=new Font("Segoe UI",19,FontStyle.Bold);
        Label("Ausgabe: ASUS TUF Gaming H1 Wireless",24,58,510,26);
        Label("Modus",24,96,175,25);
        mode.DropDownStyle=ComboBoxStyle.DropDownList;
        mode.Items.AddRange(new object[]{"Bei Stille \u00b7 begrenzt verl\u00e4ngern","Dauerbetrieb \u00b7 Ton wiederholen"});
        mode.SelectedIndex=0;
        Put(mode,210,93,305,28);
        Label("Stille bis zum ersten Ton",24,136,245,27);
        Put(min,258,133,66,28);Label("Min.",331,137,45,24);
        Put(sec,377,133,64,28);Label("Sek.",451,137,64,24);
        Label("Abstand zwischen T\u00f6nen",24,176,245,27);
        Put(repeatMin,258,173,66,28);Label("Min.",331,177,45,24);
        Put(repeatSec,377,173,64,28);Label("Sek.",451,177,64,24);
        Label("T\u00f6ne pro Stillephase",24,216,245,27);
        Put(signals,258,213,66,28);Label("1 = keine Wiederholung",331,217,225,24);
        Label("Tondauer",24,256,175,27);
        length.DecimalPlaces=1;length.Increment=0.5m;
        length.ValueChanged+=(s,e)=>{decimal v=Half(length.Value);if(v!=length.Value)length.Value=v;};
        Put(length,258,253,66,28);Label("Sekunden",331,257,200,24);
        Label("Tonpegel",24,296,175,27);
        level.DecimalPlaces=2;level.Increment=0.05m;
        Put(level,258,293,66,28);Label("% des Testsignals",331,297,225,24);
        windowsStart.Text="Mit Windows starten (bei Anmeldung)";
        runOnOpen.Text="\u00dcberwachung beim \u00d6ffnen starten";
        Put(windowsStart,24,333,511,28);
        Put(runOnOpen,24,362,511,28);
        minimizeToTray.Text="In den Infobereich minimieren";
        Put(minimizeToTray,24,391,540,28);
        tray.Icon=Icon;
        tray.Text="Headset-Wachhalter";
        trayMenu.Items.AddRange(new ToolStripItem[]{trayOpen,trayExit});
        tray.ContextMenuStrip=trayMenu;
        trayOpen.Click+=(s,e)=>RestoreFromTray();
        trayExit.Click+=(s,e)=>Close();
        tray.MouseDoubleClick+=(s,e)=>{if(e.Button==MouseButtons.Left)RestoreFromTray();};
        Resize+=(s,e)=>MinimizeToTrayIfRequested();
        Button(start,"Start",24,439,100);Button(stop,"Stopp",133,439,100);Button(test,"Ton testen",245,439,130);
        Button(update,"Auf Updates pr\u00fcfen",390,439,175);
        update.Click+=(s,e)=>CheckForUpdate();
        start.BackColor=Color.FromArgb(26,104,75);start.ForeColor=Color.White;start.FlatStyle=FlatStyle.Flat;start.FlatAppearance.BorderSize=0;
        Put(next,24,490,545,28);next.Font=new Font("Segoe UI",10,FontStyle.Bold);
        Put(state,24,525,545,75);
        mode.SelectedIndexChanged+=(s,e)=>RefreshStatus();
        signals.ValueChanged+=(s,e)=>RefreshStatus();
        LoadSettings();
        try {
            string previous=Options.ShortcutTarget(startupPath);
            windowsStart.Checked=String.Equals(previous,Application.ExecutablePath,StringComparison.OrdinalIgnoreCase);
            if(previous!=null && !windowsStart.Checked)note="Autostart zeigt auf eine andere Version. H\u00e4kchen setzen, um auf diese Version umzustellen.";
        }
        catch {note="Windows-Autostart konnte nicht gelesen werden.";}
        windowsStart.CheckedChanged+=(s,e)=>ChangeStartup();
        runOnOpen.CheckedChanged+=(s,e)=>{SaveSettings();RefreshStatus();};
        minimizeToTray.CheckedChanged+=(s,e)=>SaveSettings();
        Shown+=(s,e)=>{if(runOnOpen.Checked)Start();};

        start.Click+=(s,e)=>Start();stop.Click+=(s,e)=>Stop("Gestoppt.");
        test.Click+=(s,e)=>{if(!running)Pulse();};
        timer.Interval=100;timer.Tick+=(s,e)=>Tick();
        FormClosing+=(s,e)=>{timer.Stop();if(active!=null)active.Cancel();CloseMeter();SaveSettings();};
        FormClosed+=(s,e)=>tray.Visible=false;
        RefreshStatus();timer.Start();
    }
    void MinimizeToTrayIfRequested()
    {
        if(inTray || !Visible || !minimizeToTray.Checked || WindowState!=FormWindowState.Minimized)return;
        inTray=true;
        tray.Visible=true;
        UpdateTrayText();
        Hide();
        ShowInTaskbar=false;
    }
    void RestoreFromTray()
    {
        if(!inTray)return;
        ShowInTaskbar=true;
        Show();
        WindowState=FormWindowState.Normal;
        inTray=false;
        tray.Visible=false;
        Activate();
    }
    void UpdateTrayText()
    {
        string label=running?"Headset-Wachhalter: aktiv":"Headset-Wachhalter: gestoppt";
        if(tray.Text!=label)tray.Text=label;
    }
    protected override void Dispose(bool disposing)
    {
        if(disposing){
            timer.Dispose();
            tray.Dispose();
            trayMenu.Dispose();
            CloseMeter();
        }
        base.Dispose(disposing);
    }
    void LoadSettings()
    {
        try {
            string source=settingsPath;
            if(!File.Exists(source) && source==Options.SettingsPath)source=Options.LegacySettingsPath;
            if(!File.Exists(source))return;
            string[] lines=File.ReadAllLines(source);
            if(lines.Length!=6 && lines.Length<9)return;
            decimal duration;
            if(decimal.TryParse(lines[3],NumberStyles.Number,CultureInfo.InvariantCulture,out duration) &&
               duration>=length.Minimum && duration<=length.Maximum)length.Value=Half(duration);
            ReadNumber(lines[1],min);ReadNumber(lines[2],sec);ReadNumber(lines[4],level);
            mode.SelectedIndex=lines[0]=="1"?1:0;
            runOnOpen.Checked=lines[5]=="1";
            if(lines.Length>=9){ReadNumber(lines[6],repeatMin);ReadNumber(lines[7],repeatSec);ReadNumber(lines[8],signals);}
            else {repeatMin.Value=min.Value;repeatSec.Value=sec.Value;}
            if(lines.Length>=10)minimizeToTray.Checked=lines[9]=="1";
        } catch {note="Gespeicherte Einstellungen konnten nicht geladen werden.";}
    }
    static decimal Half(decimal n){return Math.Round(n*2,0,MidpointRounding.AwayFromZero)/2;}
    static void ReadNumber(string value,NumericUpDown field)
    {
        decimal parsed;
        if(decimal.TryParse(value,NumberStyles.Number,CultureInfo.InvariantCulture,out parsed) &&
           parsed>=field.Minimum && parsed<=field.Maximum)field.Value=parsed;
    }
    void SaveSettings()
    {
        try {
            Directory.CreateDirectory(Path.GetDirectoryName(settingsPath));
            var inv=CultureInfo.InvariantCulture;
            File.WriteAllLines(settingsPath,new[]{mode.SelectedIndex.ToString(inv),min.Value.ToString(inv),
                sec.Value.ToString(inv),length.Value.ToString(inv),level.Value.ToString(inv),runOnOpen.Checked?"1":"0",
                repeatMin.Value.ToString(inv),repeatSec.Value.ToString(inv),signals.Value.ToString(inv),minimizeToTray.Checked?"1":"0"});
        } catch {note="Einstellungen konnten nicht gespeichert werden.";RefreshStatus();}
    }
    void ChangeStartup()
    {
        if(restoringStartup)return;
        try {
            Options.SetStartup(startupPath,windowsStart.Checked);
        } catch {
            restoringStartup=true;
            try {windowsStart.Checked=!windowsStart.Checked;} finally {restoringStartup=false;}
            note="Windows-Autostart konnte nicht ge\u00e4ndert werden.";RefreshStatus();
        }
    }
    internal static int CheckOptions()
    {
        string dir=Path.Combine(Path.GetTempPath(),"Headset-Wachhalter-Test-"+Guid.NewGuid().ToString("N"));
        string settings=Path.Combine(dir,"settings.txt"),link=Path.Combine(dir,"Test.lnk");
        Directory.CreateDirectory(dir);
        try {
            using(var f=new MainForm(settings,link)) {
                using(var bitmap=f.Icon.ToBitmap()){
                    var color=bitmap.GetPixel(bitmap.Width/2,bitmap.Height/2);
                    if(color.A!=255 || color.G<52 || color.G>99 || color.R>30 || color.B<44 || color.B>80)return 32;
                }
                if(f.windowsStart.Checked || f.runOnOpen.Checked || f.length.Minimum!=0.5m ||
                   f.length.Increment!=0.5m || f.length.Value!=10 || Audio.Frames(0.5m)!=24000 ||
                   Audio.Frames(1.5m)!=72000)return 20;
                f.length.Value=0.5m;f.length.UpButton();
                if(f.length.Value!=1m)return 21;
                f.length.DownButton();
                f.signals.Value=3;f.repeatSec.Value=10;f.repeatMin.Value=0;
                if(!f.repeatSec.Enabled || f.RepeatGap!=10000)return 29;
                f.runOnOpen.Checked=true;
                if(File.Exists(link))return 22;
                f.windowsStart.Checked=true;
                if(!String.Equals(Options.ShortcutTarget(link),Application.ExecutablePath,StringComparison.OrdinalIgnoreCase))return 23;
            }
            using(var f=new MainForm(settings,link)) {
                if(!f.windowsStart.Checked || !f.runOnOpen.Checked || f.length.Value!=0.5m || f.signals.Value!=3 || f.RepeatGap!=10000)return 24;
                f.windowsStart.Checked=false;
                if(File.Exists(link) || !f.runOnOpen.Checked)return 25;
                f.Show();Application.DoEvents();
                if(!f.running || f.active!=null)return 26;
                f.WindowState=FormWindowState.Minimized;Application.DoEvents();
                if(!f.Visible || !f.ShowInTaskbar || f.tray.Visible || f.inTray)return 33;
                f.WindowState=FormWindowState.Normal;Application.DoEvents();
                f.minimizeToTray.Checked=true;
                var currentMeter=f.meter;
                f.WindowState=FormWindowState.Minimized;Application.DoEvents();
                if(f.Visible || f.ShowInTaskbar || !f.tray.Visible || !f.inTray || !f.running)return 34;
                bool ticked=false;
                f.timer.Tick+=(s,e)=>ticked=true;
                var wait=Stopwatch.StartNew();
                while(!ticked && wait.ElapsedMilliseconds<2000){Thread.Sleep(10);Application.DoEvents();}
                if(!ticked)return 35;
                if(!f.running || f.meter!=currentMeter || f.tray.Text!="Headset-Wachhalter: aktiv")return 38;
                f.RestoreFromTray();Application.DoEvents();
                if(!f.Visible)return 40;
                if(!f.ShowInTaskbar)return 41;
                if(f.tray.Visible || f.inTray)return 42;
                if(f.WindowState!=FormWindowState.Normal)return 36;
                if(!f.running)return 43;
                f.WindowState=FormWindowState.Minimized;Application.DoEvents();
                f.trayMenu.Show(new Point(30,30));f.trayExit.PerformClick();Application.DoEvents();
                if(!f.IsDisposed || f.Visible || f.tray.Visible || f.meter!=null)return 37;
            }
            using(var f=new MainForm(settings,link)) {
                if(f.windowsStart.Checked || !f.runOnOpen.Checked || !f.minimizeToTray.Checked)return 27;
                f.runOnOpen.Checked=false;
            }
            using(var f=new MainForm(settings,link)) {
                f.Show();Application.DoEvents();
                if(f.running)return 28;
                f.Close();
            }
            return 0;
        } finally {File.Delete(link);File.Delete(settings);Directory.Delete(dir);}
    }
    static NumericUpDown Number(decimal lo,decimal hi,decimal v){return new NumericUpDown{Minimum=lo,Maximum=hi,Value=v,TextAlign=HorizontalAlignment.Right};}
    Label Label(string t,int x,int y,int w,int h){var l=new Label{Text=t};Put(l,x,y,w,h);return l;}
    void Put(Control c,int x,int y,int w,int h){c.SetBounds(x,y,w,h);Controls.Add(c);}
    void Button(Button b,string t,int x,int y,int w){b.Text=t;Put(b,x,y,w,35);}
    void CloseMeter(){if(meter!=null){meter.Dispose();meter=null;}}
    void Start()
    {
        if(running || active!=null)return;
        if(Auto && Gap<5000){note="Die Stille vor dem ersten Ton muss mindestens 5 Sekunden dauern.";RefreshStatus();return;}
        if(Repeats && (RepeatGap<5000 || RepeatGap<=(long)(length.Value*1000))){note="Der Abstand zwischen T\u00f6nen muss mindestens 5 Sekunden betragen und l\u00e4nger als die Tondauer sein.";RefreshStatus();return;}
        try {
            if(Auto){meter=new HeadsetMeter();flow.Begin(clock.ElapsedMilliseconds,meter.Peak>0.0003f,Gap);}
            running=true;
            note=Auto?"Nach dem letzten Ton folgt der Nachlauf. Neuer Ton vom PC startet die Stillemessung neu.":"Dauerbetrieb ist aktiv.";
            SaveSettings();
            if(!Auto)Pulse();
        } catch {Stop("ASUS-Ausgabe kann nicht gemessen werden. Empfänger und Verbindung prüfen.");}
        RefreshStatus();
    }
    void Stop(string reason)
    {
        running=false;
        if(active!=null)active.Cancel();
        CloseMeter();note=reason;RefreshStatus();
    }
    void Tick()
    {
        if(running && active==null){
            long now=clock.ElapsedMilliseconds;
            if(Auto && now>=ignoreThrough){
                try {if(flow.Tick(now,meter.Peak>0.0003f,Gap,RepeatGap,(int)signals.Value))Pulse();}
                catch {Stop("ASUS-Ausgabe nicht mehr erreichbar. Neu verbinden und Start drücken.");}
            }
            else if(!Auto && now>=due)Pulse();
        }
        RefreshStatus();
    }
    async void Pulse()
    {
        if(active!=null)return;
        var token=new CancellationTokenSource();active=token;
        due=clock.ElapsedMilliseconds+RepeatGap;
        decimal s=length.Value,a=level.Value;
        note="Spielt "+s.ToString("0.0")+" Sekunden bei "+a.ToString("0.00")+" %.";RefreshStatus();
        try {
            await Task.Run(()=>Audio.Play(s,a,token.Token));
            if(!token.IsCancellationRequested)note="Letztes Signal: "+DateTime.Now.ToString("HH:mm:ss")+".";
        } catch(OperationCanceledException) {}
          catch(Exception ex){if(!token.IsCancellationRequested)Stop(ex.Message);}
        finally {
            ignoreThrough=clock.ElapsedMilliseconds+400;active=null;token.Dispose();
            if(!IsDisposed && !Disposing)RefreshStatus();
        }
    }
    void RefreshStatus()
    {
        bool editing=!running && active==null;
        start.Enabled=editing;test.Enabled=editing;stop.Enabled=!editing;
        mode.Enabled=length.Enabled=level.Enabled=editing;
        min.Enabled=sec.Enabled=signals.Enabled=editing && Auto;
        repeatMin.Enabled=repeatSec.Enabled=editing && Repeats;
        long now=clock.ElapsedMilliseconds;
        if(!running)next.Text=active==null?"Aus":"Manueller Test";
        else if(!Auto)next.Text="Dauerbetrieb · nächster Ton in "+TimeLeft(due-now);
        else switch(flow.State){
            case Cycle.Phase.Waiting:next.Text="Ton erkannt · warte auf Stille";break;
            case Cycle.Phase.First:next.Text="1/2 · Überbrückungston in "+TimeLeft(flow.Due-now);break;
            case Cycle.Phase.Repeat:next.Text="Ton "+(flow.Sent+1)+" von "+signals.Value+" in "+TimeLeft(flow.Due-now);break;
            case Cycle.Phase.Second:next.Text="2/2 · Nachlauf "+TimeLeft(flow.Due-now)+" · kein weiterer Ton";break;
            default:next.Text="Fertig · warte auf neuen Ton";break;
        }
        state.Text=note;
        if(inTray)UpdateTrayText();
    }
    async void CheckForUpdate()
    {
        update.Enabled=false;
        try {
            Version latest=await Updates.Latest();
            if(IsDisposed || Disposing)return;
            if(latest==null){MessageBox.Show(this,"Auf GitHub ist noch kein Release verf\u00fcgbar.","Updates");return;}
            if(latest<=Updates.Current){
                MessageBox.Show(this,"Du hast bereits die aktuelle Version ("+Updates.Current+").","Updates");return;
            }
            if(MessageBox.Show(this,"Version "+latest+" ist verf\u00fcgbar. Download im Browser \u00f6ffnen?\n\nZum Aktualisieren das Tool beenden und die alte EXE am selben Ort ersetzen.","Update verf\u00fcgbar",MessageBoxButtons.YesNo,MessageBoxIcon.Information)==DialogResult.Yes){
                Process.Start(new ProcessStartInfo(Updates.DownloadUrl(latest)){UseShellExecute=true});
            }
        } catch {
            if(!IsDisposed && !Disposing)MessageBox.Show(this,"GitHub konnte nicht gepr\u00fcft werden. Bitte sp\u00e4ter erneut versuchen.","Updates");
        } finally {if(!IsDisposed && !Disposing)update.Enabled=true;}
    }
    static string TimeLeft(long ms){long s=Math.Max(0,(ms+999)/1000);return String.Format("{0}:{1:00}",s/60,s%60);}
}


internal static class Options
{
    internal static readonly string SettingsPath=Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Headset-Wachhalter","settings.txt");
    internal static readonly string LegacySettingsPath=Path.Combine(Path.GetDirectoryName(SettingsPath),"settings-v3.txt");
    internal static readonly string ShortcutPath=Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.Startup),"Headset-Wachhalter 3.lnk");
    internal static string ShortcutTarget(string path)
    {
        if(!File.Exists(path))return null;
        return WithShortcut<string>(path,s=>(string)s.TargetPath);
    }
    static T WithShortcut<T>(string path,Func<dynamic,T> fn)
    {
        object shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        object link=null;
        try {
            link=((dynamic)shell).CreateShortcut(path);
            return fn(link);
        } finally {
            if(link!=null)Marshal.FinalReleaseComObject(link);
            Marshal.FinalReleaseComObject(shell);
        }
    }
    internal static void SetStartup(string path,bool enabled)
    {
        if(!enabled){File.Delete(path);return;}
        WithShortcut<bool>(path,s=>{
            s.TargetPath=Application.ExecutablePath;
            s.WorkingDirectory=Path.GetDirectoryName(Application.ExecutablePath);
            s.Description="Headset-Wachhalter beim Anmelden \u00f6ffnen";
            s.Save();
            return true;
        });
    }
}

internal sealed class HeadsetMeter : IDisposable
{
    [StructLayout(LayoutKind.Sequential)] struct Key { public Guid fmt; public uint id; }
    [StructLayout(LayoutKind.Explicit,Size=24)] struct Value {
        [FieldOffset(0)]public ushort type;[FieldOffset(8)]public IntPtr ptr;
    }
    [ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Enumerator { void EnumAudioEndpoints(int flow,uint state,out Collection collection); }
    [ComImport,Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Collection { void GetCount(out uint count);void Item(uint index,out Device device); }
    [ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Device {
        void Activate(ref Guid iid,uint clsctx,IntPtr args,[MarshalAs(UnmanagedType.IUnknown)]out object target);
        void OpenPropertyStore(uint access,out Props props);
    }
    [ComImport,Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Props { void GetCount(out uint count);void GetAt(uint idx,out Key key);void GetValue(ref Key key,out Value value); }
    [ComImport,Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Meter { void GetPeakValue(out float peak); }
    [DllImport("ole32.dll")] static extern int PropVariantClear(ref Value value);
    Meter meter;
    public HeadsetMeter()
    {
        var e=(Enumerator)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")));
        Collection list=null;
        try {
            e.EnumAudioEndpoints(0,1,out list);uint count;list.GetCount(out count);
            for(uint i=0;i<count;i++){
                Device d=null;Props p=null;
                try {
                    list.Item(i,out d);d.OpenPropertyStore(0,out p);
                    var key=new Key{fmt=new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"),id=14};
                    Value v;p.GetValue(ref key,out v);string name;
                    try {name=v.type==31?Marshal.PtrToStringUni(v.ptr):null;}finally{PropVariantClear(ref v);}
                    if(name==null || name.IndexOf("TUF GAMING H1",StringComparison.OrdinalIgnoreCase)<0)continue;
                    if(meter!=null)throw new InvalidOperationException("Mehrere ASUS-Ausgaben.");
                    var iid=typeof(Meter).GUID;object instance;d.Activate(ref iid,23,IntPtr.Zero,out instance);meter=(Meter)instance;
                } finally {Release(p);Release(d);}
            }
            if(meter==null)throw new InvalidOperationException("ASUS-Ausgabe fehlt.");
        } catch {Dispose();throw;}
        finally {Release(list);Release(e);}
    }
    public float Peak { get {float value;meter.GetPeakValue(out value);return value;} }
    public void Dispose(){Release(meter);meter=null;}
    static void Release(object obj){if(obj!=null)Marshal.ReleaseComObject(obj);}
}

internal static class Audio
{
    [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)] struct Caps {
        public ushort m,p; public uint ver;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string name;
        public uint formats; public ushort ch,res; public uint support;
    }
    [StructLayout(LayoutKind.Sequential,Pack=2)] struct Fmt { public ushort tag,ch; public uint rate,bps; public ushort align,bits,extra; }
    [StructLayout(LayoutKind.Sequential)] struct Hdr { public IntPtr data; public uint len, rec; public UIntPtr user; public uint flags,loops; public IntPtr next; public UIntPtr reserved; }
    [DllImport("winmm.dll")] static extern uint waveOutGetNumDevs();
    [DllImport("winmm.dll",CharSet=CharSet.Unicode,ExactSpelling=true)] static extern uint waveOutGetDevCapsW(UIntPtr id,out Caps c,uint size);
    [DllImport("winmm.dll")] static extern uint waveOutOpen(out IntPtr h,uint id,ref Fmt f,IntPtr cb,IntPtr inst,uint flags);
    [DllImport("winmm.dll")] static extern uint waveOutPrepareHeader(IntPtr h,IntPtr p,uint size);
    [DllImport("winmm.dll")] static extern uint waveOutWrite(IntPtr h,IntPtr p,uint size);
    [DllImport("winmm.dll")] static extern uint waveOutUnprepareHeader(IntPtr h,IntPtr p,uint size);
    [DllImport("winmm.dll")] static extern uint waveOutReset(IntPtr h);
    [DllImport("winmm.dll")] static extern uint waveOutClose(IntPtr h);
    static uint Find(out string label)
    {
        uint id=0,count=0; label=null;
        for(uint i=0;i<waveOutGetNumDevs();i++)
        {
            Caps c;
            if(waveOutGetDevCapsW((UIntPtr)i,out c,(uint)Marshal.SizeOf(typeof(Caps)))==0 &&
                c.name!=null && c.name.IndexOf("TUF GAMING H1",StringComparison.OrdinalIgnoreCase)>=0)
            { id=i; label=c.name; count++; }
        }
        if(count!=1) throw new InvalidOperationException(count==0 ? "ASUS-Headset nicht gefunden. Kein Ton abgespielt." : "Mehrere passende Ausgaben. Kein Ton abgespielt.");
        return id;
    }
    public static string DeviceName() { string s; Find(out s); return s; }
    static void Check(uint code,string step) { if(code!=0) throw new InvalidOperationException("ASUS-Ausgabe: "+step+" fehlgeschlagen ("+code+")."); }
    const int rate=48000;
    internal static int Frames(decimal seconds){return (int)(rate*seconds);}
    public static void Play(decimal seconds,decimal percent,CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        string label; uint id=Find(out label);
        int frames=Frames(seconds);
        double amp=(double)percent/100.0*32767.0;
        short[] pcm=new short[frames*2];
        for(int i=0;i<frames;i++) { double fade=Math.Min(1,Math.Min(i,frames-1-i)/4800.0); pcm[2*i]=pcm[2*i+1]=(short)(amp*fade*Math.Sin(2*Math.PI*440*i/rate)); }
        token.ThrowIfCancellationRequested();
        Fmt f=new Fmt{tag=1,ch=2,rate=rate,bps=rate*4,align=4,bits=16};
        IntPtr h; Check(waveOutOpen(out h,id,ref f,IntPtr.Zero,IntPtr.Zero,0),"Öffnen");
        GCHandle pin=GCHandle.Alloc(pcm,GCHandleType.Pinned);
        uint hs=(uint)Marshal.SizeOf(typeof(Hdr)); IntPtr p=Marshal.AllocHGlobal((int)hs); bool ready=false;
        try {
            Marshal.StructureToPtr(new Hdr{data=pin.AddrOfPinnedObject(),len=(uint)(pcm.Length*2)},p,false);
            Check(waveOutPrepareHeader(h,p,hs),"Vorbereiten"); ready=true;
            token.ThrowIfCancellationRequested(); Check(waveOutWrite(h,p,hs),"Wiedergabe");
            var w=Stopwatch.StartNew();
            while((Marshal.PtrToStructure<Hdr>(p).flags&1)==0){
                token.ThrowIfCancellationRequested();
                if(w.Elapsed.TotalSeconds>(double)seconds+3)throw new TimeoutException("Das ASUS-Headset hat nicht rechtzeitig geantwortet.");
                Thread.Sleep(15);
            }
        }
        finally {
            if(ready){waveOutReset(h);waveOutUnprepareHeader(h,p,hs);}
            waveOutClose(h);Marshal.FreeHGlobal(p);pin.Free();
        }
    }
}