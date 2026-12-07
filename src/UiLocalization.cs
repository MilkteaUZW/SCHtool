// Display language (2.8): Japanese (default), English, Thai.
// Only what is shown on screen is translated: control captions, menu items, column headers, cell and list
// display text, tool tips and message boxes. Values, game data, saved settings and identifiers stay unchanged,
// so the program logic always works with the original Japanese strings.
// SCHtool's Japanese text is translated by catalogue (exact sentence first, then by known fragments so that
// text built from several pieces is covered). In Thai, BrawlCrate's English UI is translated as well.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace SCHtool {
 public static class UiLocalization {
  public const string NoTranslate="SCHtool.NoTranslate";
  public static readonly string[] Languages={"ja","en","th"};
  public static readonly string[] LanguageNames={"日本語","English","ไทย"};
  static CombatLabels store;
  static CombatLabels Store {get{return store??(store=new CombatLabels(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"SCHtool","ui-settings.xml")));}}
  public static string Saved {get{string v=Store.Get("language");return Languages.Contains(v)?v:"ja";}set{Store.Set("language",value=="ja"?"":value);}}
  public static string Language {get;private set;}
  static UiLocalization(){Language="ja";}
  static Dictionary<string,string> exact=new Dictionary<string,string>(StringComparer.Ordinal);
  static Dictionary<string,string> normalized=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  static Regex fragments;static readonly List<KeyValuePair<Regex,string>> rules=new List<KeyValuePair<Regex,string>>();
  static readonly Regex japanese=new Regex("[぀-ヿ一-鿿！-～　-〿]");
  static readonly HashSet<Control> watched=new HashSet<Control>();
  static readonly HashSet<ToolStripItem> watchedItems=new HashSet<ToolStripItem>();
  static readonly HashSet<Type> described=new HashSet<Type>();
  static readonly HashSet<PropertyGrid> grids=new HashSet<PropertyGrid>();
  static Font font;static readonly ToolTip fullText=new ToolTip();
  static Timer timer;static bool running;static IntPtr hook;static HookProc callback;
  public static bool Active {get{return Language!="ja";}}
  public static int TranslationCount {get{return exact.Count;}}

  // ---- catalogue ----
  public static void Load(string language){
   Language=Languages.Contains(language)?language:"ja";exact.Clear();normalized.Clear();rules.Clear();fragments=null;if(Language=="ja")return;
   using(var stream=typeof(UiLocalization).Assembly.GetManifestResourceStream("SCHtool.ui."+Language+".json"))using(var reader=new StreamReader(stream,Encoding.UTF8)){var s=new JavaScriptSerializer{MaxJsonLength=int.MaxValue};exact=new Dictionary<string,string>(s.Deserialize<Dictionary<string,string>>(reader.ReadToEnd()),StringComparer.Ordinal);}
   foreach(var pair in exact)if(!japanese.IsMatch(pair.Key)){string key=Normalize(pair.Key);if(key.Length>0)normalized[key]=pair.Value.Trim();}
   var keys=exact.Keys.Where(k=>japanese.IsMatch(k)&&k.Trim().Length>0).OrderByDescending(k=>k.Length).ThenBy(k=>k,StringComparer.Ordinal).Select(Regex.Escape).ToArray();
   fragments=new Regex(string.Join("|",keys),RegexOptions.CultureInvariant);
   // Number patterns whose word order differs from Japanese.
   string[][] table=Language=="en"?new[]{
    new[]{@"(\d+)フレーム目","frame $1"},new[]{@"第(\d+)段","stage $1"},new[]{@"(\d+)段目: ","Stage $1: "},new[]{@"(\d+)フレーム(?!目|後に|待って|）)","$1 frames"},new[]{@"経路([\d,]+)","Path $1"},new[]{@"(\d+)件","$1 items"},new[]{@"(\d+)個","$1"},new[]{@"(\d+)行","$1 rows"}}
   :new[]{
    new[]{@"(\d+)フレーム目","เฟรมที่ $1"},new[]{@"第(\d+)段","ขั้นที่ $1"},new[]{@"(\d+)段目: ","ขั้นที่ $1: "},new[]{@"(\d+)フレーム(?!目|後に|待って|）)","$1 เฟรม"},new[]{@"経路([\d,]+)","เส้นทาง $1"},new[]{@"(\d+)件","$1 รายการ"},new[]{@"(\d+)個","$1"},new[]{@"(\d+)行","$1 แถว"}};
   foreach(var r in table)rules.Add(new KeyValuePair<Regex,string>(new Regex(r[0],RegexOptions.CultureInvariant),r[1]));
  }
  static string Normalize(string text){return Regex.Replace(text.Replace("&",""),@"[\s:：.…]+$","").Trim();}
  // Translation of one displayed string; returns the input when nothing applies.
  public static string Text(string text){
   if(!Active||string.IsNullOrEmpty(text))return text;
   string value;if(exact.TryGetValue(text,out value))return value;
   if(text.IndexOf('|')>=0){var parts=text.Split('|');if(parts.Length%2==0){for(int i=0;i<parts.Length;i+=2)parts[i]=Text(parts[i]);return string.Join("|",parts);}}
   if(japanese.IsMatch(text)){
    string result=text;foreach(var r in rules)result=r.Key.Replace(result,m=>{string inner=r.Value;for(int g=1;g<m.Groups.Count;g++)inner=inner.Replace("$"+g,m.Groups[g].Value);return inner;});
    if(fragments!=null)result=fragments.Replace(result,m=>exact[m.Value]);
    if(Language=="en")result=Regex.Replace(result,@"[ \t]{2,}"," ");
    return result;
   }
   if(Language=="th"){
    string key=Normalize(text);
    if(normalized.TryGetValue(key,out value)){string suffix=text.EndsWith("...")||text.EndsWith("…")?"…":Regex.IsMatch(text,@":\s*$")?":":"";return value+suffix;}
    foreach(string caption in new[]{"Advanced Model Editor","Model Viewer","Interpolation Editor","Collision Editor","Texture Preview","BrawlCrate Settings"})
     if(text==caption||text.StartsWith(caption+" - ",StringComparison.Ordinal)||text.IndexOf(" - "+caption+" - ",StringComparison.Ordinal)>=0)return text.Replace(caption,Text(caption));
   }
   return text;
  }
  static string Message(string text){
   if(string.IsNullOrEmpty(text))return text;string translated=Text(text);if(translated!=text||japanese.IsMatch(text))return translated;
   return string.Join("\r\n",text.Replace("\r\n","\n").Split('\n').Select(Text));
  }
  public static string PropertyText(string text){string value=Text(text);if(value!=text)return value;string spaced=Regex.Replace(text??"",@"(?<=[a-z0-9])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])"," ");value=Text(spaced);return value!=spaced?value:text;}

  // ---- live UI ----
  public static void Start(string language){
   Load(language);if(!Active||timer!=null)return;
   if(Language=="th"){System.Threading.Thread.CurrentThread.CurrentUICulture=System.Globalization.CultureInfo.GetCultureInfo("th-TH");font=new Font("Leelawadee UI",9F);}
   callback=OnCbt;hook=SetWindowsHookEx(5,callback,IntPtr.Zero,GetCurrentThreadId());
   timer=new Timer{Interval=200};timer.Tick+=(s,e)=>ScanOpenForms();timer.Start();
   Application.Idle+=(s,e)=>ScanOpenForms();
   Application.ApplicationExit+=(s,e)=>{timer.Stop();if(hook!=IntPtr.Zero){UnhookWindowsHookEx(hook);hook=IntPtr.Zero;}};
  }
  public static void ScanOpenForms(){if(running||!Active)return;running=true;try{foreach(var form in Application.OpenForms.Cast<Form>().ToArray())if(!form.IsDisposed)Apply(form);}finally{running=false;}}
  static bool Skip(object tag){return tag as string==NoTranslate;}
  static void SetText(Control control){if(Skip(control.Tag))return;string text=control.Text;string translated=Text(text);
   if(Language=="th"&&control is Label&&control.Width<120){if(translated=="การเลื่อนตำแหน่ง:")translated="เลื่อน:";else if(translated=="การหมุน:")translated="หมุน:";else if(translated=="มาตราส่วน:")translated="ขนาด:";}
   if(translated!=text)control.Text=translated;
   if((control is Button||control is Label||control is CheckBox)&&!control.AutoSize&&TextRenderer.MeasureText(translated,control.Font).Width>control.Width-6)fullText.SetToolTip(control,translated);
  }
  static bool Editable(Control c){return c is TextBoxBase||c is NumericUpDown||c is ComboBox||c is ListBox||c is TreeView;}
  public static void Apply(Control control){
   if(!Active||control==null||control.IsDisposed)return;
   if(watched.Add(control)){
    control.ControlAdded+=(s,e)=>Apply(e.Control);
    control.Disposed+=(s,e)=>{watched.Remove(control);var g=control as PropertyGrid;if(g!=null)grids.Remove(g);};
    if(!Editable(control))control.TextChanged+=(s,e)=>SetText(control);
    if(font!=null&&!(control is TextBoxBase)&&!(control is NumericUpDown)&&!control.Font.FontFamily.Name.Equals("Consolas",StringComparison.OrdinalIgnoreCase))control.Font=font;
    if(Language=="th"){var button=control as Button;if(button!=null&&button.Dock==DockStyle.None&&button.AutoSize)button.MinimumSize=new Size(60,28);}
    var search=control as TextBox;
    if(search!=null&&(search.Name=="txtSearchAnim"||search.Name=="txtSearchBone")){EventHandler placeholder=(s,e)=>{if(search.ForeColor==Color.Gray&&(search.Text=="Search for an animation..."||search.Text=="Search for a bone..."))search.Text=Text(search.Text);};search.TextChanged+=placeholder;search.Leave+=placeholder;placeholder(null,EventArgs.Empty);}
    // Lists and combo boxes hold program values; translate only how items are drawn.
    var list=control as ListControl;
    if(list!=null&&!Skip(control.Tag)&&!(control is ComboBox&&((ComboBox)control).DropDownStyle==ComboBoxStyle.DropDown)){
     var combo=control as ComboBox;
     if(combo!=null&&combo.DrawMode!=DrawMode.Normal){}
     else if(combo!=null&&Language=="th"&&new[]{"editor","cboSpotFunc","cboDistFunc","cboLightType","cboFogType","cboCamProj","cboCamType","colorIndex"}.Contains(combo.Name)){
      combo.DrawMode=DrawMode.OwnerDrawFixed;combo.ItemHeight=Math.Max(combo.ItemHeight,(font??combo.Font).Height+2);
      combo.DrawItem+=(s,e)=>{e.DrawBackground();if(e.Index>=0&&e.Index<combo.Items.Count)TextRenderer.DrawText(e.Graphics,Text(combo.GetItemText(combo.Items[e.Index])),combo.Font,e.Bounds,e.ForeColor,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix);e.DrawFocusRectangle();};}
     else{list.FormattingEnabled=true;list.Format+=(s,e)=>{var v=e.Value as string??(e.Value==null||e.Value is ValueType?null:e.Value.ToString());if(v!=null&&japanese.IsMatch(v))e.Value=Text(v);};RefreshList(control);}
    }
    var dg=control as DataGridView;
    if(dg!=null){dg.CellFormatting+=(s,e)=>{var v=e.Value as string;if(v!=null&&japanese.IsMatch(v)&&!(dg.IsCurrentCellInEditMode&&dg.CurrentCell!=null&&dg.CurrentCell.RowIndex==e.RowIndex&&dg.CurrentCell.ColumnIndex==e.ColumnIndex)){string t=Text(v);if(t!=v){e.Value=t;e.FormattingApplied=true;}}};
     dg.ColumnAdded+=(s,e)=>e.Column.HeaderText=Text(e.Column.HeaderText);}
    var tabs=control as TabControl;if(tabs!=null)tabs.ControlAdded+=(s,e)=>Apply(e.Control);
    var form=control as Form;if(form!=null)form.Shown+=(s,e)=>Apply(form);
   }
   if(!Editable(control))SetText(control);
   if(control.ContextMenuStrip!=null)ApplyItems(control.ContextMenuStrip.Items);
   var strip=control as ToolStrip;if(strip!=null)ApplyItems(strip.Items);
   var grid=control as DataGridView;if(grid!=null)foreach(DataGridViewColumn column in grid.Columns)column.HeaderText=Text(column.HeaderText);
   var pg=control as PropertyGrid;if(pg!=null){if(grids.Add(pg))pg.SelectedObjectsChanged+=(s,e)=>Describe(pg);Describe(pg);}
   foreach(Control child in control.Controls)Apply(child);
  }
  static void RefreshList(Control control){var combo=control as ComboBox;if(combo!=null){combo.Invalidate();return;}var lb=control as ListBox;if(lb!=null)lb.Refresh();}
  static void ApplyItems(ToolStripItemCollection items){foreach(ToolStripItem item in items){
   if(Skip(item.Tag))continue;
   if(!(item is ToolStripControlHost)){string t=Text(item.Text);if(t!=item.Text)item.Text=t;}
   string tip=Message(item.ToolTipText);if(tip!=item.ToolTipText)item.ToolTipText=tip;
   var drop=item as ToolStripDropDownItem;
   if(watchedItems.Add(item)){
    item.Disposed+=(s,e)=>watchedItems.Remove(item);
    item.TextChanged+=(s,e)=>{if(!(item is ToolStripControlHost)&&!Skip(item.Tag)){string t=Text(item.Text);if(t!=item.Text)item.Text=t;}};
    if(drop!=null)drop.DropDownOpening+=(s,e)=>ApplyItems(drop.DropDownItems);
    var host=item as ToolStripControlHost;if(host!=null&&host.Control!=null)Apply(host.Control);
   }
   if(drop!=null&&drop.HasDropDownItems)ApplyItems(drop.DropDownItems);
  }}
  static void Describe(PropertyGrid grid){bool changed=false;foreach(object value in grid.SelectedObjects){
   if(value==null)continue;Type type=value.GetType();if(!type.Assembly.GetName().Name.StartsWith("Brawl",StringComparison.Ordinal)&&type.Assembly!=typeof(Host).Assembly)continue;
   if(described.Add(type)){TypeDescriptor.AddProvider(new Provider(TypeDescriptor.GetProvider(type)),type);changed=true;}
  }if(changed)grid.Refresh();}
  sealed class Provider:TypeDescriptionProvider {public Provider(TypeDescriptionProvider parent):base(parent){}public override ICustomTypeDescriptor GetTypeDescriptor(Type type,object instance){return new Descriptor(base.GetTypeDescriptor(type,instance));}}
  sealed class Descriptor:CustomTypeDescriptor {
   public Descriptor(ICustomTypeDescriptor parent):base(parent){}
   public override PropertyDescriptorCollection GetProperties(){return Wrap(base.GetProperties());}
   public override PropertyDescriptorCollection GetProperties(Attribute[] attributes){return Wrap(base.GetProperties(attributes));}
   static PropertyDescriptorCollection Wrap(PropertyDescriptorCollection p){return new PropertyDescriptorCollection(p.Cast<PropertyDescriptor>().Select(x=>(PropertyDescriptor)new Property(x)).ToArray(),true);}
  }
  sealed class Property:PropertyDescriptor {
   readonly PropertyDescriptor original;public Property(PropertyDescriptor value):base(value){original=value;}
   public override string DisplayName{get{return PropertyText(original.DisplayName);}}
   public override string Category{get{return PropertyText(original.Category);}}
   public override string Description{get{return Message(original.Description);}}
   public override Type ComponentType{get{return original.ComponentType;}}
   public override Type PropertyType{get{return original.PropertyType;}}
   public override bool IsReadOnly{get{return original.IsReadOnly;}}
   public override bool IsBrowsable{get{return original.IsBrowsable;}}
   public override TypeConverter Converter{get{return original.Converter;}}
   public override object GetEditor(Type type){return original.GetEditor(type);}
   public override bool CanResetValue(object component){return original.CanResetValue(component);}
   public override object GetValue(object component){return original.GetValue(component);}
   public override void SetValue(object component,object value){original.SetValue(component,value);}
   public override void ResetValue(object component){original.ResetValue(component);}
   public override bool ShouldSerializeValue(object component){return original.ShouldSerializeValue(component);}
   public override void AddValueChanged(object component,EventHandler handler){original.AddValueChanged(component,handler);}
   public override void RemoveValueChanged(object component,EventHandler handler){original.RemoveValueChanged(component,handler);}
  }
  // MessageBox and common dialogs are not in Application.OpenForms: a thread-local CBT hook translates them on activation.
  delegate IntPtr HookProc(int code,IntPtr wParam,IntPtr lParam);delegate bool EnumProc(IntPtr window,IntPtr parameter);
  static IntPtr OnCbt(int code,IntPtr window,IntPtr lParam){
   if(code==5){try{var form=Control.FromHandle(window) as Form;if(form!=null)Apply(form);TranslateWindow(window,true);EnumChildWindows(window,(child,param)=>{TranslateWindow(child,false);return true;},IntPtr.Zero);}catch(Exception ex){System.Diagnostics.Debug.WriteLine(ex);}}
   return CallNextHookEx(hook,code,window,lParam);
  }
  static void TranslateWindow(IntPtr window,bool caption){
   var cls=new StringBuilder(128);GetClassName(window,cls,cls.Capacity);string name=cls.ToString();
   if(!caption&&name!="Static"&&name!="Button")return;if(!caption&&Control.FromHandle(window)!=null)return;
   var text=new StringBuilder(32768);GetWindowText(window,text,text.Capacity);string source=text.ToString(),value=Message(source);if(source!=value)SetWindowText(window,value);
  }
  [DllImport("user32.dll")]static extern IntPtr SetWindowsHookEx(int kind,HookProc callback,IntPtr module,uint thread);
  [DllImport("user32.dll")]static extern bool UnhookWindowsHookEx(IntPtr handle);
  [DllImport("user32.dll")]static extern IntPtr CallNextHookEx(IntPtr handle,int code,IntPtr wParam,IntPtr lParam);
  [DllImport("kernel32.dll")]static extern uint GetCurrentThreadId();
  [DllImport("user32.dll")]static extern bool EnumChildWindows(IntPtr window,EnumProc callback,IntPtr parameter);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetWindowText(IntPtr window,StringBuilder text,int capacity);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr window,StringBuilder text,int capacity);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern bool SetWindowText(IntPtr window,string text);

  // ---- language menu ----
  public static void InstallMenu(ToolStripMenuItem parent,Form main){
   var menu=new ToolStripMenuItem("表示言語 / Language / ภาษา"){Tag=NoTranslate};
   for(int i=0;i<Languages.Length;i++){string code=Languages[i];var item=new ToolStripMenuItem(LanguageNames[i]){Tag=NoTranslate,Checked=Saved==code};item.Click+=(s,e)=>Choose(code,main);menu.DropDownItems.Add(item);}
   parent.DropDownItems.Add(new ToolStripSeparator());parent.DropDownItems.Add(menu);
  }
  static void Choose(string code,Form main){
   if(code==Saved)return;Saved=code;
   if(MessageBox.Show(main,"表示言語を変更しました。SCHtoolを再起動すると切り替わります。今すぐ再起動しますか？","SCHtool",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
   FormClosedEventHandler restart=(s,e)=>{try{System.Diagnostics.Process.Start(Application.ExecutablePath);}catch(Exception ex){Host.ReportError(ex);}};
   main.FormClosed+=restart;main.Close();if(!main.IsDisposed&&main.Visible)main.FormClosed-=restart;
  }
 }
}
