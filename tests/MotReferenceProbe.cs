using System;using System.IO;using System.Linq;using System.Collections.Generic;using System.Web.Script.Serialization;
using BrawlLib.SSBB.ResourceNodes;using BrawlLib.Internal;
namespace SCHtool {
 class MotReferenceProbe {
  static MDL0Node Model(ResourceNode n){if(n is MDL0Node)return (MDL0Node)n;foreach(var c in n.Children){var m=Model(c);if(m!=null)return m;}return null;}
  static float[] V(Vector3 v){return new[]{v._x,v._y,v._z};}
  static float[][] Points(Matrix m){return new[]{V(m*new Vector3()),V(m*new Vector3(1,0,0)),V(m*new Vector3(0,1,0)),V(m*new Vector3(0,0,1))};}
  static int Main(string[] args){try{
   using(var root=NodeFactory.FromFile(null,args[0])){
    var model=Model(root);var bones=MotConverter.Bones(model).ToArray();
    var skeleton=bones.Select(b=>new{name=b.Name,parent=b.Parent is MDL0BoneNode?b.Parent.Name:null,rotation=V(b.Rotation),position=V(b.Translation),scale=V(b.Scale)}).ToArray();
    var clips=MotMotion.Parse(File.ReadAllBytes(args[1])).Clips;var samples=new List<object>();
    foreach(var clip in clips.Where(c=>c.Id<3)){
     int matched,missing;using(var chr=MotConverter.Convert(clip,model,"reference",out matched,out missing)){
      foreach(int frame in new[]{0,1,7,23,61,chr.FrameCount-1}.Distinct().Where(f=>f<chr.FrameCount)){
       model.ApplyCHR(chr,frame+1);
       samples.Add(new{clip=clip.Id,frame=frame,bones=bones.Select(b=>new{name=b.Name,points=Points(b.Matrix)}).ToArray()});
      }
     }
    }
    File.WriteAllText(args[2],new JavaScriptSerializer{MaxJsonLength=int.MaxValue}.Serialize(new{skeleton=skeleton,samples=samples}));
   }
   return 0;
  }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}}
 }
}
