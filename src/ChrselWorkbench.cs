using System;using System.Collections.Generic;using System.Drawing;using System.Drawing.Drawing2D;using System.IO;using System.Linq;using System.Text;using System.Windows.Forms;using BrawlLib.SSBB.ResourceNodes;
namespace SCHtool {
 public static class ChrselIntegration {
  static readonly List<ChrselWorkbench> forms=new List<ChrselWorkbench>();
  public static void Install(MenuStrip menu,Func<ResourceNode> root){var group=new ToolStripMenuItem("キャラセレ");var open=new ToolStripMenuItem("キャラクターセレクトの並びを編集…");open.Click+=(s,e)=>Open(root);group.DropDownItems.Add(open);menu.Items.Add(group);}
  public static ChrselWorkbench Open(Func<ResourceNode> root){var f=forms.LastOrDefault(x=>!x.IsDisposed);if(f==null){f=new ChrselWorkbench(root);forms.Add(f);f.FormClosed+=(a,b)=>forms.Remove(f);}f.Show();f.Activate();return f;}
  public static bool CloseAll(){foreach(var f in forms.ToArray()){f.Close();if(!f.IsDisposed)return false;}return true;}
 }
 public sealed partial class CombatWorkbench {internal static string BuiltInName(string key){string v;return names.TryGetValue(key,out v)?v:null;}}

 public sealed class ChrselWorkbench:Form {
  public sealed class Slot {public ChrselRecord Record;public string ModelKey,Name,TextureName;public bool Named,MissingImage;public Bitmap Icon;public readonly List<string> Problems=new List<string>();public bool Duplicate;}
  readonly Func<ResourceNode> currentRoot;readonly CombatLabels labels;ResourceNode root,ownedRoot,seqNode;byte[] seqBaseline;ChrselDocument doc;bool rootAlive;ResourceEventHandler rootDisposing;
  readonly Dictionary<int,Slot> slots=new Dictionary<int,Slot>();// by record index
  readonly GridPanel grid;readonly Label fileLabel=new Label{AutoSize=true,Padding=new Padding(0,6,0,0)},info=new Label{Dock=DockStyle.Fill,Font=new Font("Yu Gothic UI",10f)},status=new Label{Dock=DockStyle.Bottom,Height=40};
  readonly PictureBox big=new PictureBox{Dock=DockStyle.Top,Height=140,SizeMode=PictureBoxSizeMode.Zoom};readonly ListBox warnings=new ListBox{Dock=DockStyle.Bottom,Height=170,HorizontalScrollbar=true};
  readonly CheckBox swapMode=new CheckBox{Text="入れ替えモード（ドロップ先と交換）",AutoSize=true},detail=new CheckBox{Text="詳細表示",AutoSize=true};
  int selected=-1;
  public ChrselDocument Document {get{return doc;}}public int SelectedSlot {get{return selected;}}public bool SwapMode {get{return swapMode.Checked;}set{swapMode.Checked=value;}}public bool DetailMode {get{return detail.Checked;}set{detail.Checked=value;}}
  public Slot SlotInfo(int slot){return slots[doc.Order[slot]];}

