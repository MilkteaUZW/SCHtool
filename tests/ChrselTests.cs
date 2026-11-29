using System;using System.IO;using System.Linq;
namespace SCHtool {public static class ChrselTests {
 static int checks;static void Check(bool ok,string message){checks++;if(!ok)throw new Exception(message);}
 static ChrselDocument Open(string fpkPath,out FpkArchive archive,out int index){archive=FpkArchive.Parse(File.ReadAllBytes(fpkPath));index=archive.Entries.FindIndex(e=>ChrselDocument.IsChrselName(e.Name));Check(index>=0,"chrsel SEQ member");var e0=archive.Entries[index];return new ChrselDocument(e0.Name,e0.Read());}
 static void OnlyOrderBytes(ChrselDocument d,byte[] before,byte[] after){Check(before.Length==after.Length,"SEQ size preserved");int changed=0;for(int i=0;i<before.Length;i++)if(before[i]!=after[i]){changed++;Check(d.IsOrderByte(i),"only order bytes change (0x"+i.ToString("X")+")");}Check(changed>0,"order changed");}
 static void Roundtrip(string fpkPath,string output,string label){
  FpkArchive archive;int index;var d=Open(fpkPath,out archive,out index);byte[] seq=archive.Entries[index].Read();
  Check(d.Build().SequenceEqual(seq),label+": no-op SEQ byte exact");Check(d.Order.OrderBy(v=>v).SequenceEqual(Enumerable.Range(0,d.Count)),label+": order is a permutation of the records");
  var start=d.Order;d.Move(0,d.Count-1);var moved=d.Order;Check(moved[d.Count-1]==start[0]&&moved[0]==start[1]&&moved.Take(d.Count-1).SequenceEqual(start.Skip(1)),label+": move shifts neighbours");
  d.Swap(3,7);var swapped=d.Order;Check(swapped[3]==moved[7]&&swapped[7]==moved[3],label+": swap");d.Undo();Check(d.Order.SequenceEqual(moved),label+": undo");d.Redo();Check(d.Order.SequenceEqual(swapped),label+": redo");Check(d.Dirty,label+": dirty");
  byte[] edited=d.Build();OnlyOrderBytes(d,seq,edited);var reread=new ChrselDocument(d.Name,edited);Check(reread.OrderOffset==d.OrderOffset&&reread.Count==d.Count&&reread.OriginalOrder.SequenceEqual(swapped),label+": SEQ reopen keeps order");
  if(d.MirrorAfterOrder)Check(reread.MirrorAfterOrder,label+": rotation copy kept identical");
  var entries=archive.Entries.ToList();archive.Entries[index]=FpkArchive.Create(archive.Entries[index].Name,edited,archive.Entries[index].Attribute);byte[] fpk=archive.Build();string path=Path.Combine(output,label+"-reordered.fpk");File.WriteAllBytes(path,fpk);
  FpkArchive again;int index2;var reopened=Open(path,out again,out index2);Check(reopened.OriginalOrder.SequenceEqual(swapped),label+": FPK reopen keeps order");Check(again.Entries.Count==entries.Count,label+": member count");
  var source=FpkArchive.Parse(File.ReadAllBytes(fpkPath));for(int i=0;i<entries.Count;i++){Check(again.Entries[i].Name==source.Entries[i].Name&&again.Entries[i].Attribute==source.Entries[i].Attribute,label+": member names/attributes");if(i!=index)Check(again.Entries[i].Read().SequenceEqual(source.Entries[i].Read()),label+": other members unchanged "+source.Entries[i].Name);}
  d.ResetToOriginal();Check(d.Build().SequenceEqual(seq),label+": reset restores original bytes");
  bool rejected=false;try{d.SetOrder(new int[3]);}catch(InvalidDataException){rejected=true;}Check(rejected,label+": invalid order rejected");
 }
 public static int Main(string[] args){try{Directory.CreateDirectory(args[2]);
  FpkArchive a;int i;var stock=Open(args[0],out a,out i);Check(stock.Count==63&&stock.MetadataOffset==0x1A920&&stock.OrderOffset==0x1B1B0&&!stock.MirrorAfterOrder,"stock layout 63 / 0x1A920 / 0x1B1B0, found "+stock.Count+" / 0x"+stock.MetadataOffset.ToString("X")+" / 0x"+stock.OrderOffset.ToString("X")+" mirror="+stock.MirrorAfterOrder+" head="+string.Join(",",stock.OriginalOrder.Take(6)));
  Check(stock.OriginalOrder.Take(4).SequenceEqual(new[]{25,46,48,39}),"stock order head IBU00 ACL00 ETE00 NDN00");Check(stock.Records.Count(r=>r.IsRandom)==2,"two random entries");
  Check(ChrselDocument.Column(18)==6&&ChrselDocument.Row(19)==1&&ChrselDocument.Slot(6,2)==20,"column-major three rows");
  Roundtrip(args[0],args[2],"stock");
  var expanded=Open(args[1],out a,out i);Check(expanded.Count==101&&expanded.OrderOffset==0x4D554,"expanded layout 101 / 0x4D554");Roundtrip(args[1],args[2],"expanded");
  Console.WriteLine("PASS chrsel checks="+checks+" stock=63 expanded=101; layout detection, column-major grid, move/swap/undo/redo/reset, order-only byte edits (+rotation copy), SEQ/FPK reopen, other members unchanged");return 0;}
  catch(Exception ex){Console.WriteLine(ex);return 1;}}
}}
