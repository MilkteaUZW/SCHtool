using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace SCHtool {
 public sealed class FpkEntry {
  public string Name;
  public uint Attribute;
  public byte[] Packed;
  public int RawSize;
  public byte[] Read() { return Packed.Length == RawSize ? (byte[])Packed.Clone() : Prs.Decode(Packed, RawSize); }
 }
 public sealed class FpkArchive {
  public readonly List<FpkEntry> Entries = new List<FpkEntry>();
  public static uint Word(byte[] b, int p) { return ((uint)b[p]<<24)|((uint)b[p+1]<<16)|((uint)b[p+2]<<8)|b[p+3]; }
  static void Put(byte[] b,int p,uint v) { b[p]=(byte)(v>>24);b[p+1]=(byte)(v>>16);b[p+2]=(byte)(v>>8);b[p+3]=(byte)v; }
  public static void CheckName(string name) {
   if (String.IsNullOrWhiteSpace(name) || name.Length>32 || name.Any(c=>c<32||c>126) || name.IndexOf(':')>=0 || name.Replace('\\','/').StartsWith("//") || name.Replace('\\','/').TrimStart('/').Split('/').Any(s=>s==".."||s=="."||s.Length==0))
    throw new InvalidDataException("FPK内の名前は安全な相対パス（ASCII・32バイト以内）にしてください: "+name);
  }
  public static string RelativePath(string name){CheckName(name);return name.Replace('\\','/').TrimStart('/').Replace('/',Path.DirectorySeparatorChar);}
  public static FpkArchive Parse(byte[] b) {
   if(b.Length<16 || Word(b,0)>0xFFFF || Word(b,8)!=16 || Word(b,12)!=b.Length) throw new InvalidDataException("超クライマックスヒーローズ形式のFPKではありません。");
   uint count=Word(b,4); if(count>(b.Length-16)/48) throw new InvalidDataException("FPKの項目数が不正です。");
   var a=new FpkArchive();var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   var extents=new List<Tuple<long,long>>();
   for(int i=0;i<count;i++) {
    int p=16+i*48,n=0;while(n<32&&b[p+n]!=0)n++;
    for(int j=0;j<n;j++) if(b[p+j]<32||b[p+j]>126) throw new InvalidDataException("FPKのファイル名が不正です。");
    string name=Encoding.ASCII.GetString(b,p,n);CheckName(name);
    if(!names.Add(name.Replace('\\','/'))) throw new InvalidDataException("FPK内で名前が重複しています: "+name);
    uint off=Word(b,p+36),size=Word(b,p+40),raw=Word(b,p+44);
    if((size>0&&off<16L+count*48L) || (long)off+size>b.Length || raw>536870912 || size>Int32.MaxValue || (raw>0&&size==0)) throw new InvalidDataException("FPK内の範囲またはサイズが不正です: "+name+" offset="+off+" packed="+size+" raw="+raw);
    byte[] packed=new byte[(int)size];Buffer.BlockCopy(b,(int)off,packed,0,(int)size);
    a.Entries.Add(new FpkEntry{Name=name,Attribute=Word(b,p+32),Packed=packed,RawSize=(int)raw});
    if(size>0)extents.Add(Tuple.Create((long)off,(long)off+size));
   }
   extents.Sort((x,y)=>x.Item1.CompareTo(y.Item1));for(int i=1;i<extents.Count;i++)if(extents[i].Item1<extents[i-1].Item2)throw new InvalidDataException("FPK内のデータ範囲が重複しています。");
   return a;
  }
  public byte[] Build() {
   var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);long length=16L+Entries.Count*48L;
   foreach(var e in Entries) { CheckName(e.Name);if(!names.Add(e.Name.Replace('\\','/')))throw new InvalidDataException("名前が重複しています: "+e.Name);length=(length+15)&~15L;length+=e.Packed.Length; }
   if(length>Int32.MaxValue)throw new InvalidDataException("FPKが大きすぎます。");
   byte[] b=new byte[(int)length];Put(b,4,(uint)Entries.Count);Put(b,8,16);Put(b,12,(uint)length);int offset=16+Entries.Count*48;
   for(int i=0;i<Entries.Count;i++) { var e=Entries[i];int p=16+i*48;offset=(offset+15)&~15;byte[] name=Encoding.ASCII.GetBytes(e.Name);Buffer.BlockCopy(name,0,b,p,name.Length);Put(b,p+32,e.Attribute);Put(b,p+36,(uint)offset);Put(b,p+40,(uint)e.Packed.Length);Put(b,p+44,(uint)e.RawSize);Buffer.BlockCopy(e.Packed,0,b,offset,e.Packed.Length);offset+=e.Packed.Length; }
   Put(b,0,Checksum(b));return b;
  }
  public static uint Checksum(byte[] b){uint sum=0;int start=checked(16+(int)Word(b,4)*48);for(int i=start;i<b.Length;i++)sum=(sum+b[i])&0xFFFF;return sum;}
  public static FpkEntry Create(string name,byte[] raw,uint attribute) {
   CheckName(name);byte[] packed=Prs.Encode(raw);
   if(packed.Length>=raw.Length)packed=(byte[])raw.Clone();
   return new FpkEntry{Name=name,Attribute=attribute,Packed=packed,RawSize=raw.Length};
  }
  public static void SaveAtomic(string path,byte[] bytes) {
   // Validate before touching the destination. Keep a backup when overwriting.
   Parse(bytes);path=Path.GetFullPath(path);string temp=Path.Combine(Path.GetDirectoryName(path),".schtool-"+Guid.NewGuid().ToString("N")+".tmp");
   try { using(var f=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){f.Write(bytes,0,bytes.Length);f.Flush(true);} if(File.Exists(path))File.Replace(temp,path,path+".bak",true);else File.Move(temp,path); }
   finally { if(File.Exists(temp))File.Delete(temp); }
  }
 }
 public static class Prs {
  sealed class Reader {
   readonly byte[] b;int p,bits,flag;
   public Reader(byte[] data){b=data;}
   public int Byte(){if(p>=b.Length)throw new InvalidDataException("PRSデータが途中で終了しています。");return b[p++];}
   public int Bit(){if(bits==0){flag=Byte();bits=8;}int v=(flag>>7)&1;flag<<=1;bits--;return v;}
  }
  public static byte[] Decode(byte[] packed,int size) {
   if(size<0||size>536870912)throw new InvalidDataException("PRSサイズが不正です。");
   var r=new Reader(packed);var output=new byte[size];int p=0;
   while(p<size) {
    if(r.Bit()==1){output[p++]=(byte)r.Byte();continue;}
    int distance,length;
    if(r.Bit()==0){length=(r.Bit()<<1|r.Bit())+2;distance=r.Byte()-256;}
    else {int v=r.Byte()<<8|r.Byte();distance=(v|unchecked((int)0xFFFF0000))>>3;length=v&7;length=length==0?r.Byte()+1:length+2;}
    if(p+distance<0||distance>=0||length>size-p)throw new InvalidDataException("PRS参照位置または展開サイズが不正です。");
    for(int j=0;j<length;j++){output[p]=output[p+distance];p++;}
   }
   return output;
  }
  sealed class Writer {
   readonly List<byte> data=new List<byte>();int flag=-1,bits;
   public void Bit(int b){if(bits==0){flag=data.Count;data.Add(0);bits=8;}bits--;data[flag]|=(byte)(b<<bits);}
   public void Byte(int b){data.Add((byte)b);}
   public byte[] Finish(){Bit(0);Bit(1);Byte(0);Byte(0);Byte(0);return data.ToArray();}
  }
  public static byte[] Encode(byte[] raw) {
   var w=new Writer();int[] head=new int[65536];for(int i=0;i<head.Length;i++)head[i]=-1;
   int[] previous=new int[raw.Length];int p=0;
   while(p<raw.Length) {
    int best=0,dist=0;
    if(p+1<raw.Length) {
     int key=raw[p]<<8|raw[p+1],candidate=head[key],attempt=0;
     while(candidate>=0&&p-candidate<=8191&&attempt++<128){int n=2,limit=Math.Min(256,raw.Length-p);while(n<limit&&raw[candidate+n]==raw[p+n])n++;if(n>best&&(n>=3||p-candidate<=256)){best=n;dist=p-candidate;if(n==limit)break;}candidate=previous[candidate];}
    }
    int used=best>=2?best:1;
    if(best<2){w.Bit(1);w.Byte(raw[p]);}
    else if(best<=5&&dist<=256){w.Bit(0);w.Bit(0);w.Bit((best-2)>>1);w.Bit((best-2)&1);w.Byte(-dist);}
    else {w.Bit(0);w.Bit(1);int value=(-dist<<3)|(best<=9?best-2:0);w.Byte(value>>8);w.Byte(value);if(best>9)w.Byte(best-1);}
    for(int j=0;j<used;j++){int q=p+j;if(q+1<raw.Length){int key=raw[q]<<8|raw[q+1];previous[q]=head[key];head[key]=q;}}
    p+=used;
   }
   return w.Finish();
  }
 }
}
