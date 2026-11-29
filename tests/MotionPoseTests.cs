using System;using System.IO;using System.Linq;using BrawlLib.Internal;using BrawlLib.SSBB.ResourceNodes;
namespace SCHtool {class MotionPoseTests {
 static int checks;static double maximum;
 static MDL0Node Model(ResourceNode n){if(n is MDL0Node)return (MDL0Node)n;foreach(var child in n.Children){var m=Model(child);if(m!=null)return m;}return null;}
 static Vector3[] Points(MDL0Node model){return MotConverter.Bones(model).SelectMany(b=>new[]{b.Matrix*new Vector3(),b.Matrix*new Vector3(1,0,0),b.Matrix*new Vector3(0,1,0),b.Matrix*new Vector3(0,0,1)}).ToArray();}
 static void Compare(Vector3[] a,Vector3[] b,string label){for(int i=0;i<a.Length;i++){double d=Math.Max(Math.Abs(a[i]._x-b[i]._x),Math.Max(Math.Abs(a[i]._y-b[i]._y),Math.Abs(a[i]._z-b[i]._z)));maximum=Math.Max(maximum,d);if(d>.00003)throw new Exception(label+" world pose differs: "+d);checks++;}}
 static int Main(string[] args){try{using(var root=NodeFactory.FromFile(null,args[0])){var model=Model(root);var entry=MotArchive.Parse(File.ReadAllBytes(args[1])).Entries[0];var timeline=new MotionTimeline(entry.Bytes,entry.Game);int a,b;
  using(var before=MotConverter.Convert(entry.Read(),model,"before",out a,out b))using(var after=MotConverter.Convert(MotArchive.ReadClip(timeline.Build(),entry.Id,entry.Game),model,"after",out a,out b)){
   foreach(int f in new[]{0,1,7,20,41,timeline.Frames.Count-1}.Where(f=>f<timeline.Frames.Count)){model.ApplyCHR(before,f+1);var points=Points(model);model.ApplyCHR(after,f+1);Compare(points,Points(model),"Dense SCHM save/reopen");}
   model.ApplyCHR(before,21);var pose=Points(model);var clip=MotConverter.CapturePose(model,entry.Game);var capture=new MotionTimeline(MotionTimeline.New(1),entry.Game);capture.Paste(0,clip,true);using(var chr=MotConverter.Convert(MotArchive.ReadClip(capture.Build(),0,entry.Game),model,"captured",out a,out b)){model.ApplyCHR(chr,1);Compare(pose,Points(model),"Viewer pose import");}
   int end=timeline.Frames.Count-1;timeline.Retime(0,end,2);using(var chr=MotConverter.Convert(MotArchive.ReadClip(timeline.Build(),0,entry.Game),model,"speed",out a,out b)){foreach(int f in new[]{0,timeline.Frames.Count-1}){model.ApplyCHR(before,f==0?1:end+1);var points=Points(model);model.ApplyCHR(chr,f+1);Compare(points,Points(model),"Saved 2x speed endpoints");}}
  }
 }Console.WriteLine("PASS saved SCHM / capture / speed world-pose checks="+checks+" maxError="+maximum);return 0;}catch(Exception ex){Console.Error.WriteLine(ex);return 1;}}
}}
