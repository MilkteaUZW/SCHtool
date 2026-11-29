using System;using System.Collections.Generic;using System.Diagnostics;using System.Drawing;using System.Globalization;using System.IO;using System.Linq;using System.Reflection;using System.Windows.Forms;
using BrawlLib.Internal;using BrawlLib.SSBB.ResourceNodes;using BrawlLib.Internal.Windows.Controls.Model_Panel;
using Editor=BrawlCrate.UI.Model_Previewer.ModelEditControl.ModelEditControl;
namespace SCHtool {
 public sealed partial class CommandWorkbench {
  FpkArchive archive;
  public FpkArchive Archive {get{return archive;}}
  public string ModelPath {get{return modelPath;}}
  public SchmData MotionClip(int id){var m=MotionCandidates(id).FirstOrDefault();return m==null?null:m.Clip;}
  public HashSet<int> SuperBankIds(){var result=new HashSet<int>();if(Document==null)return result;string name=Document.Sounds.Name.Replace('\\','/');string bank=name.Substring(0,name.LastIndexOf('/')+1)+"0030.mot";MotArchive m;if(motionIndex.TryGetValue(bank,out m))foreach(var c in m.Entries)result.Add(c.Id);return result;}
  public int MotionFrames(int id){var c=MotionClip(id);return c==null?0:Math.Max(1,(int)Math.Round(c.Read().Duration*60)+1);}
  SuperMoveWorkbench superWindow;
  public SuperMoveWorkbench OpenSuperViewer(){
   if(Document==null)throw new InvalidOperationException("先にキャラクターのFPKを読み込んでください。");
   var editor=MotEditorIntegration.LastEditor;if(editor==null&&!string.IsNullOrEmpty(modelPath)&&File.Exists(modelPath))editor=MotEditorIntegration.OpenModel(modelPath);if(editor==null)throw new InvalidOperationException("［モデルを開く］からモデルを読み込んでください。");
   if(superWindow!=null&&!superWindow.IsDisposed)superWindow.Close();superWindow=new SuperMoveWorkbench(this,editor);superWindow.Show();return superWindow;
  }
 }
 // 2.7 item 7: attacker + opponent + SCN0 camera + extra BRRES for one super move, placed from the SEQ.
 public sealed class SuperMoveWorkbench:Form {
  readonly CommandWorkbench owner;readonly Editor editor;SuperPlan plan;
  readonly ComboBox actions=new ComboBox{Width=260,DropDownStyle=ComboBoxStyle.DropDownList};
  readonly DataGridView timeline=new DataGridView{Dock=DockStyle.Fill,AllowUserToAddRows=false,AllowUserToDeleteRows=false,ReadOnly=true,RowHeadersVisible=false,SelectionMode=DataGridViewSelectionMode.FullRowSelect,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,MultiSelect=false};
  readonly ListBox notes=new ListBox{Dock=DockStyle.Bottom,Height=120,HorizontalScrollbar=true};
  readonly TrackBar seek=new TrackBar{Dock=DockStyle.Top,Minimum=0,Maximum=1,TickStyle=TickStyle.None,Height=30};
  readonly Label frameLabel=new Label{AutoSize=true,Padding=new Padding(0,7,0,0)},opponentLabel=new Label{AutoSize=true,Padding=new Padding(0,7,0,0)};
  readonly CheckBox follow=new CheckBox{Text="SCN0カメラを追従",Checked=true,AutoSize=true},showOpponent=new CheckBox{Text="相手を表示",Checked=true,AutoSize=true},loop=new CheckBox{Text="ループ",AutoSize=true};
  readonly NumericUpDown ox=Num(),oy=Num(),oz=Num(),ory=new NumericUpDown{Minimum=-360,Maximum=360,DecimalPlaces=1,Width=70};
  readonly Timer clock=new Timer{Interval=15};readonly Stopwatch watch=new Stopwatch();int frame,startFrame,currentSegment=-1;bool playing,loadingUi;
  BRRESNode preview;readonly Dictionary<int,CHR0Node> attackerChr=new Dictionary<int,CHR0Node>(),victimChr=new Dictionary<int,CHR0Node>();
  ResourceNode opponentRoot,cameraRoot;MDL0Node opponent;readonly Dictionary<string,SCN0Node> scenes=new Dictionary<string,SCN0Node>();
  readonly GLRenderEventHandler preRender;
  static NumericUpDown Num(){return new NumericUpDown{Minimum=-10000,Maximum=10000,DecimalPlaces=1,Width=75};}
  public SuperPlan Plan {get{return plan;}}public int Frame {get{return frame;}}public MDL0Node Opponent {get{return opponent;}}public Editor ModelEditor {get{return editor;}}public FpkArchive OwnerArchive {get{return owner.Archive;}}public int CurrentSegment {get{return currentSegment;}}
  string Key {get{return "super/"+CombatLabels.Character(owner.Document.Sounds.Name)+"/"+(plan==null?-1:plan.Action).ToString("X3");}}
  public SuperMoveWorkbench(CommandWorkbench owner,Editor editor){
   this.owner=owner;this.editor=editor;Text="SCHtool — 超必殺技ビュアー（攻撃側＋相手＋カメラ＋追加モデル）";Width=980;Height=720;MinimumSize=new Size(820,560);
   var top=Bar();top.Controls.Add(new Label{Text="超必殺技",AutoSize=true,Padding=new Padding(0,7,0,0)});top.Controls.Add(actions);Button(top,"▶ 再生 / 一時停止",TogglePlay);Button(top,"最初へ",()=>{Pause();SetFrame(0);});top.Controls.Add(loop);top.Controls.Add(follow);top.Controls.Add(frameLabel);
   var opp=Bar();opp.Controls.Add(showOpponent);Button(opp,"相手のモデルを選ぶ…",ChooseOpponent);Button(opp,"同じキャラクターを相手にする",()=>SetOpponent("self",null,true));opp.Controls.Add(opponentLabel);
   var adj=Bar();adj.Controls.Add(new Label{Text="相手の位置の手動調整 X",AutoSize=true,Padding=new Padding(0,7,0,0)});adj.Controls.Add(ox);adj.Controls.Add(new Label{Text="Y",AutoSize=true,Padding=new Padding(0,7,0,0)});adj.Controls.Add(oy);adj.Controls.Add(new Label{Text="Z",AutoSize=true,Padding=new Padding(0,7,0,0)});adj.Controls.Add(oz);adj.Controls.Add(new Label{Text="向き（度）",AutoSize=true,Padding=new Padding(0,7,0,0)});adj.Controls.Add(ory);Button(adj,"調整を0に戻す",()=>{loadingUi=true;ox.Value=oy.Value=oz.Value=ory.Value=0;loadingUi=false;OffsetChanged();});Button(adj,"追加モデル（エフェクト・武器など）…",()=>ModelParts.OpenForm(editor));
   foreach(var n in new[]{ox,oy,oz,ory})n.ValueChanged+=(s,e)=>{if(!loadingUi)Safe(OffsetChanged);};
   foreach(string h in new[]{"対象","モーション","開始フレーム","長さ","カメラ","配置・時刻の根拠"})timeline.Columns.Add("S"+timeline.Columns.Count,h);timeline.Columns[5].FillWeight=260;timeline.CellDoubleClick+=(s,e)=>{if(e.RowIndex>=0)Safe(()=>{Pause();SetFrame(((SuperSegment)timeline.Rows[e.RowIndex].Tag).Start);});};
   var notesLabel=new Label{Dock=DockStyle.Bottom,Height=20,Text="再現できない要素・未確定の点（ビュアーでは表示されません）"};
   Controls.Add(timeline);Controls.Add(seek);Controls.Add(notesLabel);Controls.Add(notes);Controls.Add(adj);Controls.Add(opp);Controls.Add(top);
   seek.Scroll+=(s,e)=>Safe(()=>{Pause();SetFrame(seek.Value);});follow.CheckedChanged+=(s,e)=>{ModelParts.Settings.Set(Key+"/camera",follow.Checked?"":"0");ApplyCamera();editor.ModelPanel.Invalidate();};showOpponent.CheckedChanged+=(s,e)=>{if(opponent!=null)opponent.IsRendering=showOpponent.Checked;editor.ModelPanel.Invalidate();};
   clock.Tick+=(s,e)=>Safe(Tick);preRender=BeforeRender;editor.ModelPanel.PreRender+=preRender;
   FormClosed+=(s,e)=>Cleanup();editor.Disposed+=(s,e)=>{if(!IsDisposed)Close();};
   LoadCamera();var ids=owner.SuperBankIds();foreach(int a in SuperMoveAnalysis.CandidateActions(owner.Document,ids))actions.Items.Add(new ActionItem{Action=a});
   actions.SelectedIndexChanged+=(s,e)=>Safe(()=>Analyze(((ActionItem)actions.SelectedItem).Action));
   if(actions.Items.Count==0)notes.Items.Add("このキャラクターには超必殺技用のモーション（0030.mot）を使う動作が見つかりません。");else actions.SelectedIndex=Math.Max(0,actions.Items.Cast<ActionItem>().ToList().FindIndex(i=>i.Action==0xc1));
  }
  sealed class ActionItem {public int Action;public override string ToString(){return (Action==0xc1?"超必殺技（Action ":"超必殺技関連の動作（Action ")+Action.ToString("X3")+"）";}}
  static FlowLayoutPanel Bar(){return new FlowLayoutPanel{Dock=DockStyle.Top,AutoSize=true};}
  void Button(FlowLayoutPanel bar,string text,Action action){var b=new Button{Text=text,AutoSize=true};b.Click+=(s,e)=>Safe(action);bar.Controls.Add(b);}
  void Safe(Action action){try{action();}catch(Exception ex){Pause();Host.ReportError(ex);MessageBox.Show(this,ex.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Error);}}
  void LoadCamera(){
   var fpk=owner.Archive;if(fpk==null)return;string key=CombatLabels.Character(owner.Document.Sounds.Name);string folder=Path.GetDirectoryName(owner.Document.Sounds.Name.Replace('\\','/')).Replace('\\','/');string chr=folder.Substring(folder.LastIndexOf('/')+1);
   var entry=fpk.Entries.FirstOrDefault(e=>e.Name.Equals("cam/chr/"+chr+"/0000.brsca",StringComparison.OrdinalIgnoreCase));if(entry==null){notes.Items.Add("カメラファイル cam/chr/"+chr+"/0000.brsca がFPKにありません。");return;}
   cameraRoot=FromBytes(entry.Read());foreach(var s in Walk(cameraRoot).OfType<SCN0Node>())if(ScnCameraDocument.Cameras(s).Length>0)scenes[s.Name]=s;
  }
  static ResourceNode FromBytes(byte[] raw){var map=BrawlLib.Internal.IO.FileMap.FromTempFile(raw.Length);System.Runtime.InteropServices.Marshal.Copy(raw,0,(IntPtr)map.Address,raw.Length);var root=NodeFactory.FromSource(null,new DataSource(map),false);if(root==null)throw new InvalidDataException("読み込めないデータです。");return root;}
  static IEnumerable<ResourceNode> Walk(ResourceNode n){yield return n;foreach(var c in n.Children)foreach(var x in Walk(c))yield return x;}
  public void Analyze(int action){
   Pause();var ids=owner.SuperBankIds();plan=SuperMoveAnalysis.Analyze(owner.Document,action,ids,owner.MotionFrames,scenes.Select(s=>new KeyValuePair<string,int>(s.Key,s.Value.FrameCount)).ToList());
   var model=editor.TargetModel as MDL0Node;if(model==null)throw new InvalidOperationException("モデルビュアーでモデルを選択してください。");
   ReleasePreview();preview=new BRRESNode{Name="SCHtool_super_preview.brres"};preview._origPath=Path.Combine(Path.GetTempPath(),"SCHtool-super-"+Guid.NewGuid().ToString("N")+".brres");preview.GetOrCreateFolder<CHR0Node>();
   foreach(var seg in plan.Attacker)if(!attackerChr.ContainsKey(seg.MotionId)){var chr=Convert(seg.MotionId,model);if(chr!=null){preview.GetOrCreateFolder<CHR0Node>().AddChild(chr);attackerChr[seg.MotionId]=chr;}}
   preview.IsDirty=false;if(!editor._openedFiles.Contains(preview))editor._openedFiles.Add(preview);
   var check=(ToolStripMenuItem)editor.GetType().GetField("chkExternalAnims",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance).GetValue(editor);check.Checked=true;
   loadingUi=true;try{
    timeline.Rows.Clear();foreach(var seg in plan.Attacker)AddRow("攻撃側",seg);foreach(var seg in plan.Victim)AddRow("相手",seg);
    notes.Items.Clear();foreach(var n in SuperPlan.NotReproduced.Concat(plan.Notes))notes.Items.Add(n);
    seek.Maximum=Math.Max(1,plan.Total-1);follow.Checked=ModelParts.Settings.Get(Key+"/camera")!="0";
    var o=ModelParts.Settings.Get(Key+"/offset").Split(',');decimal v;var boxes=new[]{ox,oy,oz,ory};for(int i=0;i<4;i++)boxes[i].Value=i<o.Length&&decimal.TryParse(o[i],NumberStyles.Float,CultureInfo.InvariantCulture,out v)?Math.Max(boxes[i].Minimum,Math.Min(boxes[i].Maximum,v)):0;
   }finally{loadingUi=false;}
   string saved=ModelParts.Settings.Get(Key+"/opponent");var parts=saved.Split('\t');
   try{if(saved.Length==0||parts[0]=="self")SetOpponent("self",null,false);else SetOpponent(parts[0],parts.Length>1&&parts[1].Length>0?parts[1]:null,false);}catch(Exception ex){notes.Items.Add("保存した相手モデルを読み込めません："+ex.Message);SetOpponent("self",null,false);}
   currentSegment=-1;CheckFraming();currentSegment=-1;SetFrame(0);
  }
  public readonly List<int> OffFrameSegments=new List<int>();
  // For each cut, check at its middle frame whether the camera looks at the attacker or the opponent.
  // A cut that points elsewhere usually follows a game-side movement of the fighters that the viewer does not reproduce.
  void CheckFraming(){
   OffFrameSegments.Clear();var model=editor.TargetModel as MDL0Node;if(model==null)return;
   for(int k=0;k<plan.Attacker.Count;k++){var seg=plan.Attacker[k];SCN0Node scene;if(seg.Camera==null||!scenes.TryGetValue(seg.Camera,out scene))continue;var cam=ScnCameraDocument.Cameras(scene).FirstOrDefault();if(cam==null||cam.Type!=BrawlLib.SSBB.Types.SCN0CameraType.Aim)continue;
    int local=seg.Duration/2;SetFrame(seg.Start+local);Func<CameraKeyframeMode,float> V=m=>cam.GetFrameValue(m,Math.Min(scene.FrameCount-1,local));var pos=new Vector3(V(CameraKeyframeMode.PosX),V(CameraKeyframeMode.PosY),V(CameraKeyframeMode.PosZ));var dir=new Vector3(V(CameraKeyframeMode.AimX),V(CameraKeyframeMode.AimY),V(CameraKeyframeMode.AimZ))-pos;
    double best=180;foreach(var m in new[]{model,opponent}.Where(x=>x!=null)){var hip=MotConverter.Bones(m).FirstOrDefault(b=>b.Name=="X")??MotConverter.Bones(m).FirstOrDefault();if(hip==null)continue;var p=hip.Matrix.GetPoint();if(m==opponent&&opponent._matrixOffset.HasValue)p=opponent._matrixOffset.Value*p;var v=p-pos;double cos=(dir._x*v._x+dir._y*v._y+dir._z*v._z)/Math.Sqrt((dir._x*dir._x+dir._y*dir._y+dir._z*dir._z)*(v._x*v._x+v._y*v._y+v._z*v._z)+1e-9);best=Math.Min(best,Math.Acos(Math.Max(-1,Math.Min(1,cos)))*180/Math.PI);}
    if(best>45){OffFrameSegments.Add(k);if(k<timeline.Rows.Count){timeline.Rows[k].Cells[4].Value=seg.Camera+"（人物が画角外）";timeline.Rows[k].Cells[4].Style.ForeColor=Color.DarkRed;}}}
   if(OffFrameSegments.Count>0)notes.Items.Add("カメラの先に人物がいないカット："+string.Join("、",OffFrameSegments.Select(k=>plan.Attacker[k].Camera))+"。ゲームではSEQの移動命令でキャラクター自体が動きますが、このビュアーはその移動を再現していないため、構図がずれます（位置の手動調整で近づけられます）。");
  }
  void AddRow(string side,SuperSegment seg){int n=timeline.Rows.Add(side,seg.MotionId.ToString("X4"),seg.Start,seg.Duration+1,seg.Camera??(side=="相手"?"—":"なし"),(seg.StartKnown?"":"［未確定］")+seg.Basis);timeline.Rows[n].Tag=seg;if(!seg.StartKnown)timeline.Rows[n].DefaultCellStyle.ForeColor=Color.DarkRed;}
  CHR0Node Convert(int id,MDL0Node target){var clip=owner.MotionClip(id);if(clip==null)return null;var mot=MotMotion.Parse(MotArchive.Single(clip.Bytes,clip.Id,MotionGame.SuperClimaxHeroes).Build(),MotionGame.SuperClimaxHeroes);int matched,missing;return MotConverter.Convert(mot.Clips[0],target,"SUPER_0x"+id.ToString("X4"),out matched,out missing);}
  // ---- opponent ----
  void ChooseOpponent(){using(var d=new OpenFileDialog{Filter="キャラクターFPK / BRRES|*.fpk;*.brres",Title="相手のモデル（人型のキャラクター）"}){if(d.ShowDialog(this)!=DialogResult.OK)return;string member=null;if(Path.GetExtension(d.FileName).Equals(".fpk",StringComparison.OrdinalIgnoreCase)){var arc=FpkArchive.Parse(File.ReadAllBytes(d.FileName));member=arc.Entries.Where(e=>e.Name.StartsWith("chr/")&&e.Name.EndsWith("/0000.brres",StringComparison.OrdinalIgnoreCase)).Select(e=>e.Name).FirstOrDefault();if(member==null)throw new InvalidDataException("このFPKにはキャラクターのモデル（chr/…/0000.brres）がありません。");}SetOpponent(d.FileName,member,true);}}
  public void SetOpponent(string source,string member,bool save){
   ReleaseOpponent();byte[] raw;string label;
   if(source=="self"){var fpk=owner.Archive;string folder=Path.GetDirectoryName(owner.Document.Sounds.Name.Replace('\\','/')).Replace('\\','/');var entry=fpk==null?null:fpk.Entries.FirstOrDefault(e=>e.Name.Equals(folder+"/0000.brres",StringComparison.OrdinalIgnoreCase));if(entry==null){opponentLabel.Text="相手：なし（モデルが見つかりません）";return;}raw=entry.Read();label="同じキャラクター（仮の相手）";}
   else{byte[] file=File.ReadAllBytes(source);if(member!=null){var e=FpkArchive.Parse(file).Entries.FirstOrDefault(x=>x.Name.Equals(member,StringComparison.OrdinalIgnoreCase));if(e==null)throw new FileNotFoundException(member);raw=e.Read();}else raw=file;label=Path.GetFileName(source)+(member==null?"":" / "+member);}
   opponentRoot=FromBytes(raw);opponent=Walk(opponentRoot).OfType<MDL0Node>().FirstOrDefault();if(opponent==null){opponentRoot.Dispose();opponentRoot=null;throw new InvalidDataException("相手のファイルにモデル（MDL0）がありません。");}
   foreach(var c in opponent.Children){var _=c.Children.Count;}
   editor.AppendTarget(opponent);opponent.IsRendering=showOpponent.Checked;victimChr.Clear();if(plan!=null)foreach(var seg in plan.Victim)if(!victimChr.ContainsKey(seg.MotionId)){var chr=Convert(seg.MotionId,opponent);if(chr!=null)victimChr[seg.MotionId]=chr;}
   opponentLabel.Text="相手："+label+(plan!=null&&plan.Victim.Count==0?"（やられモーションなし・待機姿勢）":"");
   if(save&&plan!=null)ModelParts.Settings.Set(Key+"/opponent",source=="self"?"self":source+"\t"+(member??""));
   OffsetChanged(false);editor.ModelPanel.Invalidate();
  }
  void ReleaseOpponent(){if(opponent!=null){try{var field=typeof(Editor).BaseType.GetField("_targetModels",BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic);var list=field==null?null:field.GetValue(editor) as System.Collections.IList;if(list!=null)list.Remove(opponent);editor.ModelPanel.RemoveTarget(opponent,true);}catch(Exception ex){Host.ReportError(ex);}}foreach(var c in victimChr.Values)c.Dispose();victimChr.Clear();if(opponentRoot!=null)opponentRoot.Dispose();opponentRoot=null;opponent=null;}
  void OffsetChanged(){OffsetChanged(true);}
  void OffsetChanged(bool save){if(opponent==null)return;opponent._matrixOffset=Matrix.TransformMatrix(new Vector3(1,1,1),new Vector3(0,(float)ory.Value,0),new Vector3((float)ox.Value,(float)oy.Value,(float)oz.Value));if(save&&plan!=null)ModelParts.Settings.Set(Key+"/offset",string.Join(",",new[]{ox,oy,oz,ory}.Select(n=>n.Value.ToString(CultureInfo.InvariantCulture))));PoseOpponent();editor.ModelPanel.Invalidate();}
  public void SetOpponentOffset(decimal x,decimal y,decimal z,decimal ry){loadingUi=true;ox.Value=x;oy.Value=y;oz.Value=z;ory.Value=ry;loadingUi=false;OffsetChanged();}
  // ---- playback ----
  void TogglePlay(){if(playing)Pause();else Play();}
  public void Play(){if(plan==null||plan.Attacker.Count==0)throw new InvalidOperationException("再生できる超必殺技がありません。");if(frame>=plan.Total-1)SetFrame(0);startFrame=frame;watch.Restart();playing=true;MotionSound.SetExternalPlaying(editor,true);clock.Start();}
  public void Pause(){playing=false;clock.Stop();watch.Stop();if(!editor.IsDisposed)MotionSound.SetExternalPlaying(editor,false);}
  public bool Playing {get{return playing;}}
  void Tick(){if(!playing)return;int next=startFrame+(int)(watch.Elapsed.TotalSeconds*60);if(next>=plan.Total){if(loop.Checked){startFrame=0;watch.Restart();currentSegment=-1;next=0;}else{SetFrame(plan.Total-1);Pause();return;}}if(next!=frame)SetFrame(next);}
  SuperSegment Active(List<SuperSegment> list,int f){SuperSegment best=null;foreach(var s in list)if(s.Start<=f&&(best==null||s.Start>=best.Start))best=s;return best??list.FirstOrDefault();}
  public void SetFrame(int f){
   if(plan==null||plan.Attacker.Count==0)return;frame=Math.Max(0,Math.Min(plan.Total-1,f));var seg=Active(plan.Attacker,frame);int k=plan.Attacker.IndexOf(seg);int local=Math.Max(0,Math.Min(seg.Duration,frame-seg.Start));
   CHR0Node chr;bool changed=k!=currentSegment;
   if(changed&&attackerChr.TryGetValue(seg.MotionId,out chr)){editor.SelectedCHR0=chr;}
   editor.SetFrame(local+1);
   if(changed){currentSegment=k;var cues=new List<SoundCue>();var n=new List<string>();owner.BuildSoundCues(seg.Path,seg.Event,cues,n);MotionSound.SetCues(editor,cues,n);ModelParts.ClearTimeline(editor);}
   PoseOpponent();ApplyCamera();seek.Value=Math.Min(seek.Maximum,frame);frameLabel.Text="フレーム "+(frame+1)+" / "+plan.Total+"　攻撃側 "+seg.MotionId.ToString("X4")+(seg.Camera==null?"":"　カメラ "+seg.Camera);
   if(timeline.Rows.Count>k&&k>=0&&!timeline.Rows[k].Selected){loadingUi=true;timeline.ClearSelection();timeline.Rows[k].Selected=true;loadingUi=false;}
   editor.ModelPanel.Invalidate();
  }
  void PoseOpponent(){if(opponent==null)return;var v=plan==null?null:Active(plan.Victim,frame);CHR0Node chr;if(v!=null&&victimChr.TryGetValue(v.MotionId,out chr))opponent.ApplyCHR(chr,Math.Max(0,Math.Min(v.Duration,frame-v.Start))+1);else opponent.ApplyCHR(null,0);}
  void BeforeRender(ModelPanelViewport viewport){
   try{PoseOpponent();}catch(Exception ex){Host.ReportError(ex);}
  }
  public void ApplyCamera(){
   try{var viewport=editor.ModelPanel.CurrentViewport;if(!follow.Checked||plan==null||viewport==null||plan.Attacker.Count==0)return;var seg=Active(plan.Attacker,frame);SCN0Node scene;if(seg.Camera==null||!scenes.TryGetValue(seg.Camera,out scene))return;var cam=ScnCameraDocument.Cameras(scene).FirstOrDefault();if(cam==null)return;
    var camera=viewport.Camera;var position=camera._defaultTranslate;var rotation=camera._defaultRotate;var scale=camera._defaultScale;
    try{camera._defaultTranslate=new Vector3();camera._defaultRotate=new Vector3();camera._defaultScale=new Vector3(1,1,1);cam.SetCamera(viewport,Math.Max(0,Math.Min(scene.FrameCount-1,frame-seg.Start)),false);if(camera.NearDepth<0.05f)camera.NearDepth=0.05f;}finally{camera._defaultTranslate=position;camera._defaultRotate=rotation;camera._defaultScale=scale;}
   }catch(Exception ex){Host.ReportError(ex);}
  }
  void ReleasePreview(){if(preview!=null){if(editor.SelectedCHR0!=null&&attackerChr.ContainsValue(editor.SelectedCHR0))editor.SelectedCHR0=null;editor._openedFiles.Remove(preview);preview.Dispose();preview=null;}attackerChr.Clear();}
  void Cleanup(){Pause();clock.Dispose();if(!editor.IsDisposed){editor.ModelPanel.PreRender-=preRender;MotionSound.Clear(editor);}ReleaseOpponent();ReleasePreview();if(cameraRoot!=null)cameraRoot.Dispose();if(!editor.IsDisposed)editor.ModelPanel.Invalidate();}
 }
}
