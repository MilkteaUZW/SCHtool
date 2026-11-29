using System;using System.Collections.Generic;using System.Drawing;using System.IO;using System.Linq;using System.Reflection;using System.Text.RegularExpressions;using System.Windows.Forms;
using BrawlLib.OpenGL;using BrawlLib.SSBB.ResourceNodes;using BrawlLib.Internal.Windows.Controls.Model_Panel;
using Editor=BrawlCrate.UI.Model_Previewer.ModelEditControl.ModelEditControl;
namespace SCHtool {
 // Game visibility rules for the model viewer, plus extra BRRES models attached to bones.
 // Hands: SCH models carry alternative hand meshes on visibility bones L_HAND_00..09 / R_HAND_00..09 (bone IDs 120..139).
 // FUN_800D8140 shows exactly one shape per hand; a reset (FUN_800D8084, FUN_800C0F34) selects shape 0.
 // SEQ slot 0x36 (FUN_80178BA8) changes the shape: case 4 both -> 0, 5/1C left, 6/1D right.
 public sealed class HandChange {public int Frame,Hand,Shape;}// Hand: 0 left, 1 right, 2 both
 public static class ModelParts {
  static readonly Regex HandBone=new Regex(@"^([LR])_HAND_(\d+)$",RegexOptions.IgnoreCase);
  static CombatLabels settings;internal static CombatLabels Settings {get{return settings??(settings=new CombatLabels(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"SCHtool","viewer-settings.xml")));}set{settings=value;}}
  public sealed class Attachment {public string Source,Member,Bone;public ResourceNode Root;public MDL0Node Model;public bool Missing;public override string ToString(){return (Member??Path.GetFileName(Source))+" → "+(string.IsNullOrEmpty(Bone)?"原点（取り付けなし）":Bone)+(Missing?"（取り付け先ボーンなし）":"");}}
  sealed class State {
   public Editor Editor;public MDL0Node Model;public string Key;public bool GameRules=true,Touched;public readonly List<HandChange> Timeline=new List<HandChange>();public readonly List<string> Notes=new List<string>();
   public readonly List<Attachment> Attachments=new List<Attachment>();public ToolStripLabel Label;public PartsForm Form;
  }
  static readonly Dictionary<Editor,State> states=new Dictionary<Editor,State>();
#if !THAI
  public static string HandText(CommandEvent ev){string side=ev.Hand==0?"左手":ev.Hand==1?"右手":"両手";return ev.Hand==2?"両手の形を初期（形0）に戻す":side+"の形 "+(ev.Id<0?"（実行時に決定）":ev.Id.ToString());}
#endif

  public static void Install(Editor editor,ToolStrip toolbar){
   if(states.ContainsKey(editor))return;var s=new State{Editor=editor};states[editor]=s;
   var button=new ToolStripButton("表示パーツ・追加モデル…");button.Click+=(o,e)=>{try{OpenForm(editor);}catch(Exception ex){MessageBox.Show(editor,ex.Message,"SCHtool",MessageBoxButtons.OK,MessageBoxIcon.Error);}};s.Label=new ToolStripLabel("");var own=new ToolStrip{Dock=DockStyle.Top,GripStyle=ToolStripGripStyle.Hidden,Name="SCHtoolPartsToolbar"};own.Items.Add(button);own.Items.Add(s.Label);editor.Controls.Add(own);editor.Controls.SetChildIndex(own,editor.Controls.Count-1);
   editor.ModelPanel.PreRender+=viewport=>{try{Apply(s,viewport);}catch(Exception ex){Host.ReportError(ex);}};
   editor.Disposed+=(o,e)=>{foreach(var a in s.Attachments.ToArray())Release(s,a);states.Remove(editor);};
  }
  static State Get(Editor editor){State s;if(editor==null||!states.TryGetValue(editor,out s))throw new InvalidOperationException("モデルビュアーが開いていません。");return s;}
  public static bool IsInstalled(Editor editor){return editor!=null&&states.ContainsKey(editor);}

