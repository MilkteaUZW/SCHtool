using System;using System.Collections.Generic;using System.ComponentModel;using System.IO;using System.Linq;using System.Runtime.InteropServices;
using BrawlLib.Internal;using BrawlLib.Internal.IO;using BrawlLib.SSBB.ResourceNodes;
namespace SCHtool {
 public class WBinNode:ResourceNode {
  WBinArchive archive;byte[] pending;
  readonly Dictionary<ResourceNode,int> slots=new Dictionary<ResourceNode,int>();
  public override bool supportsCompression{get{return false;}}
  [Category("クライマックスヒーローズW BIN"),ReadOnly(true)]public int 格納数{get{return Children.Count;}}
  [Category("クライマックスヒーローズW BIN"),ReadOnly(true)]public string 形式{get{return "リトルエンディアン / 相対オフセット / 32バイト境界";}}
  public static ResourceNode TryParse(DataSource source,ResourceNode parent){
   if(source.Length<32||source.Length>WBinArchive.Limit)return null;uint first=unchecked((uint)Marshal.ReadInt32((IntPtr)source.Address));if(first<32||first>65536||first>source.Length||(first&31)!=0)return null;
   int[] offsets;return WBinArchive.TryLayout(FpkNode.Bytes(source),out offsets)?new WBinNode():null;
  }
  public override bool OnInitialize(){int depth=0;for(var parent=Parent;parent!=null;parent=parent.Parent)if(++depth>64)throw new InvalidDataException("BINの入れ子が深すぎます。");slots.Clear();pending=null;archive=WBinArchive.Parse(FpkNode.Bytes(WorkingUncompressed));if(_name==null)_name=Path.GetFileName(_origPath)??"archive.bin";return archive.Entries.Count>0;}
  static string Extension(byte[] bytes){
   int[] offsets;if(WBinArchive.TryLayout(bytes,out offsets))return ".bin";
   if(bytes.Length>=4){uint tag=FpkArchive.Word(bytes,0);if(tag==0x62726573)return ".brres";if(tag==0x55aa382d)return ".arc";if(tag==0x0020af30)return ".tpl";if(bytes[0]==0xfe&&bytes[1]==0xff)return ".txt";}
   return ".dat";
  }
  public static ResourceNode LoadMember(ResourceNode parent,byte[] bytes,string name){
   if(bytes.Length>WBinArchive.Limit)throw new InvalidDataException("BINの内部データが大きすぎます。");
   FileMap map=bytes.Length==0?null:FileMap.FromTempFile(bytes.Length);
   try{
    DataSource source=DataSource.Empty;if(map!=null){Marshal.Copy(bytes,0,(IntPtr)map.Address,bytes.Length);source=new DataSource(map);}
    ResourceNode node;bool initialize=true;string extension=Extension(bytes);
    if(extension==".bin")node=new WBinNode();else if(extension==".brres"||extension==".arc"||extension==".tpl"){node=NodeFactory.FromSource(parent,source,false);initialize=node==null;}else node=null;
    if(node==null)node=new WBinRawNode();
    if(initialize)node.Initialize(parent,source);
    node._name=name;return node;
   }catch{if(map!=null)map.Dispose();throw;}
  }
  public override void OnPopulate(){for(int i=0;i<archive.Entries.Count;i++){var bytes=archive.Entries[i];var child=LoadMember(this,bytes,i.ToString("D4")+Extension(bytes));slots.Add(child,i);}}
  public ResourceNode ReplaceMember(ResourceNode child,byte[] bytes){
   int index;if(child==null||child.Parent!=this||!slots.TryGetValue(child,out index))throw new InvalidOperationException("BIN内の格納項目を選択してください。");
   var node=LoadMember(null,bytes,index.ToString("D4")+Extension(bytes));RemoveChild(child);InsertChild(node,index);slots.Remove(child);slots.Add(node,index);child.Dispose();return node;
  }
  static IEnumerable<PLT0Node> Palettes(ResourceNode node){var palette=node as PLT0Node;if(palette!=null&&palette.Version==3)yield return palette;foreach(var child in node.Children)foreach(var p in Palettes(child))yield return p;}
  public static byte[] NativeBytes(ResourceNode node){
   var bin=node as WBinNode;if(bin!=null)return bin.Serialize();
   var palettes=Palettes(node).ToArray();node.Rebuild();
   foreach(var palette in palettes){byte[] header=FpkNode.Bytes(palette.WorkingUncompressed);if(header.Length<64||FpkArchive.Word(header,16)!=64||header.Skip(32).Take(32).Any(b=>b!=0))throw new InvalidDataException("このv3パレットの追加データは保存できません: "+palette.Name);Marshal.WriteByte((IntPtr)palette.WorkingUncompressed.Address,8,0);Marshal.WriteByte((IntPtr)palette.WorkingUncompressed.Address,9,0);Marshal.WriteByte((IntPtr)palette.WorkingUncompressed.Address,10,0);Marshal.WriteByte((IntPtr)palette.WorkingUncompressed.Address,11,3);}
   return FpkNode.Bytes(node.WorkingSource);
  }
  public byte[] Serialize(){
   if(Children.Count!=archive.Entries.Count)throw new InvalidOperationException("BINの格納数は変更できません。既存の項目を置換してください。");
   for(int i=0;i<Children.Count;i++){int slot;if(!slots.TryGetValue(Children[i],out slot)||slot!=i)throw new InvalidOperationException("BINの格納順は変更できません。既存の項目を置換してください。");archive.Entries[i]=NativeBytes(Children[i]);}return archive.Build();
  }
  public override int OnCalculateSize(bool force){pending=Serialize();return pending.Length;}
  public override void OnRebuild(VoidPtr address,int length,bool force){if(pending==null||pending.Length!=length)pending=Serialize();Marshal.Copy(pending,0,(IntPtr)address,length);pending=null;}
  public override void Export(string path){try{byte[] bytes=Serialize();if(Parent==null){_changed=true;Merge();}WBinArchive.SaveAtomic(path,bytes,true);if(Parent==null)IsDirty=false;}catch{_changed=true;throw;}}
 }
 public class WBinRawNode:RawDataNode {
  public override bool supportsCompression{get{return false;}}
  public override bool OnInitialize(){bool result=base.OnInitialize();if(string.IsNullOrEmpty(_name)||_name=="<null>")_name=Path.GetFileName(_origPath)??"data.bin";return result;}
  // Only root .bin files use this fallback; nested unknown data is explicitly instantiated above.
  public static ResourceNode TryParse(DataSource source,ResourceNode parent){
   if(parent!=null||source.Map==null||string.IsNullOrEmpty(source.Map.FilePath)||!source.Map.FilePath.EndsWith(".bin",StringComparison.OrdinalIgnoreCase)||source.Length>WBinArchive.Limit)return null;
   if(source.Length>=4){uint tag=unchecked((uint)Marshal.ReadInt32((IntPtr)source.Address));if(tag==0x73657262||tag==0x2d38aa55||tag==0x30af2000)return null;int[] offsets;if(WBinArchive.TryLayout(FpkNode.Bytes(source),out offsets))return null;}
   return new WBinRawNode();
  }
  public void Apply(byte[] bytes){if(bytes.Length>WBinArchive.Limit)throw new InvalidDataException("BINが大きすぎます。");var map=FileMap.FromTempFile(Math.Max(1,bytes.Length));try{if(bytes.Length>0)Marshal.Copy(bytes,0,(IntPtr)map.Address,bytes.Length);ReplaceRaw(new DataSource(map).Address,bytes.Length);SignalPropertyChange();}finally{map.Dispose();}}
  public override void Export(string path){try{byte[] bytes=WBinNode.NativeBytes(this);if(Parent==null){_changed=true;Merge();}WBinArchive.SaveAtomic(path,bytes,false);if(Parent==null)IsDirty=false;}catch{_changed=true;throw;}}
 }
}
