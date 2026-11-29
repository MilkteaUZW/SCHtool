using System;using System.Collections.Generic;using System.Drawing;using System.Linq;using System.Text.RegularExpressions;using System.Windows.Forms;
namespace SCHtool {
 // 2.7 item 6: every motion of the character (and the common motions) in one categorised list.
 // The category is estimated from how the SEQ starts the motion (action numbers whose meaning is known,
 // command table, voice names of the sounds played with it); the user can override it.
 public sealed partial class CommandWorkbench {
  public static readonly string[] MotionCategories={"登場","勝利","敗北・やられ・ダウン","フォームチェンジ","待機・移動・ガード","超必殺技","攻撃","その他"};
  public sealed class MotionUse {public int Action,Table,Depth;public CommandPath Path;public CommandEvent Event;}
  sealed class MotionRow {public MotionItem Item;public string Category,AutoCategory,Reason="";public List<MotionUse> Uses=new List<MotionUse>();}
  readonly ComboBox motionCategory=new ComboBox{Width=190,DropDownStyle=ComboBoxStyle.DropDownList};
  Dictionary<int,List<MotionUse>> motionUses;CommandDocument motionUsesFor;
  static readonly Regex FormVoice=new Regex(@"FORMCHANGE|FOMECHANGE|LINERCHANGE|CHANGEVOICE|PCHANGE|/CHANGE(/|\d|$)",RegexOptions.IgnoreCase),NotForm=new Regex(@"^SID/BAT/",RegexOptions.IgnoreCase);
  static string ActionScene(int action){if(action==0x80||action>=0x87&&action<=0x8f)return "登場";if(action==0x86)return "タッグ登場";if(action==0x81)return "勝利";if(action==0x82)return "ラウンド勝利";if(action>=0x83&&action<=0x85)return "決着（勝利以外）";if(action==0xc1||action==0xc2)return "超必殺技";if(action==0x182||action==0x183||action>=0x190&&action<=0x193)return "フォームチェンジ";if(action<0x30)return "待機・移動・ガード";if(action<0x80)return "やられ・ダウン・受け身";return "";}
  // Every MOT event reachable from each action; Depth = number of motions before it in that path.
  Dictionary<int,List<MotionUse>> MotionUses(){
   if(motionUsesFor==Document&&motionUses!=null)return motionUses;var result=new Dictionary<int,List<MotionUse>>();
   if(Document!=null){var tables=new[]{Document.ActionTable}.Concat(Document.Commands.Select(c=>c.TableOffset)).Where(t=>t>=0).Distinct().ToArray();
    var seen=new HashSet<string>();
    foreach(int table in tables)for(int a=0;a<512;a++)foreach(var p in Document.Trace(a,table)){int depth=0;foreach(var e in p.Events){if(e.Kind!="MOT")continue;if(e.Id>=0&&seen.Add(e.Id+":"+a+":"+depth)){List<MotionUse> list;if(!result.TryGetValue(e.Id,out list))result[e.Id]=list=new List<MotionUse>();list.Add(new MotionUse{Action=a,Table=table,Depth=depth,Path=p,Event=e});}depth++;}}}
   motionUsesFor=Document;motionUses=result;return result;
  }
  // Uses that start the motion directly (first motion of an action), else the shallowest ones.
  static List<MotionUse> MainUses(List<MotionUse> all){if(all==null||all.Count==0)return new List<MotionUse>();int min=all.Min(u=>u.Depth);return all.Where(u=>u.Depth==min).GroupBy(u=>u.Action).Select(g=>g.First()).OrderBy(u=>u.Action).ToList();}
  IEnumerable<string> SoundNames(MotionUse use){var f=SoundWindow(false);var catalog=f==null?null:f.Catalog;if(catalog==null)yield break;int i=use.Path.Events.IndexOf(use.Event);string stage=StageOf(use.Event.Timing);for(int j=i+1;j<use.Path.Events.Count;j++){var e=use.Path.Events[j];if(e.Kind=="MOT"||StageOf(e.Timing)!=stage)break;if(e.Kind!="SE")continue;int id=SoundId(e);var entry=id<0?null:catalog.Find(id);if(entry!=null&&entry.Name!=null)yield return entry.Name;}}
  string AutoCategory(MotionItem item,List<MotionUse> uses,out string reason){
   var names=uses.SelectMany(SoundNames).ToList();var actions=uses.Select(u=>u.Action).ToList();var commands=new HashSet<int>(Document==null?new int[0]:Document.Commands.SelectMany(c=>c.Actions??new[]{c.ActionId}));
   string form=names.FirstOrDefault(n=>FormVoice.IsMatch(n)&&!NotForm.IsMatch(n));if(form!=null){reason="音「"+form+"」";return "フォームチェンジ";}
   // 021A-021C exist only for characters with form changes; the form-change action (0x182/0x183) selects them at run time.
   if(item.Clip.Id>=0x21a&&item.Clip.Id<=0x21c){reason="フォームチェンジのあるキャラクターだけが持つモーション（021A〜021C）";return "フォームチェンジ";}
   if(actions.Any(a=>a==0x182||a==0x183||a>=0x190&&a<=0x193)){reason="フォームチェンジの動作で使用";return "フォームチェンジ";}
   if(actions.Any(a=>a==0x80||a>=0x86&&a<=0x8f)||item.Clip.Id==0xf0){reason="登場の動作で使用";return "登場";}
   if(names.Any(n=>Regex.IsMatch(n,"/VO/(START|TAGENTRY)")))
    {reason="登場ボイス";return "登場";}
   if(actions.Any(a=>a==0x81||a==0x82)||item.Clip.Id==0xf3||item.Clip.Id==0xfc||names.Any(n=>Regex.IsMatch(n,"/VO/(TAG)?WIN"))){reason="勝利の動作で使用";return "勝利";}
   if(actions.Any(a=>a>=0x83&&a<=0x85)||names.Any(n=>Regex.IsMatch(n,"/VO/(KO|GAMEOVER)"))){reason="決着（勝利以外）の動作で使用";return "敗北・やられ・ダウン";}
   if(actions.Any(a=>a<0x30)){reason="基本動作で使用";return "待機・移動・ガード";}
   if(actions.Count>0&&actions.All(a=>a==0xc1||a==0xc2)||item.Source.EndsWith("/0030.mot",StringComparison.OrdinalIgnoreCase)||names.Any(n=>n.Contains("/VO/CUTIN"))){reason=item.Source.EndsWith("/0030.mot",StringComparison.OrdinalIgnoreCase)?"超必殺技用のMOT（0030.mot）":"超必殺技の動作で使用";return "超必殺技";}
   if(actions.Any(a=>commands.Contains(a))){reason="操作コマンドの技";return "攻撃";}
   if(actions.Count>0&&actions.All(a=>a>=0x30&&a<0x80)||names.Any(n=>n.Contains("/VO/DMG"))){reason="被ダメージ・ダウン系の動作で使用";return "敗北・やられ・ダウン";}
   reason=uses.Count==0?"SEQから呼ばれていません":"分類できる手がかりがありません";return "その他";
  }
  string CategoryKey(MotionItem item){return "motion-category/"+CombatLabels.Character(Document.Sounds.Name)+"/"+item.Source.ToLowerInvariant()+"/"+item.Clip.Id.ToString("X4");}
  IEnumerable<MotionItem> CharacterMotions(){
   string name=Document==null?"":Document.Sounds.Name.Replace('\\','/');string prefix=name.Substring(0,Math.Max(0,name.LastIndexOf('/')+1));
   foreach(var pair in motionIndex.OrderBy(p=>p.Key.StartsWith("external:")?2:p.Key.Replace('\\','/').StartsWith("chr/cmn/",StringComparison.OrdinalIgnoreCase)?1:0).ThenBy(p=>p.Key)){
    string key=pair.Key.Replace('\\','/');if(!(prefix.Length>0&&key.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)||key.StartsWith("chr/cmn/",StringComparison.OrdinalIgnoreCase)||key.StartsWith("external:")))continue;
    foreach(var clip in pair.Value.Entries)yield return new MotionItem{Source=pair.Key,Clip=clip};}
  }
  readonly List<MotionRow> motionRows=new List<MotionRow>();
  void InstallMotionCatalog(TabPage page){
   motionCategory.Items.Add("分類：すべて");motionCategory.Items.AddRange(MotionCategories);motionCategory.SelectedIndex=0;motionCategory.SelectedIndexChanged+=(s,e)=>{if(!motionLoading)Safe(()=>{motionStale=true;EnsureMotionLibrary();});};
   var bar=Bar();bar.Controls.Add(motionCategory);Add(bar,"▶ 再生（SE・ボイスも同期）",PlaySelectedLibraryMotion);Add(bar,"分類を変更…",ChangeMotionCategory);Add(bar,"表示名の編集を保存",()=>commonMotions.EndEdit());Add(bar,"汎用FPK / MOTを追加…",AddCommonFile);
   foreach(string title in new[]{"分類","モーション","表示名（ツール保存）","使われる場面","SE・ボイス","収録MOT","判定の理由"})commonMotions.Columns.Add("M"+commonMotions.Columns.Count,title);
   commonMotions.EditMode=DataGridViewEditMode.EditOnEnter;commonMotions.ReadOnly=false;foreach(DataGridViewColumn c in commonMotions.Columns){c.ReadOnly=c.Index!=2;c.SortMode=DataGridViewColumnSortMode.NotSortable;}commonMotions.DefaultCellStyle.WrapMode=DataGridViewTriState.True;commonMotions.AutoSizeRowsMode=DataGridViewAutoSizeRowsMode.AllCells;
   var weights=new float[]{70,80,90,110,220,90,110};for(int i=0;i<weights.Length;i++)commonMotions.Columns[i].FillWeight=weights[i];
   FormClosing+=(s,e)=>commonMotions.EndEdit();
   commonMotions.CellValueChanged+=(s,e)=>{if(motionLoading||e.RowIndex<0||e.ColumnIndex!=2)return;var row=commonMotions.Rows[e.RowIndex];var m=row.Tag as MotionRow;if(m!=null)Safe(()=>labels.Set(MotionNameKey(m.Item),Convert.ToString(row.Cells[2].Value)));};
   commonMotions.CellDoubleClick+=(s,e)=>{if(e.RowIndex>=0&&e.ColumnIndex!=2)Safe(PlaySelectedLibraryMotion);};
   page.Controls.Add(commonMotions);page.Controls.Add(bar);page.Controls.Add(new Label{Dock=DockStyle.Bottom,Height=36,Text="このキャラクターのモーションと共通モーションをすべて表示します。分類はSEQでの使われ方とボイス名から自動で判定した推定です。違う場合は［分類を変更…］で直せます（ツールに保存）。"});
  }
  static string MotionNameKey(MotionItem item){return "common-motion/"+item.Source.ToLowerInvariant()+"/"+item.Clip.Id.ToString("X4");}
  void FillMotionLibrary(){
   motionRows.Clear();commonMotions.Rows.Clear();if(Document==null&&motionIndex.Count==0)return;
   var uses=MotionUses();bool detail=DetailMode;string filter=motionCategory.SelectedIndex<=0?null:(string)motionCategory.SelectedItem;
   foreach(var item in CharacterMotions()){
    List<MotionUse> all;uses.TryGetValue(item.Clip.Id,out all);var main=MainUses(all);string reason="";string auto=Document==null?"その他":AutoCategory(item,main,out reason);if(Document==null)reason="";
    string manual=Document==null?"":labels.Get(CategoryKey(item));var row=new MotionRow{Item=item,AutoCategory=auto,Category=MotionCategories.Contains(manual)?manual:auto,Reason=MotionCategories.Contains(manual)?"手動で設定":reason};row.Uses.AddRange(main);motionRows.Add(row);
    if(filter!=null&&row.Category!=filter)continue;
    var scenes=main.Select(u=>{string s=ActionScene(u.Action);var cmd=Document.Commands.FirstOrDefault(c=>!c.Combo&&c.ActionId==u.Action);if(cmd!=null)s=detail?ActionName(cmd):Regex.Replace(ActionName(cmd)," / Action [0-9A-F]+$","");return detail?(s.Length>0?s+" ":"")+"Action "+u.Action.ToString("X3"):s.Length>0?s:"その他の動作";}).Distinct().ToList();
    var first=main.FirstOrDefault();string sounds=first==null?"":string.Join("、",first.Path.Events.Where(e=>e.Kind=="SE"&&ResolveTiming(first.Path,e).Motion==first.Event).Select(e=>SoundItem(first.Path,e)).Distinct().Take(4));
    int frames=Math.Max(1,(int)Math.Round(item.Clip.Read().Duration*60)+1);
    int n=commonMotions.Rows.Add(row.Category,item.Clip.Id.ToString("X4")+"（"+frames+"フレーム）",labels.Get(MotionNameKey(item)),scenes.Count==0?(row.Category=="フォームチェンジ"?"フォームチェンジ（実行時に選択）":"SEQから呼ばれていません"):string.Join("、",scenes.Take(4))+(scenes.Count>4?" ほか"+(scenes.Count-4)+"件":""),sounds.Length==0?"なし":sounds,item.Source,row.Reason);
    commonMotions.Rows[n].Tag=row;if(row.Category=="その他")commonMotions.Rows[n].DefaultCellStyle.ForeColor=Color.DimGray;
   }
   commonMotions.Columns[5].Visible=detail;commonMotions.Columns[6].Visible=true;
  }
  MotionRow SelectedMotionRow(){var row=commonMotions.CurrentRow==null?null:commonMotions.CurrentRow.Tag as MotionRow;if(row==null)throw new InvalidOperationException("モーションを選択してください。");return row;}
  public void PlaySelectedLibraryMotion(){var row=SelectedMotionRow();PlayClip(row.Item.Clip);status.Text="再生: "+row.Item;var use=row.Uses.FirstOrDefault();if(use!=null){ApplyHands(use.Path,use.Event);ApplySounds(use.Path,use.Event);}else{var editor=MotEditorIntegration.LastEditor;if(editor!=null){MotionSound.SetCues(editor,new SoundCue[0],new[]{row.Category=="フォームチェンジ"?"フォームチェンジのモーションはゲームが実行時に選ぶため、どの音がどのフレームで鳴るか特定できません（タイミング未確定・鳴らしません）":"SEQから呼ばれていないモーションのため、鳴らす音はありません"});ModelParts.ClearTimeline(editor);}status.Text+=row.Category=="フォームチェンジ"?"　SE・ボイス：タイミング未確定のため鳴らしません":"";}}
  void ChangeMotionCategory(){var row=SelectedMotionRow();if(Document==null)return;using(var f=new Form{Text="モーションの分類",Width=380,Height=330,StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MinimizeBox=false,MaximizeBox=false}){var list=new ListBox{Dock=DockStyle.Fill};list.Items.Add("自動判定（"+row.AutoCategory+"）に戻す");list.Items.AddRange(MotionCategories);list.SelectedIndex=Math.Max(0,Array.IndexOf(MotionCategories,row.Category)+1);var ok=new Button{Text="ツールに保存",Dock=DockStyle.Bottom,DialogResult=DialogResult.OK,Height=30};f.Controls.Add(list);f.Controls.Add(ok);f.AcceptButton=ok;if(f.ShowDialog(this)!=DialogResult.OK)return;SetMotionCategory(row.Item.Source,row.Item.Clip.Id,list.SelectedIndex<=0?"":(string)list.SelectedItem);}}
  public void SetMotionCategory(string source,int id,string category){var item=motionRows.Select(r=>r.Item).FirstOrDefault(i=>i.Source==source&&i.Clip.Id==id);if(item==null)throw new InvalidOperationException("モーションがありません。");labels.Set(CategoryKey(item),category??"");motionStale=true;EnsureMotionLibrary();}
  public string[] MotionCategoryOf(int id){return motionRows.Where(r=>r.Item.Clip.Id==id).Select(r=>r.Category).ToArray();}
  public int MotionRowCount {get{return motionRows.Count;}}
 }
}
