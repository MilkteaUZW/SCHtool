using System;using System.Collections.Generic;using System.Linq;
namespace SCHtool {
 public sealed class ComboTransition {
  public int Offset,Table,From,To,Buttons,Window,Mode=-1,Assault=-1,Flags;
  public string Conditions="";
 }
 public sealed partial class CommandDocument {
  public readonly List<ComboTransition> Transitions=new List<ComboTransition>();
  public bool ComboLimitReached;
  readonly Dictionary<string,CommandPath[]> comboCache=new Dictionary<string,CommandPath[]>();
  void BuildCombos(){
   var tables=new List<int>();var definitions=new List<int>();
   for(int p=32;p+20<=Bytes.Length;p+=4){
    if(W(Bytes,p)==0x0803023f&&W(Bytes,p+8)==0x08016100&&W(Bytes,p+12)==0x5a8&&W(Bytes,p+16)==0x02000000&&At(W(Bytes,p+4),2048))tables.Add(W(Bytes,p+4));
    if(W(Bytes,p)==0x08037000&&W(Bytes,p+4)==0x3b0&&W(Bytes,p+8)==0x3f000000&&At(W(Bytes,p+12),4))definitions.Add(W(Bytes,p+12));
   }
   tables=tables.Distinct().OrderBy(p=>p).ToList();if(tables.Count==0)return;ActionTable=tables[0];
   foreach(int definition in definitions.Distinct()){
    // Per-form action tables normally precede their transition table. Keep every
    // form separate; never resolve one form's IDs using another form's pointers.
    int table=tables.Where(t=>t<definition).DefaultIfEmpty(tables[0]).Max();
    var records=new List<int>();for(int p=definition,n=0;At(p,4)&&n<512;p+=4,n++){int at=W(Bytes,p);if(at==-1)break;if(!At(at,12))break;records.Add(at);}
    var ends=records.Distinct().OrderBy(p=>p).ToArray();
    foreach(int record in records.Distinct()){
     int next=ends.FirstOrDefault(p=>p>record);int end=Math.Min(Bytes.Length,next==0?record+2048:next);
     // Recognise a complete action/input/transition clause, not a numeric ID
     // range. Unrecognised predicates remain visible in the condition label.
     for(int p=record;p+40<=end;p+=4){
      if(W(Bytes,p)!=6||W(Bytes,p+4)!=1)continue;int from=W(Bytes,p+8);if(from<0||from>=512)continue;
      int mode=-1,assault=-1;for(int q=record;q+8<=p;q+=4){if(W(Bytes,q)==0x23&&W(Bytes,q+4)>=0&&W(Bytes,q+4)<=1)mode=W(Bytes,q+4);if(W(Bytes,q)==0x21&&W(Bytes,q+4)>=0&&W(Bytes,q+4)<=1)assault=W(Bytes,q+4);}
      int input=-1,finish=-1;for(int q=p+12;q+16<=Math.Min(end,p+160);q+=4){
       if(W(Bytes,q)==0x21&&W(Bytes,q+4)>=0&&W(Bytes,q+4)<=1)assault=W(Bytes,q+4);
       if(W(Bytes,q)==3&&W(Bytes,q+4)==2&&W(Bytes,q+8)==W(Bytes,q+12)&&(W(Bytes,q+8)==0x10||W(Bytes,q+8)==0x20||W(Bytes,q+8)==0x40)){input=q;break;}
      }
      if(input<0)continue;
      for(int q=input+16;q+16<=Math.Min(end,p+192);q+=4){if(W(Bytes,q)==0x0e&&W(Bytes,q+12)==0x22){finish=q;break;}if(W(Bytes,q)==6&&W(Bytes,q+4)==1)break;}
      if(finish<0)continue;int to=W(Bytes,finish+8);if(to<0||to>=512)continue;
      int window=W(Bytes,input-4);var edge=new ComboTransition{Offset=p,Table=table,From=from,To=to,Buttons=W(Bytes,input+8),Window=window,Mode=mode,Assault=assault,Flags=W(Bytes,finish+4)};
      edge.Conditions=(mode<0?"操作条件共通":"操作条件23="+mode)+(assault<0?"":" / 強化条件21="+assault)+" / 受付値 "+window+" / 派生フラグ0x"+edge.Flags.ToString("X");
      if(!Transitions.Any(e=>e.Table==table&&e.From==from&&e.To==to&&e.Buttons==edge.Buttons&&e.Window==window&&e.Mode==mode&&e.Assault==assault&&e.Flags==edge.Flags))Transitions.Add(edge);p=finish+12;
     }
    }
   }
   var roots=Commands.ToArray();Commands.Clear();
   foreach(int table in tables){int profile=tables.IndexOf(table)+1;foreach(var source in roots){
    var root=CopyCommand(source);root.TableOffset=table;root.Profile=profile;root.Actions=new[]{root.ActionId};root.Inputs=new[]{root.Buttons};if(profile>1)root.LabelSuffix="/profile/"+table.ToString("X");Commands.Add(root);
    Expand(root,root.Actions,root.Inputs,new List<ComboTransition>(),-1,-1,0);
   }}
  }
  static ActionCommand CopyCommand(ActionCommand r){return new ActionCommand{Offset=r.Offset,ActionId=r.ActionId,Direction=r.Direction,Buttons=r.Buttons,Required=r.Required,Forbidden=r.Forbidden,Flags=r.Flags,Input=r.Input,DefaultName=r.DefaultName,Conditions=r.Conditions};}
  void Expand(ActionCommand root,int[] actions,int[] inputs,List<ComboTransition> edges,int mode,int assault,int depth){
   if(depth>=11){ComboLimitReached=true;return;}
   if(Commands.Count>=3000){ComboLimitReached=true;return;}
   foreach(var edge in Transitions.Where(e=>e.Table==root.TableOffset&&e.From==actions.Last())){if(Commands.Count>=3000){ComboLimitReached=true;break;}
    if(actions.Contains(edge.To)||mode>=0&&edge.Mode>=0&&mode!=edge.Mode||assault>=0&&edge.Assault>=0&&assault!=edge.Assault)continue;
    int m=edge.Mode<0?mode:edge.Mode,a=edge.Assault<0?assault:edge.Assault;var chain=actions.Concat(new[]{edge.To}).ToArray();var buttons=inputs.Concat(new[]{edge.Buttons}).ToArray();var path=edges.Concat(new[]{edge}).ToList();
    var row=CopyCommand(root);row.ActionId=edge.To;row.Actions=chain;row.Inputs=buttons;row.TableOffset=root.TableOffset;row.Profile=root.Profile;
    row.DefaultName=(buttons.All(b=>b==0x10)?"弱連打コンボ":buttons.All(b=>b==0x20)?"強連打コンボ":buttons.All(b=>b==0x40)?"必殺技連打コンボ":"派生コンボ")+"（"+buttons.Length+"入力）";
    row.Conditions=string.Join(" → ",path.Select((e,i)=>"第"+(i+2)+"段: "+e.Conditions));
    row.LabelSuffix="/combo/"+root.TableOffset.ToString("X")+"/"+root.Offset.ToString("X")+"/"+string.Join("-",path.Select(e=>e.Offset.ToString("X")));
    Commands.Add(row);Expand(root,chain,buttons,path,m,a,depth+1);
   }
  }
  public static string NameKey(string name,ActionCommand row){return CombatLabels.Technique(name,row.Combo?row.Actions[0]:row.ActionId)+row.LabelSuffix;}
  public CommandPath[] Trace(ActionCommand row){
   int table=row.TableOffset==0?ActionTable:row.TableOffset;if(!row.Combo)return Trace(row.ActionId,table);
   string key=row.LabelSuffix;CommandPath[] cached;if(comboCache.TryGetValue(key,out cached))return cached;
   var result=new List<CommandPath>{new CommandPath()};bool limited=false;
   for(int stage=0;stage<row.Actions.Length;stage++){
    var options=Trace(row.Actions[stage],table);if(options.Length==0){foreach(var item in result)item.End+=" / 第"+(stage+1)+"段未解析";continue;}
    var next=new List<CommandPath>();foreach(var previous in result){foreach(var option in options){
     var item=new CommandPath{Branch=previous.Branch+" / 第"+(stage+1)+"段: "+option.Branch,End=previous.End+" / 第"+(stage+1)+"段: "+option.End};item.Events.AddRange(previous.Events);
     foreach(var e in option.Events)item.Events.Add(new CommandEvent{Offset=e.Offset,Id=e.Id,Hand=e.Hand,Wait=e.Wait,Kind=e.Kind,Sound=e.Sound,Timing="第"+(stage+1)+"段 / "+e.Timing});
     next.Add(item);if(next.Count>=64){limited=true;break;}
    }if(next.Count>=64)break;}result=next;
   }
   if(limited)foreach(var path in result)path.End+=" / 組合せは64候補まで";cached=result.ToArray();if(comboCache.Count>=12)comboCache.Clear();comboCache[key]=cached;return cached;
  }
 }
}



