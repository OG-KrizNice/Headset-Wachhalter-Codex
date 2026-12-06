using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

internal sealed class SharedTheme
{
    internal static readonly string[] Keys={"background","surface","raised","line","primary","text","muted","focus","error","onPrimary","statusBar","onStatusBar","navigationBar","onNavigationBar"};
    static readonly string[] Light={"#f5f8f7","#f5f8f7","#e5eef7","#aab9c5","#1a684b","#172b25","#40586e","#1d4ed8","#a61b35","#ffffff","#f5f8f7","#172b25","#f5f8f7","#172b25"};
    static readonly string[] Dark={"#10151e","#18212e","#243143","#526179","#2563eb","#f1f5f9","#bac7d8","#fbbf24","#fda4af","#ffffff","#18212e","#f1f5f9","#18212e","#f1f5f9"};
    internal string Name,Mode,Source,CatalogId;
    readonly Dictionary<string,Color>[] palettes={new Dictionary<string,Color>(),new Dictionary<string,Color>()};
    readonly HeaderGradient[] gradients=new HeaderGradient[2];
    internal static SharedTheme Standard(string mode,bool builtIn=true)
    {
        var t=new SharedTheme{Mode=mode,Name=mode=="dark"?"Dunkel":mode=="light"?"Hell":"System"};
        for(int i=0;i<Keys.Length;i++){
            t.palettes[0][Keys[i]]=ReadColor(Light[i]);t.palettes[1][Keys[i]]=ReadColor(Dark[i]);
        }
        if(builtIn){
            t.gradients[0]=new HeaderGradient{Angle=115,Colors=new[]{ReadColor("#f5f8f7"),ReadColor("#1a684b")},Positions=new[]{0f,1f}};
            t.gradients[1]=new HeaderGradient{Angle=115,Colors=new[]{ReadColor("#18212e"),ReadColor("#2563eb")},Positions=new[]{0f,1f}};
        }
        return t;
    }
    internal bool IsDark(bool osDark){return Mode=="dark" || (Mode=="system" && osDark);}
    internal Dictionary<string,Color> Colors(bool osDark){return palettes[IsDark(osDark)?1:0];}
    internal HeaderGradient Gradient(bool osDark){return gradients[IsDark(osDark)?1:0];}
    static object Require(IDictionary<string,object> d,string key)
    {
        object value;
        if(!d.TryGetValue(key,out value))throw new FormatException("Feld fehlt: "+key);
        return value;
    }
    static IDictionary<string,object> Object(object value)
    {
        var result=value as IDictionary<string,object>;
        if(result==null)throw new FormatException("Theme enthaelt ein ungueltiges Objekt.");
        return result;
    }
    static Color ReadColor(object value)
    {
        string hex=value as string;
        if(hex==null || !Regex.IsMatch(hex,@"\A#[0-9A-Fa-f]{6}\z"))throw new FormatException("Farben brauchen das Format #RRGGBB.");
        return Color.FromArgb(unchecked((int)0xFF000000)|Int32.Parse(hex.Substring(1),NumberStyles.HexNumber,CultureInfo.InvariantCulture));
    }
    static HeaderGradient ReadGradient(object value)
    {
        var d=Object(value);object angle=Require(d,"angle");
        var stops=Require(d,"stops") as object[];
        if(!(angle is int) || (int)angle<0 || (int)angle>359 || stops==null || stops.Length<2 || stops.Length>5)
            throw new FormatException("Ungueltige Kopfzeilenverlaeufe.");
        var g=new HeaderGradient{Angle=(int)angle,Colors=new Color[stops.Length],Positions=new float[stops.Length]};
        int previous=-1;
        for(int i=0;i<stops.Length;i++){
            var stop=Object(stops[i]);object at=Require(stop,"at");
            if(!(at is int) || (int)at<=previous || (int)at>100)throw new FormatException("Ungueltige Position im Farbverlauf.");
            previous=(int)at;g.Positions[i]=previous/100f;g.Colors[i]=ReadColor(Require(stop,"color"));
        }
        if(g.Positions[0]!=0 || g.Positions[stops.Length-1]!=1)throw new FormatException("Verlauf muss von 0 bis 100 reichen.");
        return g;
    }
    internal static SharedTheme Parse(string json,string fallback)
    {
        if(json==null || json.Length>32768)throw new FormatException("Theme-Datei ist zu gross.");
        var data=Object(new JavaScriptSerializer{MaxJsonLength=32768,RecursionLimit=20}.DeserializeObject(json.TrimStart('\uFEFF')));
        var t=Standard("system",false);object raw;
        if(data.TryGetValue("version",out raw)){
            if(!(raw is int) || (int)raw!=1)throw new FormatException("Unbekannte Theme-Version.");
            t.Mode=Require(data,"mode") as string;
            if(t.Mode!="system" && t.Mode!="light" && t.Mode!="dark")throw new FormatException("Ungueltiger Darstellungsmodus.");
            var palettes=Object(Require(data,"palettes"));
            for(int i=0;i<2;i++){
                string mode=i==0?"light":"dark";
                var p=Object(Require(palettes,mode));
                foreach(string key in Keys)t.palettes[i][key]=ReadColor(Require(p,key));
                if(data.TryGetValue("gradients",out raw)){
                    var g=Object(raw);
                    if(g.TryGetValue(mode,out raw))t.gradients[i]=ReadGradient(raw);
                }
            }
        } else {
            var legacy=data.TryGetValue("EigeneFarben",out raw)?Object(raw):data;
            var choices=new Dictionary<string,Color>();
            for(int i=0;i<9;i++)if(legacy.TryGetValue(Keys[i],out raw))choices.Add(Keys[i],ReadColor(raw));
            if(choices.Count==0)throw new FormatException("Keine bekannte Farbpalette.");
            Color bg;bool dark=choices.TryGetValue("background",out bg) && bg.GetBrightness()<0.5;
            t.Mode=dark?"dark":"light";var pal=t.Colors(false);
            foreach(var pair in choices)pal[pair.Key]=pair.Value;
            if(choices.ContainsKey("surface"))pal["statusBar"]=pal["navigationBar"]=pal["surface"];
            if(choices.ContainsKey("text"))pal["onStatusBar"]=pal["onNavigationBar"]=pal["text"];
        }
        string name=data.TryGetValue("name",out raw)?raw as string:null;
        if(String.IsNullOrWhiteSpace(name))name=fallback;
        name=String.IsNullOrWhiteSpace(name)?"Importiertes Design":name.Trim();
        t.Name=name.Length>60?name.Substring(0,60):name;t.Source=json;
        return t;
    }
    internal static SharedTheme[] ReadCatalog()
    {
        using(var stream=typeof(SharedTheme).Assembly.GetManifestResourceStream("Canva-Themes-Katalog.json"))
        using(var reader=new StreamReader(stream,Encoding.UTF8)){
            var serializer=new JavaScriptSerializer();
            var catalog=Object(serializer.DeserializeObject(reader.ReadToEnd()));
            var themes=(object[])Require(catalog,"themes");
            var ids=new HashSet<string>(StringComparer.Ordinal);
            var variants=new List<SharedTheme>();
            foreach(var entry in themes){
                var data=Object(entry);
                var id=(string)Require(data,"id");
                if(String.IsNullOrWhiteSpace(id) || !ids.Add(id))throw new FormatException("Ungültige Katalog-ID.");
                string json=serializer.Serialize(data);
                foreach(var mode in new[]{"light","dark"}){
                    var theme=Parse(json,id);
                    theme.CatalogId=id;
                    theme.Mode=mode;
                    variants.Add(theme);
                }
            }
            return variants.ToArray();
        }
    }
    public override string ToString(){return Name;}
}
internal sealed class HeaderGradient
{
    internal int Angle;
    internal Color[] Colors;
    internal float[] Positions;
}
internal sealed class ThemeHeader : Panel
{
    internal HeaderGradient Gradient;
    protected override void OnPaintBackground(PaintEventArgs e)
    {
        if(Gradient==null || Width<2 || Height<2){base.OnPaintBackground(e);return;}
        using(var brush=new LinearGradientBrush(ClientRectangle,Gradient.Colors[0],Gradient.Colors[Gradient.Colors.Length-1],Gradient.Angle-90)){
            brush.InterpolationColors=new ColorBlend{Colors=Gradient.Colors,Positions=Gradient.Positions};
            e.Graphics.FillRectangle(brush,ClientRectangle);
        }
    }
}
internal sealed class ThemeLibrary
{
    internal readonly List<SharedTheme> Entries=new List<SharedTheme>();
    internal int Selected;
    internal string CatalogId, CatalogMode;
    readonly string file;
    internal ThemeLibrary(string file){this.file=file;}
    internal sealed class Row { public string Name {get;set;} public string Json {get;set;} }
    internal sealed class Data { public int Selected {get;set;} public string CatalogId {get;set;} public string CatalogMode {get;set;} public Row[] Entries {get;set;} }
    static JavaScriptSerializer Serializer(){return new JavaScriptSerializer{MaxJsonLength=1024*1024,RecursionLimit=24};}
    internal void Load()
    {
        if(!File.Exists(file))return;
        if(new FileInfo(file).Length>1024*1024)throw new FormatException("Designsammlung ist zu gross.");
        Data data=Serializer().Deserialize<Data>(File.ReadAllText(file));
        if(data==null || data.Entries==null || data.Entries.Length>20)
            throw new FormatException("Ungueltige Designsammlung.");
        var parsed=new List<SharedTheme>();
        foreach(var row in data.Entries){
            if(row==null)throw new FormatException("Ungueltiger Designeintrag.");
            parsed.Add(SharedTheme.Parse(row.Json,row.Name));
        }
        Entries.Clear();Entries.AddRange(parsed);
        Selected=data.Selected>=0 && data.Selected<3+Entries.Count?data.Selected:0;
        CatalogId=data.CatalogId;CatalogMode=data.CatalogMode;
        if(!String.IsNullOrEmpty(CatalogId))Selected=0;
    }
    internal void Save()
    {
        string tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        try{
            var data=new Data{Selected=Selected,CatalogId=CatalogId,CatalogMode=CatalogMode,Entries=Entries.ConvertAll(t=>new Row{Name=t.Name,Json=t.Source}).ToArray()};
            File.WriteAllText(tmp,Serializer().Serialize(data),new UTF8Encoding(false));
            if(File.Exists(file))File.Replace(tmp,file,null);
            else File.Move(tmp,file);
        }finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
}
internal sealed partial class MainForm
{
    readonly ComboBox themeSelect=new ComboBox();
    readonly Button themeImport=new Button(), themeRemove=new Button();
    readonly ThemeHeader themeHeader=new ThemeHeader();
    readonly SharedTheme[] builtInThemes={SharedTheme.Standard("system"),SharedTheme.Standard("light"),SharedTheme.Standard("dark")};
    static readonly SharedTheme[] catalogThemes=SharedTheme.ReadCatalog();
    ThemeLibrary themeLibrary;
    Label themeHeading;
    bool rebuildingThemes, lastDark;
    long nextThemeCheck;
    static bool WindowsDark()
    {
        try{
            using(var key=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize")){
                return key!=null && Object.Equals(key.GetValue("AppsUseLightTheme",1),0);
            }
        } catch {return false;}
    }
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd,int attr,ref int value,int size);
    static int ColorRef(Color c){return c.R|(c.G<<8)|(c.B<<16);}
    void InitThemes(Label title)
    {
        themeHeading=title;title.Parent=themeHeader;title.Location=new Point(24,12);title.BackColor=Color.Transparent;
        Put(themeHeader,0,0,595,54);themeHeader.SendToBack();
        Label("@design",24,485,115,30);
        themeSelect.DropDownStyle=ComboBoxStyle.DropDownList;themeSelect.AccessibleName=T("themeactive");
        themeSelect.DropDownWidth=385;
        themeSelect.FormattingEnabled=true;
        themeSelect.Format+=(s,e)=>{
            var item=(SharedTheme)e.ListItem;
            if(item.CatalogId!=null)e.Value=item.Name+" · "+T(item.Mode);
        };
        Put(themeSelect,140,483,230,30);
        Button(themeRemove,"\u00d7",380,480,40);themeRemove.AccessibleName=T("themeremove");
        Button(themeImport,"@themeimport",430,480,135);
        themeLibrary=new ThemeLibrary(Path.Combine(Path.GetDirectoryName(settingsPath),"themes.json"));
        try{themeLibrary.Load();}
        catch{note=T("themebadlib");}
        PopulateThemes();
        themeImport.Click+=(s,e)=>ImportTheme();
        themeRemove.Click+=(s,e)=>RemoveTheme();
        themeSelect.SelectedIndexChanged+=(s,e)=>{
            if(rebuildingThemes || themeSelect.SelectedIndex<0)return;
            int old=themeLibrary.Selected;
            string oldId=themeLibrary.CatalogId,oldMode=themeLibrary.CatalogMode;
            var item=(SharedTheme)themeSelect.SelectedItem;
            themeLibrary.CatalogId=item.CatalogId;themeLibrary.CatalogMode=item.CatalogId==null?null:item.Mode;
            themeLibrary.Selected=item.CatalogId==null?themeSelect.SelectedIndex:0;
            if(!SaveThemeLibrary()){
                themeLibrary.Selected=old;themeLibrary.CatalogId=oldId;themeLibrary.CatalogMode=oldMode;
                PopulateThemes();
            }
            else ApplyTheme(WindowsDark());
        };
        foreach(Button button in new[]{start,stop,test,update,themeImport,themeRemove}){
            button.GotFocus+=(s,e)=>ApplyTheme(lastDark);button.LostFocus+=(s,e)=>ApplyTheme(lastDark);
        }
        HandleCreated+=(s,e)=>ApplyTheme(WindowsDark());
        ApplyTheme(WindowsDark());
    }
    void PopulateThemes()
    {
        rebuildingThemes=true;
        try{
            themeSelect.Items.Clear();themeSelect.Items.AddRange(builtInThemes);
            foreach(var item in themeLibrary.Entries)themeSelect.Items.Add(item);
            int catalogIndex=Array.FindIndex(catalogThemes,item=>item.CatalogId==themeLibrary.CatalogId && item.Mode==themeLibrary.CatalogMode);
            int catalogStart=themeSelect.Items.Count;
            themeSelect.Items.AddRange(catalogThemes);
            themeSelect.SelectedIndex=catalogIndex<0?themeLibrary.Selected:catalogStart+catalogIndex;
        }finally{rebuildingThemes=false;}
    }
    bool SaveThemeLibrary()
    {
        try{themeLibrary.Save();return true;}
        catch(Exception){ui.Dialog(this,T("design"),T("themesaveerr"));return false;}
    }
    void ImportTheme()
    {
        if(themeLibrary.Entries.Count>=20){ui.Dialog(this,T("design"),T("themelimit"));return;}
        using(var dialog=new OpenFileDialog{Title=T("themeimport"),Filter="JSON (*.json)|*.json",CheckFileExists=true}){
            if(dialog.ShowDialog(this)!=DialogResult.OK)return;
            SharedTheme item;
            try{
                if(new FileInfo(dialog.FileName).Length>32768)throw new FormatException("Theme-Datei ist zu gross.");
                item=SharedTheme.Parse(File.ReadAllText(dialog.FileName,new UTF8Encoding(false,true)),Path.GetFileNameWithoutExtension(dialog.FileName));
            }catch(Exception){ui.Dialog(this,T("design"),T("themeinvalid"));return;}
            int old=themeLibrary.Selected;
            string oldId=themeLibrary.CatalogId,oldMode=themeLibrary.CatalogMode;
            themeLibrary.Entries.Add(item);themeLibrary.Selected=2+themeLibrary.Entries.Count;
            themeLibrary.CatalogId=themeLibrary.CatalogMode=null;
            if(!SaveThemeLibrary()){
                themeLibrary.Entries.RemoveAt(themeLibrary.Entries.Count-1);themeLibrary.Selected=old;
                themeLibrary.CatalogId=oldId;themeLibrary.CatalogMode=oldMode;
                return;
            }
            PopulateThemes();ApplyTheme(WindowsDark());
        }
    }
    void RemoveTheme()
    {
        int selected=themeLibrary.Selected,index=selected-3;
        if(index<0)return;
        var item=themeLibrary.Entries[index];
        themeLibrary.Entries.RemoveAt(index);themeLibrary.Selected=0;
        if(!SaveThemeLibrary()){themeLibrary.Entries.Insert(index,item);themeLibrary.Selected=selected;return;}
        PopulateThemes();ApplyTheme(WindowsDark());
    }
    void CheckSystemTheme()
    {
        if(clock.ElapsedMilliseconds<nextThemeCheck)return;
        nextThemeCheck=clock.ElapsedMilliseconds+1200;
        var item=themeSelect.SelectedItem as SharedTheme;
        if(item==null || item.Mode!="system")return;
        bool dark=WindowsDark();
        if(dark!=lastDark)ApplyTheme(dark);
    }
    void ApplyTheme(bool dark)
    {
        var theme=themeSelect.SelectedItem as SharedTheme;
        if(theme==null)return;
        lastDark=dark;
        var c=theme.Colors(dark);
        BackColor=c["background"];ForeColor=c["text"];
        foreach(Control control in Controls){
            if(control is Button){
                var button=(Button)control;
                button.FlatStyle=FlatStyle.Flat;button.FlatAppearance.BorderSize=1;button.FlatAppearance.BorderColor=button.Focused?c["focus"]:c["line"];
                button.FlatAppearance.MouseDownBackColor=c["surface"];button.FlatAppearance.MouseOverBackColor=c["surface"];
                button.BackColor=control==start?c["primary"]:c["raised"];button.ForeColor=control==start?c["onPrimary"]:c["text"];
                if(control==start){button.FlatAppearance.MouseDownBackColor=c["primary"];button.FlatAppearance.MouseOverBackColor=c["primary"];}
            } else if(control is ComboBox || control is NumericUpDown){
                control.BackColor=c["surface"];control.ForeColor=c["text"];
            }else{
                control.BackColor=c["background"];control.ForeColor=c["text"];
            }
        }
        next.BackColor=state.BackColor=c["statusBar"];next.ForeColor=state.ForeColor=c["onStatusBar"];
        trayMenu.BackColor=c["navigationBar"];trayMenu.ForeColor=c["onNavigationBar"];
        trayOpen.ForeColor=trayExit.ForeColor=c["onNavigationBar"];
        themeHeader.BackColor=c["surface"];themeHeader.Gradient=theme.Gradient(dark);
        themeHeading.BackColor=Color.Transparent;themeHeading.ForeColor=c["text"];themeHeader.Invalidate(true);
        themeRemove.Enabled=themeLibrary.Selected>=3;
        if(IsHandleCreated){
            try{
                int flag=theme.IsDark(dark)?1:0,bg=ColorRef(c["statusBar"]),fg=ColorRef(c["onStatusBar"]);
                if(DwmSetWindowAttribute(Handle,20,ref flag,4)!=0)DwmSetWindowAttribute(Handle,19,ref flag,4);
                DwmSetWindowAttribute(Handle,35,ref bg,4);
                DwmSetWindowAttribute(Handle,36,ref fg,4);
            }catch(DllNotFoundException){}catch(EntryPointNotFoundException){}
        }
    }
    internal static bool CheckThemes()
    {
        string dir=Path.Combine(Path.GetTempPath(),"Headset-Theme-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string file=Path.Combine(dir,"themes.json");
        try{
            if(catalogThemes.Length!=90)return false;
            for(int i=0;i<catalogThemes.Length;i+=2){
                var lightVariant=catalogThemes[i];var darkVariant=catalogThemes[i+1];
                if(lightVariant.CatalogId!=darkVariant.CatalogId || lightVariant.Name!=darkVariant.Name ||
                   lightVariant.IsDark(true) || !darkVariant.IsDark(false) ||
                   lightVariant.Colors(false)["background"]==darkVariant.Colors(true)["background"])return false;
            }
            var system=SharedTheme.Standard("system");
            var fixedLight=SharedTheme.Standard("light");
            var fixedDark=SharedTheme.Standard("dark");
            foreach(string key in SharedTheme.Keys){
                if(system.Colors(false)[key]!=fixedLight.Colors(true)[key] ||
                   system.Colors(true)[key]!=fixedDark.Colors(false)[key])return false;
            }
            if(system.Gradient(false).Angle!=115 || system.Gradient(true).Angle!=115 ||
               system.Gradient(false).Colors[1]!=system.Colors(false)["primary"] ||
               system.Gradient(true).Colors[1]!=system.Colors(true)["primary"])return false;
            string light=Palette("#aa1111"),dark=Palette("#1122aa");
            string json="{\"version\":1,\"name\":\"Gemeinsam\",\"mode\":\"system\",\"palettes\":{\"light\":"+light+",\"dark\":"+dark+"},\"gradients\":{\"dark\":{\"angle\":115,\"stops\":[{\"color\":\"#123456\",\"at\":0},{\"color\":\"#222222\",\"at\":30},{\"color\":\"#abcdef\",\"at\":100}]}}}";
            var t=SharedTheme.Parse(json,"Fallback");
            if(t.Name!="Gemeinsam" || t.Colors(false)["background"]!=Color.FromArgb(170,17,17) ||
                t.Colors(true)["background"]!=Color.FromArgb(17,34,170) || t.Gradient(false)!=null ||
                t.Gradient(true).Angle!=115 || t.Gradient(true).Positions[1]!=0.3f)return false;
            foreach(string invalid in new[]{json.Replace("\"version\":1","\"version\":2"),json.Replace("\"angle\":115","\"angle\":360"),
                json.Replace("\"at\":30","\"at\":0"),json.Replace("\"at\":100","\"at\":90"),json.Replace("#abcdef","oops"),json.Replace("\"focus\":","\"missing\":")}){
                try{SharedTheme.Parse(invalid,"Fallback");return false;}catch(FormatException){}
            }
            if(SharedTheme.Parse("{\"background\":\"#000000\"}","Legacy").Mode!="dark")return false;
            var lib=new ThemeLibrary(file);
            lib.Entries.Add(t);lib.Selected=3;lib.Save();lib=new ThemeLibrary(file);lib.Load();
            if(lib.Selected!=3 || lib.Entries.Count!=1 || lib.Entries[0].Name!="Gemeinsam")return false;
            using(var form=new MainForm(Path.Combine(dir,"audio.txt"),Path.Combine(dir,"startup.lnk"))){
                if(form.themeSelect.SelectedIndex!=3 || !form.themeRemove.Enabled || form.Icon==null || form.tray.Icon!=form.Icon)return false;
                form.ApplyTheme(false);
                if(form.BackColor!=t.Colors(false)["background"] || form.themeHeader.Gradient!=null)return false;
                form.ApplyTheme(true);
                if(form.BackColor!=t.Colors(true)["background"] || form.themeHeader.Gradient==null ||
                    form.next.ForeColor!=t.Colors(true)["onStatusBar"])return false;
                using(var bitmap=new Bitmap(form.themeHeader.Width,form.themeHeader.Height)){
                    form.themeHeader.DrawToBitmap(bitmap,form.themeHeader.ClientRectangle);
                    if(bitmap.GetPixel(8,21)==bitmap.GetPixel(bitmap.Width-8,21))return false;
                }
                form.themeRemove.PerformClick();
                // Hidden-form buttons do not run PerformClick. Use the same handler directly for isolated tests.
                if(form.themeLibrary.Selected!=0)form.RemoveTheme();
                if(form.themeLibrary.Entries.Count!=0 || form.themeSelect.SelectedIndex!=0 || form.themeSelect.Items.Count!=93)return false;
                form.themeSelect.SelectedIndex=3;
                if(form.BackColor!=catalogThemes[0].Colors(true)["background"] || form.themeRemove.Enabled)return false;
                form.themeSelect.SelectedIndex=4;
                if(form.BackColor!=catalogThemes[1].Colors(false)["background"])return false;
            }
            using(var form=new MainForm(Path.Combine(dir,"audio.txt"),Path.Combine(dir,"startup.lnk"))){
                if(form.themeSelect.SelectedIndex!=4 || form.themeLibrary.CatalogId!=catalogThemes[1].CatalogId ||
                   form.themeLibrary.CatalogMode!="dark")return false;
            }
            lib=new ThemeLibrary(file);lib.Load();
            lib.CatalogId="removed-theme";lib.Save();
            using(var form=new MainForm(Path.Combine(dir,"audio.txt"),Path.Combine(dir,"startup.lnk"))){
                if(form.themeSelect.SelectedIndex!=0)return false;
            }
            return lib.Selected==0 && lib.Entries.Count==0 && !File.Exists(Path.Combine(dir,"audio.txt")) && !File.Exists(Path.Combine(dir,"startup.lnk"));
        }finally{if(File.Exists(file))File.Delete(file);Directory.Delete(dir);}
    }
    static string Palette(string bg)
    {
        var dict=new Dictionary<string,string>();
        foreach(var key in SharedTheme.Keys)dict[key]=key=="background"?bg:"#234567";
        return new JavaScriptSerializer().Serialize(dict);
    }
}