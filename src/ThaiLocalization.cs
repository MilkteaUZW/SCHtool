// Thai presentation layer. Resource names, values, identifiers and invariant culture are preserved.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace SCHtool {
 public static class ThaiLocalization {
  // Do not initialize fonts or the serializer while BrawlCrate's settings upgrade enumerates types.
  static ThaiLocalization(){}
  static readonly Dictionary<string,string> exact=ReadCatalog();
  static readonly Dictionary<string,string> normalized=NormalizeCatalog();
  static readonly HashSet<Control> watched=new HashSet<Control>();
  static readonly HashSet<ToolStripItem> watchedItems=new HashSet<ToolStripItem>();
  static readonly HashSet<Type> described=new HashSet<Type>();
  static readonly HashSet<PropertyGrid> grids=new HashSet<PropertyGrid>();
  static readonly Font thaiFont=new Font("Leelawadee UI",9F);
  static readonly ToolTip fullText=new ToolTip();
  static Timer timer;
  static bool running;
  static IntPtr hook;
  static HookProc callback;
  public static int TranslationCount {get{return exact.Count;}}
  static Dictionary<string,string> ReadCatalog(){using(var stream=typeof(ThaiLocalization).Assembly.GetManifestResourceStream("SCHtool.th-TH.json"))using(var reader=new StreamReader(stream,Encoding.UTF8))return new JavaScriptSerializer().Deserialize<Dictionary<string,string>>(reader.ReadToEnd());}
  static string Normalize(string text){return Regex.Replace(text.Replace("&",""),@"[\s:：.\u2026]+$","").Trim();}
  static Dictionary<string,string> NormalizeCatalog(){var result=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);foreach(var pair in exact){string key=Normalize(pair.Key);if(key.Length>0)result[key]=pair.Value.Trim();}return result;}
  public static string Text(string text){
   if(string.IsNullOrEmpty(text))return text;
   string value;if(exact.TryGetValue(text,out value))return value;
   // Preserve file filter patterns and the WinForms filter index.
   if(text.IndexOf('|')>=0){var parts=text.Split('|');if(parts.Length%2==0){for(int i=0;i<parts.Length;i+=2)parts[i]=Text(parts[i]);return string.Join("|",parts);}}
   string key=Normalize(text);
   if(normalized.TryGetValue(key,out value)){
    string suffix=text.EndsWith("...")?"…":text.EndsWith("…")?"…":Regex.IsMatch(text,@":\s*$")?":":"";
    return value+suffix;
   }
   // Native editor captions include a document name. Translate only the fixed caption.
   foreach(string caption in new[]{"Advanced Model Editor","Model Viewer","Interpolation Editor","Collision Editor","Texture Preview","BrawlCrate Settings"}){
    if(text==caption||text.StartsWith(caption+" - ",StringComparison.Ordinal)||text.IndexOf(" - "+caption+" - ",StringComparison.Ordinal)>=0)return text.Replace(caption,Text(caption));
   }
   return text;
  }
  static string Message(string text){
   if(string.IsNullOrEmpty(text))return text;
   string translated=Text(text);if(translated!=text)return translated;
   // A dialog can contain a file name followed by a fixed question, or an error followed by a path.
   string fragments=text;
   foreach(var pair in exact.OrderByDescending(p=>p.Key.Length)){
    if(pair.Key.Length<12||pair.Key==pair.Value)continue;
    if(fragments.StartsWith(pair.Key,StringComparison.Ordinal))fragments=pair.Value+fragments.Substring(pair.Key.Length);
    if(fragments.EndsWith(pair.Key,StringComparison.Ordinal))fragments=fragments.Substring(0,fragments.Length-pair.Key.Length)+pair.Value;
   }
   if(fragments!=text)return fragments;
   return string.Join("\r\n",text.Replace("\r\n","\n").Split('\n').Select(Text));
  }
  public static string PropertyText(string text){
   string value=Text(text);if(value!=text)return value;
   string spaced=Regex.Replace(text,@"(?<=[a-z0-9])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])"," ");
   value=Text(spaced);return value!=spaced?value:text;
  }
  public static void Start(){
   if(timer!=null)return;
   // UI culture selects Thai resources; numeric/data culture stays invariant with the original application.
   System.Threading.Thread.CurrentThread.CurrentUICulture=CultureInfo.GetCultureInfo("th-TH");
   callback=OnCbt;hook=SetWindowsHookEx(5,callback,IntPtr.Zero,GetCurrentThreadId());
   timer=new Timer{Interval=200};timer.Tick+=(s,e)=>ScanOpenForms();timer.Start();
   Application.Idle+=(s,e)=>ScanOpenForms();
   Application.ApplicationExit+=(s,e)=>{timer.Stop();if(hook!=IntPtr.Zero){UnhookWindowsHookEx(hook);hook=IntPtr.Zero;}};
  }
  public static void ScanOpenForms(){
   if(running)return;running=true;try{foreach(var form in Application.OpenForms.Cast<Form>().ToArray())if(!form.IsDisposed)Apply(form);}finally{running=false;}
  }
  static void SetText(Control control){string text=control.Text;string translated=Text(text);
   if(control is Label&&control.Width<120){if(translated=="การเลื่อนตำแหน่ง:")translated="เลื่อน:";else if(translated=="การหมุน:")translated="หมุน:";else if(translated=="มาตราส่วน:")translated="ขนาด:";}
   if(translated!=text)control.Text=translated;
   if((control is Button||control is Label||control is CheckBox)&&!control.AutoSize&&TextRenderer.MeasureText(translated,control.Font).Width>control.Width-6)fullText.SetToolTip(control,translated);
  }
  public static void Apply(Control control){
   if(control==null||control.IsDisposed)return;
   bool first=watched.Add(control);
   if(first){
    control.ControlAdded+=(s,e)=>Apply(e.Control);
    control.Disposed+=(s,e)=>{watched.Remove(control);var grid=control as PropertyGrid;if(grid!=null)grids.Remove(grid);};
    if(!(control is TextBoxBase)&&!(control is NumericUpDown)&&!(control is ComboBox)&&!(control is ListBox)&&!(control is TreeView))control.TextChanged+=(s,e)=>SetText(control);
    // Code editors, hex editors and numeric controls retain their deliberate monospace fonts.
    if(!(control is TextBoxBase)&&!(control is NumericUpDown)&&!control.Font.FontFamily.Name.Equals("Consolas",StringComparison.OrdinalIgnoreCase))control.Font=thaiFont;
    var button=control as Button;if(button!=null&&button.Dock==DockStyle.None&&button.AutoSize){button.MinimumSize=new Size(60,28);}
    var form=control as Form;if(form!=null)form.Shown+=(s,e)=>Apply(form);
    var search=control as TextBox;
    if(search!=null&&(search.Name=="txtSearchAnim"||search.Name=="txtSearchBone")){
     EventHandler placeholder=(s,e)=>{if(search.ForeColor==Color.Gray&&(search.Text=="Search for an animation..."||search.Text=="Search for a bone..."))search.Text=Text(search.Text);};
     search.TextChanged+=placeholder;search.Leave+=placeholder;placeholder(null,EventArgs.Empty);
    }
    var combo=control as ComboBox;
    if(combo!=null&&combo.DrawMode==DrawMode.Normal&&new[]{"editor","cboSpotFunc","cboDistFunc","cboLightType","cboFogType","cboCamProj","cboCamType","colorIndex"}.Contains(combo.Name)){
     // Draw translated fixed options while keeping the native enum/index values intact.
     combo.DrawMode=DrawMode.OwnerDrawFixed;combo.ItemHeight=Math.Max(combo.ItemHeight,thaiFont.Height+2);
     combo.DrawItem+=(s,e)=>{e.DrawBackground();if(e.Index>=0&&e.Index<combo.Items.Count)TextRenderer.DrawText(e.Graphics,Text(combo.GetItemText(combo.Items[e.Index])),combo.Font,e.Bounds,e.ForeColor,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix);e.DrawFocusRectangle();};
    }
   }
   if(!(control is TextBoxBase)&&!(control is NumericUpDown)&&!(control is ComboBox)&&!(control is ListBox)&&!(control is TreeView))SetText(control);
   if(control.ContextMenuStrip!=null)ApplyItems(control.ContextMenuStrip.Items);
   var strip=control as ToolStrip;if(strip!=null)ApplyItems(strip.Items);
   var dg=control as DataGridView;if(dg!=null)foreach(DataGridViewColumn column in dg.Columns)column.HeaderText=Text(column.HeaderText);
   var pg=control as PropertyGrid;if(pg!=null){
    if(grids.Add(pg))pg.SelectedObjectsChanged+=(s,e)=>Describe(pg);
    Describe(pg);
   }
   // List values can be resource identifiers. Never translate the contents of lists or trees.
   foreach(Control child in control.Controls)Apply(child);
  }
  static void ApplyItems(ToolStripItemCollection items){foreach(ToolStripItem item in items){
   // Combo boxes hold game profiles, clip IDs and other program values; source translations handle those.
   if(!(item is ToolStripControlHost)){string translated=Text(item.Text);if(translated!=item.Text)item.Text=translated;}
   item.ToolTipText=Message(item.ToolTipText);
   var drop=item as ToolStripDropDownItem;
   if(watchedItems.Add(item)){
    item.Disposed+=(s,e)=>watchedItems.Remove(item);
    if(drop!=null)drop.DropDownOpening+=(s,e)=>ApplyItems(drop.DropDownItems);
   }
   if(drop!=null&&drop.HasDropDownItems)ApplyItems(drop.DropDownItems);
  }}
  static void Describe(PropertyGrid grid){bool changed=false;foreach(object value in grid.SelectedObjects){
   if(value==null)continue;Type type=value.GetType();if(!type.Assembly.GetName().Name.StartsWith("Brawl",StringComparison.Ordinal)&&type.Assembly!=typeof(Host).Assembly)continue;
   if(described.Add(type)){TypeDescriptor.AddProvider(new ThaiProvider(TypeDescriptor.GetProvider(type)),type);changed=true;}
  }if(changed)grid.Refresh();}
  sealed class ThaiProvider:TypeDescriptionProvider {
   public ThaiProvider(TypeDescriptionProvider parent):base(parent){}
   public override ICustomTypeDescriptor GetTypeDescriptor(Type type,object instance){return new ThaiDescriptor(base.GetTypeDescriptor(type,instance));}
  }
  sealed class ThaiDescriptor:CustomTypeDescriptor {
   public ThaiDescriptor(ICustomTypeDescriptor parent):base(parent){}
   public override PropertyDescriptorCollection GetProperties(){return Wrap(base.GetProperties());}
   public override PropertyDescriptorCollection GetProperties(Attribute[] attributes){return Wrap(base.GetProperties(attributes));}
   static PropertyDescriptorCollection Wrap(PropertyDescriptorCollection properties){return new PropertyDescriptorCollection(properties.Cast<PropertyDescriptor>().Select(p=>(PropertyDescriptor)new ThaiProperty(p)).ToArray(),true);}
  }
  sealed class ThaiProperty:PropertyDescriptor {
   readonly PropertyDescriptor original;
   public ThaiProperty(PropertyDescriptor value):base(value){original=value;}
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
  // Native MessageBox and common dialogs do not appear in Application.OpenForms.
  // A thread-local CBT hook translates their static text before activation, without modifying inputs.
  delegate IntPtr HookProc(int code,IntPtr wParam,IntPtr lParam);
  delegate bool EnumProc(IntPtr window,IntPtr parameter);
  static IntPtr OnCbt(int code,IntPtr window,IntPtr lParam){
   if(code==5){try{
    var form=Control.FromHandle(window) as Form;if(form!=null)Apply(form);
    TranslateWindow(window,true);
    EnumChildWindows(window,(child,param)=>{TranslateWindow(child,false);return true;},IntPtr.Zero);
   }catch(Exception ex){System.Diagnostics.Debug.WriteLine(ex);}}
   return CallNextHookEx(hook,code,window,lParam);
  }
  static void TranslateWindow(IntPtr window,bool caption){
   var cls=new StringBuilder(128);GetClassName(window,cls,cls.Capacity);string name=cls.ToString();
   if(!caption&&name!="Static"&&name!="Button")return;
   // Managed controls are handled above, including editable controls that must be left alone.
   if(!caption&&Control.FromHandle(window)!=null)return;
   var text=new StringBuilder(32768);GetWindowText(window,text,text.Capacity);string source=text.ToString(),value=Message(source);
   if(source!=value)SetWindowText(window,value);
  }
  [DllImport("user32.dll")]static extern IntPtr SetWindowsHookEx(int kind,HookProc callback,IntPtr module,uint thread);
  [DllImport("user32.dll")]static extern bool UnhookWindowsHookEx(IntPtr handle);
  [DllImport("user32.dll")]static extern IntPtr CallNextHookEx(IntPtr handle,int code,IntPtr wParam,IntPtr lParam);
  [DllImport("kernel32.dll")]static extern uint GetCurrentThreadId();
  [DllImport("user32.dll")]static extern bool EnumChildWindows(IntPtr window,EnumProc callback,IntPtr parameter);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetWindowText(IntPtr window,StringBuilder text,int capacity);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr window,StringBuilder text,int capacity);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern bool SetWindowText(IntPtr window,string text);
 }
}