  public ChrselWorkbench(Func<ResourceNode> rootGetter,CombatLabels store=null){
   currentRoot=rootGetter;labels=store??CombatLabels.Default;Text="SCHtool — キャラクターセレクトの並び";Width=1280;Height=820;MinimumSize=new Size(980,640);KeyPreview=true;
   grid=new GridPanel(this){Dock=DockStyle.Fill};
   var top=Bar();Add(top,"開いているFPKを読み込む",()=>LoadRoot(currentRoot(),false));Add(top,"FPKを開く…",OpenFpk);top.Controls.Add(fileLabel);
   var tools=Bar();Add(tools,"元に戻す (Ctrl+Z)",()=>{Need();doc.Undo();Changed();});Add(tools,"やり直し (Ctrl+Y)",()=>{Need();doc.Redo();Changed();});Add(tools,"読み込み時の並びに戻す",()=>{Need();doc.ResetToOriginal();Changed();});tools.Controls.Add(swapMode);tools.Controls.Add(detail);Add(tools,"キャラクター名称…",RenameSelected);
   var saves=Bar();saves.Dock=DockStyle.Bottom;Add(saves,"元のFPKへ反映",ApplySource);Add(saves,"FPKを別名保存…",SaveFpkDialog);
   var help=new Label{Dock=DockStyle.Top,Height=38,ForeColor=Color.DimGray,Text="アイコンをドラッグして、移動先の枠に落とします（間のキャラクターは1つずつずれます。入れ替えモードでは2人を交換）。矢印キーで選択、Ctrl＋矢印キーで隣と交換します。ゲーム画面と同じ3段で、左の列から順に並びます。"};
   var side=new Panel{Dock=DockStyle.Right,Width=330,Padding=new Padding(6)};var warnTitle=new Label{Dock=DockStyle.Bottom,Height=22,Text="警告",Font=new Font(Font,FontStyle.Bold)};side.Controls.Add(info);side.Controls.Add(big);side.Controls.Add(warnTitle);side.Controls.Add(warnings);
   Controls.Add(grid);Controls.Add(side);Controls.Add(help);Controls.Add(tools);Controls.Add(top);Controls.Add(saves);Controls.Add(status);
   detail.CheckedChanged+=(s,e)=>{grid.Invalidate();UpdateInfo();};warnings.DoubleClick+=(s,e)=>{var w=warnings.SelectedItem as Warning;if(w!=null&&w.Slot>=0)Select(w.Slot);};
   FormClosing+=(s,e)=>{if(doc!=null&&doc.Dirty&&MessageBox.Show(this,"保存していない並び替えを破棄しますか？",Text,MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)e.Cancel=true;};
   FormClosed+=(s,e)=>Release();
   status.Text="メイン画面で 2d/chrsel/0000.fpk を開いて［開いているFPKを読み込む］を押すか、［FPKを開く…］を選んでください。";
  }
  static FlowLayoutPanel Bar(){return new FlowLayoutPanel{Dock=DockStyle.Top,AutoSize=true};}
  void Add(FlowLayoutPanel bar,string text,Action action){var b=new Button{Text=text,AutoSize=true};b.Click+=(s,e)=>Safe(action);bar.Controls.Add(b);}
  void Safe(Action action){try{action();}catch(Exception ex){Host.ReportError(ex);MessageBox.Show(this,ex.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Error);}}
  void Need(){if(doc==null)throw new InvalidOperationException("キャラクターセレクトのFPKを読み込んでください。");}

  protected override bool ProcessCmdKey(ref Message msg,Keys keys){
   if(doc!=null&&!(ActiveControl is TextBox||ActiveControl is ListBox)){
    if(keys==(Keys.Control|Keys.Z)){Safe(()=>{doc.Undo();Changed();});return true;}
    if(keys==(Keys.Control|Keys.Y)||keys==(Keys.Control|Keys.Shift|Keys.Z)){Safe(()=>{doc.Redo();Changed();});return true;}
    var key=keys&Keys.KeyCode;int step=key==Keys.Left?-ChrselDocument.Rows:key==Keys.Right?ChrselDocument.Rows:key==Keys.Up?-1:key==Keys.Down?1:0;
    if(step!=0&&(keys&Keys.Alt)==0){int from=selected<0?0:selected;int to=from+step;if(key==Keys.Up&&ChrselDocument.Row(from)==0||key==Keys.Down&&ChrselDocument.Row(from)==ChrselDocument.Rows-1)to=from;if(to<0||to>=doc.Count)to=from;if((keys&Keys.Control)!=0){if(to!=from)Safe(()=>MoveCharacter(from,to,true));}else Select(to);return true;}
   }
   return base.ProcessCmdKey(ref msg,keys);
  }

  // ---- loading ----
  void OpenFpk(){using(var d=new OpenFileDialog{Filter="キャラクターセレクトFPK|*.fpk"})if(d.ShowDialog(this)==DialogResult.OK)LoadFile(d.FileName);}
  public void LoadFile(string path){var node=NodeFactory.FromFile(null,path);if(node==null)throw new InvalidDataException("FPKを読み込めません。");try{LoadRoot(node,true);}finally{if(ownedRoot!=node)node.Dispose();}}
  public void LoadRoot(ResourceNode node,bool owned){
   if(node==null)throw new InvalidOperationException("メイン画面でFPKを開いてください。");
   var fpk=node as FpkNode;if(fpk==null)throw new InvalidDataException("FPKを開いてください。");
   var member=fpk.Children.FirstOrDefault(c=>ChrselDocument.IsChrselName(c.Name));if(member==null)throw new InvalidDataException("このFPKにはキャラクターセレクトのデータ（2d/chrsel/0000.seq）がありません。fpack/2d/chrsel/0000.fpk を開いてください。");
   byte[] raw=FpkNode.Bytes(member.WorkingUncompressed);var next=new ChrselDocument(member.Name,raw);
   if(doc!=null&&doc.Dirty&&MessageBox.Show(this,"保存していない並び替えを破棄しますか？",Text,MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
   Release();root=node;if(owned)ownedRoot=node;seqNode=member;seqBaseline=raw;doc=next;rootAlive=true;rootDisposing=n=>rootAlive=false;member.Disposing+=rootDisposing;
   BuildSlots(fpk);fileLabel.Text=(string.IsNullOrEmpty(node._origPath)?node.Name:node._origPath)+"　（"+doc.Count+"枠・"+doc.Columns+"列）";selected=-1;Select(0);grid.UpdateExtent();Changed();
  }
  void Release(){if(seqNode!=null&&rootDisposing!=null)seqNode.Disposing-=rootDisposing;foreach(var s in slots.Values)if(s.Icon!=null)s.Icon.Dispose();slots.Clear();if(ownedRoot!=null){ownedRoot.Dispose();ownedRoot=null;}root=null;seqNode=null;doc=null;}
  void BuildSlots(FpkNode fpk){
   var textures=new Dictionary<int,List<TEX0Node>>();
   foreach(var member in fpk.Children){string n=member.Name.Replace('\\','/');int bank=n.EndsWith("chrsel/0000.brtex",StringComparison.OrdinalIgnoreCase)?0x1E:n.EndsWith("chrsel/0100.brtex",StringComparison.OrdinalIgnoreCase)?0x1F:n.EndsWith("chrsel/0200.brtex",StringComparison.OrdinalIgnoreCase)?0x20:-1;if(bank>=0)textures[bank]=All(member).OfType<TEX0Node>().ToList();}
   foreach(var r in doc.Records){
    var slot=new Slot{Record=r};int bank=(int)(r.FaceKey>>8),index=(int)(r.FaceKey&0xFF);List<TEX0Node> list;
    TEX0Node tex=r.FaceKey>0xFFFF||!textures.TryGetValue(bank,out list)||index>=list.Count?null:list[index];
    if(tex==null){slot.MissingImage=true;}else{slot.TextureName=tex.Name;try{slot.Icon=new Bitmap(TextureEditing.Image(tex));}catch(Exception){slot.MissingImage=true;}}
    string key=slot.TextureName!=null&&slot.TextureName.StartsWith("chrsel_",StringComparison.OrdinalIgnoreCase)?slot.TextureName.Substring(7).ToLowerInvariant():null;slot.ModelKey=key;
    if(r.IsRandom){slot.Name="ランダム";slot.Named=true;}else ResolveName(slot);
    slots[r.Index]=slot;
   }
  }
  static IEnumerable<ResourceNode> All(ResourceNode n){yield return n;foreach(var c in n.Children)foreach(var d in All(c))yield return d;}
  static string LabelKey(string model){return CombatLabels.Character("chr/"+model+"/0000.seq");}
  void ResolveName(Slot slot){string name=null;if(slot.ModelKey!=null){name=labels.Get(LabelKey(slot.ModelKey));if(string.IsNullOrEmpty(name))name=CombatWorkbench.BuiltInName(slot.ModelKey);}slot.Named=!string.IsNullOrEmpty(name);slot.Name=slot.Named?name:"名称未登録"+(slot.ModelKey==null?"":"（"+slot.ModelKey.ToUpperInvariant()+"）");}

  // ---- warnings ----
  public sealed class Warning {public int Slot;public string Text;public override string ToString(){return Text;}}
  public List<Warning> Warnings(){
   var result=new List<Warning>();if(doc==null)return result;var order=doc.Order;foreach(var s in slots.Values){s.Problems.Clear();s.Duplicate=false;}
   for(int i=0;i<order.Length;i++){var s=slots[order[i]];string where="No."+(i+1)+"（"+(ChrselDocument.Column(i)+1)+"列目・"+RowName(i)+"）";
    if(s.MissingImage){s.Problems.Add("アイコン画像が見つかりません（参照先が存在しない／空きの可能性）");result.Add(new Warning{Slot=i,Text=where+"：アイコン画像の参照先がありません。空き枠か、画像が追加されていない可能性があります。"});}
    if(!s.Record.IsRandom&&s.Record.ConfigIndex<=0){s.Problems.Add("内部IDが設定されていません");result.Add(new Warning{Slot=i,Text=where+"：内部IDが0です（空き枠の可能性）。"});}
    if(!s.Named&&!s.MissingImage)result.Add(new Warning{Slot=i,Text=where+"："+s.Name+"。［キャラクター名称…］で名前を登録できます。"});}
   foreach(var g in order.Select((r,i)=>new{r,i}).GroupBy(x=>x.r).Where(g=>g.Count()>1)){var s=slots[g.Key];s.Duplicate=true;s.Problems.Add("同じキャラクターが複数の枠にあります");result.Add(new Warning{Slot=g.First().i,Text="重複："+s.Name+" が "+string.Join("・",g.Select(x=>"No."+(x.i+1)))+" にあります。"});}
   foreach(var g in order.Distinct().Select(r=>slots[r]).Where(s=>!s.Record.IsRandom&&s.Record.ConfigIndex>0).GroupBy(s=>s.Record.ConfigIndex).Where(g=>g.Count()>1)){foreach(var s in g){s.Duplicate=true;s.Problems.Add("内部ID "+g.Key+" が他のキャラクターと重複しています");}result.Add(new Warning{Slot=Array.IndexOf(order,g.First().Record.Index),Text="重複ID："+g.Key+" を "+string.Join("・",g.Select(s=>s.Name))+" が使っています。"});}
   var missing=doc.Records.Where(r=>!order.Contains(r.Index)).ToList();foreach(var r in missing)result.Add(new Warning{Slot=-1,Text="並びに入っていないキャラクター："+slots[r.Index].Name+"（内部ID "+r.ConfigIndex+"）"});
   return result;
  }
  static string RowName(int slot){return new[]{"上段","中段","下段"}[ChrselDocument.Row(slot)];}

  // ---- editing ----
  public void MoveCharacter(int from,int to,bool viaKeyboard=false){Need();if(viaKeyboard||swapMode.Checked)doc.Swap(from,to);else doc.Move(from,to);selected=to;Changed();grid.EnsureVisible(to);}
  public void Select(int slot){if(doc==null||slot<0||slot>=doc.Count)return;selected=slot;grid.EnsureVisible(slot);grid.Invalidate();UpdateInfo();}
  void Changed(){if(doc==null)return;var list=Warnings();warnings.BeginUpdate();warnings.Items.Clear();foreach(var w in list)warnings.Items.Add(w);if(list.Count==0)warnings.Items.Add(new Warning{Slot=-1,Text="問題は見つかりませんでした。"});warnings.EndUpdate();grid.Invalidate();UpdateInfo();
   int moved=doc.Order.Where((v,i)=>v!=doc.OriginalOrder[i]).Count();status.Text=(doc.Dirty?"未保存の並び替えがあります。":"保存済み／変更なし。")+(moved>0?"　読み込み時から位置が変わった枠："+moved:"")+"　警告："+list.Count;}
  void UpdateInfo(){
   if(doc==null||selected<0){info.Text="";big.Image=null;return;}var s=SlotInfo(selected);big.Image=s.Icon;
   var t=new StringBuilder();t.AppendLine(s.Name);t.AppendLine();t.AppendLine("スロット：No."+(selected+1)+"（"+(ChrselDocument.Column(selected)+1)+"列目・"+RowName(selected)+"）");t.AppendLine("内部ID："+(s.Record.IsRandom?"ランダム選択":s.Record.ConfigIndex.ToString()));
   int was=Array.IndexOf(doc.OriginalOrder,s.Record.Index);if(was!=selected)t.AppendLine("読み込み時の位置：No."+(was+1));
   foreach(var p in s.Problems)t.AppendLine("⚠ "+p);
   if(detail.Checked){t.AppendLine();t.AppendLine("— 詳細 —");t.AppendLine("情報表の行："+s.Record.Index+"（SEQ 0x"+s.Record.Offset.ToString("X")+"）");t.AppendLine("イベントコード：0x"+s.Record.EventCode.ToString("X"));t.AppendLine("顔画像キー：0x"+s.Record.FaceKey.ToString("X")+(s.TextureName==null?"":"（"+s.TextureName+"）"));t.AppendLine("作品画像キー：0x"+s.Record.SeriesKey.ToString("X"));t.AppendLine("並び順の表：SEQ 0x"+doc.OrderOffset.ToString("X")+(doc.MirrorAfterOrder?"（直後の作業用コピーも更新）":""));}
   info.Text=t.ToString();
  }
  void RenameSelected(){Need();if(selected<0)throw new InvalidOperationException("キャラクターを選択してください。");var s=SlotInfo(selected);if(s.Record.IsRandom)throw new InvalidOperationException("ランダムの名前は変更できません。");if(s.ModelKey==null)throw new InvalidOperationException("アイコン画像がないため、どのキャラクターか特定できません。");
   using(var f=new Form{Text="キャラクター名称（"+s.ModelKey.ToUpperInvariant()+"）",Width=460,Height=150,StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MinimizeBox=false,MaximizeBox=false}){var input=new TextBox{Dock=DockStyle.Top,Text=labels.Get(LabelKey(s.ModelKey))};var note=new Label{Dock=DockStyle.Top,Height=34,Text="HP／ダメージ画面のキャラクター名称と共通です。空欄で内蔵の名称に戻します。"};var ok=new Button{Text="保存",Dock=DockStyle.Bottom,DialogResult=DialogResult.OK};f.Controls.Add(input);f.Controls.Add(note);f.Controls.Add(ok);f.AcceptButton=ok;if(f.ShowDialog(this)==DialogResult.OK)SetName(s.ModelKey,input.Text);}}
  public void SetName(string model,string name){labels.Set(LabelKey(model),name);foreach(var s in slots.Values)if(s.ModelKey==model&&!s.Record.IsRandom)ResolveName(s);Changed();}

  // ---- saving ----
  void CheckSource(){if(!rootAlive||ownedRoot!=root&&currentRoot()!=root||!FpkNode.Bytes(seqNode.WorkingUncompressed).SequenceEqual(seqBaseline))throw new InvalidOperationException("元のFPKが閉じられたか、別の画面で変更されました。読み込み直してください。");}
  // Returns plain-language differences other than the slot order. Throws if the result cannot be read back.
  public List<string> Verify(byte[] before,byte[] after){
   var problems=new List<string>();FpkArchive a,b;try{a=FpkArchive.Parse(before);b=FpkArchive.Parse(after);}catch(Exception ex){throw new InvalidDataException("保存するFPKを読み直せませんでした: "+ex.Message);}
   if(a.Entries.Count!=b.Entries.Count)problems.Add("FPK内のファイル数が変わります（"+a.Entries.Count+"→"+b.Entries.Count+"）。");
   for(int i=0;i<Math.Min(a.Entries.Count,b.Entries.Count);i++){var x=a.Entries[i];var y=b.Entries[i];if(x.Name!=y.Name||x.Attribute!=y.Attribute){problems.Add("ファイル名または属性が変わります："+x.Name);continue;}byte[] rx=x.Read(),ry=y.Read();
    if(!ChrselDocument.IsChrselName(x.Name)){if(!rx.SequenceEqual(ry))problems.Add("並び替えと無関係のファイルが変わります："+x.Name);continue;}
    if(rx.Length!=ry.Length){problems.Add("キャラクターセレクトのSEQのサイズが変わります。");continue;}
    var check=new ChrselDocument(y.Name,ry);if(check.OrderOffset!=doc.OrderOffset||check.Count!=doc.Count||!check.OriginalOrder.SequenceEqual(doc.Order))throw new InvalidDataException("保存後のデータから並び順を正しく読み直せません。保存を中止しました。");
    int other=0,first=-1;for(int p=0;p<rx.Length;p++)if(rx[p]!=ry[p]&&!doc.IsOrderByte(p)){other++;if(first<0)first=p;}if(other>0)problems.Add("並び順以外の "+other+" バイトが変わります（最初の位置 SEQ 0x"+first.ToString("X")+"）。");}
   return problems;
  }
  bool ConfirmProblems(List<string> problems){return problems.Count==0||MessageBox.Show(this,"並び替え以外の変更が見つかりました。\n\n"+string.Join("\n",problems.Take(12))+(problems.Count>12?"\n…ほか "+(problems.Count-12)+" 件":"")+"\n\nこのまま保存しますか？",Text,MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)==DialogResult.Yes;}
  public byte[] BuildFpk(){Need();CheckSource();var fpk=(FpkNode)root;byte[] baseline=fpk.Serialize();byte[] seq=doc.Build();if(seq.SequenceEqual(seqBaseline))return baseline;var archive=FpkArchive.Parse(baseline);int index=archive.Entries.FindIndex(e=>e.Name==seqNode.Name);if(index<0)throw new InvalidDataException("キャラクターセレクトのSEQが見つかりません。");archive.Entries[index]=FpkArchive.Create(seqNode.Name,seq,archive.Entries[index].Attribute);return archive.Build();}
  public void SaveFpkTo(string path,Func<List<string>,bool> confirm=null){
   Need();CheckSource();if(!string.IsNullOrEmpty(root._origPath)&&Path.GetFullPath(path).Equals(Path.GetFullPath(root._origPath),StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("開いている元のFPKには上書きできません。別名で保存するか［元のFPKへ反映］を使ってください。");
   byte[] baseline=((FpkNode)root).Serialize(),bytes=BuildFpk();var problems=Verify(baseline,bytes);if(!(confirm??ConfirmProblems)(problems))return;FpkArchive.SaveAtomic(path,bytes);doc.MarkSaved();Changed();status.Text="保存しました: "+path+(File.Exists(path+".bak")?"（上書き前のファイルは .bak に保存）":"");
  }
  void SaveFpkDialog(){Need();using(var d=new SaveFileDialog{Filter="FPK|*.fpk",FileName="0000.fpk"})if(d.ShowDialog(this)==DialogResult.OK)SaveFpkTo(d.FileName);}
  public void ApplySource(){Need();if(ownedRoot==root||currentRoot()!=root)throw new InvalidOperationException("メイン画面で開いているFPKから読み込んだ場合に使用できます。");CheckSource();byte[] seq=doc.Build();if(seq.SequenceEqual(seqBaseline)){status.Text="変更はありません。";return;}
   byte[] baseline=((FpkNode)root).Serialize();var problems=Verify(baseline,BuildFpk());if(!ConfirmProblems(problems))return;
   var map=BrawlLib.Internal.IO.FileMap.FromTempFile(seq.Length);System.Runtime.InteropServices.Marshal.Copy(seq,0,(IntPtr)map.Address,seq.Length);seqNode.ReplaceRaw(map);seqNode.SignalPropertyChange();seqBaseline=seq;doc.MarkSaved();Changed();status.Text="FPKへ反映しました。メイン画面でFPKを保存してください（上書き時は .bak を作成します）。";}

  // ---- grid ----
  sealed class GridPanel:Panel {
   readonly ChrselWorkbench owner;const int Gap=6,Margin0=10;int CellH {get{return Math.Max(128,Math.Min(220,(ClientSize.Height-2*Margin0-2*Gap-SystemInformation.HorizontalScrollBarHeight)/3));}}int CellW {get{return CellH*13/16;}}int IconSize {get{return CellH-64;}}int dragFrom=-1,dropAt=-1;Point down;bool dragging;readonly Timer scroll=new Timer{Interval=60};int scrollDir;
   protected override void OnResize(EventArgs e){base.OnResize(e);UpdateExtent();}public GridPanel(ChrselWorkbench o){owner=o;DoubleBuffered=true;AutoScroll=true;BackColor=Color.FromArgb(40,40,48);TabStop=true;scroll.Tick+=(s,e)=>{if(scrollDir!=0){AutoScrollPosition=new Point(-AutoScrollPosition.X+scrollDir*30,0);Invalidate();}};}
   public void UpdateExtent(){var d=owner.doc;AutoScrollMinSize=d==null?Size.Empty:new Size(Margin0*2+d.Columns*(CellW+Gap),Margin0*2+ChrselDocument.Rows*(CellH+Gap));Invalidate();}
   Rectangle Cell(int slot){return new Rectangle(Margin0+ChrselDocument.Column(slot)*(CellW+Gap)+AutoScrollPosition.X,Margin0+ChrselDocument.Row(slot)*(CellH+Gap)+AutoScrollPosition.Y,CellW,CellH);}
   int Hit(Point p){var d=owner.doc;if(d==null)return -1;int x=p.X-AutoScrollPosition.X-Margin0,y=p.Y-AutoScrollPosition.Y-Margin0;if(x<0||y<0)return -1;int c=x/(CellW+Gap),r=y/(CellH+Gap);if(r>=ChrselDocument.Rows)return -1;int s=ChrselDocument.Slot(c,r);return s<d.Count?s:-1;}
   public void EnsureVisible(int slot){var r=Cell(slot);if(r.Left<0)AutoScrollPosition=new Point(-AutoScrollPosition.X+r.Left-Margin0,0);else if(r.Right>ClientSize.Width)AutoScrollPosition=new Point(-AutoScrollPosition.X+r.Right-ClientSize.Width+Margin0,0);Invalidate();}
   protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);Focus();int s=Hit(e.Location);if(s>=0&&e.Button==MouseButtons.Left){owner.Select(s);dragFrom=s;down=e.Location;dragging=false;}}
   protected override void OnMouseMove(MouseEventArgs e){base.OnMouseMove(e);if(dragFrom<0||e.Button!=MouseButtons.Left)return;if(!dragging&&(Math.Abs(e.X-down.X)>5||Math.Abs(e.Y-down.Y)>5)){dragging=true;Cursor=Cursors.Hand;scroll.Start();}if(dragging){dropAt=Hit(e.Location);scrollDir=e.X<40?-1:e.X>ClientSize.Width-40?1:0;Invalidate();}}
   protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);scroll.Stop();scrollDir=0;Cursor=Cursors.Default;if(dragging&&dragFrom>=0){int to=Hit(e.Location);if(to>=0&&to!=dragFrom){int from=dragFrom;owner.Safe(()=>owner.MoveCharacter(from,to));}}dragFrom=-1;dropAt=-1;dragging=false;Invalidate();}
   protected override void OnScroll(ScrollEventArgs se){base.OnScroll(se);Invalidate();}
   protected override void OnMouseWheel(MouseEventArgs e){AutoScrollPosition=new Point(-AutoScrollPosition.X-e.Delta/2,0);Invalidate();}
   protected override void OnPaint(PaintEventArgs e){
    base.OnPaint(e);var d=owner.doc;var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.InterpolationMode=InterpolationMode.HighQualityBicubic;
    if(d==null){TextRenderer.DrawText(g,"キャラクターセレクトのFPKを読み込むと、ここに並びが表示されます。",Font,new Point(20,20),Color.Gainsboro);return;}
    using(var small=new Font("Yu Gothic UI",8f))using(var nameFont=new Font("Yu Gothic UI",8.5f,FontStyle.Bold)){
     var order=d.Order;var original=d.OriginalOrder;
     for(int i=0;i<d.Count;i++){var r=Cell(i);if(r.Right<0||r.Left>ClientSize.Width)continue;var s=owner.slots[order[i]];
      Color back=s.MissingImage?Color.FromArgb(110,40,40):s.Duplicate?Color.FromArgb(120,80,20):s.Record.IsRandom?Color.FromArgb(60,60,90):Color.FromArgb(70,72,84);
      using(var b=new SolidBrush(back))g.FillRectangle(b,r);
      if(order[i]!=original[i])using(var p=new Pen(Color.FromArgb(120,200,255),2))g.DrawRectangle(p,r.X+1,r.Y+1,r.Width-3,r.Height-3);
      TextRenderer.DrawText(g,"No."+(i+1),small,new Point(r.X+3,r.Y+2),Color.Silver);
      int icon=IconSize;var iconRect=new Rectangle(r.X+(CellW-icon)/2,r.Y+18,icon,icon);if(s.Icon!=null)g.DrawImage(s.Icon,iconRect);else{using(var p=new Pen(Color.IndianRed,2))g.DrawRectangle(p,iconRect);TextRenderer.DrawText(g,"画像なし",small,iconRect,Color.MistyRose,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);}
      TextRenderer.DrawText(g,s.Name,nameFont,new Rectangle(r.X+2,r.Y+20+icon,CellW-4,28),s.Named?Color.White:Color.Khaki,TextFormatFlags.HorizontalCenter|TextFormatFlags.WordBreak|TextFormatFlags.EndEllipsis);
      string id=s.Record.IsRandom?"ランダム":"ID "+s.Record.ConfigIndex;if(owner.detail.Checked)id+=" / 行"+s.Record.Index;TextRenderer.DrawText(g,id,small,new Rectangle(r.X,r.Bottom-16,CellW,14),Color.Silver,TextFormatFlags.HorizontalCenter);
      if(s.Problems.Count>0)TextRenderer.DrawText(g,"⚠",nameFont,new Point(r.Right-18,r.Y+2),Color.Orange);
      if(i==owner.selected)using(var p=new Pen(Color.Gold,3))g.DrawRectangle(p,r.X+1,r.Y+1,r.Width-3,r.Height-3);
      if(dragging&&i==dropAt&&i!=dragFrom)using(var p=new Pen(Color.LimeGreen,4)){if(!owner.swapMode.Checked)p.DashStyle=DashStyle.Dash;g.DrawRectangle(p,r.X+2,r.Y+2,r.Width-5,r.Height-5);}
     }
     if(dragging&&dragFrom>=0){var s=owner.slots[order[dragFrom]];var pt=PointToClient(Cursor.Position);if(s.Icon!=null)using(var ia=new System.Drawing.Imaging.ImageAttributes()){var cm=new System.Drawing.Imaging.ColorMatrix{Matrix33=0.7f};ia.SetColorMatrix(cm);g.DrawImage(s.Icon,new Rectangle(pt.X-32,pt.Y-32,64,64),0,0,s.Icon.Width,s.Icon.Height,GraphicsUnit.Pixel,ia);}}
    }
   }
  }
 }
}
