using System;
using System.IO;
using System.Reflection;
using IronPython.Hosting;
class ApiSmoke {
 [STAThread] static int Main(){
  try {
   Directory.SetCurrentDirectory(AppDomain.CurrentDomain.BaseDirectory);
   var engine=Python.CreateEngine();var paths=engine.GetSearchPaths();
   paths.Add(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"BrawlAPI","Lib","Python"));engine.SetSearchPaths(paths);
   engine.Execute("import encodings, os, json, traceback, datetime\nassert json.loads('{\"ok\": true}')[\"ok\"]");
   var assembly=Assembly.LoadFrom("BrawlCrate.exe");
   System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(assembly.GetType("BrawlCrate.Program").TypeHandle);
   foreach(var type in assembly.GetTypes())if(type.Name=="BrawlAPIInternal"){
    var flags=BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
    var property=type.GetProperty("PythonEnabled",flags);var field=type.GetField("PythonEnabled",flags);
    object enabled=property!=null?property.GetValue(null,null):field.GetValue(null);
    if(!Object.Equals(enabled,true))throw new Exception("BrawlAPI PythonEnabled is false");
    Console.WriteLine("PASS BrawlAPI PythonEnabled=True; encodings/os/json/traceback/datetime imports OK");return 0;
   }
   throw new Exception("BrawlAPIInternal was not found");
  }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
 }
}