  // ---- timeline (set by the command list for the motion being previewed) ----
  public static void ClearTimeline(Editor editor){State s;if(editor!=null&&states.TryGetValue(editor,out s)){s.Timeline.Clear();s.Notes.Clear();UpdateLabel(s);}}
  public static void SetTimeline(Editor editor,IEnumerable<HandChange> changes,IEnumerable<string> notes){var s=Get(editor);s.Timeline.Clear();s.Timeline.AddRange(changes.OrderBy(c=>c.Frame));s.Notes.Clear();s.Notes.AddRange(notes);UpdateLabel(s);editor.ModelPanel.Invalidate();if(s.Form!=null&&!s.Form.IsDisposed)s.Form.RefreshAll();}
#if !THAI
  // Hand events of one traced path around a motion event: those before the motion set the starting shape,
  // later ones with a SEQ frame play at that frame, untimed ones are reported and not guessed.
  public static List<HandChange> FromPath(CommandPath path,CommandEvent motion,List<string> notes){
   var result=new List<HandChange>();if(path==null)return result;int start=motion==null?-1:path.Events.IndexOf(motion);
   for(int i=0;i<path.Events.Count;i++){var e=path.Events[i];if(i>start&&start>=0&&e.Kind=="MOT")break;if(e.Kind!="HAND")continue;
    if(e.Id<0){notes.Add(HandText(e)+"：形が実行時に決まるため反映していません");continue;}
    int frame=0;if(i>start&&start>=0){float f;var m=Regex.Match(e.Timing??"",@"SEQフレーム ([0-9.]+)");if(m.Success&&float.TryParse(m.Groups[1].Value,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out f))frame=(int)Math.Round(f);else if((e.Timing??"").Contains("フレーム未確定")&&path.Events.Skip(start+1).Take(i-start-1).All(x=>x.Kind=="HAND"))frame=0;else{notes.Add(HandText(e)+"：タイミング未確定のため反映していません");continue;}}
    result.Add(new HandChange{Frame=frame,Hand=e.Hand,Shape=e.Id});}
   return result;
  }
#endif
  public static int[] ShapesAt(Editor editor,int frame){return ShapesAt(Get(editor),frame);}
  static int[] ShapesAt(State s,int frame){var shapes=new[]{0,0};foreach(var c in s.Timeline){if(c.Frame>frame)break;if(c.Hand==2){shapes[0]=0;shapes[1]=0;}else if(c.Hand==0||c.Hand==1)shapes[c.Hand]=c.Shape;}return shapes;}

