using System;using System.Collections.Generic;using System.Drawing;using System.IO;using System.Linq;using System.Runtime.InteropServices;using BrawlLib.Internal.IO;using BrawlLib.SSBB.ResourceNodes;
namespace SCHtool {public class WBinTests {
 static int checks,containers,raws,brres,models,textures;static void Check(bool value,string message){if(!value)throw new Exception(message);checks++;}
 static IEnumerable<ResourceNode> Walk(ResourceNode node){yield return node;foreach(var child in node.Children)foreach(var member in Walk(child))yield return member;}
 static void FixtureTests(){
  byte[] b=new byte[128];WBinArchive.Write32(b,0,32);WBinArchive.Write32(b,4,64);WBinArchive.Write32(b,8,128);b[32]=17;b[64]=23;var a=WBinArchive.Parse(b);Check(a.Build().SequenceEqual(b),"Synthetic no-op");a.Entries[0]=Enumerable.Repeat((byte)7,65).ToArray();var changed=a.Build();int[] offsets;Check(WBinArchive.TryLayout(changed,out offsets)&&offsets.SequenceEqual(new[]{32,128,192}),"Growing aligned offsets");Check(changed.Skip(128).Take(64).SequenceEqual(b.Skip(64)),"Other entry bytes unchanged");Check(changed.Skip(97).Take(31).All(x=>x==0),"Padding");a.Entries[0]=new byte[0];changed=a.Build();Check(WBinArchive.Parse(changed).Entries[0].Length==0,"Empty slot");
  a.Entries[0]=new byte[32];a.Entries[1]=new byte[0];Check(WBinArchive.Parse(a.Build()).Entries.Count==2,"Last empty slot retained");a.Entries[0]=new byte[0];Check(WBinArchive.Parse(a.Build()).Entries.Count==2,"All empty slots retained");
  foreach(int position in new[]{0,4,8,12}){byte[] invalid=(byte[])b.Clone();invalid[position]=255;Check(!WBinArchive.TryLayout(invalid,out offsets),"Invalid directory/padding "+position);}
  a.Entries.Add(new byte[0]);bool rejected=false;try{a.Build();}catch(InvalidOperationException){rejected=true;}Check(rejected,"Slot count change rejected");
 }
 public static int Main(string[] args){try{
  NodeFactory.AddParser(typeof(WBinNode));NodeFactory.AddParser(typeof(WBinRawNode));FixtureTests();string root=args[0];string output=Path.Combine(Path.GetTempPath(),"SCHtool-WBIN-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(output);
  foreach(string file in Directory.GetFiles(root,"*.bin",SearchOption.AllDirectories)){
   byte[] bytes=File.ReadAllBytes(file);int[] offsets;bool container=WBinArchive.TryLayout(bytes,out offsets);
   using(var node=NodeFactory.FromFile(null,file)){
    Check(node!=null,"Root parse: "+file);Check(container?node is WBinNode:node is WBinRawNode,"Root type: "+file+" "+node.GetType());
    Check(node.Name==Path.GetFileName(file),"Root filename: "+file+" "+node.Name);
    Check(WBinNode.NativeBytes(node).SequenceEqual(bytes),"Native no-op: "+file);
    string exported=Path.Combine(output,"noop-"+Path.GetFileName(Path.GetDirectoryName(file))+"-"+Path.GetFileName(file));node.Export(exported);Check(File.ReadAllBytes(exported).SequenceEqual(bytes),"Native unedited export: "+file);Check(WBinNode.NativeBytes(node).SequenceEqual(bytes),"Live tree unchanged after export: "+file);
    var nodes=Walk(node).ToArray();containers+=nodes.OfType<WBinNode>().Count();raws+=nodes.OfType<WBinRawNode>().Count();brres+=nodes.OfType<BRRESNode>().Count();models+=nodes.OfType<MDL0Node>().Count();textures+=nodes.OfType<TEX0Node>().Count();
   }
  }
  string character=Path.Combine(root,"chr","ch01.bin"),edited=Path.Combine(output,"character.bin");File.Copy(character,edited);byte[] original=File.ReadAllBytes(character);
  using(var node=(WBinNode)NodeFactory.FromFile(null,edited)){
   var group=(WBinNode)node.Children[0];byte[] sibling=WBinNode.NativeBytes(group.Children[1]);var model=Walk(group.Children[0]).OfType<MDL0Node>().First();string before=model.Name;model.Name=before+"_SCHtool_W_BIN_growth_test";
   var texture=Walk(group.Children[0]).OfType<TEX0Node>().First(t=>!t.HasPalette);string textureName=texture.Name;int width=texture.Width,height=texture.Height;
   using(var image=new Bitmap(width*2,height)){using(var graphics=Graphics.FromImage(image))graphics.Clear(Color.Magenta);TextureEditing.Replace(texture,image);}
   byte[] result=node.Serialize();Check(result.Length!=original.Length,"Edited BRRES changes container length");Check(WBinNode.NativeBytes(group.Children[1]).SequenceEqual(sibling),"Unedited sibling unchanged");
   string blocked=Path.Combine(output,"blocked.bin");Directory.CreateDirectory(blocked);bool failed=false;try{node.Export(blocked);}catch(IOException){failed=true;}catch(UnauthorizedAccessException){failed=true;}Check(failed&&node.IsDirty,"Save failure retains dirty state");Check(node.Serialize().SequenceEqual(result),"Save failure retains edited bytes");Check(!Directory.GetFiles(output,".schtool-wbin-*.tmp").Any(),"Failed save cleans temporary file");
   node.Export(edited);Check(File.ReadAllBytes(edited+".bak").SequenceEqual(original),"Same-file backup");Check(File.ReadAllBytes(edited).SequenceEqual(result),"Same-file save bytes");
   using(var reopened=(WBinNode)NodeFactory.FromFile(null,edited)){
    Check(Walk(reopened).OfType<MDL0Node>().Any(m=>m.Name==model.Name),"Model name edit saved");var tex=Walk(reopened).OfType<TEX0Node>().First(t=>t.Name==textureName&&t.Width==width*2);Check(tex.Height==height,"Texture dimensions saved");using(var image=TextureEditing.Image(tex)){var color=image.GetPixel(0,0);Check(color.R>220&&color.B>220&&color.G<35,"Texture pixels saved");}
    byte[] saved=reopened.Serialize();reopened.Export(edited);Check(File.ReadAllBytes(edited).SequenceEqual(saved),"Repeated save stable");
   }
   group.Export(Path.Combine(output,"nested.bin"));Check(WBinArchive.Parse(File.ReadAllBytes(Path.Combine(output,"nested.bin"))).Entries.Count==group.Children.Count,"Nested export");
  }
  string action=Path.Combine(root,"act","ch00n.bin"),rawPath=Path.Combine(output,"action.bin");File.Copy(action,rawPath);byte[] raw=File.ReadAllBytes(action);
  using(var node=(WBinRawNode)NodeFactory.FromFile(null,rawPath)){node.Export(rawPath);Check(File.ReadAllBytes(rawPath).SequenceEqual(raw),"Unedited raw same-path export");byte[] edit=(byte[])raw.Clone();edit[0]^=1;node.Apply(edit);Check(node.IsDirty,"Raw dirty");Check(WBinNode.NativeBytes(node).SequenceEqual(edit),"Raw edit");node.Export(rawPath);Check(File.ReadAllBytes(rawPath).SequenceEqual(edit),"Raw export");Check(File.ReadAllBytes(rawPath+".bak").SequenceEqual(raw),"Raw backup");using(var reopened=NodeFactory.FromFile(null,rawPath))Check(WBinNode.NativeBytes(reopened).SequenceEqual(edit),"Raw reopen");}
  Console.WriteLine("PASS W BIN checks="+checks+" files="+Directory.GetFiles(root,"*.bin",SearchOption.AllDirectories).Length+" tables="+containers+" rawNodes="+raws+" BRRES="+brres+" models="+models+" textures="+textures+"; nested/no-op, resized BRRES, model/texture edits, sibling preservation, raw edits, atomic save/backups/reopen; output="+output);return 0;
 }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}}
}}
