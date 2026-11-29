using System;using System.Collections.Generic;using System.IO;using System.Linq;
using BrawlLib.Internal;using BrawlLib.SSBB.ResourceNodes;
namespace SCHtool {
 public sealed class WChr0Options {
  public double SourceFps=60,TranslationScale=0; // zero = median anatomical segment ratio
  public readonly Dictionary<string,string> BoneMap=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
 }
 public sealed class WChr0Result:IDisposable {
  public CHR0Node Animation;public double TranslationScale;public int MappedBones;public string[] UnmappedBones;public Dictionary<string,string> BoneMap;
  public void Dispose(){if(Animation!=null)Animation.Dispose();}
 }
 public static class WChr0Retarget {
  static readonly Dictionary<string,string[]> aliases=new Dictionary<string,string[]>(StringComparer.OrdinalIgnoreCase){
   {"hip",new[]{"hips","hip","pelvis","Bip01 Pelvis"}}, {"waist",new[]{"spine1","waist","spine"}}, {"breast",new[]{"spine3","breast","spine2"}},
   {"neck",new[]{"neck"}}, {"head",new[]{"head"}}, {"ago",new[]{"jaw","ago"}},
   {"L_collar",new[]{"LeftShoulder","L_collar"}},{"R_collar",new[]{"RightShoulder","R_collar"}},
   {"L_harm",new[]{"LeftArm","L_harm"}},{"R_harm",new[]{"RightArm","R_harm"}},
   {"L_larm",new[]{"LeftForearm","L_larm"}},{"R_larm",new[]{"RightForearm","R_larm"}},
   {"L_hand",new[]{"LeftHand","L_hand"}},{"R_hand",new[]{"RightHand","R_hand"}},
   {"L_hleg",new[]{"LeftUpLeg","L_hleg"}},{"R_hleg",new[]{"RightUpLeg","R_hleg"}},
   {"L_lleg",new[]{"LeftLeg","L_lleg"}},{"R_lleg",new[]{"RightLeg","R_lleg"}},
   {"L_foot",new[]{"LeftFoot","L_foot"}},{"R_foot",new[]{"RightFoot","R_foot"}},
   {"L_toe",new[]{"LeftToeBase","L_toe"}},{"R_toe",new[]{"RightToeBase","R_toe"}},
   {"w_150L",new[]{"_ITEM_L","w_150L"}},{"w_160R",new[]{"_ITEM_R","w_160R"}}
  };
  public static Dictionary<string,string> Mapping(MDL0Node source,MDL0Node target,WChr0Options options){
   var sources=MotConverter.Bones(source).GroupBy(b=>b.Name,StringComparer.OrdinalIgnoreCase).Where(g=>g.Count()==1).ToDictionary(g=>g.Key,g=>g.Single(),StringComparer.OrdinalIgnoreCase);
   var result=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
   var known=new HashSet<string>(SuperClimaxBones.Names.Values,StringComparer.OrdinalIgnoreCase);
   foreach(var bone in MotConverter.Bones(target)){
    string name;if(options.BoneMap.TryGetValue(bone.Name,out name)){if(string.IsNullOrWhiteSpace(name))continue;if(!sources.ContainsKey(name))throw new InvalidDataException("変換元ボーンがありません: "+name);result[bone.Name]=sources[name].Name;continue;}
    if(!known.Contains(bone.Name)&&!bone.Name.StartsWith("w_",StringComparison.OrdinalIgnoreCase))continue;
    if(sources.ContainsKey("hip")&&sources.ContainsKey(bone.Name)){result[bone.Name]=sources[bone.Name].Name;continue;}
    string key=bone.Name.EndsWith("EX",StringComparison.OrdinalIgnoreCase)?bone.Name.Substring(0,bone.Name.Length-2):bone.Name;string[] names;
    if(!aliases.TryGetValue(key,out names))names=new[]{key};
    foreach(string candidate in names)if(sources.ContainsKey(candidate)){result[bone.Name]=sources[candidate].Name;break;}
   }return result;
  }
  public static bool Humanoid(MDL0Node model){var names=new HashSet<string>(MotConverter.Bones(model).Select(b=>b.Name),StringComparer.OrdinalIgnoreCase);return names.Contains("hips")||names.Contains("hip")||names.Contains("Bip01 Pelvis");}
  public static bool SuperClimax(MDL0Node model){var names=new HashSet<string>(MotConverter.Bones(model).Select(b=>b.Name),StringComparer.OrdinalIgnoreCase);return names.Contains("hip")&&names.Contains("L_harm")&&names.Contains("R_harm");}
  internal struct Q {
   public double X,Y,Z,W;public Q(double x,double y,double z,double w){X=x;Y=y;Z=z;W=w;}
   public static Q Identity{get{return new Q(0,0,0,1);}}
   public Q Inverse(){return new Q(-X,-Y,-Z,W);}
   public static Q operator *(Q a,Q b){return new Q(a.W*b.X+a.X*b.W+a.Y*b.Z-a.Z*b.Y,a.W*b.Y-a.X*b.Z+a.Y*b.W+a.Z*b.X,a.W*b.Z+a.X*b.Y-a.Y*b.X+a.Z*b.W,a.W*b.W-a.X*b.X-a.Y*b.Y-a.Z*b.Z);}
   public static Q Euler(Vector3 r){double x=r._x*Math.PI/360,y=r._y*Math.PI/360,z=r._z*Math.PI/360;return new Q(0,0,Math.Sin(z),Math.Cos(z))*new Q(0,Math.Sin(y),0,Math.Cos(y))*new Q(Math.Sin(x),0,0,Math.Cos(x));}
   public Vector3 Rotate(Vector3 v){var r=this*new Q(v._x,v._y,v._z,0)*Inverse();return new Vector3((float)r.X,(float)r.Y,(float)r.Z);}
   public Vector3 Angles(){double s=Math.Max(-1,Math.Min(1,2*(W*Y-Z*X))),y=Math.Asin(s),x,z;if(Math.Abs(s)>1-1e-10){z=0;x=2*Math.Atan2(X,W);}else{x=Math.Atan2(2*(W*X+Y*Z),1-2*(X*X+Y*Y));z=Math.Atan2(2*(W*Z+X*Y),1-2*(Y*Y+Z*Z));}return new Vector3((float)(x*180/Math.PI),(float)(y*180/Math.PI),(float)(z*180/Math.PI));}
  }
  internal sealed class Pose {public Q Rotation;public Vector3 Position,Scale;}
  internal static Vector3 Mul(Vector3 a,Vector3 b){return new Vector3(a._x*b._x,a._y*b._y,a._z*b._z);}
  internal static Vector3 Div(Vector3 a,Vector3 b){if(Math.Abs(b._x)<1e-8||Math.Abs(b._y)<1e-8||Math.Abs(b._z)<1e-8)throw new InvalidDataException("ゼロスケールの骨格は変換できません。");return new Vector3(a._x/b._x,a._y/b._y,a._z/b._z);}
  internal static Dictionary<MDL0BoneNode,Pose> Poses(MDL0BoneNode[] bones,bool bind){var result=new Dictionary<MDL0BoneNode,Pose>();foreach(var bone in bones){Pose parent;var p=bone.Parent as MDL0BoneNode;if(p==null||!result.TryGetValue(p,out parent))parent=new Pose{Rotation=Q.Identity,Position=new Vector3(),Scale=new Vector3(1,1,1)};var s=bind?bone.Scale:bone.FrameState.Scale;var r=bind?bone.Rotation:bone.FrameState.Rotate;var t=bind?bone.Translation:bone.FrameState.Translate;result[bone]=new Pose{Rotation=parent.Rotation*Q.Euler(r),Position=parent.Position+parent.Rotation.Rotate(Mul(parent.Scale,t)),Scale=Mul(parent.Scale,s)};}return result;}
  public static double AutoScale(MDL0Node source,MDL0Node target,Dictionary<string,string> map){
   var sb=MotConverter.Bones(source).ToArray();var tb=MotConverter.Bones(target).ToArray();var sp=Poses(sb,true);var tp=Poses(tb,true);var sn=sb.ToDictionary(b=>b.Name,StringComparer.OrdinalIgnoreCase);var tn=tb.ToDictionary(b=>b.Name,StringComparer.OrdinalIgnoreCase);var ratios=new List<double>();
   foreach(var pair in new[]{new[]{"L_hleg","L_lleg"},new[]{"R_hleg","R_lleg"},new[]{"L_lleg","L_foot"},new[]{"R_lleg","R_foot"},new[]{"L_harm","L_larm"},new[]{"R_harm","R_larm"},new[]{"L_larm","L_hand"},new[]{"R_larm","R_hand"}}){string a,b;if(!map.TryGetValue(pair[0],out a)||!map.TryGetValue(pair[1],out b))continue;double sl=Length(sp[sn[a]].Position-sp[sn[b]].Position),tl=Length(tp[tn[pair[0]]].Position-tp[tn[pair[1]]].Position);if(sl>1e-7&&tl>1e-7)ratios.Add(tl/sl);}
   if(ratios.Count<2)throw new InvalidDataException("体格の倍率を自動判定できません。移動倍率を手動指定してください。");ratios.Sort();return ratios.Count%2!=0?ratios[ratios.Count/2]:(ratios[ratios.Count/2-1]+ratios[ratios.Count/2])/2;
  }
  static double Length(Vector3 v){return Math.Sqrt((double)v._x*v._x+(double)v._y*v._y+(double)v._z*v._z);}
  static Vector3 Unwrap(Vector3 value,Vector3 previous){for(int i=0;i<3;i++){while(value[i]-previous[i]>180)value[i]-=360;while(value[i]-previous[i]<-180)value[i]+=360;}return value;}
  public static WChr0Result Convert(CHR0Node clip,MDL0Node source,MDL0Node target,WChr0Options options){
   if(!SuperClimax(target))throw new InvalidDataException("変換先には超クライマックスヒーローズの人体モデルを選択してください。");
   if(options.SourceFps<1||options.SourceFps>240)throw new InvalidDataException("変換元FPSは1～240で指定してください。");
   int frames=checked((int)Math.Round((clip.FrameCount-1)*60/options.SourceFps)+1);if(frames<1||frames>36001)throw new InvalidDataException("変換可能なフレーム数を超えています。");
   var map=Mapping(source,target,options);if(!map.ContainsKey("hip")||map.Count<12)throw new InvalidDataException("腰・四肢のボーン対応が不足しています。変換元モデルとボーン対応を確認してください。");
   if((long)frames*map.Count*3>2000000)throw new InvalidDataException("変換データが大きすぎます。元FPSを上げてフレーム数を減らしてください。");var sb=MotConverter.Bones(source).ToArray();var tb=MotConverter.Bones(target).ToArray();var sn=sb.ToDictionary(b=>b.Name,StringComparer.OrdinalIgnoreCase);var bindSource=Poses(sb,true);var bindTarget=Poses(tb,true);
   var curveNames=new HashSet<string>(clip.Children.Select(c=>c.Name),StringComparer.OrdinalIgnoreCase);bool animated=false;foreach(string sourceName in map.Values)for(ResourceNode b=sn[sourceName];b is MDL0BoneNode;b=b.Parent)if(curveNames.Contains(b.Name))animated=true;if(!animated)throw new InvalidDataException("このCHR0には対応する人体ボーンのカーブがありません。");
   double ratio=options.TranslationScale==0?AutoScale(source,target,map):options.TranslationScale;if(double.IsNaN(ratio)||double.IsInfinity(ratio)||ratio<=0||ratio>10000)throw new InvalidDataException("移動倍率が不正です。");
   var output=new CHR0Node{Name=clip.Name+"_SCH",FrameCount=frames,Loop=clip.Loop};var entries=tb.Where(b=>map.ContainsKey(b.Name)).ToDictionary(b=>b,b=>output.CreateEntry(b.Name));var previous=new Dictionary<MDL0BoneNode,Vector3>();
   try{for(int frame=0;frame<frames;frame++){
    source.ApplyCHR(clip,1+frame*(float)(options.SourceFps/60));var poseSource=Poses(sb,false);var poseTarget=new Dictionary<MDL0BoneNode,Pose>();
    foreach(var bone in tb){Pose parent;var p=bone.Parent as MDL0BoneNode;if(p==null||!poseTarget.TryGetValue(p,out parent))parent=new Pose{Rotation=Q.Identity,Position=new Vector3(),Scale=new Vector3(1,1,1)};
     var t=bone.Translation;var s=bone.Scale;var r=bone.Rotation;string name;
     if(map.TryGetValue(bone.Name,out name)){
      var sourceBone=sn[name];var bind=bindSource[sourceBone];var sample=poseSource[sourceBone];Q desired=sample.Rotation*bind.Rotation.Inverse()*bindTarget[bone].Rotation;r=(parent.Rotation.Inverse()*desired).Angles();
      s=Mul(bone.Scale,Div(sourceBone.FrameState.Scale,sourceBone.Scale));
      if(bone.Name.Equals("hip",StringComparison.OrdinalIgnoreCase)){
       var desiredPosition=bindTarget[bone].Position+(sourceBone.Matrix.GetPoint()-bind.Position)*(float)ratio;t=Div(parent.Rotation.Inverse().Rotate(desiredPosition-parent.Position),parent.Scale);s=Mul(bone.Scale,Div(sample.Scale,bind.Scale));
      }else{
       var sourceParent=sourceBone.Parent as MDL0BoneNode;Q sourceParentQ=sourceParent!=null?poseSource[sourceParent].Rotation:Q.Identity;var delta=sourceParentQ.Rotate(sourceBone.FrameState.Translate-sourceBone.Translation)*(float)ratio;t+=Div(parent.Rotation.Inverse().Rotate(delta),parent.Scale);
      }
      Vector3 old;if(previous.TryGetValue(bone,out old))r=Unwrap(r,old);previous[bone]=r;
      float[] values={s._x,s._y,s._z,r._x,r._y,r._z,t._x,t._y,t._z};for(int axis=0;axis<9;axis++){if(float.IsNaN(values[axis])||float.IsInfinity(values[axis]))throw new InvalidDataException("変換後の姿勢が有限値ではありません。");entries[bone].SetKeyframe(axis,frame,values[axis],true);}
     }
     poseTarget[bone]=new Pose{Rotation=parent.Rotation*Q.Euler(r),Position=parent.Position+parent.Rotation.Rotate(Mul(parent.Scale,t)),Scale=Mul(parent.Scale,s)};
    }
   }
   return new WChr0Result{Animation=output,TranslationScale=ratio,MappedBones=map.Count,BoneMap=map,UnmappedBones=tb.Where(b=>!map.ContainsKey(b.Name)).Select(b=>b.Name).ToArray()};
   }catch{output.Dispose();throw;}finally{source.ApplyCHR(null,0);}
  }
  public static byte[] ToSchm(CHR0Node animation,MDL0Node target){
   var copy=new MotionClipboard{Game=MotionGame.SuperClimaxHeroes};try{for(int f=0;f<animation.FrameCount;f++){target.ApplyCHR(animation,f+1);var pose=MotConverter.CapturePose(target,MotionGame.SuperClimaxHeroes);if(copy.Channels==null)copy.Channels=pose.Channels;copy.Frames.Add(pose.Frames[0]);}
    var timeline=new MotionTimeline(MotionTimeline.New(1),MotionGame.SuperClimaxHeroes);timeline.Paste(0,copy,true);return timeline.Build();
   }finally{target.ApplyCHR(null,0);}
  }
 }
}

