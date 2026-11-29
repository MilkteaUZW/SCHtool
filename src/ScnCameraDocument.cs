using System;using System.IO;using System.Linq;using System.Collections.Generic;
using System.Runtime.InteropServices;using BrawlLib.Internal.IO;using BrawlLib.SSBB.ResourceNodes;
namespace SCHtool {
 public sealed class ScnCameraDocument:IDisposable {
  public SCN0Node Scene {get;private set;}public bool Dirty {get;private set;}
  readonly List<byte[]> undo=new List<byte[]>(),redo=new List<byte[]>();
  public ScnCameraDocument(SCN0Node source){Scene=Read(Bytes(source));}
  public static byte[] Bytes(SCN0Node source){string path=Path.Combine(Path.GetTempPath(),"SCHtool-camera-"+Guid.NewGuid()+".scn0");try{source.Export(path);return File.ReadAllBytes(path);}finally{if(File.Exists(path))File.Delete(path);}}
  public static SCN0Node Read(byte[] bytes){if(bytes.Length<32||bytes.Length>32*1024*1024||bytes[0]!=83||bytes[1]!=67||bytes[2]!=78||bytes[3]!=48)throw new InvalidDataException("SCN0のデータが不正です。");var map=FileMap.FromTempFile(bytes.Length);Marshal.Copy(bytes,0,(IntPtr)map.Address,bytes.Length);var node=new SCN0Node();try{node.Initialize(null,new DataSource(map));foreach(var c in Cameras(node)){var ignored=c.KeyArrays;}return node;}catch{node.Dispose();throw;}}
  public static SCN0CameraNode[] Cameras(SCN0Node scene){var populated=scene.Children.Count;return scene.CameraGroup==null?new SCN0CameraNode[0]:scene.CameraGroup.Children.OfType<SCN0CameraNode>().ToArray();}
  public SCN0CameraNode Camera(int index){var cameras=Cameras(Scene);if(index<0||index>=cameras.Length)throw new InvalidDataException("カメラを選択してください。");return cameras[index];}
  public float[] Values(int camera,int frame){CheckFrame(frame);var c=Camera(camera);return Enumerable.Range(0,15).Select(i=>c.GetFrameValue((CameraKeyframeMode)i,frame)).ToArray();}
  void CheckFrame(int frame){if(frame<0||frame>=Scene.FrameCount)throw new ArgumentOutOfRangeException("frame");}
  static void Validate(float[] values,BrawlLib.Wii.Graphics.ProjectionType projection){if(values==null||values.Length!=15||values.Any(v=>float.IsNaN(v)||float.IsInfinity(v)))throw new InvalidDataException("カメラの値は15項目の有限な数値で指定してください。");if(values[3]<=0||values[4]<=0||values[5]<=values[4]||(projection==BrawlLib.Wii.Graphics.ProjectionType.Perspective&&(values[13]<=0||values[13]>=180))||(projection==BrawlLib.Wii.Graphics.ProjectionType.Orthographic&&values[14]<=0))throw new InvalidDataException("アスペクト比・Near・Heightは正数、FarはNearより大きく、FOVは0より大きく180未満で指定してください。");}
  void Snapshot(){undo.Add(Bytes(Scene));while(undo.Count>30||undo.Sum(b=>(long)b.Length)>64*1024*1024)undo.RemoveAt(0);redo.Clear();}
  public void Edit(int camera,int frame,float[] values,bool[] keys,float[] tangents){CheckFrame(frame);Validate(values,Camera(camera).ProjectionType);if(keys==null||keys.Length!=15||tangents==null||tangents.Length!=15||tangents.Any(v=>float.IsNaN(v)||float.IsInfinity(v)))throw new InvalidDataException("キーと接線の指定が不正です。");var c=Camera(camera);Snapshot();for(int i=0;i<15;i++){if(keys[i]){var key=c.KeyArrays[i].SetFrameValue(frame,values[i],false);key._tangent=tangents[i];}else c.KeyArrays[i].Remove(frame);}c.SignalPropertyChange();Dirty=true;}
  public void Paste(int camera,int frame,float[] values){Edit(camera,frame,values,Enumerable.Repeat(true,15).ToArray(),new float[15]);}
  public void Resize(int frames){if(frames<1||frames>36001)throw new InvalidDataException("フレーム数は1～36001です。");Snapshot();Scene.FrameCount=frames;Scene.SignalPropertyChange();Dirty=true;}
  public void SetCameraType(int camera,BrawlLib.SSBB.Types.SCN0CameraType type,BrawlLib.Wii.Graphics.ProjectionType projection){Validate(Values(camera,0),projection);Snapshot();Camera(camera).Type=type;Camera(camera).ProjectionType=projection;Dirty=true;}
  public bool Undo(){return Restore(undo,redo);}public bool Redo(){return Restore(redo,undo);}
  bool Restore(List<byte[]> from,List<byte[]> to){if(from.Count==0)return false;var next=Read(from[from.Count-1]);to.Add(Bytes(Scene));from.RemoveAt(from.Count-1);Scene.Dispose();Scene=next;Dirty=true;return true;}
  public void Saved(){Dirty=false;}
  public void Save(string path){var bytes=Bytes(Scene);using(var check=Read(bytes)){if(check.FrameCount!=Scene.FrameCount)throw new InvalidDataException("SCN0保存時の検証に失敗しました。");}Atomic(path,bytes);Saved();}
  public static void Atomic(string path,byte[] bytes){path=Path.GetFullPath(path);string temp=Path.Combine(Path.GetDirectoryName(path),".schtool-camera-"+Guid.NewGuid()+".tmp");try{using(var f=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){f.Write(bytes,0,bytes.Length);f.Flush(true);}if(File.Exists(path))File.Replace(temp,path,path+".bak",true);else File.Move(temp,path);}finally{if(File.Exists(temp))File.Delete(temp);}}
  public void Dispose(){if(Scene!=null){Scene.Dispose();Scene=null;}}
 }
}



