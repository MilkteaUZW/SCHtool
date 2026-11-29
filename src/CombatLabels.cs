using System;using System.Collections.Generic;using System.IO;using System.Linq;using System.Text;using System.Xml;
namespace SCHtool {
 // Tool metadata only: never written into an archive or SEQ.
 public sealed class CombatLabels {
  readonly string path;readonly Dictionary<string,string> values=new Dictionary<string,string>(StringComparer.Ordinal);
  public static readonly CombatLabels Default=new CombatLabels(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"SCHtool","combat-labels.xml"));
  public string FilePath {get{return path;}}
  public CombatLabels(string file){path=file;if(!File.Exists(file))return;var settings=new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null};using(var reader=XmlReader.Create(file,settings)){while(reader.Read())if(reader.NodeType==XmlNodeType.Element&&reader.Name=="label"){string key=reader.GetAttribute("key"),value=reader.GetAttribute("value");if(key!=null&&value!=null)values[key]=value;}}}
  public string Get(string key,string fallback=""){string value;return values.TryGetValue(key,out value)?value:fallback;}
  public void Set(string key,string value){SetMany(new[]{new KeyValuePair<string,string>(key,value)});}
  public void SetMany(IEnumerable<KeyValuePair<string,string>> changes){var next=new Dictionary<string,string>(values,StringComparer.Ordinal);foreach(var change in changes){if(string.IsNullOrWhiteSpace(change.Value))next.Remove(change.Key);else next[change.Key]=change.Value.Trim();}Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";try{using(var writer=XmlWriter.Create(temp,new XmlWriterSettings{Encoding=new UTF8Encoding(false),Indent=true})){writer.WriteStartElement("SCHtoolLabels");writer.WriteAttributeString("version","1");foreach(var item in next.OrderBy(p=>p.Key)){writer.WriteStartElement("label");writer.WriteAttributeString("key",item.Key);writer.WriteAttributeString("value",item.Value);writer.WriteEndElement();}writer.WriteEndElement();}if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);values.Clear();foreach(var item in next)values[item.Key]=item.Value;}finally{if(File.Exists(temp))File.Delete(temp);}}
  public static string Character(string seq){return seq.Replace('\\','/').ToLowerInvariant();}
  public static string Attack(string seq,CombatValue field){return Character(seq)+"/hit/"+field.Offset.ToString("X8");}
  public static string Technique(string seq,int action){return Character(seq)+"/action/"+action.ToString("X3");}
 }
}
