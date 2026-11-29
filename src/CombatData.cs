using System;using System.Collections.Generic;using System.IO;using System.Linq;
namespace SCHtool {
 public sealed class CombatValue {
  public int Offset,CommandOffset,Index,StartFrame,EndFrame;public string Kind,Category;public float Multiplier=1;public int[] Actions=new int[0];
  public string Label {get{return Kind=="HP"?"HP設定 "+Index:(Kind=="ScriptedDamage"?"演出設定 ":"攻撃設定 ")+Index;}}
 }
 public sealed class CombatData {
  public readonly string Name;public readonly byte[] Original;byte[] bytes,saved;readonly List<byte[]> undo=new List<byte[]>(),redo=new List<byte[]>();
  public readonly List<CombatValue> Hp=new List<CombatValue>(),Attacks=new List<CombatValue>();public int UnsupportedAttacks;
  public bool Dirty {get{return !bytes.SequenceEqual(saved);}}public void MarkSaved(){saved=Build();}
  public byte[] Build(){return (byte[])bytes.Clone();}public int Value(CombatValue field){return I32(bytes,field.Offset);}public int OriginalValue(CombatValue field){return I32(Original,field.Offset);}
  static uint U32(byte[] b,int p){return (uint)b[p]<<24|(uint)b[p+1]<<16|(uint)b[p+2]<<8|b[p+3];}static int I32(byte[] b,int p){return unchecked((int)U32(b,p));}
  static void Put(byte[] b,int p,int value){uint v=unchecked((uint)value);b[p]=(byte)(v>>24);b[p+1]=(byte)(v>>16);b[p+2]=(byte)(v>>8);b[p+3]=(byte)v;}
  public CombatData(string name,byte[] raw){Name=name;Original=(byte[])raw.Clone();bytes=(byte[])raw.Clone();saved=(byte[])raw.Clone();if(bytes.Length<32||bytes.Length>16*1024*1024||U32(bytes,0)!=9||U32(bytes,4)!=64||U32(bytes,8)!=64||U32(bytes,16)!=0x01320000)throw new InvalidDataException("対応する超クラヒのキャラクターSEQではありません。");
   int entry=I32(bytes,20),stats=-1;if(entry<32||entry%4!=0||entry>bytes.Length-16)throw new InvalidDataException("SEQの初期化命令位置が不正です。");for(int p=entry;p+16<=Math.Min(entry+160,bytes.Length);p+=4)if(U32(bytes,p)==0x08037000&&U32(bytes,p+4)==0x3b8&&U32(bytes,p+8)==0x3f000000){stats=I32(bytes,p+12);break;}
   if(stats>=32&&stats<bytes.Length-60)for(int index=0,p=stats;index<64&&p+60<=bytes.Length;index++,p+=60){int value=I32(bytes,p);if(value<=0)break;if(value>10000000)throw new InvalidDataException("HP設定表の範囲を確認できません。");Hp.Add(new CombatValue{Offset=p,Index=index,Kind="HP",Category="最大HP（基礎値）"});}
   for(int p=32;p+52<=bytes.Length;p+=4){if(U32(bytes,p)>>16!=0x3712)continue;if(U32(bytes,p)!=0x3712213f||U32(bytes,p+8)!=0x3f||U32(bytes,p+16)!=0x3f){UnsupportedAttacks++;continue;}int start=I32(bytes,p+4),end=I32(bytes,p+12),profile=I32(bytes,p+48),damage=I32(bytes,p+36);if(start<0||start>65535||end<start||end>65535||profile<32||profile%4!=0||profile>bytes.Length-88||damage < -1||damage>10000000){UnsupportedAttacks++;continue;}Attacks.Add(new CombatValue{Offset=p+36,CommandOffset=p,Index=Attacks.Count,StartFrame=start,EndFrame=end,Kind="Damage",Category="その他 / 共通"});p+=48;}
   for(int p=32;p+36<=bytes.Length;p+=4){if(U32(bytes,p)!=0x3502213f)continue;if(U32(bytes,p+8)!=0x3f||U32(bytes,p+16)!=0x3f||U32(bytes,p+24)!=0x3f){UnsupportedAttacks++;continue;}int value=I32(bytes,p+12);float multiplier=BitConverter.ToSingle(BitConverter.GetBytes(U32(bytes,p+28)),0);if(value<0||value>1000000||float.IsNaN(multiplier)||float.IsInfinity(multiplier)||multiplier<0||multiplier>100){UnsupportedAttacks++;continue;}Attacks.Add(new CombatValue{Offset=p+12,CommandOffset=p,Kind="ScriptedDamage",Category="超必殺技 / 演出",Multiplier=multiplier});p+=32;}
   Attacks.Sort((a,b)=>a.Offset.CompareTo(b.Offset));for(int i=0;i<Attacks.Count;i++)Attacks[i].Index=i;
   if(Hp.Count==0&&Attacks.Count==0)throw new InvalidDataException("確認済みのHP・基礎ダメージ設定がありません。");AssociateActions();
  }
  void AssociateActions(){AssociateActions(bytes,Attacks);}
  internal static void AssociateActions(byte[] bytes,List<CombatValue> Attacks){int table=-1;for(int p=32;p+20<=bytes.Length;p+=4)if(U32(bytes,p)==0x0803023f&&U32(bytes,p+8)==0x08016100&&U32(bytes,p+12)==0x5a8&&U32(bytes,p+16)==0x02000000){int t=I32(bytes,p+4);if(t>=32&&t+2048<=bytes.Length){table=t;break;}}if(table<0)return;
   var actions=new Dictionary<int,List<int>>();int valid=0;for(int id=0;id<512;id++){int target=I32(bytes,table+id*4);if(target<32||target%4!=0||target>bytes.Length-4)continue;valid++;List<int> ids;if(!actions.TryGetValue(target,out ids))actions[target]=ids=new List<int>();ids.Add(id);}if(valid<480)return;
   var starts=new SortedSet<int>(actions.Keys);var branches=new List<Tuple<int,int>>();for(int p=32;p+8<=bytes.Length;p+=4){if(p>=table&&p<table+2048)continue;uint op=U32(bytes,p);if(op!=0x01320000&&op!=0x013c0000)continue;int target=I32(bytes,p+4);if(target<32||target%4!=0||target>bytes.Length-4)continue;starts.Add(target);branches.Add(Tuple.Create(p,target));}
   int[] boundaries=starts.ToArray();Func<int,int> owner=p=>{int index=Array.BinarySearch(boundaries,p);if(index<0)index=~index-1;return index<0?-1:boundaries[index];};var edges=new Dictionary<int,List<int>>();foreach(var b in branches){int from=owner(b.Item1);if(from<0)continue;List<int> to;if(!edges.TryGetValue(from,out to))edges[from]=to=new List<int>();to.Add(b.Item2);}
   var fields=Attacks.GroupBy(a=>owner(a.CommandOffset)).ToDictionary(g=>g.Key,g=>g.ToArray());var uses=Attacks.ToDictionary(a=>a,a=>new HashSet<int>());
   foreach(var action in actions){var visited=new HashSet<int>();var stack=new Stack<int>();stack.Push(action.Key);while(stack.Count>0&&visited.Count<4096){int at=stack.Pop();if(!visited.Add(at))continue;CombatValue[] fs;if(fields.TryGetValue(at,out fs))foreach(var f in fs)foreach(int id in action.Value)uses[f].Add(id);List<int> next;if(edges.TryGetValue(at,out next))foreach(int n in next)stack.Push(n);}}
   foreach(var field in Attacks){field.Actions=uses[field].OrderBy(i=>i).ToArray();if(field.Kind=="ScriptedDamage")continue;var categories=field.Actions.Select(Category).Where(c=>c!="その他 / 共通").Distinct().ToArray();if(categories.Length==1)field.Category=categories[0];else if(categories.Length>1)field.Category="共有: "+string.Join(" / ",categories);}
  }
  static string Category(int id){if(id>=0x90&&id<=0x9f)return "弱攻撃";if(id>=0xa0&&id<=0xaf)return "強攻撃";if(id>=0xb0&&id<=0xbf)return "必殺技系";return "その他 / 共通";}
  void Snapshot(){undo.Add((byte[])bytes.Clone());while(undo.Count>30||undo.Sum(b=>(long)b.Length)>64*1024*1024)undo.RemoveAt(0);redo.Clear();}
  public void Set(CombatValue field,int value){if(!Hp.Contains(field)&&!Attacks.Contains(field))throw new InvalidDataException("設定項目が一致しません。");if(value>(field.Kind=="HP"?10000000:1000000)||value<(field.Kind=="HP"?1:0))throw new InvalidDataException(field.Kind=="HP"?"最大HPは1～10000000で指定してください。":"基礎ダメージは0～1000000で指定してください。");if(Value(field)<0)throw new InvalidOperationException("特殊計算の設定は直接変更できません。");if(Value(field)==value)return;Snapshot();Put(bytes,field.Offset,value);}
  public void Reset(){if(bytes.SequenceEqual(Original))return;Snapshot();bytes=(byte[])Original.Clone();}public bool Undo(){return Restore(undo,redo);}public bool Redo(){return Restore(redo,undo);}bool Restore(List<byte[]> from,List<byte[]> to){if(from.Count==0)return false;to.Add((byte[])bytes.Clone());bytes=from[from.Count-1];from.RemoveAt(from.Count-1);return true;}
 }
}


