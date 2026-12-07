using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows.Forms;
using System.Drawing;
using BrawlCrate.UI;
using BrawlCrate.NodeWrappers;
using BrawlLib.SSBB.ResourceNodes;

[assembly: AssemblyTitle("SCHtool")]
[assembly: AssemblyProduct("SCHtool")]
[assembly: AssemblyDescription("Super Climax Heroes FPK editor powered by BrawlCrate")]
#if THAI
[assembly: AssemblyVersion("1.4.0.0")]
#else
[assembly: AssemblyVersion("2.8.0.0")]
#endif
namespace SCHtool {
 public static class Host {
  static readonly Type Program=typeof(MainForm).Assembly.GetType("BrawlCrate.Program",true);
  static readonly BindingFlags Static=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static;
  static MainForm form;
  static MenuStrip FindMenu(Control parent){foreach(Control child in parent.Controls){var menu=child as MenuStrip;if(menu!=null)return menu;menu=FindMenu(child);if(menu!=null)return menu;}return null;}
  static object Call(string name,Type[] types,params object[] args){return Program.GetMethod(name,Static,null,types,null).Invoke(null,args);}
  static ResourceNode Root {get{return (ResourceNode)Program.GetProperty("RootNode",Static).GetValue(null,null);}}
  static ResourceNode Selected() {
   var tree=(TreeView)typeof(MainForm).GetField("resourceTree",BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).GetValue(form);
   var wrapper=tree.SelectedNode as BaseWrapper;return wrapper==null?null:wrapper.Resource;
  }
  internal static void ReportError(Exception ex){try{File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"SCHtool-error.log"),DateTime.Now.ToString("s")+Environment.NewLine+ex+Environment.NewLine+Environment.NewLine);}catch(IOException){}catch(UnauthorizedAccessException){}}
  static void Safe(Action action){try{action();}catch(Exception ex){while(ex is TargetInvocationException&&ex.InnerException!=null)ex=ex.InnerException;ReportError(ex);MessageBox.Show(form,ex.Message+"\n詳細: SCHtool-error.log","SCHtool",MessageBoxButtons.OK,MessageBoxIcon.Error);}}
  [STAThread] public static void Main(string[] args) {DesktopPin.Install();
   try {
    bool editSmoke=args.Length>0&&args[0]=="--motion-edit-smoke";
    bool motionSmoke=args.Length>0&&(args[0]=="--mot-smoke"||editSmoke);
    bool binSmoke=false;bool chrSmoke=false;
#if !THAI
    chrSmoke=args.Length>0&&(args[0]=="--parts-smoke"||args[0]=="--language-smoke"||args[0]=="--chrsel-smoke"||args[0]=="--command-close-smoke"||args[0]=="--command-smoke"||args[0]=="--sound-smoke"||args[0]=="--close-smoke"||args[0]=="--combat-smoke"||args[0]=="--display-smoke"||args[0]=="--scn-smoke"||args[0]=="--woriginal-smoke"||args[0]=="--wchr0-smoke"||args[0]=="--dktransfer-smoke");
    binSmoke=args.Length>0&&args[0]=="--wbin-smoke";
#endif
    bool smoke=args.Length>0&&(args[0]=="--smoke"||motionSmoke||binSmoke||chrSmoke);
    string fileArgument=args.Length>(smoke?1:0)?Path.GetFullPath(args[smoke?1:0]):null;
    Directory.SetCurrentDirectory(AppDomain.CurrentDomain.BaseDirectory);
    // NodeFactory also discovers parsers in the entry assembly. AddParser is idempotently
    // guarded here because the shipped BrawlLib already supports that discovery.
    var parsers=typeof(NodeFactory).GetField("_parsers",Static).GetValue(null) as System.Collections.IEnumerable;
    bool registered=false;foreach(Delegate parser in parsers)if(parser.Method.DeclaringType==typeof(FpkNode))registered=true;
    if(!registered)NodeFactory.AddParser(typeof(FpkNode));
    foreach(var nodeType in new[]{typeof(MotNode),typeof(SchmNode)}){bool found=false;foreach(Delegate parser in parsers)if(parser.Method.DeclaringType==nodeType)found=true;if(!found)NodeFactory.AddParser(nodeType);}
#if !THAI
    foreach(var nodeType in new[]{typeof(WBinNode),typeof(WBinRawNode)}){bool found=false;foreach(Delegate parser in parsers)if(parser.Method.DeclaringType==nodeType)found=true;if(!found)NodeFactory.AddParser(nodeType);}
#endif
    // Initialize BrawlCrate, then set the application name before constructing its window.
    Program.GetField("AssemblyTitleFull",Static).SetValue(null,"SCHtool 1.4 — SCH / Dragon Knight MOT Editor");
    Program.GetField("AssemblyTitleShort",Static).SetValue(null,"SCHtool 1.4");
#if THAI
    Program.GetField("AssemblyTitleFull",Static).SetValue(null,"SCHtool 1.4 — ภาษาไทย — ตัวแก้ไข MOT ของ SCH / Dragon Knight");
    Program.GetField("AssemblyTitleShort",Static).SetValue(null,"SCHtool 1.4 TH");
#else
    Program.GetField("AssemblyTitleFull",Static).SetValue(null,"SCHtool 2.8 — SCH / Dragon Knight / Climax Heroes W BIN Editor");
    Program.GetField("AssemblyTitleShort",Static).SetValue(null,"SCHtool 2.8");
#endif
    var settings=typeof(MainForm).Assembly.GetType("BrawlCrate.Properties.Settings");var instance=settings.GetProperty("Default",Static).GetValue(null,null);settings.GetProperty("UpdateAutomatically").SetValue(instance,false,null);
    if(smoke)settings.GetProperty("APIEnabled").SetValue(instance,true,null);
    form=MainForm.Instance;Application.ThreadException+=(sender,e)=>ReportError(e.Exception);
#if THAI
    // BrawlCrate sets WinForms exception policy during initialization. Install hooks afterwards.
    ThaiLocalization.Start();
#else
    // Display language (Japanese default / English / Thai). Automated tests use Japanese unless SCHTOOL_LANGUAGE is set.
    {string language=smoke?(Environment.GetEnvironmentVariable("SCHTOOL_LANGUAGE")??"ja"):UiLocalization.Saved;if(language!="ja")UiLocalization.Start(language);}
#endif
    form.FormClosing+=(s,e)=>{if(!MotionWorkbench.CloseAll())e.Cancel=true;};
    if(smoke && !(bool)typeof(MainForm).Assembly.GetType("BrawlCrate.API.BrawlAPIInternal").GetProperty("PythonEnabled",Static).GetValue(null,null))throw new InvalidOperationException("BrawlAPI Python initialization failed");
    string iconPath=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"SCHtool.ico");
    if(File.Exists(iconPath))form.Icon=new Icon(iconPath);
    var open=(OpenFileDialog)Program.GetField("OpenDlg",Static).GetValue(null);
    open.Filter="SCHtool (*.fpk;*.mot;*.schm;*.brres)|*.fpk;*.mot;*.schm;*.brres|All files (*.*)|*.*";
    var menu=FindMenu(form);
    if(menu==null)throw new InvalidOperationException("BrawlCrateのメニューが見つかりません。");
#if THAI
    // Native BrawlCrate confines its menu to the narrow resource-tree pane.
    // Use the full window width so the Thai menus remain accessible.
    form.Controls.Add(menu);menu.Dock=DockStyle.Top;menu.CanOverflow=true;
    form.Controls.SetChildIndex(menu,form.Controls.Count-1);
#endif
    var sch=new ToolStripMenuItem("SCHtool / FPK");menu.Items.Insert(0,sch);
    Add(sch,"FPKを開く…",Open,Keys.Control|Keys.Alt|Keys.O);
    Add(sch,"FPKを閉じる",CloseFpk,Keys.Control|Keys.Alt|Keys.W);
    Add(sch,"FPKを保存",()=>Save(false),Keys.Control|Keys.Alt|Keys.S);
    Add(sch,"FPKを名前を付けて保存…",()=>Save(true));sch.DropDownItems.Add(new ToolStripSeparator());
    Add(sch,"内部ファイルを追加…",Import);
    Add(sch,"選択ファイルを置換…",Replace);
    Add(sch,"選択ファイルの名前を変更…",Rename);
    Add(sch,"選択ファイルを削除",Delete);
    Add(sch,"選択ファイルをバイナリ編集…",HexEdit);sch.DropDownItems.Add(new ToolStripSeparator());
    Add(sch,"テクスチャを表示・PNGで編集…",Texture);
    Add(sch,"選択MOTをモデルエディターへ読み込む",()=>{var member=Member();if(!member.Name.EndsWith(".mot",StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("MOTファイルを選択してください。");MotEditorIntegration.LoadSelected(member);});
    Add(sch,"すべて展開…",Extract);
    var motions=new ToolStripMenuItem("MOT / SCHM");menu.Items.Insert(1,motions);
    Add(motions,"MOT / SCHMを開く…",OpenMotions);
    Add(motions,"新規MOT…",()=>MotionWorkbench.Open(new MotArchive().Build(),"new.mot",MotEditorIntegration.LastEditor,null,false,null,MotionGame.SuperClimaxHeroes));
    Add(motions,"選択MOT / SCHMの内部・フレーム編集…",OpenMotionEditor);
    var resourceTree=(TreeView)typeof(MainForm).GetField("resourceTree",BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).GetValue(form);
    resourceTree.NodeMouseDoubleClick+=(s,e)=>{var node=e.Node as BaseWrapper;if(node!=null&&(node.Resource is MotNode||node.Resource is SchmNode))Safe(OpenMotionEditor);};
    Add(sch,"使い方",()=>System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"README.md")){UseShellExecute=true}));
