using System;using System.IO;using System.Linq;using BrawlLib.Internal;using BrawlLib.SSBB.ResourceNodes;
namespace SCHtool {
 class MotRegressionTests {
  static int checks;
  static void Check(bool value,string message){if(!value)throw new Exception(message);checks++;}
  static MDL0Node Model(ResourceNode n){if(n is MDL0Node)return (MDL0Node)n;foreach(var c in n.Children){var m=Model(c);if(m!=null)return m;}return null;}
  static Vector3 Rotate(Vector3 v,double x,double y,double z){
   double a=v._x,b=v._y*Math.Cos(x)-v._z*Math.Sin(x),c=v._y*Math.Sin(x)+v._z*Math.Cos(x);
   double d=a*Math.Cos(y)+c*Math.Sin(y),e=-a*Math.Sin(y)+c*Math.Cos(y);
   return new Vector3((float)(d*Math.Cos(z)-b*Math.Sin(z)),(float)(d*Math.Sin(z)+b*Math.Cos(z)),(float)e);
  }
  static void Compare(MDL0Node model,int id,int kind,float[][] values,int frame,double x,double y,double z,Vector3 offset){
   var clip=new MotClip{Duration=1};clip.Tracks.Add(new MotTrack{BoneId=id,Kind=kind,Times=new[]{0f,1f},Values=values});
   var bone=MotConverter.ResolveBone(MotConverter.Bones(model),id);int matched,missing;
   using(var chr=MotConverter.Convert(clip,model,"regression",out matched,out missing)){
    model.ApplyCHR(chr,frame+1);
    foreach(var point in new[]{new Vector3(),new Vector3(1,0,0),new Vector3(0,1,0),new Vector3(0,0,1)}){
     var expected=bone.BindMatrix*(Rotate(point,x,y,z)+offset);var actual=bone.Matrix*point;
     Check(Math.Abs(expected._x-actual._x)<.00002&&Math.Abs(expected._y-actual._y)<.00002&&Math.Abs(expected._z-actual._z)<.00002,"World transform differs: id="+id+" kind="+kind+" frame="+frame+" expected="+expected+" actual="+actual);
    }
   }
   model.ApplyCHR(null,0);
  }
  static int Main(string[] args){try{
   using(var root=NodeFactory.FromFile(null,args[0])){
    var m=Model(root);var bones=MotConverter.Bones(m).ToArray();
    string[] names={"Y","X","Z","hip","waist","breast","neck","head","L_collar","L_harm","L_larm","L_hand","R_collar","R_harm","R_larm","R_hand","L_hleg","L_lleg","L_foot","R_hleg","R_lleg","R_foot"};
    for(int id=0;id<names.Length;id++)Check(MotConverter.ResolveBone(bones,id).Name==names[id],"Wrong bone ID "+id);
    Check(MotConverter.ResolveBone(bones,150).Name=="w_150L","Numbered weapon bone");
    Check(MotConverter.ResolveBone(bones,999)==null,"Unknown ID");
    Compare(m,3,1,new[]{new[]{100f,200f,300f,0f},new[]{100f,200f,300f,0f}},30,0,0,0,new Vector3(1,2,3));
    Compare(m,3,4,new[]{new[]{.3f,.4f,.5f,0f},new[]{.3f,.4f,.5f,0f}},30,.3,.4,.5,new Vector3());
    Compare(m,7,4,new[]{new[]{.3f,(float)(Math.PI/2),.5f,0f},new[]{.3f,(float)(Math.PI/2),.5f,0f}},30,.3,Math.PI/2,.5,new Vector3());
    Compare(m,3,8,new[]{new[]{1f,0f,0f,10f},new[]{0f,1f,1f,50f}},30,Math.PI/6,-Math.PI/8,Math.PI/4,new Vector3());
    Compare(m,7,8,new[]{new[]{0f,0f,-1f,23f},new[]{0f,0f,-1f,23f}},30,23*Math.PI/180,Math.PI/2,0,new Vector3());
   }
   Console.WriteLine("PASS MOT regression checks="+checks+" (SCH IDs, numbered weapons, centimetre/rest-basis translation, Euler radians, direction-roll Euler interpolation, gimbal poles)");return 0;
  }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}}
 }
}
