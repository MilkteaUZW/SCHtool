using System;using System.Collections.Generic;using System.IO;using System.Linq;
namespace SCHtool {
 // Character-select roster inside 2d/chrsel/0000.seq.
 // Metadata: 0x1C-byte records (+0 config index, +4 event code, +8 face texture key, +0C/+10 = 0x0FFFFFFF, +14 series art key).
 // Working order: one 32-bit metadata record index per slot. The screen shows it column-major in three rows
 // (slot i -> column i/3, row i%3); verified against the stock screen (column 6 = WIZ00 / RAN00 / FOZ00).
 public sealed class ChrselRecord {
  public int Index,Offset,ConfigIndex;public uint EventCode,FaceKey,SeriesKey;
  public bool IsRandom {get{return ConfigIndex==0&&EventCode==0xFFFFFFFF;}}
 }
 public sealed class ChrselDocument {
  public const int Rows=3,RecordSize=0x1C;
  public readonly string Name;public readonly byte[] Original;public readonly int MetadataOffset,OrderOffset,Count;public readonly bool MirrorAfterOrder;
  public readonly List<ChrselRecord> Records=new List<ChrselRecord>();
  readonly int[] originalOrder;int[] order;readonly List<int[]> undo=new List<int[]>(),redo=new List<int[]>();int[] saved;
  public int[] Order {get{return (int[])order.Clone();}}public int[] OriginalOrder {get{return (int[])originalOrder.Clone();}}
  public bool Dirty {get{return !order.SequenceEqual(saved);}}public bool CanUndo {get{return undo.Count>0;}}public bool CanRedo {get{return redo.Count>0;}}
  static uint W(byte[] b,int p){return MotArchive.U32(b,p);}
  public static bool IsChrselName(string name){return name.Replace('\\','/').EndsWith("chrsel/0000.seq",StringComparison.OrdinalIgnoreCase);}
  public ChrselDocument(string name,byte[] raw){
   // The chrsel script header (0x20, n, 0x40, ...) differs from fighter SEQs; the tables below are the real check.
   if(raw.Length<64||raw.Length>32*1024*1024||(raw.Length&3)!=0)throw new InvalidDataException("キャラクターセレクトのSEQではありません。");
   Name=name;Original=(byte[])raw.Clone();
   // Longest run of metadata records; expanded rosters keep the stock table and add a longer relocated one.
   int best=-1,count=0;for(int p=32;p+RecordSize<=raw.Length;p+=4){if(W(raw,p+0xC)!=0x0FFFFFFF||W(raw,p+0x10)!=0x0FFFFFFF)continue;int n=0;while(p+(n+1)*RecordSize<=raw.Length&&W(raw,p+n*RecordSize+0xC)==0x0FFFFFFF&&W(raw,p+n*RecordSize+0x10)==0x0FFFFFFF)n++;if(n>count){count=n;best=p;}}
   if(count<8)throw new InvalidDataException("キャラクター情報の表が見つかりません。キャラクターセレクトのSEQではない可能性があります。");
   MetadataOffset=best;Count=count;
   for(int r=0;r<count;r++){int p=best+r*RecordSize;Records.Add(new ChrselRecord{Index=r,Offset=p,ConfigIndex=unchecked((int)W(raw,p)),EventCode=W(raw,p+4),FaceKey=W(raw,p+8),SeriesKey=W(raw,p+0x14)});}
   // Order table: Count words that each name a record, and whose start offset is used by the script (an aligned word equal to the offset).
   var references=new Dictionary<int,int>();for(int p=32;p+4<=raw.Length;p+=4){uint v=W(raw,p);if(v<(uint)raw.Length&&(v&3)==0){int k=(int)v;int c;references.TryGetValue(k,out c);references[k]=c+1;}}
   // Scratch/zero arrays are also referenced, so prefer the most distinct record indices, then the most references.
   int orderAt=-1,bestRefs=0,bestDistinct=0;for(int p=32;p+count*4<=raw.Length;p+=4){int refs;if(!references.TryGetValue(p,out refs))continue;bool ok=true;var seen=new HashSet<uint>();for(int i=0;i<count&&ok;i++){uint v=W(raw,p+i*4);ok=v<(uint)count;seen.Add(v);}if(!ok||seen.Count*4<count*3)continue;if(seen.Count>bestDistinct||seen.Count==bestDistinct&&refs>bestRefs){orderAt=p;bestRefs=refs;bestDistinct=seen.Count;}}
   if(orderAt<0)throw new InvalidDataException("キャラクターの並び順の表が見つかりません。");
   OrderOffset=orderAt;originalOrder=Enumerable.Range(0,count).Select(i=>(int)W(raw,orderAt+i*4)).ToArray();order=(int[])originalOrder.Clone();saved=(int[])originalOrder.Clone();
   // Expanded rosters carry an initialised copy right after the order (rotation scratch). Keep it identical.
   int mirror=orderAt+count*4;MirrorAfterOrder=mirror+count*4<=raw.Length&&Enumerable.Range(0,count).All(i=>W(raw,mirror+i*4)==(uint)originalOrder[i]);
  }
  public static int Column(int slot){return slot/Rows;}public static int Row(int slot){return slot%Rows;}public static int Slot(int column,int row){return column*Rows+row;}
  public int Columns {get{return (Count+Rows-1)/Rows;}}
  public ChrselRecord RecordAt(int slot){return Records[order[slot]];}
  void Push(){undo.Add(Order);while(undo.Count>100)undo.RemoveAt(0);redo.Clear();}
  void CheckSlot(int slot){if(slot<0||slot>=Count)throw new ArgumentOutOfRangeException("slot","スロット番号が範囲外です。");}
  // Drag & drop: remove the character at "from" and insert it at "to"; the others shift by one.
  public void Move(int from,int to){CheckSlot(from);CheckSlot(to);if(from==to)return;Push();var list=order.ToList();int value=list[from];list.RemoveAt(from);list.Insert(to,value);order=list.ToArray();}
  public void Swap(int a,int b){CheckSlot(a);CheckSlot(b);if(a==b)return;Push();int t=order[a];order[a]=order[b];order[b]=t;}
  public void SetOrder(int[] next){if(next==null||next.Length!=Count||next.Any(v=>v<0||v>=Count))throw new InvalidDataException("並び順の件数または値が不正です。");if(next.SequenceEqual(order))return;Push();order=(int[])next.Clone();}
  public void Undo(){if(undo.Count==0)return;redo.Add(Order);order=undo[undo.Count-1];undo.RemoveAt(undo.Count-1);}
  public void Redo(){if(redo.Count==0)return;undo.Add(Order);order=redo[redo.Count-1];redo.RemoveAt(redo.Count-1);}
  public void ResetToOriginal(){SetOrder(originalOrder);}
  public void MarkSaved(){saved=Order;}
  public byte[] Build(){byte[] raw=(byte[])Original.Clone();for(int i=0;i<Count;i++){MotArchive.W32(raw,OrderOffset+i*4,(uint)order[i]);if(MirrorAfterOrder)MotArchive.W32(raw,OrderOffset+(Count+i)*4,(uint)order[i]);}return raw;}
  // Byte ranges that a reorder is allowed to change.
  public bool IsOrderByte(int offset){int end=OrderOffset+Count*4*(MirrorAfterOrder?2:1);return offset>=OrderOffset&&offset<end;}
 }
}
