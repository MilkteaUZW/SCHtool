using System;using System.Collections.Generic;using System.IO;using System.Linq;
namespace SCHtool {
 // Climax Heroes W: little-endian relative offsets, an EOF sentinel, 0x20 alignment.
 // There is no magic or filename table. Validate the complete directory before claiming it.
 public sealed class WBinArchive {
  public const int Limit=134217728;
  public readonly List<byte[]> Entries=new List<byte[]>();
  readonly byte[] original,header;readonly List<byte[]> baseline=new List<byte[]>();
  WBinArchive(byte[] bytes,int[] offsets){original=(byte[])bytes.Clone();header=new byte[offsets[0]];Buffer.BlockCopy(bytes,0,header,0,header.Length);for(int i=0;i<offsets.Length-1;i++){byte[] data=new byte[offsets[i+1]-offsets[i]];Buffer.BlockCopy(bytes,offsets[i],data,0,data.Length);Entries.Add(data);baseline.Add((byte[])data.Clone());}}
  public int HeaderSize{get{return header.Length;}}
  public static uint Read32(byte[] bytes,int offset){return (uint)(bytes[offset]|bytes[offset+1]<<8|bytes[offset+2]<<16|bytes[offset+3]<<24);}
  public static void Write32(byte[] bytes,int offset,uint value){for(int i=0;i<4;i++)bytes[offset+i]=(byte)(value>>(i*8));}
  public static bool TryLayout(byte[] bytes,out int[] offsets){
   offsets=null;if(bytes==null||bytes.Length<32||bytes.Length>Limit)return false;
   uint first=Read32(bytes,0);if(first<32||first>65536||first>bytes.Length||(first&31)!=0)return false;
   var list=new List<int>();uint previous=first;
   for(int p=0;p<first;p+=4){uint offset=Read32(bytes,p);
    if(offset==0){if(list.Count==0||previous!=bytes.Length)return false;for(int q=p+4;q<first;q++)if(bytes[q]!=0)return false;offsets=list.ToArray();return true;}
    if(offset<first||offset<previous||offset>bytes.Length||(offset&31)!=0)return false;list.Add((int)offset);previous=offset;
   }if(previous!=bytes.Length)return false;offsets=list.ToArray();return true;
  }
  public static WBinArchive Parse(byte[] bytes){int[] offsets;if(!TryLayout(bytes,out offsets))throw new InvalidDataException("クライマックスヒーローズWの格納型BINではありません。オフセット表・終端・32バイト境界を確認してください。");return new WBinArchive(bytes,offsets);}
  public byte[] Build(){
   if(Entries.Count!=baseline.Count)throw new InvalidOperationException("BIN内の項目数は変更できません。既存の項目を置換してください。");
   bool same=true;long length=header.Length;foreach(var bytes in Entries){if(bytes==null)throw new InvalidDataException("BINの内部データがありません。");length+=((long)bytes.Length+31)&~31L;}if(length>Limit)throw new InvalidDataException("BINが保存可能なサイズを超えています。");
   for(int i=0;i<Entries.Count;i++)if(!Entries[i].SequenceEqual(baseline[i]))same=false;if(same)return (byte[])original.Clone();
   byte[] result=new byte[(int)length];Buffer.BlockCopy(header,0,result,0,header.Length);int position=header.Length;
   for(int i=0;i<Entries.Count;i++){Write32(result,i*4,(uint)position);Buffer.BlockCopy(Entries[i],0,result,position,Entries[i].Length);position=(position+Entries[i].Length+31)&~31;}
   Write32(result,Entries.Count*4,(uint)position);Parse(result);return result;
  }
  public static void SaveAtomic(string path,byte[] bytes,bool container){
   if(bytes==null||bytes.Length>Limit)throw new InvalidDataException("BINのサイズが不正です。");if(container)Parse(bytes);
   path=Path.GetFullPath(path);string temp=Path.Combine(Path.GetDirectoryName(path),".schtool-wbin-"+Guid.NewGuid().ToString("N")+".tmp");
   try{using(var file=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){file.Write(bytes,0,bytes.Length);file.Flush(true);}if(File.Exists(path))File.Replace(temp,path,path+".bak",true);else File.Move(temp,path);}finally{if(File.Exists(temp))File.Delete(temp);}
  }
 }
}
