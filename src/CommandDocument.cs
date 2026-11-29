using System;using System.Collections.Generic;using System.IO;using System.Linq;
namespace SCHtool {
 public sealed class ActionCommand {public int Offset,ActionId,Direction,Buttons,Required,Forbidden,Flags,TableOffset,Profile;public int[] Actions,Inputs;public string Input,DefaultName,Conditions="",LabelSuffix="";public bool Combo {get{return Actions!=null&&Actions.Length>1;}}}
 public sealed class CommandEvent {public int Offset,Id=-1,Hand=-1,Wait;public string Kind,Timing;public SoundUse Sound;public override string ToString(){return Kind+" "+(Id<0?"未確定":Id.ToString("X4"));}}
 public sealed class CommandPath {public readonly List<CommandEvent> Events=new List<CommandEvent>();public string Branch="",End="";public override string ToString(){return (Branch.Length==0?"基本経路":Branch)+" / "+Events.Count+"件 / "+End;}}
 public sealed partial class CommandDocument {
  public readonly SoundDocument Sounds;public byte[] Bytes {get{return Sounds.Original;}}public readonly List<ActionCommand> Commands=new List<ActionCommand>();public int ActionTable=-1;readonly Dictionary<string,CommandPath[]> cache=new Dictionary<string,CommandPath[]>();
  static int W(byte[] b,int p){return unchecked((int)MotArchive.U32(b,p));}bool At(int p,int length){return p>=32&&p%4==0&&p<=Bytes.Length-length;}
  public CommandDocument(string name,byte[] bytes){Sounds=new SoundDocument(name,bytes);for(int p=32;p+20<=bytes.Length;p+=4){if(W(bytes,p)==0x0803023f&&W(bytes,p+8)==0x08016100&&W(bytes,p+12)==0x5a8&&W(bytes,p+16)==0x02000000&&At(W(bytes,p+4),2048))ActionTable=W(bytes,p+4);if(W(bytes,p)!=0x08037000||W(bytes,p+4)!=0x3a8||W(bytes,p+8)!=0x3f000000)continue;int table=W(bytes,p+12);for(int q=table,n=0;At(q,28)&&n<512;q+=28,n++){if(W(bytes,q)==-1)break;if(W(bytes,q)!=0x00060001)break;int id=W(bytes,q+24);if(id<0||id>=512)continue;var row=new ActionCommand{Offset=q,ActionId=id,Direction=W(bytes,q+4),Buttons=W(bytes,q+8),Required=W(bytes,q+12),Forbidden=W(bytes,q+16),Flags=W(bytes,q+20)};row.Input=DescribeInput(row);row.DefaultName=(row.Buttons==0x10?"弱攻撃":row.Buttons==0x20?"強攻撃":row.Buttons==0x40?"必殺技":row.Buttons==0x100000?"ライダーアーツ":"固有アクション")+" / Action "+id.ToString("X3");Commands.Add(row);}}BuildCombos();}
  // Default Classic mapping is configurable; unmapped conditions retain raw values.
  public static string Buttons(int bits,Func<int,string> map){var names=new List<string>();for(int i=0;i<32;i++)if((bits&(1<<i))!=0)names.Add(map(1<<i));return names.Count==0?"ボタン指定なし":string.Join(" + ",names);}
  public static string DescribeInput(ActionCommand row){return Buttons(row.Buttons,b=>"入力0x"+b.ToString("X"))+" / 方向0x"+row.Direction.ToString("X")+" / 必須0x"+row.Required.ToString("X")+" / 禁止0x"+row.Forbidden.ToString("X");}
  sealed class State {public int Pc,Register=-1,Reg2=-1,Steps,Waits,Delay=-1;public string Timing="フレーム未確定",Branch="";public int[] Returns=new int[0];public List<CommandEvent> Events=new List<CommandEvent>();public HashSet<string> Seen=new HashSet<string>();public State Clone(){return new State{Pc=Pc,Register=Register,Reg2=Reg2,Steps=Steps,Waits=Waits,Delay=Delay,Timing=Timing,Branch=Branch,Returns=Returns,Events=new List<CommandEvent>(Events),Seen=new HashSet<string>(Seen)};}}
  public CommandPath[] Trace(int action){return Trace(action,ActionTable);}public CommandPath[] Trace(int action,int table){string key=table+":"+action;CommandPath[] result;if(cache.TryGetValue(key,out result))return result;if(table<0||action<0||action>=512)return new CommandPath[0];int start=W(Bytes,table+4*action);var starts=new HashSet<int>();for(int ai=0;ai<512;ai++){int at=W(Bytes,table+4*ai);if(at!=start&&At(at,4))starts.Add(at);}var uses=Sounds.Uses.ToDictionary(u=>u.Field.CommandOffset);var todo=new Stack<State>();todo.Push(new State{Pc=W(Bytes,table+4*action)});var paths=new List<CommandPath>();var merged=new HashSet<string>();int total=0,spawned=1;bool limited=false;while(todo.Count>0){var s=todo.Pop();string end="終了";while(true){int p=s.Pc;if(s.Steps>0&&starts.Contains(p)){end="別アクションの入口（ここで停止）";break;}if(!At(p,4)){end="参照先未確定";break;}if(++s.Steps>16000||++total>160000||s.Returns.Length>12||s.Events.Count>=128){end="解析上限";limited=true;break;}string state=p+":"+s.Register+":"+s.Reg2+":"+s.Timing+":"+string.Join(",",s.Returns);if(!s.Seen.Add(state)){end="ループ（以降は反復）";break;}string global=state+":"+string.Join(",",s.Events.Select(e=>e.Offset.ToString("X")));if(!merged.Add(global)){end="共通経路へ合流";break;}int op=W(Bytes,p);s.Pc=p+4;SoundUse use;if(uses.TryGetValue(p,out use))s.Events.Add(new CommandEvent{Offset=p,Kind="SE",Id=Sounds.SoundId(use,-1),Sound=use,Timing=s.Timing,Wait=s.Waits});
   if(op==0x02000000){end="スクリプト終了 / 次アクションは実行時に決定";break;}else if(op==0x04010e3f&&At(p,8)){int id=W(Bytes,p+4);s.Register=id>=0&&id<65536?id:-1;s.Pc=p+8;}
   else if((op&unchecked((int)0xffffff00))==0x04010e00)s.Register=-1;
   else if(op==0x0401023f&&At(p,8)){int v=W(Bytes,p+4);s.Reg2=v>=0&&v<10?v:-1;s.Pc=p+8;}
   else if((op&unchecked((int)0xffffff00))==0x04010200)s.Reg2=-1;
   // Hand shape (DOL slot 0x36 / FUN_80178BA8): 04 = both hands to shape 0, 05/1C = left, 06/1D = right; only one L_HAND_nn / R_HAND_nn part is shown.
   else if((op>>24&255)==0x36&&(op>>8&255)==0x21){int sub=op>>16&255;if(sub==4)s.Events.Add(new CommandEvent{Offset=p,Kind="HAND",Hand=2,Id=0,Timing=s.Timing,Wait=s.Waits});else if(sub==5||sub==6||sub==0x1c||sub==0x1d){int shape=(op&255)==0x02?s.Reg2:(op&255)==0x3f&&At(p,8)?W(Bytes,p+4):-1;s.Events.Add(new CommandEvent{Offset=p,Kind="HAND",Hand=sub==5||sub==0x1c?0:1,Id=shape>=0&&shape<10?shape:-1,Timing=s.Timing,Wait=s.Waits});}}
   // SEQ group 0x33 (FUN_80171560): sub 3 waits until a counter reaches N; modes 3/5 read the own motion frame (actor+0x58 -> +0xC).
   // Subs 3/4/7/9/0F/10/26/27 can yield; other modes and subs are counted as waits of unknown length.
   else if((op>>24&255)==0x33&&(op>>16&255)==3&&(op&0xffff)==0x213f&&At(p,12)){int n=W(Bytes,p+4),mode=W(Bytes,p+8);s.Waits++;s.Timing=(mode==3||mode==5)&&n>=0&&n<=65535?"SEQフレーム "+n:"フレーム未確定";s.Pc=p+12;}
   // 3306213F N sets a frame count that 33070021 then waits out (always paired in the corpus): "+N frames" after the previous wait.
   else if(op==0x3306213f&&At(p,8)){int n=W(Bytes,p+4);s.Delay=n>=0&&n<=65535?n:-1;s.Pc=p+8;}
   else if(op==0x33070021&&s.Delay>=0){s.Waits++;var dm=System.Text.RegularExpressions.Regex.Match(s.Timing,"^(.*)（＋(\\d+)）$");string baseTiming=dm.Success?dm.Groups[1].Value:s.Timing;int delay=s.Delay+(dm.Success?int.Parse(dm.Groups[2].Value):0);s.Timing=baseTiming=="フレーム未確定"?"フレーム未確定":baseTiming+"（＋"+delay+"）";s.Delay=-1;}
   else if((op>>24&255)==0x33&&new[]{3,4,7,9,0xf,0x10,0x26,0x27}.Contains(op>>16&255)){s.Waits++;s.Timing="フレーム未確定";s.Delay=-1;}
   else if(op==0x0f05270e&&At(p,8)){s.Events.Add(new CommandEvent{Offset=p,Kind="MOT",Id=s.Register,Timing=s.Timing,Wait=s.Waits});s.Pc=p+8;}
   else if(op==0x0f05273f&&At(p,12)){int id=W(Bytes,p+4);s.Events.Add(new CommandEvent{Offset=p,Kind="MOT",Id=id>=0&&id<65536?id:-1,Timing=s.Timing,Wait=s.Waits});s.Pc=p+12;}
   else if((op&unchecked((int)0xffffff00))==0x0f0f2700)s.Events.Add(new CommandEvent{Offset=p,Kind="MOT",Timing=s.Timing,Wait=s.Waits});
   else if((op==0x0f0e273f||op==0x0f0d273f)&&At(p,8)){float frame=MotArchive.F32(Bytes,p+4);s.Timing=!float.IsNaN(frame)&&!float.IsInfinity(frame)&&frame>=0&&frame<=65535?"SEQフレーム "+frame.ToString("0.###"):"フレーム未確定";s.Waits++;s.Pc=p+8;}
   else if(op==0x0f060027){s.Timing="モーション終了待ち後";s.Waits++;}
   else if(op==0x01450000){if(s.Returns.Length==0)break;s.Pc=s.Returns[s.Returns.Length-1];s.Returns=s.Returns.Take(s.Returns.Length-1).ToArray();}
   else if((op==0x013c0000||op==0x01320000)&&At(p,8)){s.Pc=W(Bytes,p+4);if(op==0x013c0000)s.Returns=s.Returns.Concat(new[]{p+8}).ToArray();}
   else if((op==0x01330000||op==0x01340000||op==0x01360000||op==0x01370000)&&At(p,8)){if(spawned<256){var other=s.Clone();other.Pc=W(Bytes,p+4);other.Branch+=(other.Branch.Length==0?"":" / ")+p.ToString("X")+":分岐";todo.Push(other);spawned++;}else limited=true;s.Branch+=(s.Branch.Length==0?"":" / ")+p.ToString("X")+":継続";s.Pc=p+8;}
  }if(s.Events.Count>0){var path=new CommandPath{Branch=s.Branch,End=end};path.Events.AddRange(s.Events);paths.Add(path);}}
  if(limited)foreach(var path in paths)path.End+=" / 分岐・解析数に上限あり";result=paths.GroupBy(p=>string.Join(";",p.Events.Where(e=>e.Kind!="HAND").Select(e=>e.Kind+":"+e.Offset+":"+e.Id+":"+e.Timing))).Select(g=>g.First()).ToArray();cache[key]=result;return result;}
 }
}




