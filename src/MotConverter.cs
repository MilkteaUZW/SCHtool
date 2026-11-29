using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using BrawlLib.Internal;
using BrawlLib.SSBB.ResourceNodes;

namespace SCHtool {
 public static class MotConverter {
  static readonly Dictionary<int,string> Names=SuperClimaxBones.Names;

  public static IEnumerable<MDL0BoneNode> Bones(ResourceNode node){
   var b=node as MDL0BoneNode;if(b!=null)yield return b;
   foreach(var c in node.Children)foreach(var bone in Bones(c))yield return bone;
  }
  public static string BoneName(int id,MotionGame game=MotionGame.SuperClimaxHeroes){
   if(game==MotionGame.DragonKnight){string dk;return DragonKnightBones.Names.TryGetValue(id,out dk)?dk:null;}
   if(game==MotionGame.Unknown)return null;
   string name;if(Names.TryGetValue(id,out name))return name;
   return null;
  }
  public static MDL0BoneNode ResolveBone(IEnumerable<MDL0BoneNode> bones,int id,MotionGame game=MotionGame.SuperClimaxHeroes){
   if(game==MotionGame.Unknown)return null;string name=BoneName(id,game);
   var exact=bones.FirstOrDefault(b=>string.Equals(b.Name,name,StringComparison.OrdinalIgnoreCase));
   if(exact!=null)return exact;
   // Numbered weapon/accessory bones, e.g. w_150L. Reject ambiguous matches.
   var numbered=bones.Where(b=>Regex.IsMatch(b.Name,@"(?<!\d)0*"+id+@"(?!\d)")).Take(2).ToArray();
   return numbered.Length==1?numbered[0]:null;
  }

