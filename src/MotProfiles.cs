using System;using System.Collections.Generic;using System.IO;using System.Linq;using System.Security.Cryptography;using System.Text;
namespace SCHtool {
 public enum MotionGame {Unknown,SuperClimaxHeroes,DragonKnight}
 public static class MotProfiles {
  static readonly Dictionary<string,MotionGame> hashes=new Dictionary<string,MotionGame>(StringComparer.OrdinalIgnoreCase);
  static readonly Dictionary<string,MotionGame> paths=new Dictionary<string,MotionGame>(StringComparer.OrdinalIgnoreCase);
  static MotProfiles(){using(var stream=typeof(MotProfiles).Assembly.GetManifestResourceStream("SCHtool.MotProfiles.txt")){if(stream==null)return;using(var reader=new StreamReader(stream))while(!reader.EndOfStream){string line=reader.ReadLine();int colon=line.IndexOf(':');if(colon<1)continue;string prefix=line.Substring(0,colon);MotionGame game=prefix.EndsWith("D")?MotionGame.DragonKnight:MotionGame.SuperClimaxHeroes;var table=prefix.StartsWith("P")?paths:hashes;string key=line.Substring(colon+1);MotionGame old;if(table.TryGetValue(key,out old)&&old!=game)table[key]=MotionGame.Unknown;else table[key]=game;}}}
  public static string Name(MotionGame game){return game==MotionGame.DragonKnight?"Dragon Knight":game==MotionGame.SuperClimaxHeroes?"超クライマックスヒーローズ":"未判定（規格を選択）";}
  public static string Hash(byte[] bytes){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","");}
  public static MotionGame Detect(byte[] bytes){MotionGame game;return hashes.TryGetValue(Hash(bytes),out game)?game:MotionGame.Unknown;}
  public static MotionGame DetectPaths(IEnumerable<string> names){var known=names.Select(n=>{MotionGame game;return paths.TryGetValue(n.TrimStart('/').Replace('\\','/'),out game)?game:MotionGame.Unknown;}).Where(g=>g!=MotionGame.Unknown).Distinct().ToArray();return known.Length==1?known[0]:MotionGame.Unknown;}
  public static MotionGame ReadSidecar(string path,byte[] bytes){if(string.IsNullOrEmpty(path))return MotionGame.Unknown;string meta=path+".schtool";if(!File.Exists(meta))return MotionGame.Unknown;try{var lines=File.ReadAllLines(meta);MotionGame game;if(lines.Length==3&&lines[0]=="SCHtool Motion Profile 1"&&Enum.TryParse(lines[1],out game)&&(game==MotionGame.SuperClimaxHeroes||game==MotionGame.DragonKnight)&&lines[2]==Hash(bytes))return game;}catch(IOException){}catch(UnauthorizedAccessException){}return MotionGame.Unknown;}
  public static MotionGame Read(string path,byte[] bytes){var game=ReadSidecar(path,bytes);return game==MotionGame.Unknown?Detect(bytes):game;}
  public static void SaveSidecar(string path,byte[] bytes,MotionGame game){if(game==MotionGame.Unknown)return;string meta=Path.GetFullPath(path)+".schtool",content="SCHtool Motion Profile 1\n"+game+"\n"+Hash(bytes)+"\n";if(File.Exists(meta)&&File.ReadAllText(meta)==content)return;string temp=meta+"."+Guid.NewGuid().ToString("N")+".tmp";try{File.WriteAllText(temp,content,new UTF8Encoding(false));if(File.Exists(meta))File.Replace(temp,meta,null);else File.Move(temp,meta);}finally{if(File.Exists(temp))File.Delete(temp);}}
  public static void Require(MotionGame game){if(game!=MotionGame.SuperClimaxHeroes&&game!=MotionGame.DragonKnight)throw new InvalidOperationException("MOTのゲーム規格を判定できません。［超クライマックスヒーローズ］または［Dragon Knight］を選択してください。");}
 }
}
