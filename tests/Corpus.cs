using System;
using System.IO;
using System.Linq;
using BrawlLib.SSBB.ResourceNodes;
namespace SCHtool {
 class Corpus {
  static int Main(string[] args){int files=0,members=0,checksumMatches=0;long rawBytes=0;string current="";try{NodeFactory.AddParser(typeof(FpkNode));foreach(string path in Directory.EnumerateFiles(args[0],"*.fpk",SearchOption.AllDirectories)){current=path;byte[] b=File.ReadAllBytes(path);var a=FpkArchive.Parse(b);if(FpkArchive.Word(b,0)==FpkArchive.Checksum(b))checksumMatches++;foreach(var e in a.Entries){byte[] raw=e.Read();members++;rawBytes+=raw.Length;}if(args.Length>1&&args[1]=="--tree")using(var node=NodeFactory.FromFile(null,path) as FpkNode){if(node==null||node.Children.Count!=a.Entries.Count||!node.Serialize().SequenceEqual(b))throw new Exception("BrawlCrate tree / unchanged roundtrip differs");}files++;if(files%100==0)Console.WriteLine("Checked "+files+" FPKs");}Console.WriteLine("PASS files="+files+" members="+members+" rawBytes="+rawBytes+" checksums="+checksumMatches+"/"+files);return 0;}catch(Exception ex){Console.Error.WriteLine("File="+current+" after files="+files+" members="+members+": "+ex);return 1;}}
 }
}
