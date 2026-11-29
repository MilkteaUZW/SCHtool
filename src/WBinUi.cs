using System;using System.Collections.Generic;using System.Drawing;using System.IO;using System.Linq;using System.Reflection;using System.Windows.Forms;
using BrawlCrate.UI;using BrawlCrate.NodeWrappers;using BrawlLib.SSBB.ResourceNodes;
namespace SCHtool {
 public static class WBinUi {
  static MainForm main;static readonly Type program=typeof(MainForm).Assembly.GetType("BrawlCrate.Program",true);static readonly BindingFlags flags=BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
  static ResourceNode Root{get{return (ResourceNode)program.GetProperty("RootNode",flags).GetValue(null,null);}}
  static ResourceNode Selected{get{var node=main.resourceTree.SelectedNode as BaseWrapper;return node==null?null:node.Resource;}}
  static object Call(string name,Type[] types,params object[] args){return program.GetMethod(name,flags,null,types,null).Invoke(null,args);}
  static void Safe(Action action){try{action();}catch(Exception ex){while(ex is TargetInvocationException&&ex.InnerException!=null)ex=ex.InnerException;MessageBox.Show(main,ex.Message,"SCHtool — W BIN",MessageBoxButtons.OK,MessageBoxIcon.Error);}}
  static void Item(ToolStripMenuItem menu,string text,Action action){var item=new ToolStripMenuItem(text);item.Click+=(s,e)=>Safe(action);menu.DropDownItems.Add(item);}
  public static void Install(MainForm form,MenuStrip menu){
   main=form;
   // A full-width menu avoids hiding the added archive menus in the narrow tree pane.
   main.Controls.Add(menu);menu.Dock=DockStyle.Top;menu.CanOverflow=true;main.Controls.SetChildIndex(menu,main.Controls.Count-1);
   var bin=new ToolStripMenuItem("W BIN");menu.Items.Insert(Math.Min(2,menu.Items.Count),bin);
   Item(bin,"WのBINを開く…",OpenDialog);Item(bin,"BINを保存",()=>Save(false));Item(bin,"BINを名前を付けて保存…",()=>Save(true));Item(bin,"BINを閉じる",()=>{Require();Call("Close",new[]{typeof(bool)},false);});bin.DropDownItems.Add(new ToolStripSeparator());
   Item(bin,"選択項目を展開…",ExportSelected);Item(bin,"選択項目を置換…",ReplaceSelected);Item(bin,"選択データを16進数・数値で編集…",EditSelected);Item(bin,"内部ファイルをすべて展開…",ExtractAll);bin.DropDownItems.Add(new ToolStripSeparator());
   Item(bin,"選択CHR0をWモデルで再生",PreviewWAnimation);Item(bin,"選択モデルをプレビュー",PreviewModel);Item(bin,"選択テクスチャをPNGで保存…",ExportTexture);Item(bin,"選択テクスチャをPNGで置換…",ReplaceTexture);
   var open=(OpenFileDialog)program.GetField("OpenDlg",flags).GetValue(null);open.Filter="SCHtool (*.fpk;*.bin;*.mot;*.schm;*.brres)|*.fpk;*.bin;*.mot;*.schm;*.brres|W BIN (*.bin)|*.bin|すべてのファイル (*.*)|*.*";
   main.resourceTree.NodeMouseDoubleClick+=(s,e)=>{var wrapper=e.Node as BaseWrapper;if(wrapper!=null&&wrapper.Resource is WBinRawNode&&IsBin(Root))Safe(EditSelected);};
  }
  static bool IsBin(ResourceNode node){return node is WBinNode||node is WBinRawNode;}
  static ResourceNode Require(){if(!IsBin(Root))throw new InvalidOperationException("先にクライマックスヒーローズWのBINを開いてください。");return Root;}
  static ResourceNode Selection(){Require();var node=Selected??Root;ResourceNode root=node;while(root.Parent!=null)root=root.Parent;if(root!=Root)throw new InvalidOperationException("開いているBINの項目を選択してください。");return node;}
  static IEnumerable<ResourceNode> Walk(ResourceNode node){yield return node;foreach(var child in node.Children)foreach(var member in Walk(child))yield return member;}
  public static bool Open(string path){if(!File.Exists(path))throw new FileNotFoundException("BINが見つかりません。",path);if(new FileInfo(path).Length>WBinArchive.Limit)throw new InvalidDataException("BINが読み込み可能なサイズを超えています。");return (bool)Call("Open",new[]{typeof(string)},Path.GetFullPath(path));}
  static void OpenDialog(){using(var dialog=new OpenFileDialog{Title="クライマックスヒーローズW — BINを開く",Filter="W BIN (*.bin)|*.bin|すべてのファイル (*.*)|*.*"})if(dialog.ShowDialog(main)==DialogResult.OK)Open(dialog.FileName);}
  public static void SaveTo(string path){var root=Require();root.Export(path);program.GetField("_rootPath",flags).SetValue(null,Path.GetFullPath(path));main.UpdateName();}
  static void Save(bool saveAs){Require();string path=(string)program.GetProperty("RootPath",flags).GetValue(null,null);if(saveAs||string.IsNullOrEmpty(path)){using(var dialog=new SaveFileDialog{Title="クライマックスヒーローズW — BINを保存",Filter="W BIN (*.bin)|*.bin",DefaultExt="bin",FileName=Path.GetFileName(path??"data.bin")}){if(dialog.ShowDialog(main)!=DialogResult.OK)return;path=dialog.FileName;}}SaveTo(path);}
  static void ExportSelected(){var node=Selection();using(var dialog=new SaveFileDialog{Title="BIN内の選択項目を展開",Filter="すべてのファイル (*.*)|*.*",FileName=node.Name})if(dialog.ShowDialog(main)==DialogResult.OK)WriteNew(dialog.FileName,WBinNode.NativeBytes(node),true);}
  static ResourceNode Replace(ResourceNode node,byte[] bytes){
   var container=node.Parent as WBinNode;
   if(container!=null){var result=container.ReplaceMember(node,bytes);main.TargetResource(result);return result;}
   var raw=node as WBinRawNode;if(raw!=null){raw.Apply(bytes);main.TargetResource(raw);return raw;}
   throw new InvalidOperationException("格納型BINの直下の項目、またはアクションBINを選択してください。BRRES内部はモデル・テクスチャの編集機能を使用できます。");
  }
  static void ReplaceSelected(){var node=Selection();using(var dialog=new OpenFileDialog{Title="BIN内の選択項目を置換",Filter="すべてのファイル (*.*)|*.*"})if(dialog.ShowDialog(main)==DialogResult.OK)Replace(node,File.ReadAllBytes(dialog.FileName));}
  public static WBinEditor EditorFor(ResourceNode node){
   Require();if(!(node is WBinRawNode)&&!(node.Parent is WBinNode))throw new InvalidOperationException("BINの格納項目を選択してください。格納型BIN全体のオフセット表は自動更新されます。");
   if(node is WBinNode)throw new InvalidOperationException("格納型BINは展開し、その内部項目を編集してください。オフセット表は保存時に自動更新されます。");
   var root=Root;byte[] baseline=WBinNode.NativeBytes(node);bool alive=true;ResourceEventHandler disposing=n=>alive=false;node.Disposing+=disposing;
   var editor=new WBinEditor(node.Name,baseline,bytes=>{if(!alive||Root!=root)throw new InvalidOperationException("編集元のBINが閉じられました。");if(!WBinNode.NativeBytes(node).SequenceEqual(baseline))throw new InvalidOperationException("編集元の項目が別の画面で変更されています。開き直してください。");Replace(node,bytes);});
   editor.FormClosed+=(s,e)=>node.Disposing-=disposing;return editor;
  }
  static void EditSelected(){using(var editor=EditorFor(Selection()))editor.ShowDialog(main);}
  static void WriteNew(string path,byte[] bytes,bool overwrite){if(File.Exists(path)&&!overwrite)throw new IOException("展開先に同名ファイルがあります: "+path);Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));File.WriteAllBytes(path,bytes);}
  public static void Extract(string directory){
   var root=Require();var files=new List<Tuple<string,byte[]>>();Collect(root,"",files);
   foreach(var file in files)if(File.Exists(Path.Combine(directory,file.Item1)))throw new IOException("展開先に同名ファイルがあります: "+file.Item1);
   foreach(var file in files)WriteNew(Path.Combine(directory,file.Item1),file.Item2,false);
  }
  static void Collect(ResourceNode node,string relative,List<Tuple<string,byte[]>> files){var bin=node as WBinNode;if(bin!=null){for(int i=0;i<bin.Children.Count;i++){var child=bin.Children[i];string name=i.ToString("D4")+(child is WBinNode?"":Path.GetExtension(child.Name));Collect(child,Path.Combine(relative,name),files);}}else files.Add(Tuple.Create(string.IsNullOrEmpty(relative)?"data.bin":relative,WBinNode.NativeBytes(node)));}
  static void ExtractAll(){Require();using(var dialog=new FolderBrowserDialog{Description="BINの内部ファイルを展開するフォルダー"})if(dialog.ShowDialog(main)==DialogResult.OK)Extract(dialog.SelectedPath);}
  static void PreviewWAnimation(){var selected=Selection();var clip=Walk(selected).OfType<CHR0Node>().FirstOrDefault();if(clip==null)throw new InvalidOperationException("BIN内のCHR0、またはCHR0を含むBRRESを選択してください。");string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".bin");try{File.WriteAllBytes(path,WBinNode.NativeBytes(Root));using(var library=new WChr0Library(path)){var names=new List<string>();for(var n=(ResourceNode)clip;n!=Root&&n!=null;n=n.Parent)names.Insert(0,n.Name);string suffix="/"+string.Join("/",names);var item=library.Items.FirstOrDefault(i=>i.Path.EndsWith(suffix,StringComparison.Ordinal));if(item==null)throw new InvalidOperationException("CHR0が見つかりません。");WChr0Workbench.OpenOriginalModel(item).Play();}}finally{File.Delete(path);}}
  public static void PreviewModel(){var node=Selection();var model=Walk(node).OfType<MDL0Node>().FirstOrDefault();if(model==null)throw new InvalidOperationException("MDL0モデルまたはモデルを含む格納項目を選択してください。");var wrapper=new MDL0Wrapper();wrapper.Link(model);wrapper.Preview();}
  static TEX0Node Texture(){var texture=TextureEditing.FindTexture(Selection());if(texture==null)throw new InvalidOperationException("TEX0テクスチャまたはテクスチャを含むBRRESを選択してください。TPLはツリーの標準編集機能を使用できます。");return texture;}
  static void ExportTexture(){var texture=Texture();using(var image=TextureEditing.Image(texture))using(var dialog=new SaveFileDialog{Filter="PNG (*.png)|*.png",FileName=texture.Name+".png"})if(dialog.ShowDialog(main)==DialogResult.OK)image.Save(dialog.FileName,System.Drawing.Imaging.ImageFormat.Png);}
  static void ReplaceTexture(){var texture=Texture();using(var dialog=new OpenFileDialog{Filter="PNG (*.png)|*.png"})if(dialog.ShowDialog(main)==DialogResult.OK){using(var image=new Bitmap(dialog.FileName))TextureEditing.Replace(texture,image);main.TargetResource(texture);}}
 }
}