  // ---- visibility ----
  // obj00.. are weapon / accessory meshes; their game-side switch is not traced yet.
  public static bool IsItem(string bone){return Regex.IsMatch(bone??"",@"^(obj|wep|weapon|item)",RegexOptions.IgnoreCase);}
  public sealed class Part {public string Bone;public int Hand=-1,Shape=-1;public int Objects;public override string ToString(){return Bone;}}
  public static List<Part> Parts(MDL0Node model){var result=new Dictionary<string,Part>(StringComparer.OrdinalIgnoreCase);if(model==null||model._objList==null)return new List<Part>();foreach(MDL0ObjectNode o in model._objList)foreach(var dc in o.DrawCalls.OfType<DrawCall>()){string bone=dc.VisibilityBoneNode==null?"":dc.VisibilityBoneNode.Name;if(bone.Length==0)continue;Part p;if(!result.TryGetValue(bone,out p)){p=new Part{Bone=bone};var m=HandBone.Match(bone);if(m.Success){p.Hand=m.Groups[1].Value.ToUpperInvariant()=="L"?0:1;p.Shape=int.Parse(m.Groups[2].Value);}result[bone]=p;}p.Objects++;}return result.Values.OrderBy(p=>p.Hand<0?1:0).ThenBy(p=>p.Bone,StringComparer.OrdinalIgnoreCase).ToList();}
  static string ModelKey(MDL0Node model){ResourceNode n=model;while(n.Parent!=null&&!(n.Parent is FpkNode))n=n.Parent;string key=n.Parent is FpkNode?n.Name:(Path.GetFileName(n._origPath??n.Name)+"/"+model.Name);return key.Replace('\\','/').ToLowerInvariant();}
  static string PartKey(State s,string bone){return "parts/"+s.Key+"/"+bone.ToLowerInvariant();}
  public static bool? ManualVisible(Editor editor,string bone){var s=Get(editor);Prepare(s);string v=Settings.Get(PartKey(s,bone));return v=="1"?true:v=="0"?(bool?)false:null;}
  public static void SetManualVisible(Editor editor,string bone,bool? visible){var s=Get(editor);Prepare(s);Settings.Set(PartKey(s,bone),visible==null?"":visible.Value?"1":"0");editor.ModelPanel.Invalidate();}
  public static bool GameRules(Editor editor){return Get(editor).GameRules;}
  public static void SetGameRules(Editor editor,bool on){var s=Get(editor);s.GameRules=on;editor.ModelPanel.Invalidate();UpdateLabel(s);}
  public static int CurrentFrame(Editor editor){return Math.Max(0,editor.CurrentFrame-1);}
  // Visible state of one part at a frame. Hands follow the game; other parts keep the model file's state unless set by hand.
  public static bool IsVisible(Editor editor,Part part,int frame){var s=Get(editor);Prepare(s);return Visible(s,part.Bone,ShapesAt(s,frame));}
  static bool Visible(State s,string bone,int[] shapes){if(!s.GameRules)return true;var m=HandBone.Match(bone);string v=Settings.Get(PartKey(s,bone));if(v=="1")return true;if(v=="0")return false;if(m.Success){int hand=m.Groups[1].Value.ToUpperInvariant()=="L"?0:1;return int.Parse(m.Groups[2].Value)==shapes[hand];}return true;}
  static void Prepare(State s){var model=s.Editor.TargetModel as MDL0Node;if(model==null||model==s.Model)return;s.Model=model;s.Key=ModelKey(model);RestoreAttachments(s);UpdateLabel(s);}
  static void Apply(State s,ModelPanelViewport viewport){
   Prepare(s);var model=s.Model;if(model!=null&&model._objList!=null){var shapes=ShapesAt(s,CurrentFrame(s.Editor));
    if(s.GameRules||s.Touched){foreach(MDL0ObjectNode o in model._objList)foreach(var dc in o.DrawCalls.OfType<DrawCall>()){string bone=dc.VisibilityBoneNode==null?"":dc.VisibilityBoneNode.Name;dc._render=bone.Length==0||Visible(s,bone,shapes);}s.Touched=s.GameRules;}}
   foreach(var a in s.Attachments)Follow(s,a,viewport);
  }
  static void UpdateLabel(State s){if(s.Label==null)return;if(!s.GameRules){s.Label.Text="表示：モデルファイルのまま";return;}var parts=Parts(s.Model);bool hands=parts.Any(p=>p.Hand>=0);s.Label.Text=(hands?"手の差し替えパーツ：ゲーム準拠":"表示：ゲーム準拠")+(s.Timeline.Count>0?"（この技の手の形 "+s.Timeline.Count+"件を反映）":"")+(s.Notes.Count>0?" / 未対応 "+s.Notes.Count+"件":"")+(s.Attachments.Count>0?" / 追加モデル "+s.Attachments.Count:"");}

