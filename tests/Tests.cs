using System;
using System.IO;
using System.Linq;
using BrawlLib.SSBB.ResourceNodes;
namespace SCHtool {
 public static class Tests {
  static int checks;
  static void Check(bool yes,string message){checks++;if(!yes)throw new Exception(message);}
  static void Reject(Action f,string name){bool rejected=false;try{f();}catch(InvalidDataException){rejected=true;}Check(rejected,name);}
  static System.Collections.Generic.IEnumerable<TEX0Node> Textures(ResourceNode n){var t=n as TEX0Node;if(t!=null)yield return t;foreach(var child in n.Children)foreach(var tex in Textures(child))yield return tex;}
  public static int Main(string[] args) {
   try {
    var random=new Random(1988);
    foreach(int size in new[]{0,1,2,3,8,9,15,256,8192,24000}) {
     byte[] raw=new byte[size];random.NextBytes(raw);Check(raw.SequenceEqual(Prs.Decode(Prs.Encode(raw),size)),"Random PRS "+size);
     for(int i=0;i<size;i++)raw[i]=(byte)(i%17);Check(raw.SequenceEqual(Prs.Decode(Prs.Encode(raw),size)),"Repeated PRS "+size);
    }
    Reject(()=>Prs.Decode(new byte[]{0},10),"Truncated PRS");Reject(()=>Prs.Decode(new byte[]{0,0},2),"Invalid PRS backreference");
    Reject(()=>FpkArchive.CheckName("../escape"),"Path traversal");Reject(()=>FpkArchive.CheckName("C:/escape"),"Absolute path");Reject(()=>FpkArchive.CheckName(new string('a',33)),"Long path");
    NodeFactory.AddParser(typeof(FpkNode));
    string directory=Path.Combine(Path.GetTempPath(),"SCHtool-tests-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(directory);
    var a=new FpkArchive();a.Entries.Add(FpkArchive.Create("data/test.seq",new byte[]{1,2,3,4},0x12345678));a.Entries.Add(FpkArchive.Create("data/repeated.bin",new byte[10000],7));string synthetic=Path.Combine(directory,"synthetic.fpk");File.WriteAllBytes(synthetic,a.Build());
    using(var node=NodeFactory.FromFile(null,synthetic) as FpkNode){Check(node!=null,"Factory identifies FPK");Check(node.Children.Count==2,"Children populated");Check(node.Serialize().SequenceEqual(File.ReadAllBytes(synthetic)),"No-op is byte identical");node.ReplaceMember(node.Children[0],new byte[]{8,9,10,11,12});node.Export(synthetic);var rebuilt=FpkArchive.Parse(File.ReadAllBytes(synthetic));Check(rebuilt.Entries[0].Read().SequenceEqual(new byte[]{8,9,10,11,12}),"Overwrite and reopen");Check(rebuilt.Entries[0].Attribute==0x12345678,"Attribute preserved");Check(rebuilt.Entries[1].Packed.SequenceEqual(a.Entries[1].Packed),"Unchanged packed bytes preserved");Check(File.Exists(synthetic+".bak"),"Backup created");Check(node.Serialize().SequenceEqual(File.ReadAllBytes(synthetic)),"Serialize after merge");node.Children[0].Name="data/renamed.seq";node.Import("data/added.bin",new byte[]{11,22});node.Export(synthetic);Check(FpkArchive.Parse(File.ReadAllBytes(synthetic)).Entries.Count==3,"Add and second save");node.Children[1].Remove();node.Export(synthetic);Check(FpkArchive.Parse(File.ReadAllBytes(synthetic)).Entries.Count==2,"Delete and third save");}
    foreach(string path in args)TestFile(path,directory);
    Console.WriteLine("PASS: "+checks+" checks. Artifacts: "+directory);return 0;
   }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
  }
  static void TestFile(string path,string directory) {
   byte[] original=File.ReadAllBytes(path);var archive=FpkArchive.Parse(original);foreach(var entry in archive.Entries){byte[] raw=entry.Read();Check(raw.Length==entry.RawSize,"Real decode "+entry.Name);Check(raw.SequenceEqual(Prs.Decode(Prs.Encode(raw),raw.Length)),"Real recompression "+entry.Name);}
   using(var node=NodeFactory.FromFile(null,path) as FpkNode) {
    Check(node!=null,"Real FPK parse");Check(node.Children.Count==archive.Entries.Count,"Real child count");Check(node.Serialize().SequenceEqual(original),"Real unchanged roundtrip");
    var first=node.Children[0];first.Rebuild();byte[] changed=FpkNode.Bytes(first.WorkingSource);if(changed.Length>0){changed[changed.Length-1]^=1;node.ReplaceMember(first,changed);string output=Path.Combine(directory,Guid.NewGuid().ToString("N")+".fpk");node.Export(output);var saved=FpkArchive.Parse(File.ReadAllBytes(output));Check(saved.Entries[0].Read().SequenceEqual(changed),"Real replacement saved");for(int i=1;i<saved.Entries.Count;i++)Check(saved.Entries[i].Packed.SequenceEqual(archive.Entries[i].Packed),"Real untouched member "+i);using(var reopened=NodeFactory.FromFile(null,output) as FpkNode)Check(reopened.Children.Count==node.Children.Count,"Reopen saved real FPK");}
    Console.WriteLine("FPK OK: "+path+" ("+archive.Entries.Count+" members)");
   }
   using(var node=NodeFactory.FromFile(null,path) as FpkNode){var texture=TextureEditing.FindTexture(node);if(texture!=null){using(var image=TextureEditing.Image(texture)){Check(image.Width==texture.Width&&image.Height==texture.Height,"Texture preview with companion palette");}var palette=TextureEditing.Palette(texture);if(palette!=null){int version=palette.Version;var color=palette.GetColor(0,0);color.R=(byte)(color.R>127?0:255);palette.SetColor(0,0,color);string output=Path.Combine(directory,Guid.NewGuid().ToString("N")+"-palette.fpk");node.Export(output);using(var reopened=NodeFactory.FromFile(null,output) as FpkNode){var t=TextureEditing.FindTexture(reopened);var p=TextureEditing.Palette(t);Check(p!=null,"Companion palette reopened");Check(p.GetColor(0,0).R==color.R,"Nested palette edit saved");Check(p.Version==version,"Palette version preserved");}}}}
   foreach(bool indexed in new[]{false,true})using(var node=NodeFactory.FromFile(null,path) as FpkNode){var texture=Textures(node).FirstOrDefault(t=>t.HasPalette==indexed);if(texture!=null){string name=texture.Name;int version=texture.Version;using(var image=TextureEditing.Image(texture)){using(var g=System.Drawing.Graphics.FromImage(image))g.Clear(System.Drawing.Color.Red);TextureEditing.Replace(texture,image);}string output=Path.Combine(directory,Guid.NewGuid().ToString("N")+"-png.fpk");node.Export(output);byte[] b=File.ReadAllBytes(output);Check(FpkArchive.Word(b,0)==FpkArchive.Checksum(b),"Edited FPK checksum");using(var reopened=NodeFactory.FromFile(null,output) as FpkNode){var t=Textures(reopened).First(x=>x.Name==name);Check(t.Version==version,"Texture version preserved after PNG replacement");using(var image=TextureEditing.Image(t)){var pixel=image.GetPixel(0,0);Check(pixel.R>240&&pixel.G<16&&pixel.B<16,"PNG replacement saved indexed="+indexed);}}}}
   Check(File.ReadAllBytes(path).SequenceEqual(original),"Source untouched");
  }
 }
}
