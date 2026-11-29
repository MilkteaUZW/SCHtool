using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace SCHtool {
 public sealed class MotionChannel {
  public int Bone,Kind;
  public string Key {get{return Bone+":"+Kind;}}
  public float[] Neutral(){return Kind==2?new[]{1f,1f,1f,0f}:new float[4];}
  public override string ToString(){return "0x"+Bone.ToString("X2")+" "+(MotConverter.BoneName(Bone)??"bone")+" / "+(Kind==1?"移動 (cm)":Kind==2?"拡縮":"回転 (rad)");}
 }
 public sealed class MotionMarker {public float Time;public byte[] Value;public MotionMarker Clone(float time){return new MotionMarker{Time=time,Value=Value==null?null:(byte[])Value.Clone()};}}
 public sealed class MotionEvents {public int HeaderIndex;public string Key;public readonly List<MotionMarker> Keys=new List<MotionMarker>();}
 public sealed class MotionClipboard {
  public MotionGame Game=MotionGame.SuperClimaxHeroes;
  public MotionChannel[] Channels;public readonly List<float[][]> Frames=new List<float[][]>();
  public readonly Dictionary<string,List<MotionMarker>> Events=new Dictionary<string,List<MotionMarker>>();
 }
 public sealed class MotionTimeline {
  public const int Fps=60;
  public MotionGame Game;
  public readonly List<MotionChannel> Channels=new List<MotionChannel>();
  public readonly List<float[][]> Frames=new List<float[][]>();
  public readonly List<MotionEvents> Events=new List<MotionEvents>();
  readonly byte[] source;readonly int trackCount;bool opaqueTiming;
  public MotionTimeline(byte[] schm,MotionGame game=MotionGame.SuperClimaxHeroes){
   Game=game;
   source=(byte[])schm.Clone();var clip=MotArchive.ReadClip(source,0);trackCount=MotArchive.U16(source,2);
   int count=Math.Max(1,(int)Math.Round(clip.Duration*Fps)+1);
   foreach(var track in clip.Tracks){
    int kind=track.Kind==8?4:track.Kind;
    if(kind!=1&&kind!=2&&kind!=4)throw new InvalidDataException("複合・未知トラックはフレーム編集に対応していません。");
    if(Channels.Any(c=>c.Bone==track.BoneId&&c.Kind==kind))throw new InvalidDataException("同じボーンの同種トラックが重複しています。");
    Channels.Add(new MotionChannel{Bone=track.BoneId,Kind=kind});
   }
   Guard(count,Channels.Count);
   for(int i=0;i<count;i++)Frames.Add(new float[Channels.Count][]);
   for(int c=0;c<Channels.Count;c++){
    var track=clip.Tracks[c];var sample=track;
    if(track.Kind==8)sample=new MotTrack{Times=track.Times,Values=track.Values.Select(v=>new[]{(float)(v[3]*Math.PI/180),(float)Math.Atan2(-v[2],Math.Sqrt((double)v[0]*v[0]+(double)v[1]*v[1])),(float)Math.Atan2(v[1],v[0]),0f}).ToArray()};
    for(int f=0;f<count;f++)Frames[f][c]=(float[])sample.Sample(f/(float)Fps).Clone();
   }
   var occurrences=new Dictionary<string,int>();
   for(int i=0;i<trackCount;i++){
    int p=16+i*32;int kind=MotArchive.U16(source,p+2),bone=MotArchive.U16(source,p+4),keys=MotArchive.U16(source,p+6);
    if(MotArchive.U32(source,p+12)!=0)throw new InvalidDataException("未知セクションのあるSCHMはフレーム編集できません。無編集での取り出し・置換は可能です。");
    if(IsTransform(kind,bone,keys)){if(MotArchive.U32(source,p+24)!=0||MotArchive.U32(source,p+28)!=0)throw new InvalidDataException("未知の追加セクションがあるトラックはフレーム編集できません。");continue;}
    uint time=MotArchive.U32(source,p+16),values=MotArchive.U32(source,p+20);
    if(time==0||keys==0)continue;
    if(MotArchive.U32(source,p+24)!=0||MotArchive.U32(source,p+28)!=0)opaqueTiming=true;
    string sig=MotArchive.U32(source,p).ToString("X8")+":"+bone;int occurrence;occurrences.TryGetValue(sig,out occurrence);occurrences[sig]=occurrence+1;
    var events=new MotionEvents{HeaderIndex=i,Key=sig+":"+occurrence};
    int stride=(MotArchive.U16(source,p)&2)!=0?8:16;
    for(int k=0;k<keys;k++){float t=MotArchive.F32(source,(int)time+k*4);if(float.IsNaN(t)||float.IsInfinity(t)||t<0)throw new InvalidDataException("イベント時刻が不正です。");events.Keys.Add(new MotionMarker{Time=t,Value=values==0?null:source.Skip((int)values+k*stride).Take(stride).ToArray()});}
    Events.Add(events);
   }
  }
  static bool IsTransform(int kind,int bone,int keys){return (kind&0x20)!=0&&(kind&0x40)==0&&(kind&15)!=0&&bone!=65535&&keys>0;}
  static void Guard(int frames,int channels){if(frames<1||frames>36001||(long)frames*Math.Max(1,channels)>2000000)throw new InvalidDataException("編集可能なフレーム数／トラック数の上限を超えます。");}
  static float[][] Clone(float[][] frame){return frame.Select(v=>(float[])v.Clone()).ToArray();}
  void Range(int start,int end){if(start<0||end<start||end>=Frames.Count)throw new InvalidDataException("フレーム範囲が不正です。");}
  public MotionClipboard Copy(int start,int end){
   Range(start,end);var copy=new MotionClipboard{Game=Game,Channels=Channels.Select(c=>new MotionChannel{Bone=c.Bone,Kind=c.Kind}).ToArray()};
   copy.Frames.AddRange(Frames.Skip(start).Take(end-start+1).Select(Clone));
   foreach(var e in Events)copy.Events[e.Key]=e.Keys.Where(k=>k.Time>=start/(float)Fps&&k.Time<(end+1)/(float)Fps).Select(k=>k.Clone(k.Time-start/(float)Fps)).ToList();
   return copy;
  }
  public void Delete(int start,int end){
   Range(start,end);if(end-start+1==Frames.Count)throw new InvalidDataException("最後の1フレームは削除できません。");
   if(opaqueTiming)throw new InvalidDataException("未知の時刻連動セクションがあるため、このSCHMの長さは変更できません。");
   float from=start/(float)Fps,to=(end+1)/(float)Fps,shift=(end-start+1)/(float)Fps;
   Frames.RemoveRange(start,end-start+1);
   foreach(var e in Events){e.Keys.RemoveAll(k=>k.Time>=from&&k.Time<to);foreach(var k in e.Keys)if(k.Time>=to)k.Time-=shift;}
  }
  public void Paste(int at,MotionClipboard copy,bool overwrite){
   if(copy==null||copy.Frames.Count==0)throw new InvalidDataException("先にフレームをコピーしてください。");
   if(copy.Game!=Game)throw new InvalidDataException("ゲーム規格が異なるフレームは、そのまま貼り付けできません。コピー元と貼り付け先の規格を確認してください。");
   if(at<0||at>Frames.Count)throw new InvalidDataException("貼り付け位置が不正です。");
   int newCount=overwrite?Math.Max(Frames.Count,at+copy.Frames.Count):Frames.Count+copy.Frames.Count;
   Guard(newCount,Channels.Select(c=>c.Key).Concat(copy.Channels.Select(c=>c.Key)).Distinct().Count());
   if((!overwrite||newCount!=Frames.Count)&&opaqueTiming)throw new InvalidDataException("未知の時刻連動セクションがあるため、このSCHMの長さは変更できません。");
   foreach(var channel in copy.Channels)if(!Channels.Any(c=>c.Key==channel.Key)){
    Channels.Add(new MotionChannel{Bone=channel.Bone,Kind=channel.Kind});
    for(int i=0;i<Frames.Count;i++){var frame=Frames[i].ToList();frame.Add(channel.Neutral());Frames[i]=frame.ToArray();}
   }
   var converted=copy.Frames.Select(f=>Channels.Select(c=>{int i=Array.FindIndex(copy.Channels,s=>s.Key==c.Key);return i<0?c.Neutral():(float[])f[i].Clone();}).ToArray()).ToList();
   float from=at/(float)Fps,shift=converted.Count/(float)Fps;
   if(overwrite){int n=Math.Min(converted.Count,Frames.Count-at);Frames.RemoveRange(at,n);Frames.InsertRange(at,converted);foreach(var e in Events)e.Keys.RemoveAll(k=>k.Time>=from&&k.Time<from+shift);}
   else{Frames.InsertRange(at,converted);foreach(var e in Events)foreach(var k in e.Keys)if(k.Time>=from)k.Time+=shift;}
   foreach(var e in Events){List<MotionMarker> markers;if(copy.Events.TryGetValue(e.Key,out markers))e.Keys.AddRange(markers.Select(k=>k.Clone(k.Time+from)));e.Keys.Sort((a,b)=>a.Time.CompareTo(b.Time));}
  }
  public void SetValue(int frame,int channel,int component,float value){Range(frame,frame);if(channel<0||channel>=Channels.Count||component<0||component>3||float.IsNaN(value)||float.IsInfinity(value))throw new InvalidDataException("数値が不正です。");Frames[frame][channel][component]=value;}
  public void Retime(int start,int end,double speed){
   Range(start,end);if(double.IsNaN(speed)||double.IsInfinity(speed)||speed<.01||speed>100)throw new InvalidDataException("速度倍率は0.01～100です。");
   if(opaqueTiming)throw new InvalidDataException("未知の時刻連動セクションがあるため、速度を変更できません。");
   int before=end-start+1,after=Math.Max(1,(int)Math.Round((before-1)/speed)+1);Guard(Frames.Count-before+after,Channels.Count);
   var samples=new List<float[][]>();
   for(int f=0;f<after;f++){
    double position=after==1?0:f*(before-1.0)/(after-1);int left=(int)Math.Floor(position),right=Math.Min(before-1,left+1);float t=(float)(position-left);
    samples.Add(Channels.Select((c,i)=>Enumerable.Range(0,4).Select(a=>Frames[start+left][i][a]+t*(Frames[start+right][i][a]-Frames[start+left][i][a])).ToArray()).ToArray());
   }
   Frames.RemoveRange(start,before);Frames.InsertRange(start,samples);
   float from=start/(float)Fps,to=end/(float)Fps,delta=(after-before)/(float)Fps;
   foreach(var events in Events)foreach(var k in events.Keys){if(k.Time>to)k.Time+=delta;else if(k.Time>=from)k.Time=from+(before==1?0:(k.Time-from)*(after-1)/(before-1));}
  }
  public void AddChannel(int bone,int kind){if(bone<0||bone>=65535||(kind!=1&&kind!=2&&kind!=4)||Channels.Any(c=>c.Bone==bone&&c.Kind==kind))throw new InvalidDataException("ボーンID／種類が不正か、既に存在しています。");Guard(Frames.Count,Channels.Count+1);var channel=new MotionChannel{Bone=bone,Kind=kind};Channels.Add(channel);for(int f=0;f<Frames.Count;f++){var values=Frames[f].ToList();values.Add(channel.Neutral());Frames[f]=values.ToArray();}}
  public byte[] Build(){
   if(Events.Any(e=>e.Keys.Count>65535))throw new InvalidDataException("イベントキー数がMOTの保存上限を超えています。");
   float duration=(Frames.Count-1)/(float)Fps;
   var headers=new List<byte[]>();var replacements=new Dictionary<int,int>();var consumed=new HashSet<int>();
   for(int i=0;i<trackCount;i++){
    byte[] h=source.Skip(16+i*32).Take(32).ToArray();int kind=MotArchive.U16(h,2),bone=MotArchive.U16(h,4),keys=MotArchive.U16(h,6);
    if(IsTransform(kind,bone,keys)){
     int c=Channels.FindIndex(t=>t.Bone==bone&&t.Kind==((kind&8)!=0?4:kind&15));
     if(c<0)continue;replacements[headers.Count]=c;consumed.Add(c);
    }
    headers.Add(h);
   }
   for(int c=0;c<Channels.Count;c++)if(!consumed.Contains(c)){var h=new byte[32];MotArchive.W16(h,2,0x20|Channels[c].Kind);MotArchive.W16(h,4,Channels[c].Bone);replacements[headers.Count]=c;headers.Add(h);}
   if(headers.Count>65535)throw new InvalidDataException("トラック数がMOTの保存上限を超えています。");
   var eventMap=Events.ToDictionary(e=>e.HeaderIndex);
   // Existing headers are never removed by this editor; original indexes are stable.
   var allPointers=new SortedSet<int>();for(int i=0;i<trackCount;i++)for(int f=16;f<=28;f+=4){int p=(int)MotArchive.U32(source,16+i*32+f);if(p!=0)allPointers.Add(p);}allPointers.Add(source.Length);
   var needed=new SortedSet<int>();for(int i=0;i<headers.Count;i++)if(!replacements.ContainsKey(i))for(int f=16;f<=28;f+=4)if(!eventMap.ContainsKey(i)||f>=24){int p=(int)MotArchive.U32(headers[i],f);if(p!=0)needed.Add(p);}
   using(var stream=new MemoryStream()){
    stream.SetLength(16+headers.Count*32);stream.Position=stream.Length;var relocated=new Dictionary<int,int>();var pointers=allPointers.ToArray();
    foreach(int p in needed){int index=Array.BinarySearch(pointers,p);relocated[p]=(int)stream.Position;stream.Write(source,p,(index+1<pointers.Length?pointers[index+1]:source.Length)-p);}
    for(int i=0;i<headers.Count;i++){
     var h=headers[i];int channel;
     if(replacements.TryGetValue(i,out channel)){
      var c=Channels[channel];MotArchive.W16(h,0,0x0204);MotArchive.W16(h,2,(MotArchive.U16(h,2)&~15)|c.Kind);MotArchive.W16(h,6,Frames.Count);MotArchive.WF(h,8,duration);
      MotArchive.W32(h,16,(uint)stream.Position);for(int f=0;f<Frames.Count;f++)WriteFloat(stream,f/(float)Fps);
      MotArchive.W32(h,20,(uint)stream.Position);
      foreach(var frame in Frames)foreach(float value in frame[channel])WriteFloat(stream,value);
      MotArchive.W32(h,24,0);MotArchive.W32(h,28,0);
     }else{
      MotionEvents events;if(eventMap.TryGetValue(i,out events)){
       MotArchive.W16(h,6,events.Keys.Count);MotArchive.WF(h,8,duration);MotArchive.W32(h,16,events.Keys.Count==0?0:(uint)stream.Position);foreach(var k in events.Keys)WriteFloat(stream,k.Time);
       bool hasValues=events.Keys.Any(k=>k.Value!=null);MotArchive.W32(h,20,hasValues?(uint)stream.Position:0);if(hasValues)foreach(var k in events.Keys){if(k.Value==null)throw new InvalidDataException("イベント値の形式が一致しません。");stream.Write(k.Value,0,k.Value.Length);}
      }
      for(int f=16;f<=28;f+=4)if(!eventMap.ContainsKey(i)||f>=24){int old=(int)MotArchive.U32(h,f);if(old!=0)MotArchive.W32(h,f,(uint)relocated[old]);}
     }
    }
    var result=stream.ToArray();Buffer.BlockCopy(source,0,result,0,16);MotArchive.W16(result,2,headers.Count);MotArchive.WF(result,12,duration);
    for(int i=0;i<headers.Count;i++)Buffer.BlockCopy(headers[i],0,result,16+i*32,32);
    MotArchive.ReadClip(result,0);return result;
   }
  }
  static void WriteFloat(Stream s,float value){var b=new byte[4];MotArchive.WF(b,0,value);s.Write(b,0,4);}
  public static byte[] New(int frames){if(frames<1||frames>36001)throw new InvalidDataException("フレーム数が不正です。");var raw=new byte[16];MotArchive.W32(raw,4,16);MotArchive.WF(raw,8,1f/Fps);MotArchive.WF(raw,12,(frames-1)/(float)Fps);return raw;}
 }
}
