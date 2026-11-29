using System;using System.Collections.Generic;using System.Linq;using System.Windows.Forms;
namespace SCHtool {
 // 2.7 simplified command list: the default view shows only input, technique name,
 // motion and SE/voice. Paths, action IDs, relative SE operands and SEQ offsets are
 // shown only while "詳細表示" is on.
 public sealed partial class CommandWorkbench {
  const string DetailKey="command-list/detail";
  readonly CheckBox detailMode=new CheckBox{Text="詳細表示（経路・内部ID・SEQ位置）",AutoSize=true,Padding=new Padding(8,4,0,0)};
  readonly ComboBox motionFilter=new ComboBox{Width=150,DropDownStyle=ComboBoxStyle.DropDownList},soundFilter=new ComboBox{Width=170,DropDownStyle=ComboBoxStyle.DropDownList};
  readonly List<Control> detailOnly=new List<Control>();readonly Dictionary<string,int> motionFrames=new Dictionary<string,int>();bool soundNamesRequested;
  Label pathLabel;FlowLayoutPanel pathBar;
  public bool DetailMode {get{return detailMode.Checked;}set{detailMode.Checked=value;}}
  static readonly string[] SimpleHeads={"入力操作","技名（クリックで名前を変更）","","モーション","SE・ボイス（鳴るタイミング）",""},DetailHeads={"クラシック操作 / 入力条件","操作アクション名称（ツール保存）","Action ID","モーション（経路内の順番）","SE（経路内の順番）","条件 / SEQ位置"};
  void InstallSimpleView(FlowLayoutPanel top,FlowLayoutPanel tools){
   motionFilter.Items.AddRange(new object[]{"モーション：すべて","モーションあり","モーションなし"});motionFilter.SelectedIndex=0;
   soundFilter.Items.AddRange(new object[]{"SE・ボイス：すべて","SE・ボイスあり","SE・ボイスなし"});soundFilter.SelectedIndex=0;
   top.Controls.Add(motionFilter);top.Controls.Add(soundFilter);top.Controls.Add(detailMode);
   motionFilter.SelectedIndexChanged+=(s,e)=>{if(!loading)Safe(RefreshCommands);};soundFilter.SelectedIndexChanged+=(s,e)=>{if(!loading)Safe(RefreshCommands);};
   foreach(Button b in tools.Controls.OfType<Button>())if(b.Text=="別のMOTを指定…"||b.Text=="FPK内MOTを自動検索")detailOnly.Add(b);
   foreach(var b in AllControls(this).OfType<Button>())if(b.Text=="対応Action候補を設定…")detailOnly.Add(b);
   detailMode.Checked=labels.Get(DetailKey)=="1";
   detailMode.CheckedChanged+=(s,e)=>Safe(()=>{labels.Set(DetailKey,detailMode.Checked?"1":"");ApplyDetailMode();RefreshCommands();});
   commands.CellDoubleClick+=(s,e)=>{if(e.RowIndex<0||e.ColumnIndex==1)return;Safe(()=>{if(e.ColumnIndex==4)PlaySelectedSound();else PreviewSelected();});};
   foreach(var box in new[]{paths,otherPaths}){var list=box;list.FormattingEnabled=true;list.Format+=(s,e)=>{if(DetailMode)return;int i=list.Items.IndexOf(e.ListItem);var p=e.ListItem as CommandPath;if(p==null)return;e.Value="パターン"+(i+1)+"（モーション"+p.Events.Count(x=>x.Kind=="MOT")+"・SE／ボイス"+p.Events.Count(x=>x.Kind=="SE")+"）";};}
   ApplyDetailMode();
  }
  static IEnumerable<Control> AllControls(Control c){yield return c;foreach(Control child in c.Controls)foreach(var x in AllControls(child))yield return x;}
  void ApplyDetailMode(){
   bool detail=DetailMode;var heads=detail?DetailHeads:SimpleHeads;for(int i=0;i<commands.Columns.Count;i++)commands.Columns[i].HeaderText=heads[i];
   commands.Columns[2].Visible=detail;var weights=detail?new float[]{160,100,100,170,170,100}:new float[]{140,100,120,100,280,100};for(int i=0;i<commands.Columns.Count;i++)commands.Columns[i].FillWeight=weights[i];commands.Columns[5].Visible=detail;
   events.Columns[4].Visible=detail;events.Columns[2].HeaderText=detail?"ID / 表示名":"内容";events.Columns[3].HeaderText=detail?"タイミング（静的候補）":"鳴る・始まるタイミング";
   if(otherEvents.Columns.Count>4){otherEvents.Columns[4].Visible=detail;otherEvents.Columns[2].HeaderText=events.Columns[2].HeaderText;otherEvents.Columns[3].HeaderText=events.Columns[3].HeaderText;}otherPaths.Invalidate();paths.Invalidate();if(otherCommands.Columns.Count>3)otherCommands.Columns[3].Visible=detail;
   foreach(var c in detailOnly)c.Visible=detail;
   if(pathLabel!=null)pathLabel.Text=detail?"実行経路（分岐は別候補）":"条件で内容が変わる技は、パターンを切り替えて確認できます";
  }
  // ---- simple texts ----
  static bool IsVoice(CommandEvent ev){if(ev.Sound==null)return false;int sub=ev.Sound.Opcode>>16&255;return sub==0x1f||sub==0x22;}
  string KindText(CommandEvent ev){if(DetailMode)return ev.Kind;return ev.Kind=="MOT"?"モーション":ev.Kind=="SE"?(IsVoice(ev)?"ボイス":"SE"):ev.Kind=="HAND"?"手の形":ev.Kind;}
  public static string SimpleTiming(string timing){
   if(string.IsNullOrEmpty(timing))return "タイミング未確定";string stage="";var m=System.Text.RegularExpressions.Regex.Match(timing,"^(第\\d+段) / ");if(m.Success){stage=m.Groups[1].Value+"・";timing=timing.Substring(m.Length);}
   if(timing.StartsWith("SEQフレーム "))return stage+timing.Substring("SEQフレーム ".Length)+"フレーム目";if(timing=="モーション終了待ち後")return stage+"モーション終了後";if(timing=="フレーム未確定")return stage+"タイミング未確定";return stage+timing;
  }
  // A motion with no wait command before it starts together with the technique.
  string EventTiming(CommandEvent ev){string t=SimpleTiming(ev.Timing);return ev.Kind=="MOT"&&t.EndsWith("タイミング未確定")?t.Substring(0,t.Length-"タイミング未確定".Length)+"技の開始時":t;}
  string MotionLabel(int id){if(id<0)return "実行時に決まるモーション";int frames=MotionFrameCount(id);return id.ToString("X4")+(frames>0?"（"+frames+"フレーム）":frames==0?"（MOT未読込）":"");}
  int MotionFrameCount(int id){if(Document==null)return -1;string key=Document.Sounds.Name+"/"+id;int value;if(motionFrames.TryGetValue(key,out value))return value;var item=MotionCandidates(id).FirstOrDefault();value=item==null?0:Math.Max(1,(int)Math.Round(item.Clip.Read().Duration*60)+1);motionFrames[key]=value;return value;}
  static string ShortName(string name){return System.Text.RegularExpressions.Regex.Replace(name??"","^SID/[^/]+/","");}
  string SimpleInput(ActionCommand row){var lines=Input(row).Split('\n');return "クラコン: "+lines[0]+(lines.Length>1?"\n"+lines[1]:"")+(row.Required!=0?"\n（特定の状態のときだけ）":"");}
  string SoundLabel(CommandEvent ev){return SoundLabel(ev,false);}
  string SoundLabel(CommandEvent ev,bool compact){
   if(ev.Sound!=null&&Document.Sounds.IsMuted(ev.Sound))return "無音（鳴らない設定）";int id=SoundId(ev);var f=SoundWindow(false);var catalog=f==null?null:f.Catalog;
   if(id<0)return ev.Sound!=null&&ev.Sound.Relative&&ev.Sound.Editable?(catalog==null?"キャラクター音声（BRSAR読込待ち）":"キャラクター音声（番号未確定）"):"実行時に決まる音";
   var entry=catalog==null?null:catalog.Find(id);if(entry==null)return "No."+id;string alias=catalog.Alias(entry);return "「"+(alias.Length>0?alias:compact?ShortName(entry.Name):entry.Name)+"」"+(compact?"":"No."+id);
  }
  string SoundItem(CommandPath p,CommandEvent e){string label=SoundLabel(e,true);return (IsVoice(e)?"ボイス":"SE")+(label.StartsWith("「")?label:"（"+label+"）")+" "+SoundTimingText(p,e);}
  string SimpleEventName(CommandEvent ev){return ev.Kind=="MOT"?MotionLabel(ev.Id):ev.Kind=="SE"?SoundLabel(ev):ev.Kind=="HAND"?ModelParts.HandText(ev):EventName(ev);}
  string SimpleColumn(ActionCommand row,string kind){
   var stages=Stages(row);var parts=new List<string>();
   for(int s=0;s<stages.Length;s++){
    var lines=stages[s].Select(p=>p.Events.Where(e=>e.Kind==kind).Select(e=>kind=="MOT"?MotionLabel(e.Id):SoundItem(p,e)).ToList()).ToList();
    var items=lines.SelectMany(l=>l).Distinct().ToList();bool varies=lines.Select(l=>string.Join("|",l)).Distinct().Count()>1;
    string text=items.Count==0?"なし":string.Join(kind=="MOT"?" → ":"、",items.Take(5))+(items.Count>5?" ほか"+(items.Count-5)+"件":"")+(varies?"（場合により変わる）":"");
    parts.Add(stages.Length>1?(s+1)+"段目: "+text:text);
   }
   return stages.Length==0?"なし":string.Join("\n",parts);
  }
  CommandPath[][] Stages(ActionCommand row){if(Document==null)return new CommandPath[0][];if(!row.Combo)return new[]{Document.Trace(row)};int table=row.TableOffset==0?Document.ActionTable:row.TableOffset;return row.Actions.Select(id=>Document.Trace(id,table)).ToArray();}
  bool Has(ActionCommand row,string kind){return Stages(row).Any(stage=>stage.Any(p=>p.Events.Any(e=>e.Kind==kind&&(kind!="SE"||e.Sound==null||!Document.Sounds.IsMuted(e.Sound)))));}
  bool PassesContentFilter(ActionCommand row){
   if(motionFilter.SelectedIndex>0&&Has(row,"MOT")!=(motionFilter.SelectedIndex==1))return false;
   if(soundFilter.SelectedIndex>0&&Has(row,"SE")!=(soundFilter.SelectedIndex==1))return false;return true;
  }
  // In the simple view, paths that differ only in hidden details (hand parts, offsets) are merged.
  IEnumerable<CommandPath> SimplePaths(IEnumerable<CommandPath> all){if(DetailMode)return all;return all.GroupBy(p=>string.Join(";",p.Events.Where(e=>e.Kind!="HAND").Select(e=>e.Kind+":"+(e.Kind=="SE"?SoundId(e):e.Id)+":"+SimpleTiming(e.Timing)))).Select(g=>g.First());}
  bool ShowEvent(CommandEvent ev){return DetailMode||ev.Kind!="HAND";}
  string SimpleStatus(int patterns){return "行を選ぶと、モーションとSE・ボイスを出る順番で下に表示します。行または下の一覧をダブルクリックすると、モーションはモデルビュアーで再生、SE・ボイスは試聴します。"+(patterns>1?"　この技は条件で内容が変わります（パターン"+patterns+"種類）。":"");}
  // Pick the selected event, or the first playable one of the kind in the current pattern.
  CommandEvent PickEvent(DataGridView grid,string kind){
   var ev=grid.CurrentRow==null?null:grid.CurrentRow.Tag as CommandEvent;if(ev!=null&&ev.Kind==kind)return ev;
   var first=grid.Rows.Cast<DataGridViewRow>().Select(r=>r.Tag as CommandEvent).FirstOrDefault(e=>e!=null&&e.Kind==kind&&(kind=="MOT"?e.Id>=0:SoundId(e)>=0));
   if(first==null)throw new InvalidOperationException(kind=="MOT"?"この技には再生できるモーションがありません。":"この技には試聴できるSE・ボイスがありません（実行時に決まる音・無音を除く）。");
   foreach(DataGridViewRow r in grid.Rows)if(ReferenceEquals(r.Tag,first)){grid.CurrentCell=r.Cells[0];break;}return first;
  }
  // Load sound names in the background when BRSAR can be found without asking.
  void RequestSoundNames(){if(soundNamesRequested)return;soundNamesRequested=true;Action run=()=>Safe(()=>{soundNamesRequested=false;if(IsDisposed)return;if(soundWindow!=null&&!soundWindow.IsDisposed&&soundWindow.Catalog!=null)return;var r=rootGetter();string hint=modelPath??(r==null?null:r._origPath);var f=soundWindow!=null&&!soundWindow.IsDisposed?soundWindow:SoundIntegration.Prepare(rootGetter);Cursor.Current=Cursors.WaitCursor;try{if(f.Catalog==null)f.AutoCatalog(hint,false);}finally{Cursor.Current=Cursors.Default;}soundWindow=f;basisCatalog=null;if(f.Catalog!=null){motionStale=true;RefreshCommands();}});if(IsHandleCreated)BeginInvoke(run);else HandleCreated+=(s,e)=>BeginInvoke(run);}
 }
}