#if !THAI
    WBinUi.Install(form,menu);
    CombatIntegration.Install(menu,()=>Root);SoundIntegration.Install(menu,()=>Root);CommandIntegration.Install(menu,()=>Root);ChrselIntegration.Install(menu,()=>Root);form.FormClosing+=(s,e)=>{if(!e.Cancel&&!ChrselIntegration.CloseAll())e.Cancel=true;if(!e.Cancel&&!CommandIntegration.CloseAll())e.Cancel=true;if(!e.Cancel&&!SoundIntegration.CloseAll())e.Cancel=true;};
    form.FormClosing+=(s,e)=>{if(!e.Cancel&&!CombatIntegration.CloseAll())e.Cancel=true;};
    UiLocalization.InstallMenu(sch,form);MenuOverflow.Install(menu);
    if(chrSmoke)form.Shown+=(s,e)=>form.BeginInvoke((Action)(()=>{if(args[0]=="--parts-smoke")ModelPartsGuiTests.Run(form,args[1],args[2]);else if(args[0]=="--language-smoke")LanguageGuiTests.Run(form,Root);else if(args[0]=="--chrsel-smoke")ChrselGuiTests.Run(form,Root);else if(args[0]=="--command-close-smoke")CommandCloseTests.Run(form,args[1]);else if(args[0]=="--command-smoke")CommandGuiTests.Run(form,Root,args[2],args.Length>3?args[3]:null);else if(args[0]=="--sound-smoke")SoundGuiTests.Run(form,Root,args[2],args[3]);else if(args[0]=="--close-smoke")FpkCloseTests.Run(form,args[1]);else if(args[0]=="--combat-smoke")CombatGuiTests.Run(form,Root);else if(args[0]=="--display-smoke")ModelDisplayTests.Run(form,Root);else if(args[0]=="--scn-smoke")ScnCameraTests.Run(form,args[1],args[2],args[3]);else if(args[0]=="--woriginal-smoke")WChr0GuiTest.RunOriginal(args[1],Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"SCHtool-woriginal-gui"));else WChr0GuiTest.Run(args[0]=="--dktransfer-smoke"?new[]{args[2],args[1],Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"SCHtool-dktransfer-gui"),args[3]}:new[]{args[2],args[1],Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"SCHtool-chr0-gui")});}));
    if(binSmoke)form.Shown+=(s,e)=>form.BeginInvoke((Action)(()=>WBinGuiSmoke.Run(form,args[1],args[2])));
