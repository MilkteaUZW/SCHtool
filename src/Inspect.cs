using System;
using System.Reflection;
class Inspect {
 static void Main(string[] args) {
  var a=Assembly.LoadFrom(args[0]);
  foreach(var name in args.Length>1?args[1].Split(','):new[]{"BrawlLib.SSBB.ResourceNodes.PLT0Node","BrawlLib.SSBB.ResourceNodes.TEX0Node"}) {
   var t=a.GetType(name); if(t==null) continue; Console.WriteLine("TYPE "+t);
   foreach(var m in t.GetMembers(BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.Instance|BindingFlags.DeclaredOnly)) Console.WriteLine(m.MemberType+" "+m);
  }
 }
}
