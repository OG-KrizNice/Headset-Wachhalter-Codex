using System;
using System.Collections.Generic;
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
            try {
                var outputs=HeadsetMeter.Outputs();
                foreach(var output in outputs) {
                    using(var meter=new HeadsetMeter(output.Id,true)){
                        if(!meter.Connected || !(meter.Peak>=0 && meter.Peak<=1))return 6;
                    }
                    Audio.Find(output.Id);
                }
                return outputs.Count>0?0:6;
            }
            catch(Exception e){return e.HResult==0?7:e.HResult;}
        }
        if(args.Length>0 && args[0]=="--meter-audio-check")
        {
            try {
                if(args.Length!=2)return 6;
                string outputId=args[1];
                using(var meter=new HeadsetMeter(outputId,true)) {
                    var pulse=Task.Run(()=>Audio.Play(outputId,0.5m,0.18m,CancellationToken.None));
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
        if(args.Length>0 && args[0]=="--theme-check")return MainForm.CheckThemes()?0:50;
        if(args.Length>0 && args[0]=="--language-check")return MainForm.CheckLanguages()?0:51;
        bool first;
        using(var mutex=new Mutex(true,@"Local\Headset-Wachhalter",out first)) {
            if(!first){var ui=UserUi.Read(Options.SettingsPath);ui.Dialog(null,"Headset-Wachhalter",ui.T("existing"));return 0;}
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

internal sealed partial class MainForm : Form
{
    readonly NumericUpDown min=Number(0,60,4), sec=Number(0,59,45), length=Number(0.5m,30,10), level=Number(0.03m,3,1.83m);
    readonly NumericUpDown repeatMin=Number(0,60,4), repeatSec=Number(0,59,45), signals=Number(1,10,1);
    readonly Button update=new Button();
    readonly ComboBox languages=new ComboBox();
    readonly CheckBox automaticUpdate=new CheckBox();
    readonly UserUi ui;
    bool checkingUpdates;
    readonly CheckBox minimizeToTray=new CheckBox();
    readonly NotifyIcon tray=new NotifyIcon();
    readonly ContextMenuStrip trayMenu=new ContextMenuStrip();
    readonly ToolStripMenuItem trayOpen=new ToolStripMenuItem("Fenster anzeigen");
    readonly ToolStripMenuItem trayExit=new ToolStripMenuItem("Beenden");
    bool inTray;
    readonly CheckBox windowsStart=new CheckBox(), runOnOpen=new CheckBox();
    readonly string settingsPath, startupPath;
    bool restoringStartup;
    readonly ComboBox mode=new ComboBox(), output=new ComboBox();
    string outputId="";
    bool refreshingOutputs;
    readonly Button start=new Button(), stop=new Button(), test=new Button();
    readonly Label state=new Label(), next=new Label();
    readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer();
    readonly Stopwatch clock=Stopwatch.StartNew();
    readonly Cycle flow=new Cycle();
    HeadsetMeter meter;
    CancellationTokenSource active;
    long due, ignoreThrough;
    bool running;
    string note;
    long Gap { get {return ((long)min.Value*60+(long)sec.Value)*1000;} }
    long RepeatGap { get {return ((long)repeatMin.Value*60+(long)repeatSec.Value)*1000;} }
    bool Repeats { get {return !Auto || signals.Value>1;} }
    bool Auto { get {return mode.SelectedIndex==0;} }

#if THEME_PREVIEW
    public MainForm() : this(
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Headset-Wachhalter-Design-Beta","settings.txt"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Headset-Wachhalter-Design-Beta","preview.lnk"))
    {
        windowsStart.Enabled=false;
        windowsStart.Text+=" (in der Beta deaktiviert)";
    }
#else
    public MainForm() : this(Options.SettingsPath,Options.ShortcutPath) {}
#endif
    MainForm(string settings,string startup)
    {
        settingsPath=settings;startupPath=startup;
        ui=UserUi.Read(settingsPath);note=T("ready");
        Text="Headset-Wachhalter "+Updates.Current;
#if THEME_PREVIEW
        Text+=" (Design-Beta)";
#endif
        Font=new Font("Segoe UI",10);
        AutoScaleMode=AutoScaleMode.Dpi;
        ClientSize=new Size(595,725);
        AutoScroll=true;
        FormBorderStyle=FormBorderStyle.FixedSingle;
        StartPosition=FormStartPosition.CenterScreen;
        MaximizeBox=false;
        BackColor=Color.FromArgb(245,248,247); ForeColor=Color.FromArgb(23,43,37);
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? SystemIcons.Information;
        var heading=Label("Headset-Wachhalter",24,15,510,37);
        heading.Font=new Font("Segoe UI",19,FontStyle.Bold);
        Label("@device",24,58,175,26);
        output.AccessibleName=T("device");
        output.DropDownStyle=ComboBoxStyle.DropDownList;
        output.DropDownWidth=355;
        Put(output,210,55,355,28);
        Label("@mode",24,96,175,25);
        mode.DropDownStyle=ComboBoxStyle.DropDownList;
        mode.Items.AddRange(new object[]{T("limited"),T("continuous")});
        mode.SelectedIndex=0;
        Put(mode,210,93,305,28);
        Label("@silence",24,136,245,27);
        Put(min,258,133,66,28);Label("@min",331,137,45,24);
        Put(sec,377,133,64,28);Label("@sec",451,137,64,24);
        Label("@gap",24,176,245,27);
        Put(repeatMin,258,173,66,28);Label("@min",331,177,45,24);
        Put(repeatSec,377,173,64,28);Label("@sec",451,177,64,24);
        Label("@tones",24,216,245,27);
        Put(signals,258,213,66,28);Label("@once",331,217,225,24);
        Label("@length",24,256,175,27);
        length.DecimalPlaces=1;length.Increment=0.5m;
        length.ValueChanged+=(s,e)=>{decimal v=Half(length.Value);if(v!=length.Value)length.Value=v;};
        Put(length,258,253,66,28);Label("@seconds",331,257,200,24);
        Label("@volume",24,296,175,27);
        level.DecimalPlaces=2;level.Increment=0.05m;
        Put(level,258,293,66,28);Label("@pct",331,297,225,24);
        SetText(windowsStart,"@autostart");
        SetText(runOnOpen,"@autorun");
        Put(windowsStart,24,333,511,28);
        Put(runOnOpen,24,362,511,28);
        SetText(minimizeToTray,"@mintray");
        Put(minimizeToTray,24,391,540,28);
        tray.Icon=Icon;
        tray.Text="Headset-Wachhalter";
        trayMenu.Items.AddRange(new ToolStripItem[]{trayOpen,trayExit});
        tray.ContextMenuStrip=trayMenu;
        trayOpen.Click+=(s,e)=>RestoreFromTray();
        trayExit.Click+=(s,e)=>Close();
        tray.MouseDoubleClick+=(s,e)=>{if(e.Button==MouseButtons.Left)RestoreFromTray();};
        Resize+=(s,e)=>MinimizeToTrayIfRequested();
        Button(start,"@start",24,439,100);Button(stop,"@stop",133,439,100);Button(test,"@test",245,439,130);
        Button(update,"@update",390,439,175);
        update.Click+=(s,e)=>CheckForUpdate(false);
        start.BackColor=Color.FromArgb(26,104,75);start.ForeColor=Color.White;start.FlatStyle=FlatStyle.Flat;start.FlatAppearance.BorderSize=0;
        Put(next,24,598,545,28);next.Font=new Font("Segoe UI",10,FontStyle.Bold);
        Put(state,24,631,545,63);
        InitThemes(heading);
        InitLanguages();
        mode.SelectedIndexChanged+=(s,e)=>RefreshStatus();
        signals.ValueChanged+=(s,e)=>RefreshStatus();
        LoadSettings();
        RefreshOutputs();
        Activated+=(s,e)=>{if(output.Enabled)RefreshOutputs();};
        output.DropDown+=(s,e)=>RefreshOutputs();
        output.SelectionChangeCommitted+=(s,e)=>{
            if(refreshingOutputs)return;
            var selected=output.SelectedItem as PlaybackOutput;
            if(selected!=null)outputId=selected.Id;
            note=SelectedOutput!=null?T("readytest"):T("choose");
            SaveSettings();
            RefreshStatus();
        };
        try {
            string previous=Options.ShortcutTarget(startupPath);
            windowsStart.Checked=String.Equals(previous,Application.ExecutablePath,StringComparison.OrdinalIgnoreCase);
            if(previous!=null && !windowsStart.Checked)note=T("oldstartup");
        }
        catch {note=T("readstartup");}
        windowsStart.CheckedChanged+=(s,e)=>ChangeStartup();
        runOnOpen.CheckedChanged+=(s,e)=>{SaveSettings();RefreshStatus();};
        minimizeToTray.CheckedChanged+=(s,e)=>SaveSettings();
        Shown+=(s,e)=>{if(runOnOpen.Checked)Start();if(ui.CheckUpdates)CheckForUpdate(true);};

        start.Click+=(s,e)=>Start();stop.Click+=(s,e)=>Stop(T("stopped"));
        test.Click+=(s,e)=>{if(!running)Pulse();};
        timer.Interval=100;timer.Tick+=(s,e)=>{Tick();CheckSystemTheme();};
        FormClosing+=(s,e)=>{timer.Stop();if(active!=null)active.Cancel();CloseMeter();SaveSettings();};
        FormClosed+=(s,e)=>tray.Visible=false;
        RefreshStatus();timer.Start();
    }
    string T(string key,params object[] args){return ui.T(key,args);}
    void SetText(Control c,string value)
    {
        if(value.StartsWith("@",StringComparison.Ordinal)){c.Tag=value.Substring(1);c.Text=T((string)c.Tag);}
        else c.Text=value;
    }
    void InitLanguages()
    {
        Label("@language",24,524,115,30);
        languages.AccessibleName=T("language");languages.DropDownStyle=ComboBoxStyle.DropDownList;
        languages.Items.AddRange(UserUi.Names);
        languages.SelectedIndex=ui.Index;
        Put(languages,140,522,230,30);
        SetText(automaticUpdate,"@autoupdate");automaticUpdate.Checked=ui.CheckUpdates;
        Put(automaticUpdate,24,556,540,28);
        languages.SelectionChangeCommitted+=(s,e)=>{
            int index=ui.Index;ui.Index=languages.SelectedIndex;
            if(!SaveUi()){ui.Index=index;languages.SelectedIndex=index;return;}
            note=T(running?(Auto?"monitoring":"continuouson"):"ready");
            ApplyLanguage();RefreshStatus();
        };
        automaticUpdate.CheckedChanged+=(s,e)=>{
            bool enabled=ui.CheckUpdates;ui.CheckUpdates=automaticUpdate.Checked;
            if(!SaveUi()){ui.CheckUpdates=enabled;}
        };
        ApplyLanguage();
    }
    bool SaveUi()
    {
        try{ui.Save(settingsPath);return true;}
        catch{ui.Dialog(this,T("language"),T("writesettings"));return false;}
    }
    void ApplyLanguage()
    {
        SuspendLayout();
        try{
            RightToLeft=ui.Rtl?RightToLeft.Yes:RightToLeft.No;RightToLeftLayout=ui.Rtl;
            foreach(Control c in Controls)if(c.Tag is string)c.Text=T((string)c.Tag);
            trayOpen.Text=T("show");trayExit.Text=T("exit");trayMenu.RightToLeft=RightToLeft;
            output.AccessibleName=T("device");languages.AccessibleName=T("language");
            themeSelect.AccessibleName=T("themeactive");themeRemove.AccessibleName=T("themeremove");
            int selected=Math.Max(0,mode.SelectedIndex);
            mode.Items.Clear();mode.Items.AddRange(new object[]{T("limited"),T("continuous")});mode.SelectedIndex=selected;
            builtInThemes[0].Name=T("system");builtInThemes[1].Name=T("light");builtInThemes[2].Name=T("dark");
            PopulateThemes();ApplyTheme(WindowsDark());
            if(!running && active==null)RefreshOutputs();
            if(inTray)UpdateTrayText();
        }finally{ResumeLayout();}
    }
    internal static bool CheckLanguages()
    {
        if(!UserUi.Check())return false;
        string dir=Path.Combine(Path.GetTempPath(),"Headset-Language-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string settings=Path.Combine(dir,"audio.txt");
        try{
            using(var f=new MainForm(settings,Path.Combine(dir,"startup.lnk"))){
                if(f.ui.Index!=0 || f.ui.CheckUpdates || f.automaticUpdate.Checked || f.update.Text!="Auf Updates prüfen")return false;
                for(int i=0;i<UserUi.Codes.Length;i++){
                    f.ui.Index=i;f.ApplyLanguage();
                    if(f.update.Text!=f.ui.T("update") || f.trayExit.Text!=f.ui.T("exit") ||
                        f.themeImport.Text!=f.ui.T("themeimport") || f.mode.Items[0].ToString()!=f.ui.T("limited") ||
                        f.RightToLeftLayout!=(i==5) || (f.RightToLeft==RightToLeft.Yes)!=(i==5))return false;
                }
                f.ui.Index=5;f.ui.CheckUpdates=true;f.ui.Save(settings);
            }
            var restored=UserUi.Read(settings);
            return restored.Index==5 && restored.CheckUpdates && !File.Exists(settings);
        }finally{string file=Path.Combine(dir,"ui-settings.txt");if(File.Exists(file))File.Delete(file);Directory.Delete(dir);}
    }
    PlaybackOutput SelectedOutput { get {return output.SelectedItem as PlaybackOutput;} }
    void RefreshOutputs()
    {
        refreshingOutputs=true;
        output.BeginUpdate();
        try {
            var devices=HeadsetMeter.Outputs(i=>T("value",i));
            output.Items.Clear();
            output.Items.Add(outputId.Length==0?T("choose"):T("missing"));
            output.SelectedIndex=0;
            foreach(var device in devices){
                int index=output.Items.Add(device);
                if(String.Equals(device.Id,outputId,StringComparison.OrdinalIgnoreCase))output.SelectedIndex=index;
            }
        } catch {
            output.Items.Clear();
            output.SelectedIndex=output.Items.Add(T("unavailable"));
        } finally {
            output.EndUpdate();
            refreshingOutputs=false;
            RefreshStatus();
        }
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
        string label="Headset-Wachhalter: "+T(running?"active":"stopped").TrimEnd('.');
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
            if(lines.Length>=11)outputId=lines[10];
        } catch {note=T("readsettings");}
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
                repeatMin.Value.ToString(inv),repeatSec.Value.ToString(inv),signals.Value.ToString(inv),minimizeToTray.Checked?"1":"0",outputId});
        } catch {note=T("writesettings");RefreshStatus();}
    }
    void ChangeStartup()
    {
        if(restoringStartup)return;
        try {
            Options.SetStartup(startupPath,windowsStart.Checked);
        } catch {
            restoringStartup=true;
            try {windowsStart.Checked=!windowsStart.Checked;} finally {restoringStartup=false;}
            note=T("writestartup");RefreshStatus();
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
                if(f.SelectedOutput!=null || f.start.Enabled || f.test.Enabled)return 44;
                var outputs=HeadsetMeter.Outputs();
                f.outputId=outputs.Count>0?outputs[0].Id:"unavailable-test-endpoint";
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
                if(f.outputId.Length==0 || f.active!=null)return 26;
                if(f.SelectedOutput==null){
                    if(f.running || f.start.Enabled || f.test.Enabled || f.note!=f.Disconnected)return 45;
                } else if(!f.running)return 26;
                f.WindowState=FormWindowState.Minimized;Application.DoEvents();
                if(!f.Visible || !f.ShowInTaskbar || f.tray.Visible || f.inTray)return 33;
                f.WindowState=FormWindowState.Normal;Application.DoEvents();
                f.minimizeToTray.Checked=true;
                var currentMeter=f.meter;
                f.WindowState=FormWindowState.Minimized;Application.DoEvents();
                if(f.Visible || f.ShowInTaskbar || !f.tray.Visible || !f.inTray)return 34;
                bool ticked=false;
                f.timer.Tick+=(s,e)=>ticked=true;
                var wait=Stopwatch.StartNew();
                while(!ticked && wait.ElapsedMilliseconds<2000){Thread.Sleep(10);Application.DoEvents();}
                if(!ticked)return 35;
                if(f.meter!=currentMeter || f.tray.Text!="Headset-Wachhalter: "+f.T(f.running?"active":"stopped").TrimEnd('.'))return 38;
                f.RestoreFromTray();Application.DoEvents();
                if(!f.Visible)return 40;
                if(!f.ShowInTaskbar)return 41;
                if(f.tray.Visible || f.inTray)return 42;
                if(f.WindowState!=FormWindowState.Normal)return 36;
                f.WindowState=FormWindowState.Minimized;Application.DoEvents();
                f.trayMenu.Show(new Point(30,30));f.trayExit.PerformClick();Application.DoEvents();
                if(!f.IsDisposed || f.Visible || f.tray.Visible || f.meter!=null)return 37;
            }
            using(var f=new MainForm(settings,link)) {
                if(f.windowsStart.Checked || !f.runOnOpen.Checked || !f.minimizeToTray.Checked)return 27;
                f.outputId="unavailable-test-endpoint";
                f.SaveSettings();
            }
            using(var f=new MainForm(settings,link)) {
                f.Show();Application.DoEvents();
                if(f.running || f.SelectedOutput!=null || f.start.Enabled || f.test.Enabled ||
                    f.outputId!="unavailable-test-endpoint" || f.note!=f.Disconnected)return 45;
                f.runOnOpen.Checked=false;
                f.Close();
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
    Label Label(string t,int x,int y,int w,int h){var l=new Label{AutoEllipsis=true};SetText(l,t);Put(l,x,y,w,h);return l;}
    void Put(Control c,int x,int y,int w,int h){c.SetBounds(x,y,w,h);Controls.Add(c);}
    void Button(Button b,string t,int x,int y,int w){SetText(b,t);Put(b,x,y,w,35);}
    void CloseMeter(){if(meter!=null){meter.Dispose();meter=null;}}
    void Start()
    {
        if(running || active!=null)return;
        RefreshOutputs();
        if(SelectedOutput==null){
            note=outputId.Length==0?T("choose"):Disconnected;
            RefreshStatus();
            return;
        }
        if(Auto && Gap<5000){note=T("shortsilence");RefreshStatus();return;}
        if(Repeats && (RepeatGap<5000 || RepeatGap<=(long)(length.Value*1000))){note=T("shortgap");RefreshStatus();return;}
        try {
            meter=new HeadsetMeter(outputId,Auto);
            if(Auto)flow.Begin(clock.ElapsedMilliseconds,meter.Peak>0.0003f,Gap);
            running=true;
            note=T(Auto?"monitoring":"continuouson");
            SaveSettings();
            if(!Auto)Pulse();
        } catch {Stop(T("deviceerror"));}
        RefreshStatus();
    }
    string Disconnected {get {return T("disconnected");}}
    void Stop(string reason)
    {
        running=false;
        if(active!=null)active.Cancel();
        CloseMeter();note=reason;RefreshStatus();
    }
    void Tick()
    {
        if(running){
            bool connected;
            try {connected=meter.Connected;} catch {connected=false;}
            if(!connected){
                Stop(Disconnected);
                RefreshOutputs();
                return;
            }
        }
        if(running && active==null){
            long now=clock.ElapsedMilliseconds;
            if(Auto && now>=ignoreThrough){
                try {if(flow.Tick(now,meter.Peak>0.0003f,Gap,RepeatGap,(int)signals.Value))Pulse();}
                catch {Stop(Disconnected);RefreshOutputs();}
            }
            else if(!Auto && now>=due)Pulse();
        }
        RefreshStatus();
    }
    async void Pulse()
    {
        if(active!=null || SelectedOutput==null)return;
        string endpoint=SelectedOutput.Id;
        var token=new CancellationTokenSource();active=token;
        due=clock.ElapsedMilliseconds+RepeatGap;
        decimal s=length.Value,a=level.Value;
        note=T("playing",s.ToString("0.0",ui.Culture),a.ToString("0.00",ui.Culture));RefreshStatus();
        try {
            await Task.Run(()=>Audio.Play(endpoint,s,a,token.Token));
            if(!token.IsCancellationRequested)note=T("last",DateTime.Now.ToString("HH:mm:ss",ui.Culture));
        } catch(OperationCanceledException) {}
          catch(Exception){if(!token.IsCancellationRequested){Stop(T("deviceerror"));RefreshOutputs();}}
        finally {
            ignoreThrough=clock.ElapsedMilliseconds+400;active=null;token.Dispose();
            if(!IsDisposed && !Disposing)RefreshStatus();
        }
    }
    void RefreshStatus()
    {
        bool editing=!running && active==null;
        output.Enabled=editing;
        start.Enabled=test.Enabled=editing && SelectedOutput!=null;
        stop.Enabled=!editing;
        mode.Enabled=length.Enabled=level.Enabled=editing;
        min.Enabled=sec.Enabled=signals.Enabled=editing && Auto;
        repeatMin.Enabled=repeatSec.Enabled=editing && Repeats;
        long now=clock.ElapsedMilliseconds;
        if(!running)next.Text=T(active==null?"off":"manual");
        else if(!Auto)next.Text=T("next",TimeLeft(due-now));
        else switch(flow.State){
            case Cycle.Phase.Waiting:next.Text=T("wait");break;
            case Cycle.Phase.First:next.Text=T("first",TimeLeft(flow.Due-now));break;
            case Cycle.Phase.Repeat:next.Text=T("repeat",flow.Sent+1,signals.Value,TimeLeft(flow.Due-now));break;
            case Cycle.Phase.Second:next.Text=T("after",TimeLeft(flow.Due-now));break;
            default:next.Text=T("done");break;
        }
        state.Text=note;
        if(inTray)UpdateTrayText();
    }
    async void CheckForUpdate(bool automatic)
    {
        if(checkingUpdates)return;
        checkingUpdates=true;update.Enabled=false;
        try {
            Version latest=await Updates.Latest();
            if(IsDisposed || Disposing)return;
            if(latest==null){if(!automatic)ui.Dialog(this,T("updates"),T("norelease"));return;}
            if(latest<=Updates.Current){
                if(!automatic)ui.Dialog(this,T("updates"),T("uptodate",Updates.Current));return;
            }
            if(ui.Dialog(this,T("updateavailable"),T("download",latest),true)==DialogResult.OK){
                Process.Start(new ProcessStartInfo(Updates.DownloadUrl(latest)){UseShellExecute=true});
            }
        } catch {
            if(!automatic && !IsDisposed && !Disposing)ui.Dialog(this,T("updates"),T("updateerror"));
        } finally {checkingUpdates=false;if(!IsDisposed && !Disposing)update.Enabled=true;}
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

internal sealed class PlaybackOutput
{
    internal readonly string Id, Name;
    internal PlaybackOutput(string id,string name){Id=id;Name=name;}
    public override string ToString(){return Name;}
}

internal sealed class HeadsetMeter : IDisposable
{
    [StructLayout(LayoutKind.Sequential)] struct Key { public Guid fmt; public uint id; }
    [StructLayout(LayoutKind.Explicit,Size=24)] struct Value {
        [FieldOffset(0)]public ushort type;[FieldOffset(8)]public IntPtr ptr;
    }
    [ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Enumerator {
        void EnumAudioEndpoints(int flow,uint state,out Collection collection);
        void GetDefaultAudioEndpoint(int flow,int role,out Device device);
        void GetDevice([MarshalAs(UnmanagedType.LPWStr)]string id,out Device device);
    }
    [ComImport,Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Collection { void GetCount(out uint count);void Item(uint index,out Device device); }
    [ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Device {
        void Activate(ref Guid iid,uint clsctx,IntPtr args,[MarshalAs(UnmanagedType.IUnknown)]out object target);
        void OpenPropertyStore(uint access,out Props props);
        void GetId([MarshalAs(UnmanagedType.LPWStr)]out string id);
        void GetState(out uint state);
    }
    [ComImport,Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Props { void GetCount(out uint count);void GetAt(uint idx,out Key key);void GetValue(ref Key key,out Value value); }
    [ComImport,Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Meter { void GetPeakValue(out float peak); }
    [DllImport("ole32.dll")] static extern int PropVariantClear(ref Value value);
    const uint Active=1;
    Device device;
    Meter meter;
    static Enumerator CreateEnumerator()
    {
        return (Enumerator)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")));
    }
    internal static List<PlaybackOutput> Outputs(Func<int,string> fallback=null)
    {
        var outputs=new List<PlaybackOutput>();
        var e=CreateEnumerator();
        Collection list=null;
        try {
            e.EnumAudioEndpoints(0,Active,out list);
            uint count;list.GetCount(out count);
            for(uint i=0;i<count;i++){
                Device d=null;Props p=null;
                try {
                    list.Item(i,out d);
                    string id;d.GetId(out id);
                    d.OpenPropertyStore(0,out p);
                    var key=new Key{fmt=new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"),id=14};
                    Value v;p.GetValue(ref key,out v);
                    string name;
                    try {name=v.type==31?Marshal.PtrToStringUni(v.ptr):null;}finally{PropVariantClear(ref v);}
                    outputs.Add(new PlaybackOutput(id,String.IsNullOrEmpty(name)?(fallback==null?"Wiedergabegerät "+(i+1):fallback((int)i+1)):name));
                } finally {Release(p);Release(d);}
            }
        } finally {Release(list);Release(e);}
        outputs.Sort((a,b)=>StringComparer.CurrentCultureIgnoreCase.Compare(a.Name,b.Name));
        return outputs;
    }
    public HeadsetMeter(string id,bool measure)
    {
        var e=CreateEnumerator();
        try {
            e.GetDevice(id,out device);
            if(!Connected)throw new InvalidOperationException("Wiedergabegerät getrennt.");
            if(measure){
                var iid=typeof(Meter).GUID;
                object instance;device.Activate(ref iid,23,IntPtr.Zero,out instance);meter=(Meter)instance;
            }
        } catch {Dispose();throw;}
        finally {Release(e);}
    }
    public bool Connected { get {uint state;device.GetState(out state);return state==Active;} }
    public float Peak { get {float value;meter.GetPeakValue(out value);return value;} }
    public void Dispose(){Release(meter);meter=null;Release(device);device=null;}
    static void Release(object obj){if(obj!=null)Marshal.ReleaseComObject(obj);}
}

internal static class Audio
{
    [StructLayout(LayoutKind.Sequential,Pack=2)] struct Fmt { public ushort tag,ch; public uint rate,bps; public ushort align,bits,extra; }
    [StructLayout(LayoutKind.Sequential)] struct Hdr { public IntPtr data; public uint len, rec; public UIntPtr user; public uint flags,loops; public IntPtr next; public UIntPtr reserved; }
    [DllImport("winmm.dll")] static extern uint waveOutGetNumDevs();
    [DllImport("winmm.dll")] static extern uint waveOutMessage(IntPtr device,uint message,out uint bytes,IntPtr unused);
    [DllImport("winmm.dll")] static extern uint waveOutMessage(IntPtr device,uint message,IntPtr buffer,UIntPtr bytes);
    [DllImport("winmm.dll")] static extern uint waveOutOpen(out IntPtr h,uint id,ref Fmt f,IntPtr cb,IntPtr inst,uint flags);
    [DllImport("winmm.dll")] static extern uint waveOutPrepareHeader(IntPtr h,IntPtr p,uint size);
    [DllImport("winmm.dll")] static extern uint waveOutWrite(IntPtr h,IntPtr p,uint size);
    [DllImport("winmm.dll")] static extern uint waveOutUnprepareHeader(IntPtr h,IntPtr p,uint size);
    [DllImport("winmm.dll")] static extern uint waveOutReset(IntPtr h);
    [DllImport("winmm.dll")] static extern uint waveOutClose(IntPtr h);
    const uint QueryEndpointId=0x0800+17, QueryEndpointIdSize=0x0800+18;
    static bool Matches(uint index,string endpoint)
    {
        var device=new IntPtr((long)index);
        uint bytes;
        if(waveOutMessage(device,QueryEndpointIdSize,out bytes,IntPtr.Zero)!=0 || bytes<2)return false;
        IntPtr buffer=Marshal.AllocHGlobal(checked((int)bytes));
        try {
            return waveOutMessage(device,QueryEndpointId,buffer,(UIntPtr)bytes)==0 &&
                   String.Equals(Marshal.PtrToStringUni(buffer),endpoint,StringComparison.OrdinalIgnoreCase);
        } finally {Marshal.FreeHGlobal(buffer);}
    }
    internal static uint Find(string endpoint)
    {
        uint count=waveOutGetNumDevs();
        for(uint i=0;i<count;i++){
            if(Matches(i,endpoint))return i;
        }
        throw new InvalidOperationException("Das gewählte Wiedergabegerät ist für die Tonausgabe nicht verfügbar.");
    }
    static void Check(uint code,string step) { if(code!=0) throw new InvalidOperationException("Wiedergabegerät: "+step+" fehlgeschlagen ("+code+")."); }
    const int rate=48000;
    internal static int Frames(decimal seconds){return (int)(rate*seconds);}
    public static void Play(string endpoint,decimal seconds,decimal percent,CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        int frames=Frames(seconds);
        double amp=(double)percent/100.0*32767.0;
        short[] pcm=new short[frames*2];
        for(int i=0;i<frames;i++) { double fade=Math.Min(1,Math.Min(i,frames-1-i)/4800.0); pcm[2*i]=pcm[2*i+1]=(short)(amp*fade*Math.Sin(2*Math.PI*440*i/rate)); }
        token.ThrowIfCancellationRequested();
        Fmt f=new Fmt{tag=1,ch=2,rate=rate,bps=rate*4,align=4,bits=16};
        uint id=Find(endpoint);
        IntPtr h; Check(waveOutOpen(out h,id,ref f,IntPtr.Zero,IntPtr.Zero,0),"Öffnen");
        GCHandle pin=GCHandle.Alloc(pcm,GCHandleType.Pinned);
        uint hs=(uint)Marshal.SizeOf(typeof(Hdr)); IntPtr p=Marshal.AllocHGlobal((int)hs); bool ready=false;
        try {
            if(!Matches(id,endpoint))throw new InvalidOperationException("Wiedergabegerät wurde während des Öffnens getrennt.");
            Marshal.StructureToPtr(new Hdr{data=pin.AddrOfPinnedObject(),len=(uint)(pcm.Length*2)},p,false);
            Check(waveOutPrepareHeader(h,p,hs),"Vorbereiten"); ready=true;
            token.ThrowIfCancellationRequested(); Check(waveOutWrite(h,p,hs),"Wiedergabe");
            var w=Stopwatch.StartNew();
            while((Marshal.PtrToStructure<Hdr>(p).flags&1)==0){
                token.ThrowIfCancellationRequested();
                if(w.Elapsed.TotalSeconds>(double)seconds+3)throw new TimeoutException("Das Wiedergabegerät hat nicht rechtzeitig geantwortet.");
                Thread.Sleep(15);
            }
        }
        finally {
            if(ready){waveOutReset(h);waveOutUnprepareHeader(h,p,hs);}
            waveOutClose(h);Marshal.FreeHGlobal(p);pin.Free();
        }
    }
}