#endif
    if(fileArgument!=null){if(Path.GetExtension(fileArgument).Equals(".fpk",StringComparison.OrdinalIgnoreCase))FpkArchive.Parse(File.ReadAllBytes(fileArgument));Call("Open",new[]{typeof(string)},fileArgument);}
    if(smoke&&!motionSmoke&&!binSmoke&&!chrSmoke)form.Shown+=(s,e)=>form.BeginInvoke((Action)(()=>{try{var fpk=Archive();var tex=TextureEditing.FindTexture(fpk);if(tex!=null)form.TargetResource(tex);using(var bitmap=new Bitmap(form.Width,form.Height)){form.DrawToBitmap(bitmap,new Rectangle(0,0,bitmap.Width,bitmap.Height));bitmap.Save("SCHtool-smoke.png");}string description="PASS title="+form.Text+" members="+fpk.Children.Count+" texture="+(tex==null?"none":tex.Name);string temp=Path.Combine(Path.GetTempPath(),"SCHtool-gui-"+Guid.NewGuid().ToString("N")+".fpk");fpk.Export(temp);Call("Open",new[]{typeof(string)},temp);var editable=Archive();var member=editable.Children.Last();string renamed="schtool-gui-test.bin";member.Name=renamed;if(!(bool)Call("Save",new[]{typeof(bool)},false))throw new Exception("BrawlCrate Program.Save failed");if(FpkArchive.Parse(File.ReadAllBytes(temp)).Entries.Last().Name!=renamed)throw new Exception("GUI saved name differs");VerifyClose(temp);description+="; GUI edit/save=PASS; close clean/cancel/save-failure/save/discard=PASS; embedded icon=PASS; output="+temp;File.WriteAllText("SCHtool-smoke.txt",description);form.Close();}catch(Exception ex){File.WriteAllText("SCHtool-smoke.txt",ex.ToString());Environment.Exit(1);}}));
    MotEditorIntegration.Start(()=>Root);
