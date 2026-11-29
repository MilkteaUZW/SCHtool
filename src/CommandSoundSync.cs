using System;using System.Collections.Generic;using System.Globalization;using System.Linq;using System.Text.RegularExpressions;using BrawlLib.Internal.Audio;
namespace SCHtool {
 // 2.7 item 5: frame of each SE relative to its motion, shared by the list display and synced playback.
 // A sound is placed only when the trace proves its timing:
 //  - no wait command between the motion command and the sound -> motion frame 0
 //  - after a "wait until frame N" command following the motion -> frame N
 //  - after a "wait for motion end" command following the motion -> the motion's last frame
 // Anything else is "タイミング未確定" and is never played.
 public sealed partial class CommandWorkbench {
  public sealed class SoundTiming {public CommandEvent Motion;public int Frame=-1;public bool AtEnd;public bool Known {get{return Motion!=null&&(Frame>=0||AtEnd);}}}
  static string StageOf(string timing){var m=Regex.Match(timing??"","^(第\\d+段) / ");return m.Success?m.Groups[1].Value:"";}
  static string BareTiming(string timing){var m=Regex.Match(timing??"","^第\\d+段 / ");return m.Success?timing.Substring(m.Length):(timing??"");}
  public static SoundTiming ResolveTiming(CommandPath path,CommandEvent ev){
   var result=new SoundTiming();if(path==null||ev==null)return result;int index=path.Events.IndexOf(ev);if(index<0)return result;string stage=StageOf(ev.Timing);
   for(int i=index-1;i>=0;i--){var e=path.Events[i];if(StageOf(e.Timing)!=stage)break;if(e.Kind!="MOT")continue;result.Motion=e;
    if(ev.Wait==e.Wait){result.Frame=0;return result;}
    string t=BareTiming(ev.Timing);int plus=0;var pm=Regex.Match(t,"^(.*)（＋(\\d+)）$");if(pm.Success){t=pm.Groups[1].Value;plus=int.Parse(pm.Groups[2].Value);}var m=Regex.Match(t,"^SEQフレーム ([0-9.]+)$");float f;
    if(m.Success&&float.TryParse(m.Groups[1].Value,NumberStyles.Float,CultureInfo.InvariantCulture,out f)){result.Frame=(int)Math.Round(f)+plus;return result;}
    if(t=="モーション終了待ち後"&&plus==0){result.AtEnd=true;return result;}
    return result;}
   // Sounds issued just before a motion command with no wait in between start together with it.
   for(int i=index+1;i<path.Events.Count;i++){var e=path.Events[i];if(StageOf(e.Timing)!=stage||e.Wait!=ev.Wait)break;if(e.Kind=="MOT"){result.Motion=e;result.Frame=0;return result;}}
   return result;
  }
  string SoundTimingText(CommandPath path,CommandEvent ev){
   var t=ResolveTiming(path,ev);string stage=StageOf(ev.Timing);stage=stage.Length==0?"":stage+"・";
   if(!t.Known)return stage+"タイミング未確定";if(t.AtEnd)return stage+"モーション終了時";return stage+(t.Frame==0?"モーション開始と同時":t.Frame+"フレーム目");
  }
  string EventTiming(CommandPath path,CommandEvent ev){return ev.Kind=="SE"?SoundTimingText(path,ev):EventTiming(ev);}
  // Builds the cues for one previewed motion and hands them to the model viewer.
  void ApplySounds(CommandPath path,CommandEvent motion){
   var editor=MotEditorIntegration.LastEditor;if(editor==null||!MotionSound.IsInstalled(editor))return;
   var cues=new List<SoundCue>();var notes=new List<string>();BuildSoundCues(path,motion,cues,notes);
   MotionSound.SetCues(editor,cues,notes);
   if(cues.Count>0||notes.Count>0)status.Text+="　SE・ボイス：同期 "+cues.Count+"件"+(notes.Count>0?"、鳴らさない "+notes.Count+"件（タイミング未確定など）":"");
  }
  public void BuildSoundCues(CommandPath path,CommandEvent motion,List<SoundCue> cues,List<string> notes){
   if(path!=null&&motion!=null&&path.Events.Contains(motion)){
    var f=SoundWindow(false);var catalog=f==null?null:f.Catalog;
    foreach(var ev in path.Events.Where(e=>e.Kind=="SE")){
     var t=ResolveTiming(path,ev);
     bool mine=t.Motion==motion||(t.Motion==null&&Related(path,ev,motion));if(!mine)continue;
     string name=SoundLabel(ev);
     if(ev.Sound!=null&&Document.Sounds.IsMuted(ev.Sound))continue; // muted rows do not sound in game either
     if(!t.Known){notes.Add(name+"：タイミング未確定のため鳴らしません");continue;}
     int id=SoundId(ev);if(id<0){notes.Add(name+"：鳴る音が実行時に決まるため鳴らしません");continue;}
     if(catalog==null){notes.Add("No."+id+"：BRSARが読み込まれていないため鳴らしません");continue;}
     var entry=catalog.Find(id);if(entry==null){notes.Add("No."+id+"：BRSARにない音です");continue;}
     if(entry.Stream){notes.Add(name+"：外部BRSTMの音は同期再生しません（SE一覧で試聴できます）");continue;}
     var node=entry.Node;cues.Add(new SoundCue{Frame=t.AtEnd?0:t.Frame,AtEnd=t.AtEnd,Id=id,Label=name,Source=()=>(IAudioSource)node,Gain=Math.Max(0.05f,node.Volume/127f)});
    }
   }
  }
  // An untimed sound belongs to the motion it follows in the same stage (used only to report it).
  static bool Related(CommandPath path,CommandEvent ev,CommandEvent motion){int a=path.Events.IndexOf(motion),b=path.Events.IndexOf(ev);if(b<a||StageOf(ev.Timing)!=StageOf(motion.Timing))return false;for(int i=a+1;i<b;i++)if(path.Events[i].Kind=="MOT")return false;return true;}
 }
}
