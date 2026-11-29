using System;using System.IO;using System.Linq;using System.Collections.Generic;using BrawlLib.SSBB.ResourceNodes;
namespace SCHtool {class DragonKnightCorpus {
 static MDL0Node Model(ResourceNode n){if(n is MDL0Node)return (MDL0Node)n;foreach(var c in n.Children){var model=Model(c);if(model!=null)return model;}return null;}
 static int Main(string[] args){int archives=0,files=0,clips=0,models=0,played=0,skipped=0;string current="";var seen=new HashSet<string>();try{
  foreach(string path in Directory.EnumerateFiles(args[0],"*.fpk",SearchOption.AllDirectories)){
   var fpk=FpkArchive.Parse(File.ReadAllBytes(path));archives++;
   foreach(var member in fpk.Entries.Where(e=>e.Name.EndsWith(".mot",StringComparison.OrdinalIgnoreCase)&&e.RawSize>0)){
    current=path+":"+member.Name;byte[] bytes=member.Read();var archive=MotArchive.Parse(bytes);if(archive.Game!=MotionGame.DragonKnight)throw new Exception("DK game detection failed");if(!archive.Build().SequenceEqual(bytes))throw new Exception("No-op differs");files++;clips+=archive.Entries.Count;
    string modelPath=Path.Combine(args[1],Path.ChangeExtension(member.Name.TrimStart('/').Replace('/',Path.DirectorySeparatorChar),"brres"));
    if(!File.Exists(modelPath)||!seen.Add(MotProfiles.Hash(bytes)))continue;
    using(var root=NodeFactory.FromFile(null,modelPath)){
     var model=Model(root);if(model==null)continue;models++;var bones=MotConverter.Bones(model).ToArray();
     foreach(var entry in archive.Entries){current=modelPath+":"+entry.Name;var clip=entry.Read();if(!clip.Tracks.Any(t=>MotConverter.ResolveBone(bones,t.BoneId,clip.Game)!=null)){skipped++;continue;}int matched,missing;using(var chr=MotConverter.Convert(clip,model,"DK",out matched,out missing)){
      foreach(int frame in new[]{1,Math.Max(1,chr.FrameCount/2),chr.FrameCount}){model.ApplyCHR(chr,frame);foreach(var bone in bones){var p=bone.Matrix.GetPoint();if(float.IsNaN(p._x)||float.IsInfinity(p._x)||float.IsNaN(p._y)||float.IsInfinity(p._y)||float.IsNaN(p._z)||float.IsInfinity(p._z))throw new Exception("Non-finite pose");}}
     }played++;}
    }
   }
  }
  Console.WriteLine("PASS DK disc corpus FPK="+archives+" MOT="+files+" clips="+clips+" model/MOT pairs="+models+" convertedClips="+played+" noMatchingTracks="+skipped);return 0;
 }catch(Exception ex){Console.Error.WriteLine(current+": "+ex);return 1;}}
}}
