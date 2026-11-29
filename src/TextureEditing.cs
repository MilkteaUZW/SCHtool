using System;
using System.Drawing;
using System.Linq;
using System.IO;
using BrawlLib.SSBB.ResourceNodes;
namespace SCHtool {
 public static class TextureEditing {
  public static TEX0Node FindTexture(ResourceNode node) {
   if(node is TEX0Node)return (TEX0Node)node;
   foreach(var child in node.Children){var texture=FindTexture(child);if(texture!=null)return texture;}return null;
  }
  public static PLT0Node Palette(TEX0Node texture) {
   var local=texture.GetPaletteNode();if(local!=null)return local;
   ResourceNode member=texture;while(member.Parent!=null&&!(member.Parent is FpkNode))member=member.Parent;
   var fpk=member.Parent as FpkNode;if(fpk==null)return null;
   string expected=Path.ChangeExtension(member.Name,".brplt");var companion=fpk.Children.FirstOrDefault(n=>n.Name.Equals(expected,StringComparison.OrdinalIgnoreCase));
   if(companion==null)return null;
   return FindPalette(companion,texture.Name);
  }
  static PLT0Node FindPalette(ResourceNode node,string name){var p=node as PLT0Node;if(p!=null&&p.Name==name)return p;foreach(var child in node.Children){p=FindPalette(child,name);if(p!=null)return p;}return null;}
  public static Bitmap Image(TEX0Node texture){var palette=Palette(texture);if(texture.HasPalette&&palette==null)throw new InvalidDataException("対応するパレットがありません。同名の.brpltをFPKへ追加してください。");return texture.GetImage(0,palette);}
  public static void Replace(TEX0Node texture,Bitmap image) {
   var palette=Palette(texture);var bres=texture.Parent.Parent;ResourceNode group=palette==null?null:palette.Parent;
   bool attach=group!=null&&!bres.Children.Contains(group);int version=texture.Version;int pv=palette==null?0:palette.Version;
   try {if(attach)bres.Children.Add(group);texture.Replace(image);texture.Version=version;if(palette!=null)palette.Version=pv;}
   finally {if(attach)bres.Children.Remove(group);}
  }
 }
}
