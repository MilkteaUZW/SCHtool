using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace SCHtool {
 // SCHM is a native, relocatable MOT entry, without a made-up wrapper header.
 public sealed class SchmData {
  public int Id;public MotionGame Game=MotionGame.SuperClimaxHeroes;
  public byte[] Bytes;
  public string Name {get{return Id.ToString("X4")+".schm";}}
  public MotClip Read(){return MotArchive.ReadClip(Bytes,Id,Game);}
  public SchmData Clone(){return new SchmData{Id=Id,Game=Game,Bytes=(byte[])Bytes.Clone()};}
  public override string ToString(){return Name;}
 }
 public sealed class MotArchive {
  public readonly List<SchmData> Entries=new List<SchmData>();
  public int BaseId,SlotCount;public uint Header;public MotionGame Game=MotionGame.SuperClimaxHeroes;
  public void SetGame(MotionGame game){Game=game;foreach(var entry in Entries)entry.Game=game;}
  byte[] original;int originalBase,originalSlots;uint originalHeader;
  readonly List<SchmData> baseline=new List<SchmData>();
  public static int U16(byte[] b,int p){Range(b,p,2);return b[p]<<8|b[p+1];}
  public static uint U32(byte[] b,int p){Range(b,p,4);return (uint)b[p]<<24|(uint)b[p+1]<<16|(uint)b[p+2]<<8|b[p+3];}
  public static float F32(byte[] b,int p){return BitConverter.ToSingle(BitConverter.GetBytes(U32(b,p)),0);}
  public static void Range(byte[] b,long p,long n){if(p<0||n<0||p+n>b.Length)throw new InvalidDataException("MOT/SCHMのデータ範囲が不正です。offset="+p+" size="+n+" length="+b.Length);}
  public static void W16(byte[] b,int p,int v){b[p]=(byte)(v>>8);b[p+1]=(byte)v;}
  public static void W32(byte[] b,int p,uint v){b[p]=(byte)(v>>24);b[p+1]=(byte)(v>>16);b[p+2]=(byte)(v>>8);b[p+3]=(byte)v;}
  public static void WF(byte[] b,int p,float v){W32(b,p,BitConverter.ToUInt32(BitConverter.GetBytes(v),0));}
  public static MotArchive Parse(byte[] bytes,MotionGame game=MotionGame.Unknown){
   Range(bytes,0,16);if(U32(bytes,8)!=16||U32(bytes,12)!=bytes.Length)throw new InvalidDataException("MOTヘッダーが不正です。");
   var a=new MotArchive{Header=U32(bytes,0),BaseId=U16(bytes,4),SlotCount=U16(bytes,6),Game=game==MotionGame.Unknown?MotProfiles.Detect(bytes):game};
   if(a.BaseId+a.SlotCount>65536)throw new InvalidDataException("MOTのモーションID範囲が不正です。");
   Range(bytes,16,a.SlotCount*4L);
   var offsets=new int[a.SlotCount];for(int i=0;i<offsets.Length;i++){
    uint offset=U32(bytes,16+i*4);if(offset>int.MaxValue)throw new InvalidDataException("MOTオフセットが不正です。");offsets[i]=(int)offset;
    if(offset!=0&&(offset<16+a.SlotCount*4||offset>bytes.Length-16))throw new InvalidDataException("MOT内部位置が不正です。");
   }
   var starts=offsets.Where(o=>o!=0).Distinct().OrderBy(o=>o).Concat(new[]{bytes.Length}).ToArray();
   for(int i=0;i<offsets.Length;i++)if(offsets[i]!=0){int index=Array.BinarySearch(starts,offsets[i]);byte[] raw=bytes.Skip(offsets[i]).Take(starts[index+1]-offsets[i]).ToArray();ReadClip(raw,a.BaseId+i);a.Entries.Add(new SchmData{Id=a.BaseId+i,Game=a.Game,Bytes=raw});}
   a.original=(byte[])bytes.Clone();a.originalBase=a.BaseId;a.originalSlots=a.SlotCount;a.originalHeader=a.Header;
   a.baseline.AddRange(a.Entries.Select(e=>e.Clone()));return a;
  }
  public static MotArchive Single(byte[] schm,int id=0,MotionGame game=MotionGame.SuperClimaxHeroes){ReadClip(schm,id);var a=new MotArchive{BaseId=id,SlotCount=1,Game=game};a.Entries.Add(new SchmData{Id=id,Game=game,Bytes=(byte[])schm.Clone()});return a;}
  public static MotClip ReadClip(byte[] raw,int id,MotionGame game=MotionGame.SuperClimaxHeroes){
   Range(raw,0,16);if(U32(raw,4)!=16||U32(raw,0)>65535)throw new InvalidDataException("SCHMヘッダーが不正です。");
   int tracks=U16(raw,2);Range(raw,16,tracks*32L);
   // Validate every known pointer, including event/disabled tracks which the
   // playback parser intentionally skips. Unknown sections remain byte-exact.
   for(int i=0;i<tracks;i++){
    int p=16+i*32,keys=U16(raw,p+6),format=U16(raw,p);
    for(int f=16;f<=28;f+=4){uint offset=U32(raw,p+f);if(offset!=0){if(offset<16+tracks*32)throw new InvalidDataException("SCHMの内部オフセットがヘッダーと重なっています。");Range(raw,offset,0);}}
    uint times=U32(raw,p+16),values=U32(raw,p+20);
    if(keys>0&&times!=0)Range(raw,times,keys*4L);
    if(keys>0&&values!=0){if((format&6)==0)throw new InvalidDataException("未対応のSCHM値形式です。");Range(raw,values,keys*((format&2)!=0?8L:16L));}
   }
   var wrapped=new byte[32+raw.Length];W16(wrapped,4,id);W16(wrapped,6,1);W32(wrapped,8,16);W32(wrapped,12,(uint)wrapped.Length);W32(wrapped,16,32);Buffer.BlockCopy(raw,0,wrapped,32,raw.Length);
   var result=MotMotion.Parse(wrapped).Clips[0];result.Game=game;return result;
  }
  public byte[] Build(){
   if(Entries.Select(e=>e.Id).Distinct().Count()!=Entries.Count)throw new InvalidDataException("モーションIDが重複しています。");
   if(Entries.Any(e=>e.Id<0||e.Id>65535))throw new InvalidDataException("モーションIDは0～65535です。");
   if(original!=null&&Header==originalHeader&&BaseId==originalBase&&SlotCount==originalSlots&&Entries.Count==baseline.Count&&Entries.Zip(baseline,(a,b)=>a.Id==b.Id&&a.Bytes.SequenceEqual(b.Bytes)).All(v=>v))return (byte[])original.Clone();
   int first=Entries.Count==0?BaseId:Math.Min(BaseId,Entries.Min(e=>e.Id));
   int count=Math.Max(SlotCount+BaseId-first,Entries.Count==0?0:Entries.Max(e=>e.Id)-first+1);
   if(first<0||first>65535||count<0||count>65535||first+count>65536)throw new InvalidDataException("MOTのID範囲が保存可能な範囲を超えています。");
   using(var stream=new MemoryStream()){
    stream.SetLength(Align(16+count*4));stream.Position=stream.Length;
    var directory=new byte[16+count*4];W32(directory,0,Header);W16(directory,4,first);W16(directory,6,count);W32(directory,8,16);
    foreach(var entry in Entries.OrderBy(e=>e.Id)){ReadClip(entry.Bytes,entry.Id);W32(directory,16+(entry.Id-first)*4,(uint)stream.Position);stream.Write(entry.Bytes,0,entry.Bytes.Length);while(stream.Position%16!=0)stream.WriteByte(0);}
    W32(directory,12,(uint)stream.Length);stream.Position=0;stream.Write(directory,0,directory.Length);return stream.ToArray();
   }
  }
  public int NextId(){for(int id=BaseId;id<=65535;id++)if(!Entries.Any(e=>e.Id==id))return id;throw new InvalidDataException("空きモーションIDがありません。");}
  public static int Align(int value){return checked((value+15)&~15);}
  public static void Save(string path,byte[] data,bool schm){if(schm)ReadClip(data,0);else Parse(data);path=Path.GetFullPath(path);string temp=Path.Combine(Path.GetDirectoryName(path),".schtool-motion-"+Guid.NewGuid().ToString("N")+".tmp");try{using(var f=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){f.Write(data,0,data.Length);f.Flush(true);}if(File.Exists(path))File.Replace(temp,path,path+".bak",true);else File.Move(temp,path);}finally{if(File.Exists(temp))File.Delete(temp);}}
 }
}
