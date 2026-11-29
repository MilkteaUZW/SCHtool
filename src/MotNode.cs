using System;using System.IO;using System.Linq;using System.ComponentModel;using System.Runtime.InteropServices;
using BrawlLib.Internal;using BrawlLib.Internal.IO;using BrawlLib.SSBB.ResourceNodes;
namespace SCHtool {
 public class MotNode:ResourceNode {
  MotArchive archive;byte[] pending;
  [Category("SCHtool MOT")] public MotionGame Game {get{return archive.Game;}set{LoadProfile(value);SignalPropertyChange();}}
  public void LoadProfile(MotionGame game){archive.SetGame(game);foreach(var child in Children.OfType<SchmNode>())child.Game=game;}
  public override bool supportsCompression {get{return false;}}
  [Category("SCHtool MOT"),ReadOnly(true)] public int MotionCount {get{return Children.Count;}}
  public static ResourceNode TryParse(DataSource source,ResourceNode parent){
   if(parent is FpkNode)return null; // FPK uses its member's actual extension.
   if(source.Length<16)return null;byte[] h=new byte[16];Marshal.Copy((IntPtr)source.Address,h,0,16);
   if(MotArchive.U32(h,8)!=16||MotArchive.U32(h,12)!=source.Length)return null;
   try{MotArchive.Parse(FpkNode.Bytes(source));return new MotNode();}catch(InvalidDataException){return null;}catch(OverflowException){return null;}
  }
  public override bool OnInitialize(){byte[] bytes=FpkNode.Bytes(WorkingUncompressed);archive=MotArchive.Parse(bytes,MotProfiles.Read(_origPath,bytes));if(archive.Game==MotionGame.Unknown&&Parent is FpkNode)archive.SetGame(((FpkNode)Parent).Game);if(_name==null)_name=Path.GetFileName(_origPath)??"motion.mot";return archive.Entries.Count>0;}
  public override void OnPopulate(){foreach(var entry in archive.Entries){var node=SchmNode.Create(entry.Bytes,entry.Id,archive.Game);AddChild(node,false);}}
  public byte[] Serialize(){var nodes=Children.ToArray();archive.Entries.Clear();foreach(var node in nodes){var child=node as SchmNode;if(child==null)throw new InvalidDataException("MOT内部にはSCHMだけを追加できます。");archive.Entries.Add(new SchmData{Id=child.MotionId,Game=child.Game,Bytes=child.Serialize()});}return archive.Build();}
  public void Apply(byte[] bytes){var parsed=MotArchive.Parse(bytes,archive.Game);var old=Children.ToArray();foreach(var child in old){RemoveChild(child);child.Dispose();}archive=parsed;foreach(var e in parsed.Entries)AddChild(SchmNode.Create(e.Bytes,e.Id,archive.Game));SignalPropertyChange();}
  public override int OnCalculateSize(bool force){pending=Serialize();return pending.Length;}
  public override void OnRebuild(VoidPtr address,int length,bool force){if(pending==null||pending.Length!=length)pending=Serialize();Marshal.Copy(pending,0,(IntPtr)address,length);pending=null;}
  public override void Export(string path){byte[] raw=Serialize();if(Parent==null){IsDirty=true;Merge();MotArchive.Save(path,raw,false);IsDirty=false;}else MotArchive.Save(path,raw,false);MotProfiles.SaveSidecar(path,raw,Game);}
 }
 public class SchmNode:ResourceNode {
  byte[] raw;int motionId;
  [Category("SCHtool SCHM")] public MotionGame Game {get;set;}
  public override bool supportsCompression {get{return false;}}
  [Category("SCHtool SCHM")] public int MotionId {get{return motionId;}set{if(value<0||value>65535)throw new ArgumentOutOfRangeException("value");motionId=value;_name=value.ToString("X4")+".schm";SignalPropertyChange();}}
  [Category("SCHtool SCHM"),ReadOnly(true)] public float Duration {get{return MotArchive.F32(raw,12);}}
  [Category("SCHtool SCHM"),ReadOnly(true)] public int TrackCount {get{return MotArchive.U16(raw,2);}}
  public static SchmNode Create(byte[] bytes,int id,MotionGame game=MotionGame.SuperClimaxHeroes){var map=FileMap.FromTempFile(bytes.Length);try{Marshal.Copy(bytes,0,(IntPtr)map.Address,bytes.Length);var n=new SchmNode();n.Initialize(null,new DataSource(map));n.motionId=id;n.Game=game;n._name=id.ToString("X4")+".schm";return n;}catch{map.Dispose();throw;}}
  public static ResourceNode TryParse(DataSource source,ResourceNode parent){if(parent is FpkNode||source.Length<16)return null;byte[] h=new byte[16];Marshal.Copy((IntPtr)source.Address,h,0,16);if(MotArchive.U32(h,4)!=16||MotArchive.U32(h,0)>65535)return null;try{MotArchive.ReadClip(FpkNode.Bytes(source),0);return new SchmNode();}catch(InvalidDataException){return null;}catch(OverflowException){return null;}}
  public override bool OnInitialize(){raw=FpkNode.Bytes(WorkingUncompressed);MotArchive.ReadClip(raw,0);Game=MotProfiles.Read(_origPath,raw);if(Game==MotionGame.Unknown&&Parent is MotNode)Game=((MotNode)Parent).Game;if(Game==MotionGame.Unknown&&Parent is FpkNode)Game=((FpkNode)Parent).Game;if(_name==null)_name=Path.GetFileName(_origPath)??"0000.schm";return false;}
  public byte[] Serialize(){return (byte[])raw.Clone();}
  public void Apply(byte[] bytes){MotArchive.ReadClip(bytes,motionId);raw=(byte[])bytes.Clone();SignalPropertyChange();}
  public override int OnCalculateSize(bool force){return raw.Length;}
  public override void OnRebuild(VoidPtr address,int length,bool force){Marshal.Copy(raw,0,(IntPtr)address,length);}
  public override void Export(string path){byte[] bytes=Serialize();if(Parent==null){IsDirty=true;Merge();MotArchive.Save(path,bytes,true);IsDirty=false;}else MotArchive.Save(path,bytes,true);MotProfiles.SaveSidecar(path,bytes,Game);}
 }
}
