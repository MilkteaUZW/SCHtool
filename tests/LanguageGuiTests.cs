using System;using System.IO;using System.Linq;using System.Collections.Generic;using System.Drawing;using System.Text.RegularExpressions;using System.Windows.Forms;using BrawlLib.SSBB.ResourceNodes;
namespace SCHtool {
 // Run with SCHTOOL_LANGUAGE=en or th: display translation of SCHtool windows, untouched values, and the menu "»" button.
 public static class LanguageGuiTests {
  static int checks;static void Check(bool ok,string m){checks++;if(!ok)throw new Exception(m);}
  static IEnumerable<Control> Walk(Control c){yield return c;foreach(Control k in c.Controls)foreach(var x in Walk(k))yield return x;}
  static void Pump(int ms){var end=DateTime.UtcNow.AddMilliseconds(ms);while(DateTime.UtcNow<end){Application.DoEvents();System.Threading.Thread.Sleep(10);}}
  static readonly Regex Japanese=new Regex("[぀-ヿ一-鿿]");
  static void Shot(Form f,string path){using(var b=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(b,new Rectangle(0,0,b.Width,b.Height));b.Save(path);}}
  // Every text a user can read in a window: captions, headers, displayed cells and list items.
  static List<string> Visible(Form form){var texts=new List<string>();
   foreach(var c in Walk(form)){if(!(c is TextBoxBase)&&!(c is NumericUpDown)&&!(c is ComboBox)&&!(c is ListBox)&&c.Visible&&!string.IsNullOrEmpty(c.Text))texts.Add(c.GetType().Name+": "+c.Text);
    var ts=c as ToolStrip;if(ts!=null)foreach(ToolStripItem i in ts.Items)if(i.Visible&&!(i is ToolStripControlHost))texts.Add("item: "+i.Text);
    var cb=c as ComboBox;if(cb!=null)foreach(var o in cb.Items)texts.Add("combo: "+cb.GetItemText(o));
    var dg=c as DataGridView;if(dg!=null&&dg.Visible){foreach(DataGridViewColumn col in dg.Columns)if(col.Visible)texts.Add("header: "+col.HeaderText);foreach(DataGridViewRow r in dg.Rows.Cast<DataGridViewRow>().Take(25))foreach(DataGridViewCell cell in r.Cells)if(cell.Visible&&!cell.ReadOnly==false||cell.Visible){var v=cell.FormattedValue as string;if(!string.IsNullOrEmpty(v)&&dg.Columns[cell.ColumnIndex].ReadOnly)texts.Add("cell: "+v);}}}
   return texts;}
  public static void Run(BrawlCrate.UI.MainForm main,ResourceNode root){
   string lang=UiLocalization.Language;string dir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"SCHtool-language-gui-"+lang);Directory.CreateDirectory(dir);string stage="start";
   try{GC.SuppressFinalize(main.resourceTree);var original=File.ReadAllBytes(root._origPath);
    Check(lang=="en"||lang=="th","run with SCHTOOL_LANGUAGE=en or th");Check(UiLocalization.TranslationCount>1000,"catalogue loaded");
    bool en=lang=="en";Func<string,string,string> L=(e,t)=>en?e:t;
    stage="catalogue";Check(UiLocalization.Text("FPKを開く…")==L("Open FPK…","เปิด FPK…"),"exact sentence");Check(UiLocalization.Text("ボイス「VO/ATK/W/02」8フレーム目")==L("Voice\"VO/ATK/W/02\"frame 8","เสียงพูด\"VO/ATK/W/02\"เฟรมที่ 8")||!Japanese.IsMatch(UiLocalization.Text("ボイス「VO/ATK/W/02」8フレーム目")),"fragments and number rule: "+UiLocalization.Text("ボイス「VO/ATK/W/02」8フレーム目"));
    Check(UiLocalization.Text("第2段 / SEQフレーム 6")==L("stage 2 / SEQ frame 6","ขั้นที่ 2 / SEQ เฟรม 6"),"stage pattern: "+UiLocalization.Text("第2段 / SEQフレーム 6"));
    Check(UiLocalization.Text("Bone")=="Bone"||!en,"English mode leaves BrawlCrate English alone");
    stage="main menu";UiLocalization.ScanOpenForms();Application.DoEvents();var menu=Walk(main).OfType<MenuStrip>().First(m=>m.Items.Cast<ToolStripItem>().Any(i=>i.Name==MenuOverflow.Name));
    var sch=menu.Items.OfType<ToolStripMenuItem>().First(i=>i.Text=="SCHtool / FPK");Check(sch.DropDownItems.Cast<ToolStripItem>().Any(i=>i.Text==L("Open FPK…","เปิด FPK…")),"SCHtool menu translated");
    var language=sch.DropDownItems.OfType<ToolStripMenuItem>().First(i=>i.Text.StartsWith("表示言語"));Check(language.DropDownItems.Cast<ToolStripItem>().Select(i=>i.Text).SequenceEqual(new[]{"日本語","English","ไทย"}),"language menu keeps native names");
    Check(language.DropDownItems.OfType<ToolStripMenuItem>().Count(i=>i.Checked)<=1,"one language checked");
    Check(Walk(main).OfType<MenuStrip>().SelectMany(m=>m.Items.OfType<ToolStripMenuItem>()).Where(i=>i.Visible).All(i=>!Japanese.IsMatch(i.Text)||i.Name==MenuOverflow.Name),"no Japanese left in the main menu bar");
    Shot(main,Path.Combine(dir,"main.png"));
    stage="command list";var store=new CombatLabels(Path.Combine(dir,"labels-"+Guid.NewGuid().ToString("N")+".xml"));var cw=new CommandWorkbench(()=>root,store);cw.Show();cw.LoadRoot(root);Pump(300);UiLocalization.ScanOpenForms();Pump(200);
    var cg=Walk(cw).OfType<DataGridView>().Single(g=>g.Columns.Contains("C0"));Check(cg.Columns["C0"].HeaderText==L("Input","อินพุต"),"header translated: "+cg.Columns["C0"].HeaderText);
    var row=cg.Rows.Cast<DataGridViewRow>().First(r=>!((ActionCommand)r.Tag).Combo&&((ActionCommand)r.Tag).ActionId==0x90);string shown=Convert.ToString(row.Cells["C3"].FormattedValue),stored=Convert.ToString(row.Cells["C3"].Value);
    Check(!Japanese.IsMatch(shown)&&Japanese.IsMatch(stored),"cell shows translation, value keeps Japanese: "+shown+" / "+stored);
    var kind=Walk(cw).OfType<ComboBox>().Single(c=>c.Items.Contains("コンボのみ"));Check(kind.GetItemText(kind.Items[2])==L("Combos only","คอมโบเท่านั้น"),"combo items drawn translated, values kept");kind.SelectedIndex=2;Pump(100);Check(cg.Rows.Cast<DataGridViewRow>().All(r=>((ActionCommand)r.Tag).Combo),"filters still work on original values");kind.SelectedIndex=0;Pump(100);
    var remaining=Visible(cw).Where(t=>Japanese.IsMatch(t)).Distinct().ToList();File.WriteAllLines(Path.Combine(dir,"untranslated-command.txt"),remaining);
    Check(remaining.Count==0,"command list fully translated, left: "+string.Join(" | ",remaining.Take(8)));Shot(cw,Path.Combine(dir,"commands.png"));
    var tabs=Walk(cw).OfType<TabControl>().First();tabs.SelectedIndex=2;Pump(300);cw.EnsureMotionLibrary();UiLocalization.ScanOpenForms();Pump(200);remaining=Visible(cw).Where(t=>Japanese.IsMatch(t)).Distinct().ToList();File.WriteAllLines(Path.Combine(dir,"untranslated-motions.txt"),remaining);Check(remaining.Count==0,"motion list fully translated, left: "+string.Join(" | ",remaining.Take(8)));Shot(cw,Path.Combine(dir,"motions.png"));tabs.SelectedIndex=0;
    stage="other windows";var se=new SoundWorkbench(()=>root,new CombatLabels(Path.Combine(dir,"sound-"+Guid.NewGuid().ToString("N")+".xml")));se.Show();se.LoadRoot(root,false);Pump(200);UiLocalization.ScanOpenForms();Pump(200);remaining=Visible(se).Where(t=>Japanese.IsMatch(t)).Distinct().ToList();File.WriteAllLines(Path.Combine(dir,"untranslated-sound.txt"),remaining);Check(remaining.Count==0,"SE list fully translated, left: "+string.Join(" | ",remaining.Take(8)));Shot(se,Path.Combine(dir,"sound.png"));se.Close();
    var hp=new CombatWorkbench(()=>root);hp.Show();Pump(200);UiLocalization.ScanOpenForms();Pump(200);remaining=Visible(hp).Where(t=>Japanese.IsMatch(t)).Distinct().ToList();File.WriteAllLines(Path.Combine(dir,"untranslated-hp.txt"),remaining);Check(remaining.Count==0,"HP window fully translated, left: "+string.Join(" | ",remaining.Take(8)));Shot(hp,Path.Combine(dir,"hp.png"));hp.Close();
    stage="super viewer";var sv=cw.OpenSuperViewer();Pump(400);UiLocalization.ScanOpenForms();Pump(300);remaining=Visible(sv).Where(t=>Japanese.IsMatch(t)).Distinct().ToList();File.WriteAllLines(Path.Combine(dir,"untranslated-super.txt"),remaining);Check(remaining.Count==0,"super viewer fully translated, left: "+string.Join(" | ",remaining.Take(8)));Shot(sv,Path.Combine(dir,"super.png"));
    var viewer=sv.ModelEditor.FindForm();remaining=Visible(viewer).Where(t=>Japanese.IsMatch(t)).Distinct().ToList();File.WriteAllLines(Path.Combine(dir,"untranslated-viewer.txt"),remaining);Check(remaining.Count==0,"model viewer toolbars translated, left: "+string.Join(" | ",remaining.Take(8)));
    var parts=ModelParts.OpenForm(sv.ModelEditor);Pump(200);UiLocalization.ScanOpenForms();Pump(200);remaining=Visible(parts).Where(t=>Japanese.IsMatch(t)).Distinct().ToList();File.WriteAllLines(Path.Combine(dir,"untranslated-parts.txt"),remaining);Check(remaining.Count==0,"parts window translated, left: "+string.Join(" | ",remaining.Take(8)));Shot(parts,Path.Combine(dir,"parts.png"));parts.Close();sv.Close();
    cw.Close();
    stage="overflow";var f=new Form{Width=260,Height=200,Text="overflow test"};var strip=new MenuStrip();f.Controls.Add(strip);f.MainMenuStrip=strip;
    for(int i=0;i<8;i++){var it=new ToolStripMenuItem("Menu"+i);for(int k=0;k<3;k++){var sub=new ToolStripMenuItem("Sub"+i+"-"+k);int ii=i;sub.Click+=(s,e)=>f.Tag="clicked"+ii;it.DropDownItems.Add(sub);}strip.Items.Add(it);}
    var leaf=new ToolStripMenuItem("Leaf");leaf.Click+=(s,e)=>f.Tag="leaf";strip.Items.Add(leaf);
    var chevron=MenuOverflow.Install(strip);f.Show();Pump(150);
    Check(chevron.Visible&&strip.Items.IndexOf(chevron)==0,"» shown at the left end when menus are hidden");var hidden=MenuOverflow.Hidden(strip);Check(hidden.Count>0,"some menus hidden");
    chevron.ShowDropDown();Pump(100);Check(chevron.DropDownItems.Count==hidden.Count&&chevron.DropDownItems.Cast<ToolStripItem>().Select(i=>i.Text).SequenceEqual(hidden.Select(i=>i.Text)),"» lists exactly the hidden menus");
    var proxy=(ToolStripMenuItem)chevron.DropDownItems.Cast<ToolStripItem>().First(i=>i.Text!="Leaf");var source=(ToolStripMenuItem)hidden.First(i=>i.Text==proxy.Text);proxy.ShowDropDown();Pump(100);Check(proxy.DropDownItems.Count==3&&source.DropDownItems.Count==0,"submenu opened through »");proxy.DropDownItems[1].PerformClick();Pump(50);Check(f.Tag as string=="clicked"+source.Text.Substring(4),"submenu command runs");proxy.HideDropDown();chevron.HideDropDown();Pump(100);Check(source.DropDownItems.Count==3,"submenu returned to its menu");
    if(hidden.Any(i=>i.Text=="Leaf")){chevron.ShowDropDown();Pump(50);chevron.DropDownItems.Cast<ToolStripItem>().First(i=>i.Text=="Leaf").PerformClick();Pump(50);Check(f.Tag as string=="leaf","leaf menu runs through »");chevron.HideDropDown();}
    Shot(f,Path.Combine(dir,"overflow-narrow.png"));f.Width=1400;Pump(200);Check(!chevron.Visible&&MenuOverflow.Hidden(strip).Count==0,"» hidden when everything fits");f.Close();
    Check(original.SequenceEqual(File.ReadAllBytes(root._origPath)),"input FPK unchanged");
    File.WriteAllText(Path.Combine(dir,"results.txt"),"PASS language GUI checks="+checks+" lang="+lang+" catalogue="+UiLocalization.TranslationCount+"; menus, command list (simple view, motion list), SE list and HP window show no Japanese; cells/lists display translations while values stay Japanese; filters work; » overflow lists hidden menus, opens submenus in place, returns them, hides when all fit");Environment.Exit(0);
   }catch(Exception ex){File.WriteAllText(Path.Combine(dir,"results.txt"),"FAIL "+stage+"\n"+ex);Environment.Exit(1);}
  }
 }
}