  // ---- attachments ----
  static string AttachKey(State s){return "attach/"+s.Key;}
  static void SaveAttachments(State s){Settings.Set(AttachKey(s),string.Join("\n",s.Attachments.Select(a=>a.Source+"\t"+(a.Member??"")+"\t"+(a.Bone??""))));}
  public static IList<Attachment> Attachments(Editor editor){var s=Get(editor);Prepare(s);return s.Attachments.AsReadOnly();}
  public static IEnumerable<string> Bones(Editor editor){var s=Get(editor);Prepare(s);return s.Model==null?new string[0]:MotConverter.Bones(s.Model).Select(b=>b.Name);}
  // Source: a file path (.brres / .fpk) or "fpk:" + member name inside the FPK that holds the target model.
  public static Attachment AddAttachment(Editor editor,string source,string member,string bone,bool save=true){var s=Get(editor);Prepare(s);if(s.Model==null)throw new InvalidOperationException("先にモデルを開いてください。");var a=Load(s,source,member);a.Bone=bone;s.Attachments.Add(a);editor.AppendTarget(a.Model);Follow(s,a,null);if(save)SaveAttachments(s);UpdateLabel(s);editor.ModelPanel.Invalidate();return a;}
  public static void SetAttachmentBone(Editor editor,Attachment a,string bone){var s=Get(editor);a.Bone=bone;Follow(s,a,null);SaveAttachments(s);UpdateLabel(s);editor.ModelPanel.Invalidate();}
  public static void RemoveAttachment(Editor editor,Attachment a){var s=Get(editor);Release(s,a);s.Attachments.Remove(a);SaveAttachments(s);UpdateLabel(s);editor.ModelPanel.Invalidate();}
  static void Release(State s,Attachment a){try{var field=typeof(Editor).BaseType.GetField("_targetModels",BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic);var list=field==null?null:field.GetValue(s.Editor) as System.Collections.IList;if(list!=null)list.Remove(a.Model);s.Editor.ModelPanel.RemoveTarget(a.Model,true);}catch(Exception ex){Host.ReportError(ex);}foreach(var b in MotConverter.Bones(a.Model))b.OverrideBone=null;if(a.Root!=null)a.Root.Dispose();}
  public static IEnumerable<string> FpkModelMembers(Editor editor){var s=Get(editor);Prepare(s);var fpk=OwnerFpk(s);return fpk==null?new string[0]:fpk.Children.Where(c=>c.Name.EndsWith(".brres",StringComparison.OrdinalIgnoreCase)&&!ReferenceEquals(c,Member(s))).Select(c=>c.Name);}
  static ResourceNode Member(State s){ResourceNode n=s.Model;while(n!=null&&n.Parent!=null&&!(n.Parent is FpkNode))n=n.Parent;return n;}
  static FpkNode OwnerFpk(State s){var m=Member(s);return m==null?null:m.Parent as FpkNode;}
  static Attachment Load(State s,string source,string member){
   byte[] raw;string label;
   if(source=="fpk"){var fpk=OwnerFpk(s);var node=fpk==null?null:fpk.Children.FirstOrDefault(c=>c.Name.Equals(member,StringComparison.OrdinalIgnoreCase));if(node==null)throw new FileNotFoundException("モデルと同じFPKに "+member+" がありません。");raw=FpkNode.Bytes(node.WorkingUncompressed);label=member;}
   else{if(!File.Exists(source))throw new FileNotFoundException("追加モデルのファイルがありません。",source);byte[] file=File.ReadAllBytes(source);if(member!=null&&member.Length>0){var archive=FpkArchive.Parse(file);var entry=archive.Entries.FirstOrDefault(e=>e.Name.Equals(member,StringComparison.OrdinalIgnoreCase));if(entry==null)throw new FileNotFoundException(Path.GetFileName(source)+" に "+member+" がありません。");raw=entry.Read();}else raw=file;label=member??Path.GetFileName(source);}
   var map=BrawlLib.Internal.IO.FileMap.FromTempFile(raw.Length);System.Runtime.InteropServices.Marshal.Copy(raw,0,(IntPtr)map.Address,raw.Length);var root=NodeFactory.FromSource(null,new DataSource(map),false);
   if(root==null)throw new InvalidDataException(label+" はBRRESとして読み込めません。");var model=Find(root);if(model==null){root.Dispose();throw new InvalidDataException(label+" にはモデル（MDL0）がありません。");}
   foreach(var c in model.Children){var _=c.Children.Count;}
   return new Attachment{Source=source,Member=member,Root=root,Model=model};
  }
  static MDL0Node Find(ResourceNode n){var m=n as MDL0Node;if(m!=null)return m;foreach(var c in n.Children){m=Find(c);if(m!=null)return m;}return null;}
  // The attached model's root bones take the target bone's frame matrix (MDL0BoneNode.OverrideBone), so its children follow the hand.
  static void Follow(State s,Attachment a,ModelPanelViewport viewport){
   var target=string.IsNullOrEmpty(a.Bone)||s.Model==null?null:MotConverter.Bones(s.Model).FirstOrDefault(b=>b.Name.Equals(a.Bone,StringComparison.OrdinalIgnoreCase));a.Missing=!string.IsNullOrEmpty(a.Bone)&&target==null;
   foreach(var root in a.Model.Children.OfType<MDL0GroupNode>().SelectMany(g=>g.Children).OfType<MDL0BoneNode>().Where(b=>!(b.Parent is MDL0BoneNode)))root.OverrideBone=target;
   a.Model.ApplyCHR(null,0);
  }
  static void RestoreAttachments(State s){
   foreach(var a in s.Attachments.ToArray())Release(s,a);s.Attachments.Clear();string saved=Settings.Get(AttachKey(s));if(saved.Length==0)return;var failed=new List<string>();
   foreach(var line in saved.Split('\n')){var f=line.Split('\t');if(f.Length<3)continue;try{var a=Load(s,f[0],f[1].Length==0?null:f[1]);a.Bone=f[2];s.Attachments.Add(a);s.Editor.AppendTarget(a.Model);Follow(s,a,null);}catch(Exception ex){failed.Add(ex.Message);}}
   if(failed.Count>0)s.Notes.Add("保存済みの追加モデルを読み込めません："+string.Join(" / ",failed));
  }

