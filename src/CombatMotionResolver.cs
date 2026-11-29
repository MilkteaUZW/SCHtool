using System;using System.Collections.Generic;using System.Linq;
namespace SCHtool {
 public sealed class CombatMotionReference {
  public int ActionId,MotionId;public string Technique;
  public override string ToString(){return "Action "+ActionId.ToString("X3")+" → MOT "+(MotionId<0?"未確定":MotionId.ToString("X4"))+(string.IsNullOrEmpty(Technique)?"":" / "+Technique);}
 }
 public static class CombatMotionResolver {
  sealed class State {public int Pc,Register=-1,Motion=-1;public int[] Returns=new int[0];public State Clone(){return new State{Pc=Pc,Register=Register,Motion=Motion,Returns=Returns};}}
  static int Word(byte[] b,int p){return unchecked((int)((uint)b[p]<<24|(uint)b[p+1]<<16|(uint)b[p+2]<<8|b[p+3]));}
  // Bounded static paths, not a game VM: condition branches remain alternatives.
  public static CombatMotionReference[] Resolve(CombatData data,CombatValue field){byte[] bytes=data.Original;int table=-1;for(int p=32;p+20<=bytes.Length;p+=4)if(Word(bytes,p)==0x0803023f&&Word(bytes,p+8)==0x08016100&&Word(bytes,p+12)==0x5a8&&Word(bytes,p+16)==0x02000000){int at=Word(bytes,p+4);if(at>=32&&at<=bytes.Length-2048){table=at;break;}}if(table<0)return new CombatMotionReference[0];var found=new List<CombatMotionReference>();int totalSteps=0;foreach(int action in field.Actions){var pending=new Stack<State>();pending.Push(new State{Pc=Word(bytes,table+4*action)});var seen=new HashSet<string>();int steps=0;while(pending.Count>0&&steps++<30000&&totalSteps++<200000){var state=pending.Pop();int pc=state.Pc;if(pc<32||pc%4!=0||pc>bytes.Length-4||state.Returns.Length>12)continue;string key=pc+":"+state.Register+":"+state.Motion+":"+string.Join(",",state.Returns);if(!seen.Add(key))continue;if(pc==field.CommandOffset&&state.Motion>=0){if(!found.Any(f=>f.ActionId==action&&f.MotionId==state.Motion))found.Add(new CombatMotionReference{ActionId=action,MotionId=state.Motion});continue;}int op=Word(bytes,pc);state.Pc=pc+4;
     if(op==0x04010e3f&&pc+8<=bytes.Length){int id=Word(bytes,pc+4);state.Register=id>=0&&id<65536?id:-1;state.Pc=pc+8;}
     else if((op&unchecked((int)0xffffff00))==0x04010e00){state.Register=-1;}
     else if(op==0x0f05270e&&pc+8<=bytes.Length){state.Motion=state.Register;state.Pc=pc+8;}
     else if(op==0x0f05273f&&pc+12<=bytes.Length){int id=Word(bytes,pc+4);state.Motion=id>=0&&id<65536?id:-1;state.Pc=pc+12;}
     else if((op&unchecked((int)0xffffff00))==0x0f0f2700){state.Motion=-1;}
     else if(op==0x01450000){if(state.Returns.Length==0)continue;state.Pc=state.Returns[state.Returns.Length-1];state.Returns=state.Returns.Take(state.Returns.Length-1).ToArray();}
     else if((op==0x013c0000||op==0x01320000)&&pc+8<=bytes.Length){state.Pc=Word(bytes,pc+4);if(op==0x013c0000)state.Returns=state.Returns.Concat(new[]{pc+8}).ToArray();}
     else if((op==0x01330000||op==0x01340000||op==0x01370000)&&pc+8<=bytes.Length){var branch=state.Clone();branch.Pc=Word(bytes,pc+4);pending.Push(branch);state.Pc=pc+8;}
     pending.Push(state);
    }}return found.OrderBy(f=>f.ActionId).ThenBy(f=>f.MotionId).ToArray();}
 }
}


