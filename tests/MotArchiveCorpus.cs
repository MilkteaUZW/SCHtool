using System;using System.IO;using System.Linq;
namespace SCHtool {class MotArchiveCorpus {
 static int Main(string[] args){int files=0,entries=0,empty=0;string current="";try{
  foreach(string path in Directory.EnumerateFiles(args[0],"*.fpk",SearchOption.AllDirectories)){
   var fpk=FpkArchive.Parse(File.ReadAllBytes(path));foreach(var member in fpk.Entries.Where(e=>e.Name.EndsWith(".mot",StringComparison.OrdinalIgnoreCase))){current=path+":"+member.Name;if(member.RawSize==0){empty++;continue;}byte[] bytes=member.Read();var archive=MotArchive.Parse(bytes);if(!archive.Build().SequenceEqual(bytes))throw new Exception("No-op rebuild differs");files++;entries+=archive.Entries.Count;}
  }
  Console.WriteLine("PASS raw MOT/SCHM corpus files="+files+" entries="+entries+" empty="+empty+" (all entries extracted, validated, no-op MOT byte-exact)");return 0;
 }catch(Exception ex){Console.Error.WriteLine(current+": "+ex);return 1;}}
}}