#if !THAI
    WChr0Integration.Start();
    ModelDisplayIntegration.Start();
    ScnCameraIntegration.Start(()=>Root);
    Add(sch,"SCN0カメラ・モーション同時再生…",()=>ScnCameraIntegration.Open(MotEditorIntegration.LastEditor));
    form.FormClosing+=(s,e)=>{if(!e.Cancel&&!ScnCameraIntegration.CloseAll())e.Cancel=true;};
#endif
    if(motionSmoke)form.Shown+=(s,e)=>form.BeginInvoke((Action)(()=>{try{if(editSmoke)MotEditorIntegration.EditSmoke(form,Root,args[2]);else MotEditorIntegration.Smoke(form,Root,args[2]);}catch(Exception ex){File.WriteAllText("SCHtool-mot-smoke.txt",ex.ToString());Environment.Exit(1);}}));
    Application.Run(form);
   }catch(Exception ex){File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"SCHtool-error.log"),ex.ToString());if(args.Length==0||args[0]!="--smoke")MessageBox.Show(ex.ToString(),"SCHtool 起動エラー");Environment.ExitCode=1;}
  }
  static void Add(ToolStripMenuItem parent,string title,Action action,Keys keys=Keys.None){var item=new ToolStripMenuItem(title);item.ShortcutKeys=keys;item.Click+=(s,e)=>Safe(action);parent.DropDownItems.Add(item);}
  static void OpenMotions(){using(var d=new OpenFileDialog{Filter="MOT / SCHM (*.mot;*.schm)|*.mot;*.schm"})if(d.ShowDialog(form)==DialogResult.OK){byte[] bytes=File.ReadAllBytes(d.FileName);bool schm=Path.GetExtension(d.FileName).Equals(".schm",StringComparison.OrdinalIgnoreCase);if(schm)MotArchive.ReadClip(bytes,0);else MotArchive.Parse(bytes);if(!(bool)Call("Open",new[]{typeof(string)},d.FileName))return;if(Root is MotNode||Root is SchmNode)OpenMotionEditor();else MotionWorkbench.Open(bytes,d.FileName,MotEditorIntegration.LastEditor,null,schm);}}
  static void OpenMotionEditor(){
   var node=Selected()??Root;var mot=node as MotNode;var schm=node as SchmNode;if(mot==null&&schm==null)throw new InvalidOperationException("MOTまたはSCHMを選択してください。");
   MotionWorkbench workbench=null;bool alive=true;ResourceEventHandler disposing=n=>alive=false;node.Disposing+=disposing;byte[] baseline=mot!=null?mot.Serialize():schm.Serialize();MotionGame game=mot!=null?mot.Game:schm.Game;string profilePath=node==Root?(string)Program.GetProperty("RootPath",Static).GetValue(null,null):null;var savedGame=MotProfiles.ReadSidecar(profilePath,baseline);if(savedGame!=MotionGame.Unknown){game=savedGame;if(mot!=null)mot.LoadProfile(game);else schm.Game=game;}
   Action<byte[]> commit=bytes=>{if(!alive)throw new InvalidOperationException("元のファイルは閉じられました。別ファイルとして保存してください。");byte[] current=mot!=null?mot.Serialize():schm.Serialize();if(!current.SequenceEqual(baseline))throw new InvalidOperationException("元のツリーが別の操作で変更されています。上書きを避けるため、MOT/SCHMとして別途保存してください。");if(mot!=null){mot.Game=workbench.Game;mot.Apply(bytes);}else{var a=MotArchive.Parse(bytes,workbench.Game);if(a.Entries.Count!=1)throw new InvalidOperationException("元のSCHMへ適用するにはモーションを1個にしてください。複数の場合はMOTとして保存できます。");schm.Game=workbench.Game;schm.Apply(a.Entries[0].Bytes);}baseline=mot!=null?mot.Serialize():schm.Serialize();form.TargetResource(node);};
   workbench=MotionWorkbench.Open(baseline,node.Name,MotEditorIntegration.LastEditor,commit,schm!=null,(path,bytes,isSchm)=>{
    string rootPath=(string)Program.GetProperty("RootPath",Static).GetValue(null,null);
    if(alive&&node==Root&&!string.IsNullOrEmpty(rootPath)&&Path.GetFullPath(path).Equals(Path.GetFullPath(rootPath),StringComparison.OrdinalIgnoreCase)&&isSchm==(schm!=null)){
     commit(isSchm?MotArchive.Single(bytes,schm.MotionId).Build():bytes);node.Export(path);form.UpdateName();
    }else MotArchive.Save(path,bytes,isSchm);
   },game);
   workbench.FormClosed+=(s,e)=>node.Disposing-=disposing;
  }
  static FpkNode Archive(){var fpk=Root as FpkNode;if(fpk==null)throw new InvalidOperationException("先にFPKを開いてください。");return fpk;}
  static ResourceNode Member(){var node=Selected();if(node==null||node.Parent!=Archive())throw new InvalidOperationException("FPK直下の内部ファイルを選択してください。");return node;}
  static void Open(){using(var d=new OpenFileDialog{Title="SCHtool — FPKを開く",Filter="FPK (*.fpk)|*.fpk|All files (*.*)|*.*"})if(d.ShowDialog(form)==DialogResult.OK){FpkArchive.Parse(File.ReadAllBytes(d.FileName));Call("Open",new[]{typeof(string)},d.FileName);}}
  static void CloseFpk(){CloseFpk(
   ()=>MessageBox.Show(form,"FPKの変更を保存してから閉じますか？\n［はい］保存して閉じる\n［いいえ］変更を破棄して閉じる\n［キャンセル］編集を続ける","SCHtool — FPKを閉じる",MessageBoxButtons.YesNoCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button3),
   ()=>(bool)Call("Save",new[]{typeof(bool)},false));}
  static void CloseFpk(Func<DialogResult> confirm,Func<bool> save){
   if(Root==null)return;
   var fpk=Archive();bool discard=false;
   if(fpk.IsDirty){
    var answer=confirm();
    if(answer==DialogResult.Cancel)return;
    if(answer==DialogResult.Yes && !save())return;
    discard=answer==DialogResult.No;
   }
   Call("Close",new[]{typeof(bool)},discard);
  }
  static void VerifyClose(string path){
   CloseFpk();if(Root!=null)throw new Exception("Clean close failed");
   Call("Open",new[]{typeof(string)},path);var edited=Archive();edited.Children.Last().Name="close-save-test.bin";
   CloseFpk(()=>DialogResult.Cancel,()=>{throw new Exception("Cancel attempted save");});
   if(Root!=edited)throw new Exception("Cancel closed the FPK");
   CloseFpk(()=>DialogResult.Yes,()=>false);if(Root!=edited)throw new Exception("Failed save closed the FPK");
   CloseFpk(()=>DialogResult.Yes,()=>(bool)Call("Save",new[]{typeof(bool)},false));
   if(Root!=null||FpkArchive.Parse(File.ReadAllBytes(path)).Entries.Last().Name!="close-save-test.bin")throw new Exception("Save and close failed");
   byte[] saved=File.ReadAllBytes(path);Call("Open",new[]{typeof(string)},path);Archive().Children.Last().Name="discard-test.bin";
   CloseFpk(()=>DialogResult.No,()=>{throw new Exception("Discard attempted save");});
   if(Root!=null||!saved.SequenceEqual(File.ReadAllBytes(path)))throw new Exception("Discard close changed the file");
   CloseFpk();
   using(var embedded=Icon.ExtractAssociatedIcon(Application.ExecutablePath))using(var expected=new Icon(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"SCHtool.ico"),embedded.Size))using(var actualBitmap=embedded.ToBitmap())using(var expectedBitmap=expected.ToBitmap()){
    for(int y=0;y<actualBitmap.Height;y++)for(int x=0;x<actualBitmap.Width;x++)if(actualBitmap.GetPixel(x,y)!=expectedBitmap.GetPixel(x,y))throw new Exception("Executable icon differs from supplied icon");
   }
  }
  static void Save(bool saveAs){var fpk=Archive();string path=(string)Program.GetProperty("RootPath",Static).GetValue(null,null);if(saveAs||String.IsNullOrEmpty(path)){using(var d=new SaveFileDialog{Title="SCHtool — FPKを保存",Filter="FPK (*.fpk)|*.fpk",DefaultExt="fpk",FileName=Path.GetFileName(path??"archive.fpk")}){if(d.ShowDialog(form)!=DialogResult.OK)return;path=d.FileName;}}
   fpk.Export(path);Program.GetField("_rootPath",Static).SetValue(null,path);form.UpdateName();MessageBox.Show(form,"保存しました。\n"+path,"SCHtool");}
  static string Ask(string title,string initial){using(var d=new Form{Text=title,Width=570,Height=150,StartPosition=FormStartPosition.CenterParent,MinimizeBox=false,MaximizeBox=false,FormBorderStyle=FormBorderStyle.FixedDialog}){var t=new TextBox{Left=12,Top=14,Width=530,Text=initial};var ok=new Button{Text="OK",Left=370,Top=50,DialogResult=DialogResult.OK};var cancel=new Button{Text="キャンセル",Left=455,Top=50,DialogResult=DialogResult.Cancel};d.Controls.AddRange(new Control[]{t,ok,cancel});d.AcceptButton=ok;d.CancelButton=cancel;return d.ShowDialog(form)==DialogResult.OK?t.Text:null;}}
  static void Import(){var fpk=Archive();using(var d=new OpenFileDialog{Title="追加するファイル",Filter="All files (*.*)|*.*"})if(d.ShowDialog(form)==DialogResult.OK){string name=Ask("FPK内の相対パス（ASCII・32バイト以内）",Path.GetFileName(d.FileName));if(name!=null){var n=fpk.Import(name,File.ReadAllBytes(d.FileName));form.TargetResource(n);}}}
  static void Replace(){var n=Member();using(var d=new OpenFileDialog{Title="置換するファイル",Filter="All files (*.*)|*.*"})if(d.ShowDialog(form)==DialogResult.OK)form.TargetResource(Archive().ReplaceMember(n,File.ReadAllBytes(d.FileName)));}
  static void Rename(){var n=Member();string name=Ask("FPK内の名前を変更",n.Name);if(name==null)return;FpkArchive.CheckName(name);if(Archive().Children.Any(c=>c!=n&&c.Name.Replace('\\','/').Equals(name.Replace('\\','/'),StringComparison.OrdinalIgnoreCase)))throw new InvalidDataException("名前が重複しています。");n.Name=name;}
  static void Delete(){var n=Member();if(MessageBox.Show(form,n.Name+" をFPKから削除しますか？","SCHtool",MessageBoxButtons.YesNo)==DialogResult.Yes){n.Remove();n.Dispose();}}
  static void Extract(){var fpk=Archive();using(var d=new FolderBrowserDialog{Description="展開先の新しいフォルダーを選択してください"})if(d.ShowDialog(form)==DialogResult.OK){foreach(var n in fpk.Children){string path=Path.Combine(d.SelectedPath,FpkArchive.RelativePath(n.Name));if(File.Exists(path))throw new IOException("既存ファイルを保護するため中止しました: "+path);}foreach(var n in fpk.Children){string path=Path.Combine(d.SelectedPath,FpkArchive.RelativePath(n.Name));Directory.CreateDirectory(Path.GetDirectoryName(path));n.Rebuild();File.WriteAllBytes(path,FpkNode.Bytes(n.WorkingSource));}MessageBox.Show(form,"展開しました。","SCHtool");}}
  static void HexEdit(){var n=Member();n.Rebuild();byte[] bytes=FpkNode.Bytes(n.WorkingSource);if(bytes.Length>1048576)throw new InvalidOperationException("1 MiBを超えるファイルは展開して外部エディターで編集し、置換してください。");using(var d=new Form{Text="SCHtool バイナリ編集 — "+n.Name,Width=850,Height=600,StartPosition=FormStartPosition.CenterParent}){var text=new TextBox{Multiline=true,ScrollBars=ScrollBars.Both,WordWrap=false,Font=new Font("Consolas",10),Dock=DockStyle.Fill,MaxLength=5000000};var b=new StringBuilder();for(int i=0;i<bytes.Length;i++){b.Append(bytes[i].ToString("X2"));b.Append((i+1)%16==0?Environment.NewLine:" ");}text.Text=b.ToString();var apply=new Button{Text="変更を適用",Dock=DockStyle.Bottom,Height=36};apply.Click+=(s,e)=>Safe(()=>{string hex=new string(text.Text.Where(c=>!Char.IsWhiteSpace(c)).ToArray());if(hex.Length%2!=0)throw new InvalidDataException("16進数は2桁ずつ入力してください。");byte[] raw=new byte[hex.Length/2];for(int i=0;i<raw.Length;i++)raw[i]=Convert.ToByte(hex.Substring(i*2,2),16);form.TargetResource(Archive().ReplaceMember(n,raw));d.Close();});d.Controls.Add(text);d.Controls.Add(apply);d.ShowDialog(form);}}
  static void Texture(){Archive();var selected=Selected();var tex=selected==null?null:TextureEditing.FindTexture(selected);if(tex==null)throw new InvalidOperationException("TEX0またはテクスチャを含む内部ファイルを選択してください。");using(var d=new Form{Text="SCHtool テクスチャ — "+tex.Name,Width=850,Height=650,StartPosition=FormStartPosition.CenterParent}){var picture=new PictureBox{Dock=DockStyle.Fill,SizeMode=PictureBoxSizeMode.Zoom,BackColor=Color.FromArgb(65,65,65),Image=TextureEditing.Image(tex)};var panel=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=45};var export=new Button{Text="PNGで保存…",Width=140};var replace=new Button{Text="PNGで置換…",Width=140};export.Click+=(s,e)=>Safe(()=>{using(var save=new SaveFileDialog{Filter="PNG (*.png)|*.png",FileName=tex.Name+".png"})if(save.ShowDialog(d)==DialogResult.OK)picture.Image.Save(save.FileName,System.Drawing.Imaging.ImageFormat.Png);});replace.Click+=(s,e)=>Safe(()=>{using(var open=new OpenFileDialog{Filter="PNG (*.png)|*.png"})if(open.ShowDialog(d)==DialogResult.OK){using(var bitmap=new Bitmap(open.FileName))TextureEditing.Replace(tex,bitmap);var old=picture.Image;picture.Image=TextureEditing.Image(tex);old.Dispose();}});panel.Controls.AddRange(new Control[]{export,replace});d.Controls.Add(picture);d.Controls.Add(panel);try{d.ShowDialog(form);}finally{picture.Image.Dispose();}}}
 }
}





















