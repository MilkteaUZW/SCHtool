using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using BrawlLib.Internal;
using BrawlLib.Internal.IO;
using BrawlLib.SSBB.ResourceNodes;

namespace SCHtool {
 public class FpkNode : ResourceNode {
  sealed class Original { public FpkEntry Entry;public byte[] Raw; }
  readonly Dictionary<ResourceNode,Original> originals=new Dictionary<ResourceNode,Original>();
  FpkArchive archive;byte[] originalBytes,pending;
  [Category("SCHtool FPK"),ReadOnly(true)] public MotionGame Game {get;private set;}
  public override bool supportsCompression { get {return false;} }
  public override void Dispose() {
   // Program.Close disposes the archive before MainForm.Reset clears selection.
   // Release property/hex/model controls while their mapped data is still alive.
   foreach(var main in System.Windows.Forms.Application.OpenForms.OfType<BrawlCrate.UI.MainForm>().ToArray())
    if(main.RootNode!=null&&Object.ReferenceEquals(main.RootNode.Resource,this))main.resourceTree.SelectedNode=null;
   base.Dispose();
  }
  [Category("SCHtool FPK"), ReadOnly(true)]
  public int MemberCount {get{return Children.Count;}}
  public static ResourceNode TryParse(DataSource source, ResourceNode parent) {
   if(source.Length<16)return null;byte[] header=new byte[16];Marshal.Copy((IntPtr)source.Address,header,0,16);
   if(FpkArchive.Word(header,0)>0xFFFF || FpkArchive.Word(header,8)!=16 || FpkArchive.Word(header,12)!=source.Length || FpkArchive.Word(header,4)>(source.Length-16)/48)return null;
   // Some SEQ payloads share the same first four words. Validate the directory
   // before claiming the format so they remain editable as raw data.
   try{FpkArchive.Parse(Bytes(source));return new FpkNode();}catch(InvalidDataException){return null;}
  }
  public static byte[] Bytes(DataSource source) {byte[] bytes=new byte[source.Length];if(bytes.Length>0)Marshal.Copy((IntPtr)source.Address,bytes,0,bytes.Length);return bytes;}
  public override bool OnInitialize() {
   originals.Clear();pending=null;originalBytes=Bytes(WorkingUncompressed);archive=FpkArchive.Parse(originalBytes);
   Game=MotProfiles.DetectPaths(archive.Entries.Select(e=>e.Name));
   if(_name==null)_name=Path.GetFileName(_origPath)??"archive.fpk";
   return archive.Entries.Count>0;
  }
  static ResourceNode LoadMember(ResourceNode parent,byte[] raw,string name) {
   if(raw.Length==0){var empty=new FpkRawNode(name);empty.Initialize(parent,DataSource.Empty);return empty;}
   FileMap map=FileMap.FromTempFile(raw.Length);
   try {
    Marshal.Copy(raw,0,(IntPtr)map.Address,raw.Length);var source=new DataSource(map);
    ResourceNode child;
    if(name.EndsWith(".mot",StringComparison.OrdinalIgnoreCase)){MotArchive.Parse(raw);child=new MotNode();child.Initialize(parent,source);}
    else if(name.EndsWith(".schm",StringComparison.OrdinalIgnoreCase)){MotArchive.ReadClip(raw,0);child=new SchmNode();child.Initialize(parent,source);}
    else child=NodeFactory.FromSource(parent,source,false);
    if(child==null){child=new FpkRawNode(name);child.Initialize(parent,source);}
    // The archive path is a label, not a change to the embedded BRRES.
    child._name=name;return child;
   } catch {map.Dispose();throw;}
  }
  public override void OnPopulate() {
   foreach(var entry in archive.Entries){byte[] raw=entry.Read();var child=LoadMember(this,raw,entry.Name);originals.Add(child,new Original{Entry=entry,Raw=raw});}
  }
  public ResourceNode Import(string name,byte[] raw) {
   FpkArchive.CheckName(name);if(Children.Any(c=>c.Name.Replace('\\','/').Equals(name.Replace('\\','/'),StringComparison.OrdinalIgnoreCase)))throw new InvalidDataException("名前が重複しています。");
   var node=LoadMember(null,raw,name);AddChild(node);return node;
  }
  public ResourceNode ReplaceMember(ResourceNode child,byte[] raw) {
   if(child.Parent!=this)throw new InvalidOperationException("FPK直下のファイルを選択してください。");
   var node=LoadMember(null,raw,child.Name);Original old;if(originals.TryGetValue(child,out old))originals[node]=old;
   int index=Children.IndexOf(child);RemoveChild(child);InsertChild(node,index);child.Dispose();return node;
  }
  public byte[] Serialize() {
   var result=new FpkArchive();bool same=Children.Count==archive.Entries.Count;int index=0;
   foreach(ResourceNode child in Children) {
    Original old;originals.TryGetValue(child,out old);
    // v0.40a's palette writer emits a v1 tag even for a v3 palette. The game
    // uses v3 with the same 0x40-byte header when there is no user data.
    var palettes=PaletteV3(child).ToArray();child.Rebuild();
    foreach(var palette in palettes){byte[] header=Bytes(palette.WorkingUncompressed);if(header.Length<64||FpkArchive.Word(header,16)!=64||header.Skip(32).Take(32).Any(b=>b!=0))throw new InvalidDataException("このv3パレットの追加データは保存できません: "+palette.Name);Marshal.WriteByte((IntPtr)palette.WorkingUncompressed.Address,8,0);Marshal.WriteByte((IntPtr)palette.WorkingUncompressed.Address,9,0);Marshal.WriteByte((IntPtr)palette.WorkingUncompressed.Address,10,0);Marshal.WriteByte((IntPtr)palette.WorkingUncompressed.Address,11,3);}
    byte[] raw=Bytes(child.WorkingSource);FpkEntry entry;
    if(old!=null && raw.SequenceEqual(old.Raw))entry=new FpkEntry{Name=child.Name,Attribute=old.Entry.Attribute,Packed=old.Entry.Packed,RawSize=old.Entry.RawSize};
    else entry=FpkArchive.Create(child.Name,raw,old==null?0:old.Entry.Attribute);
    if(old==null||index>=archive.Entries.Count||!Object.ReferenceEquals(old.Entry,archive.Entries[index])||entry.Name!=old.Entry.Name||!Object.ReferenceEquals(entry.Packed,old.Entry.Packed))same=false;
    result.Entries.Add(entry);index++;
   }
   return same?(byte[])originalBytes.Clone():result.Build();
  }
  static IEnumerable<PLT0Node> PaletteV3(ResourceNode node){var p=node as PLT0Node;if(p!=null&&p.Version==3)yield return p;foreach(var child in node.Children)foreach(var palette in PaletteV3(child))yield return palette;}
  public override int OnCalculateSize(bool force) {pending=Serialize();return pending.Length;}
  public override void OnRebuild(VoidPtr address,int length,bool force) {if(pending==null||pending.Length!=length)pending=Serialize();Marshal.Copy(pending,0,(IntPtr)address,length);pending=null;}
  public override void Export(string path) {
   // Merge closes the original mapped FPK before an atomic replacement on Windows.
   byte[] bytes=Serialize();IsDirty=true;Merge();FpkArchive.SaveAtomic(path,bytes);IsDirty=false;
  }
 }
 public class FpkRawNode : RawDataNode {
  public FpkRawNode():base(){}public FpkRawNode(string name):base(name){}
  public override bool supportsCompression {get{return false;}}
 }
}