  // ---- UI ----
  public static PartsForm OpenForm(Editor editor){var s=Get(editor);Prepare(s);if(s.Form==null||s.Form.IsDisposed){s.Form=new PartsForm(editor);}s.Form.RefreshAll();s.Form.Show(editor.FindForm());s.Form.Activate();return s.Form;}
  public static IList<string> Notes(Editor editor){return Get(editor).Notes.AsReadOnly();}
  public static IList<HandChange> Timeline(Editor editor){return Get(editor).Timeline.AsReadOnly();}

  public sealed class PartsForm:Form {
   readonly Editor editor;readonly CheckBox rules=new CheckBox{Text="ゲームと同じ表示ルールを使う（推奨）",AutoSize=true,Checked=true};readonly DataGridView parts=new DataGridView{Dock=DockStyle.Fill,AllowUserToAddRows=false,AllowUserToDeleteRows=false,RowHeadersVisible=false,SelectionMode=DataGridViewSelectionMode.FullRowSelect,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill};
   readonly ListBox attached=new ListBox{Dock=DockStyle.Fill};readonly ComboBox bone=new ComboBox{Width=200,DropDownStyle=ComboBoxStyle.DropDownList};readonly Label notes=new Label{Dock=DockStyle.Bottom,Height=70,ForeColor=Color.DarkRed};bool loading;
   public PartsForm(Editor e){editor=e;Text="表示パーツ・追加モデル";Width=620;Height=640;StartPosition=FormStartPosition.CenterParent;
    var split=new SplitContainer{Dock=DockStyle.Fill,Orientation=Orientation.Horizontal,SplitterDistance=330};
    var top=new FlowLayoutPanel{Dock=DockStyle.Top,AutoSize=true};top.Controls.Add(rules);var help=new Label{Dock=DockStyle.Top,Height=46,Text="手の差し替えパーツ（L_HAND／R_HAND）は、ゲームと同じく1つだけ表示します。コマンド一覧から再生すると、その技の手の形も反映します。武器などのパーツは、ゲームの切り替え条件が未解析のため手動で切り替えます。"};
    parts.Columns.Add("Part","パーツ");parts.Columns.Add("Kind","種類");parts.Columns.Add("Now","現在の表示");var choice=new DataGridViewComboBoxColumn{Name="Mode",HeaderText="設定",FlatStyle=FlatStyle.Flat};choice.Items.AddRange("自動","常に表示","常に非表示");parts.Columns.Add(choice);foreach(DataGridViewColumn c in parts.Columns)c.ReadOnly=c.Name!="Mode";
    parts.CellValueChanged+=(s,a)=>{if(loading||a.RowIndex<0||parts.Columns[a.ColumnIndex].Name!="Mode")return;var p=(Part)parts.Rows[a.RowIndex].Tag;string v=Convert.ToString(parts.Rows[a.RowIndex].Cells["Mode"].Value);SetManualVisible(editor,p.Bone,v=="常に表示"?true:v=="常に非表示"?(bool?)false:null);RefreshAll();};parts.CurrentCellDirtyStateChanged+=(s,a)=>{if(parts.IsCurrentCellDirty)parts.CommitEdit(DataGridViewDataErrorContexts.Commit);};
    rules.CheckedChanged+=(s,a)=>{if(!loading){SetGameRules(editor,rules.Checked);RefreshAll();}};
    split.Panel1.Controls.Add(parts);split.Panel1.Controls.Add(help);split.Panel1.Controls.Add(top);
    var bar=new FlowLayoutPanel{Dock=DockStyle.Top,AutoSize=true};Button(bar,"同じFPKのBRRESを追加…",AddFromFpk);Button(bar,"ファイルから追加…",AddFromFile);bar.Controls.Add(new Label{Text="取り付け先ボーン",AutoSize=true,Padding=new Padding(0,6,0,0)});bar.Controls.Add(bone);Button(bar,"外す",()=>{var a=attached.SelectedItem as Attachment;if(a!=null){RemoveAttachment(editor,a);RefreshAll();}});
    bone.SelectedIndexChanged+=(s,a)=>{if(loading)return;var at=attached.SelectedItem as Attachment;if(at!=null){SetAttachmentBone(editor,at,bone.SelectedIndex<=0?"":(string)bone.SelectedItem);RefreshAll();}};attached.SelectedIndexChanged+=(s,a)=>SyncBone();
    var title=new Label{Dock=DockStyle.Top,Height=22,Text="追加モデル（武器・持ち物など。設定は保存され、次回も自動で読み込みます）",Font=new Font(Font,FontStyle.Bold)};
    split.Panel2.Controls.Add(attached);split.Panel2.Controls.Add(bar);split.Panel2.Controls.Add(title);
    Controls.Add(split);Controls.Add(notes);
   }
   void Button(FlowLayoutPanel bar,string text,Action action){var b=new Button{Text=text,AutoSize=true};b.Click+=(s,e)=>{try{action();}catch(Exception ex){MessageBox.Show(this,ex.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Error);}};bar.Controls.Add(b);}
   void SyncBone(){loading=true;try{bone.Items.Clear();bone.Items.Add("（原点・取り付けなし）");foreach(var b in Bones(editor))bone.Items.Add(b);var a=attached.SelectedItem as Attachment;bone.SelectedIndex=a==null||string.IsNullOrEmpty(a.Bone)?0:Math.Max(0,bone.Items.IndexOf(bone.Items.Cast<object>().FirstOrDefault(x=>string.Equals(x as string,a.Bone,StringComparison.OrdinalIgnoreCase))));}finally{loading=false;}}
   static string DefaultBone(IEnumerable<string> bones){var list=bones.ToList();foreach(var name in new[]{"R_hand","w_150R","L_hand"}){var hit=list.FirstOrDefault(b=>b.Equals(name,StringComparison.OrdinalIgnoreCase));if(hit!=null)return hit;}return "";}
   void AddFromFpk(){var members=FpkModelMembers(editor).ToArray();if(members.Length==0)throw new InvalidOperationException("モデルと同じFPKに追加できるBRRESがありません。［ファイルから追加…］を使ってください。");using(var f=new Form{Text="追加するBRRES",Width=480,Height=360,StartPosition=FormStartPosition.CenterParent}){var list=new ListBox{Dock=DockStyle.Fill};list.Items.AddRange(members);list.SelectedIndex=0;var ok=new Button{Text="追加",Dock=DockStyle.Bottom,DialogResult=DialogResult.OK};f.Controls.Add(list);f.Controls.Add(ok);f.AcceptButton=ok;if(f.ShowDialog(this)!=DialogResult.OK)return;AddAttachment(editor,"fpk",(string)list.SelectedItem,DefaultBone(Bones(editor)));}RefreshAll();attached.SelectedIndex=attached.Items.Count-1;}
   void AddFromFile(){using(var d=new OpenFileDialog{Filter="BRRES / FPK|*.brres;*.fpk"})if(d.ShowDialog(this)==DialogResult.OK){string member=null;if(Path.GetExtension(d.FileName).Equals(".fpk",StringComparison.OrdinalIgnoreCase)){var names=FpkArchive.Parse(File.ReadAllBytes(d.FileName)).Entries.Select(e=>e.Name).Where(n=>n.EndsWith(".brres",StringComparison.OrdinalIgnoreCase)).ToArray();if(names.Length==0)throw new InvalidDataException("このFPKにはBRRESがありません。");using(var f=new Form{Text="追加するBRRES",Width=480,Height=360,StartPosition=FormStartPosition.CenterParent}){var list=new ListBox{Dock=DockStyle.Fill};list.Items.AddRange(names);list.SelectedIndex=0;var ok=new Button{Text="追加",Dock=DockStyle.Bottom,DialogResult=DialogResult.OK};f.Controls.Add(list);f.Controls.Add(ok);f.AcceptButton=ok;if(f.ShowDialog(this)!=DialogResult.OK)return;member=(string)list.SelectedItem;}}AddAttachment(editor,Path.GetFullPath(d.FileName),member,DefaultBone(Bones(editor)));RefreshAll();attached.SelectedIndex=attached.Items.Count-1;}}
   public void RefreshAll(){if(IsDisposed)return;loading=true;try{rules.Checked=GameRules(editor);var model=editor.TargetModel as MDL0Node;int frame=CurrentFrame(editor);parts.Rows.Clear();foreach(var p in Parts(model)){var manual=ManualVisible(editor,p.Bone);int row=parts.Rows.Add(p.Bone,p.Hand>=0?(p.Hand==0?"左手":"右手")+"の形 "+p.Shape:IsItem(p.Bone)?"武器・持ち物（切り替え条件は未解析）":"本体",IsVisible(editor,p,frame)?"表示":"非表示",manual==null?"自動":manual.Value?"常に表示":"常に非表示");parts.Rows[row].Tag=p;}
     int sel=attached.SelectedIndex;attached.Items.Clear();foreach(var a in Attachments(editor))attached.Items.Add(a);if(attached.Items.Count>0)attached.SelectedIndex=Math.Max(0,Math.Min(sel,attached.Items.Count-1));
     var lines=new List<string>(Notes(editor));if(Timeline(editor).Count>0)lines.Insert(0,"この技の手の形："+string.Join("、",Timeline(editor).Select(c=>(c.Hand==2?"両手→0":(c.Hand==0?"左":"右")+"→"+c.Shape)+"（"+c.Frame+"F）")));if(Parts(model).Any(p=>IsItem(p.Bone)))lines.Add("未対応：武器・持ち物パーツ（obj00など）の自動切り替え。必要に応じて「設定」で表示／非表示を指定してください。");lines.Add("未対応：追加モデル自体のアニメーション（取り付け先に追従するだけです）。");notes.Text=string.Join("\n",lines);}finally{loading=false;}SyncBone();}
  }
 }
}