  public static CHR0Node Convert(MotClip clip,MDL0Node model,string name,out int matched,out int missing){
   MotProfiles.Require(clip.Game);
   var bones=Bones(model).ToArray();
   var animation=new CHR0Node{Name=name,FrameCount=Math.Max(1,(int)Math.Round(clip.Duration*60)+1),Loop=false};
   matched=missing=0;
   foreach(var group in clip.Tracks.GroupBy(t=>t.BoneId)){
    var bone=ResolveBone(bones,group.Key,clip.Game);
    if(bone==null){missing+=group.Count();continue;}
    var entry=animation.CreateEntry(bone.Name);matched+=group.Count();
    var bind=EulerQuaternion(bone.Rotation._x,bone.Rotation._y,bone.Rotation._z);
    // Convert direction keys to Euler curves BEFORE linear interpolation,
    // as the reference Blender importer does.
    var rotations=group.Where(t=>(t.Kind&12)!=0).ToDictionary(t=>t,t=>RotationKeys(t));
    float[] previous=null;
    for(int frame=0;frame<animation.FrameCount;frame++){
     var scale=bone.Scale;var pos=bone.Translation;
     float[] rotation={bone.Rotation._x,bone.Rotation._y,bone.Rotation._z};
     foreach(var track in group){
      var value=track.Sample(frame/60f);
      if((track.Kind&1)!=0){
       // SCH MOT distances are centimetres, MDL0 distances are metres.
       // Blender pose locations are in the bone's rest basis.
       var delta=Rotate(bind,new[]{value[0]*bone.Scale._x*.01,value[1]*bone.Scale._y*.01,value[2]*bone.Scale._z*.01});
       pos._x+=(float)delta[0];pos._y+=(float)delta[1];pos._z+=(float)delta[2];
      }
      if((track.Kind&2)!=0){scale._x*=value[0];scale._y*=value[1];scale._z*=value[2];}
      if((track.Kind&12)!=0){
       var angles=Sample(track.Times,rotations[track],frame/60f);
       rotation=QuaternionEuler(Multiply(bind,EulerQuaternion(angles[0],angles[1],angles[2])));
      }
     }
     if(previous!=null)for(int a=0;a<3;a++){while(rotation[a]-previous[a]>180)rotation[a]-=360;while(rotation[a]-previous[a]<-180)rotation[a]+=360;}
     float[] values={scale._x,scale._y,scale._z,rotation[0],rotation[1],rotation[2],pos._x,pos._y,pos._z};
     for(int a=0;a<9;a++)entry.SetKeyframe(a,frame,values[a],true);
     previous=rotation;
    }
   }
   if(matched==0){animation.Dispose();throw new InvalidDataException("モデルと対応するMOTボーンがありません。");}
   return animation;
  }
  static float[][] RotationKeys(MotTrack track){
   return track.Values.Select(v=>(track.Kind&8)!=0
    ?new[]{v[3],(float)(Math.Atan2(-v[2],Math.Sqrt((double)v[0]*v[0]+(double)v[1]*v[1]))*180/Math.PI),(float)(Math.Atan2(v[1],v[0])*180/Math.PI)}
    :new[]{(float)(v[0]*180/Math.PI),(float)(v[1]*180/Math.PI),(float)(v[2]*180/Math.PI)}).ToArray();
  }
  static float[] Sample(float[] times,float[][] values,float time){
   int i=Array.BinarySearch(times,time);if(i>=0)return values[i];i=~i;
   if(i==0)return values[0];if(i==times.Length)return values[i-1];
   float t=(time-times[i-1])/(times[i]-times[i-1]);
   return new[]{values[i-1][0]+t*(values[i][0]-values[i-1][0]),values[i-1][1]+t*(values[i][1]-values[i-1][1]),values[i-1][2]+t*(values[i][2]-values[i-1][2])};
  }
  static double[] Multiply(double[] a,double[] b){return new[]{a[3]*b[0]+a[0]*b[3]+a[1]*b[2]-a[2]*b[1],a[3]*b[1]-a[0]*b[2]+a[1]*b[3]+a[2]*b[0],a[3]*b[2]+a[0]*b[1]-a[1]*b[0]+a[2]*b[3],a[3]*b[3]-a[0]*b[0]-a[1]*b[1]-a[2]*b[2]};}
  static double[] EulerQuaternion(double x,double y,double z){
   x*=Math.PI/360;y*=Math.PI/360;z*=Math.PI/360;
   return Multiply(Multiply(new[]{0.0,0.0,Math.Sin(z),Math.Cos(z)},new[]{0.0,Math.Sin(y),0.0,Math.Cos(y)}),new[]{Math.Sin(x),0.0,0.0,Math.Cos(x)});
  }
  static double[] Rotate(double[] q,double[] v){
   var result=Multiply(Multiply(q,new[]{v[0],v[1],v[2],0.0}),new[]{-q[0],-q[1],-q[2],q[3]});
   return result.Take(3).ToArray();
  }
  static float[] QuaternionEuler(double[] q){
   double sinY=Math.Max(-1,Math.Min(1,2*(q[3]*q[1]-q[2]*q[0])));
   double y=Math.Asin(sinY),x,z;
   if(Math.Abs(sinY)>1-1e-10){z=0;x=2*Math.Atan2(q[0],q[3]);}
   else{x=Math.Atan2(2*(q[3]*q[0]+q[1]*q[2]),1-2*(q[0]*q[0]+q[1]*q[1]));z=Math.Atan2(2*(q[3]*q[2]+q[0]*q[1]),1-2*(q[1]*q[1]+q[2]*q[2]));}
   return new[]{(float)(x*180/Math.PI),(float)(y*180/Math.PI),(float)(z*180/Math.PI)};
  }
  public static MotionClipboard CapturePose(MDL0Node model,MotionGame game=MotionGame.SuperClimaxHeroes){
   MotProfiles.Require(game);
   var channels=new List<MotionChannel>();var values=new List<float[]>();var bones=Bones(model).ToArray();
   for(int id=0;id<256;id++){
    var bone=ResolveBone(bones,id,game);if(bone==null)continue;
    var bind=EulerQuaternion(bone.Rotation._x,bone.Rotation._y,bone.Rotation._z);var inverse=new[]{-bind[0],-bind[1],-bind[2],bind[3]};
    var state=bone.FrameState;var delta=Rotate(inverse,new[]{(double)state.Translate._x-bone.Translation._x,(double)state.Translate._y-bone.Translation._y,(double)state.Translate._z-bone.Translation._z});
    if(Math.Abs(bone.Scale._x)<1e-9||Math.Abs(bone.Scale._y)<1e-9||Math.Abs(bone.Scale._z)<1e-9)continue;
    var rotation=QuaternionEuler(Multiply(inverse,EulerQuaternion(state.Rotate._x,state.Rotate._y,state.Rotate._z)));
    channels.Add(new MotionChannel{Bone=id,Kind=1});values.Add(new[]{(float)(delta[0]*100/bone.Scale._x),(float)(delta[1]*100/bone.Scale._y),(float)(delta[2]*100/bone.Scale._z),0f});
    channels.Add(new MotionChannel{Bone=id,Kind=2});values.Add(new[]{state.Scale._x/bone.Scale._x,state.Scale._y/bone.Scale._y,state.Scale._z/bone.Scale._z,0f});
    channels.Add(new MotionChannel{Bone=id,Kind=4});values.Add(new[]{(float)(rotation[0]*Math.PI/180),(float)(rotation[1]*Math.PI/180),(float)(rotation[2]*Math.PI/180),0f});
   }
   var result=new MotionClipboard{Game=game,Channels=channels.ToArray()};result.Frames.Add(values.ToArray());return result;
  }
 }
}

