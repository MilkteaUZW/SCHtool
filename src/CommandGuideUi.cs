using System;using System.Collections.Generic;using System.Linq;using System.Windows.Forms;
namespace SCHtool {
 public sealed partial class CommandWorkbench {
  readonly ComboBox commandKind=new ComboBox{Width=150,DropDownStyle=ComboBoxStyle.DropDownList};
  readonly TextBox commandSearch=new TextBox{Width=210};
  void InstallGuide(SplitContainer split,FlowLayoutPanel top){
   commandKind.Items.AddRange(new object[]{"攻撃＋コンボ","攻撃（単発）のみ","コンボのみ"});commandKind.SelectedIndex=0;
   top.Controls.Add(commandKind);top.Controls.Add(new Label{Text="検索（入力・技名）",AutoSize=true,Padding=new Padding(0,6,0,0)});top.Controls.Add(commandSearch);
   commandKind.SelectedIndexChanged+=(s,e)=>{if(!loading)Safe(RefreshCommands);};commandSearch.TextChanged+=(s,e)=>{if(!loading)Safe(RefreshCommands);};
   var tabs=new TabControl{Dock=DockStyle.Fill};var actual=new TabPage("キャラクターの操作・連打コンボ");var guide=new TabPage("共通操作（Wiki・タイプA）");
   Controls.Remove(split);actual.Controls.Add(split);tabs.TabPages.Add(actual);tabs.TabPages.Add(guide);InstallMotionTabs(tabs);Controls.Add(tabs);Controls.SetChildIndex(tabs,0);
   var grid=Grid();grid.ReadOnly=false;grid.EditMode=DataGridViewEditMode.EditOnEnter;grid.DefaultCellStyle.WrapMode=DataGridViewTriState.True;grid.AutoSizeRowsMode=DataGridViewAutoSizeRowsMode.AllCells;
   foreach(string h in new[]{"操作アクション名称（ツール保存）","クラシックコントローラー","ヌンチャク","使用条件"})grid.Columns.Add("G"+grid.Columns.Count,h);
   foreach(DataGridViewColumn c in grid.Columns){c.ReadOnly=c.Index!=0;c.SortMode=DataGridViewColumnSortMode.NotSortable;}
   foreach(var row in ControllerGuide.Rows){int n=grid.Rows.Add(labels.Get("controller-guide/"+row[0],row[1]),row[2],row[3],row[4]);grid.Rows[n].Tag=row;}
   bool updating=false;grid.CellValueChanged+=(s,e)=>{if(updating||e.RowIndex<0||e.ColumnIndex!=0)return;var row=grid.Rows[e.RowIndex];var data=row.Tag as string[];if(data==null)return;Safe(()=>{labels.Set("controller-guide/"+data[0],Convert.ToString(row.Cells[0].Value));updating=true;try{row.Cells[0].Value=labels.Get("controller-guide/"+data[0],data[1]);}finally{updating=false;}});};
   var info=new Label{Dock=DockStyle.Top,Height=45,Text="1P・操作タイプA基準。ヌンチャクA（弱）はクラコンY。クラコンAは必殺技です。\n共通操作は説明用の一覧です。対応モーション・SEの確認はキャラクターの実データ一覧を使用してください。"};
   var source=new LinkLabel{Dock=DockStyle.Bottom,Height=27,Text="出典：超クライマックスヒーローズ攻略 Wiki『ゲームシステム』（2026-11-10確認）"};source.LinkClicked+=(s,e)=>System.Diagnostics.Process.Start(ControllerGuide.Source);
   var save=new Button{Text="操作名称をツールへ保存",Dock=DockStyle.Bottom,Height=30};save.Click+=(s,e)=>grid.EndEdit();FormClosing+=(s,e)=>grid.EndEdit();guide.Controls.Add(grid);guide.Controls.Add(info);guide.Controls.Add(save);guide.Controls.Add(source);
  }
  IEnumerable<ActionCommand> VisibleCommands(){
   if(Document==null)return new ActionCommand[0];string text=commandSearch.Text;
   return Document.Commands.Where(row=>(commandKind.SelectedIndex!=1||!row.Combo)&&(commandKind.SelectedIndex!=2||row.Combo)&&(text.Length==0||(Input(row)+" "+ActionName(row)+" "+string.Join(" ",(row.Actions??new[]{row.ActionId}).Select(id=>id.ToString("X3")))+" "+row.Conditions).IndexOf(text,StringComparison.OrdinalIgnoreCase)>=0)&&PassesContentFilter(row));
  }
  void SaveCommandName(CommandDocument doc,ActionCommand action,string name){
   if(doc==null)return;string key=CommandDocument.NameKey(doc.Sounds.Name,action);savingName=true;try{
    labels.Set(key,name);foreach(DataGridViewRow row in commands.Rows){var item=row.Tag as ActionCommand;if(item!=null&&CommandDocument.NameKey(doc.Sounds.Name,item)==key)row.Cells[1].Value=labels.Get(key,item.DefaultName);}
   }finally{savingName=false;}status.Text="操作・コンボ名称をツール側へ保存しました。";
  }
  string CommandSummary(ActionCommand row,string kind){
   if(!row.Combo)return Summary(Document.Trace(row),kind);
   return string.Join(" → ",row.Actions.Select((id,stage)=>{
    var alternatives=Document.Trace(id,row.TableOffset).Select(path=>string.Join(" → ",path.Events.Where(e=>e.Kind==kind).Select(e=>kind=="MOT"?(e.Id<0?"未確定":e.Id.ToString("X4")+".schm"):(SoundId(e)<0?EventName(e):SoundId(e).ToString())))).Where(s=>s.Length>0).Distinct().ToArray();
    return "第"+(stage+1)+"段: "+(alternatives.Length==0?"未解析 / 指定なし":alternatives.Length==1?alternatives[0]:"候補 ["+string.Join(" | ",alternatives.Take(3))+(alternatives.Length>3?" | 他"+(alternatives.Length-3)+"候補（下段）":"")+"]");
   }));
  }
 }
}


