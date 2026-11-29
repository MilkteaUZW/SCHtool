using System;using System.Collections.Generic;using System.Linq;using System.Runtime.InteropServices;using System.Windows.Forms;
using BrawlLib.Internal;using BrawlLib.Internal.Audio;
using Editor=BrawlCrate.UI.Model_Previewer.ModelEditControl.ModelEditControl;
namespace SCHtool {
 // One sound to play at a motion frame.
 public sealed class SoundCue {public int Frame,Id;public string Label;public bool AtEnd;public Func<IAudioSource> Source;public float Gain=1;}
 // Decoded 16-bit PCM.
 public sealed class PcmClip {public short[] Samples;public int Rate,Channels;}
 // Plays voice/SE cues in step with the model viewer's current frame.
 // Continuous playback (and single-frame steps) start the cues whose frame is passed; seeking or
 // jumping never plays the skipped cues; pause pauses the sounds that are already playing.
 public static class MotionSound {
  sealed class State {
   public Editor Editor;public readonly List<SoundCue> Cues=new List<SoundCue>();public readonly List<string> Notes=new List<string>();
   public readonly List<Voice> Voices=new List<Voice>();public int Last=-1;public bool WasPlaying,Paused,External;public ToolStripButton Toggle;public ToolStripLabel Label;public TrackBar Volume;public Timer Timer;
  }
  static readonly Dictionary<Editor,State> states=new Dictionary<Editor,State>();
  static readonly Dictionary<object,PcmClip> pcmCache=new Dictionary<object,PcmClip>();
  public static int Started;// count of started voices (tests)
  public static readonly List<int> StartedFrames=new List<int>();
  static bool Enabled {get{return ModelParts.Settings.Get("sound-sync/enabled")!="0";}set{ModelParts.Settings.Set("sound-sync/enabled",value?"":"0");}}
  static int VolumePercent {get{int v;return int.TryParse(ModelParts.Settings.Get("sound-sync/volume"),out v)?Math.Max(0,Math.Min(100,v)):80;}set{ModelParts.Settings.Set("sound-sync/volume",value.ToString());}}
  public static void Install(Editor editor){
   if(states.ContainsKey(editor))return;var s=new State{Editor=editor};states[editor]=s;
   var bar=new ToolStrip{Dock=DockStyle.Top,GripStyle=ToolStripGripStyle.Hidden,Name="SCHtoolSoundToolbar"};
   s.Toggle=new ToolStripButton("♪ 音声を同期再生"){CheckOnClick=true,Checked=Enabled,ToolTipText="コマンド一覧から再生したモーションに合わせて、SE・ボイスを鳴らします"};
   s.Toggle.CheckedChanged+=(o,e)=>{Enabled=s.Toggle.Checked;if(!s.Toggle.Checked)StopAll(s);UpdateLabel(s);};
   s.Volume=new TrackBar{Minimum=0,Maximum=100,TickFrequency=10,Value=VolumePercent,AutoSize=false,Height=24,Width=130};s.Volume.ValueChanged+=(o,e)=>{VolumePercent=s.Volume.Value;};
   s.Label=new ToolStripLabel("");
   bar.Items.Add(s.Toggle);bar.Items.Add(new ToolStripLabel("音量"));bar.Items.Add(new ToolStripControlHost(s.Volume));bar.Items.Add(s.Label);
   editor.Controls.Add(bar);editor.Controls.SetChildIndex(bar,editor.Controls.Count-1);
   s.Timer=new Timer{Interval=5};s.Timer.Tick+=(o,e)=>{try{Tick(s);}catch(Exception ex){s.Timer.Stop();Host.ReportError(ex);}};s.Timer.Start();
   editor.Disposed+=(o,e)=>{s.Timer.Dispose();StopAll(s);states.Remove(editor);};UpdateLabel(s);
  }
  static State Get(Editor editor){State s;return editor!=null&&states.TryGetValue(editor,out s)?s:null;}
  public static bool IsInstalled(Editor editor){return Get(editor)!=null;}
  public static void Clear(Editor editor){var s=Get(editor);if(s==null)return;StopAll(s);s.Cues.Clear();s.Notes.Clear();s.Last=-1;UpdateLabel(s);}
  public static void SetCues(Editor editor,IEnumerable<SoundCue> cues,IEnumerable<string> notes){var s=Get(editor);if(s==null)return;StopAll(s);s.Cues.Clear();s.Cues.AddRange(cues.OrderBy(c=>c.Frame));s.Notes.Clear();s.Notes.AddRange(notes);s.Last=Frame(s)-1;s.WasPlaying=false;UpdateLabel(s);}
  public static IList<SoundCue> Cues(Editor editor){var s=Get(editor);return s==null?(IList<SoundCue>)new SoundCue[0]:s.Cues.AsReadOnly();}
  public static IList<string> Notes(Editor editor){var s=Get(editor);return s==null?(IList<string>)new string[0]:s.Notes.AsReadOnly();}
  public static int PlayingVoices(Editor editor){var s=Get(editor);if(s==null)return 0;s.Voices.RemoveAll(v=>{if(v.Done){v.Dispose();return true;}return false;});return s.Voices.Count;}
  public static bool AnyPaused(Editor editor){var s=Get(editor);return s!=null&&s.Paused&&s.Voices.Count>0;}
  // Another player (the super-move viewer) drives the frame; treat it as continuous playback.
  public static void SetExternalPlaying(Editor editor,bool on){var s=Get(editor);if(s!=null)s.External=on;}
  public static void SetEnabled(Editor editor,bool on){var s=Get(editor);if(s!=null)s.Toggle.Checked=on;}
  public static void SetVolume(Editor editor,int percent){var s=Get(editor);if(s!=null)s.Volume.Value=Math.Max(0,Math.Min(100,percent));}
  static int Frame(State s){return Math.Max(0,s.Editor.CurrentFrame-1);}
  static void UpdateLabel(State s){if(s.Label==null)return;if(s.Cues.Count==0&&s.Notes.Count==0){s.Label.Text=s.Toggle.Checked?"（コマンド一覧からモーションを再生すると、SE・ボイスも鳴ります）":"音声オフ";s.Label.ToolTipText="";return;}
   s.Label.Text=(s.Toggle.Checked?"":"音声オフ / ")+"SE・ボイス "+s.Cues.Count+"件"+(s.Notes.Count>0?"　タイミング未確定など鳴らさない音 "+s.Notes.Count+"件":"");
   s.Label.ToolTipText=string.Join("\n",s.Cues.Select(c=>(c.AtEnd?"モーション終了時":c.Frame+"フレーム目")+"："+c.Label).Concat(s.Notes));}
  // Called every few milliseconds.
  static void Tick(State s){
   s.Voices.RemoveAll(v=>{if(v.Done){v.Dispose();return true;}return false;});
   var editor=s.Editor;if(editor.IsDisposed)return;int frame=Frame(s);bool playing=editor.Playing||s.External;
   if(!s.Toggle.Checked||s.Cues.Count==0){s.Last=frame;s.WasPlaying=playing;return;}
   if(playing&&!s.WasPlaying){ // play / resume
    if(s.Paused&&frame==s.Last){foreach(var v in s.Voices)v.Resume();}else{StopAll(s);if(frame==0)s.Last=-1;}
    s.Paused=false;
   }
   else if(!playing&&s.WasPlaying&&!(frame>=Math.Max(0,editor.MaxFrame-1)&&!editor.Loop)){foreach(var v in s.Voices)v.Pause();s.Paused=true;} // reaching the last frame lets sounds finish
   s.WasPlaying=playing;
   if(frame==s.Last)return;
   int end=Math.Max(0,editor.MaxFrame-1);
   if(playing){
    int step=frame-s.Last;
    if(step>0&&step<=12)Fire(s,s.Last,frame,end);
    else if(step<0&&editor.Loop&&s.Last>=end-12&&frame<=12){Fire(s,s.Last,end,end);Fire(s,-1,frame,end);} // loop wrap
    else StopAll(s); // seek during playback: no burst
   }else{
    // Paused: a single-frame step forward plays the cues of that frame; any other move silences.
    StopAll(s);if(frame==s.Last+1)Fire(s,s.Last,frame,end);
   }
   s.Last=frame;
  }
  static void Fire(State s,int after,int upto,int end){foreach(var c in s.Cues){int f=c.AtEnd?end:c.Frame;if(f>after&&f<=upto)Start(s,c,f);}}
  static void Start(State s,SoundCue c,int frame){var pcm=Decode(c);if(pcm==null)return;var v=Voice.Play(pcm,c.Gain*s.Volume.Value/100f);if(v!=null){s.Voices.Add(v);Started++;StartedFrames.Add(frame);}}
  static void StopAll(State s){foreach(var v in s.Voices)v.Dispose();s.Voices.Clear();s.Paused=false;}
  static PcmClip Decode(SoundCue c){
   IAudioSource source;try{source=c.Source();}catch(Exception){return null;}if(source==null)return null;PcmClip clip;if(pcmCache.TryGetValue(source,out clip))return clip;
   var streams=source.CreateStreams();if(streams==null||streams.Length==0||streams[0]==null)return null;
   try{var st=streams[0];if(st.BitsPerSample!=16||st.Channels<1||st.Channels>2||st.Samples<=0)return null;st.IsLooping=false;st.SamplePosition=0;int total=Math.Min(st.Samples,st.Frequency*30);var data=new short[total*st.Channels];
    IntPtr buffer=Marshal.AllocHGlobal(4096*st.Channels*2);try{int done=0;while(done<total){int n=st.ReadSamples((VoidPtr)buffer,Math.Min(4096,total-done));if(n<=0)break;Marshal.Copy(buffer,data,done*st.Channels,n*st.Channels);done+=n;}}finally{Marshal.FreeHGlobal(buffer);}
    clip=new PcmClip{Samples=data,Rate=st.Frequency,Channels=st.Channels};}
   finally{foreach(var st in streams)if(st!=null)st.Dispose();}
   if(pcmCache.Count>64)pcmCache.Clear();pcmCache[source]=clip;return clip;
  }
  // ---- winmm waveOut: each voice is an independent stream, so several sounds overlap like in game ----
  sealed class Voice:IDisposable {
   [StructLayout(LayoutKind.Sequential)]struct WaveFormat {public short Tag,Channels;public int Rate,Bytes;public short Align,Bits,Size;}
   [StructLayout(LayoutKind.Sequential)]struct WaveHeader {public IntPtr Data;public int Length,Recorded;public IntPtr User;public int Flags,Loops;public IntPtr Next,Reserved;}
   [DllImport("winmm.dll")]static extern int waveOutOpen(out IntPtr h,int device,ref WaveFormat f,IntPtr cb,IntPtr inst,int flags);
   [DllImport("winmm.dll")]static extern int waveOutPrepareHeader(IntPtr h,IntPtr hdr,int size);
   [DllImport("winmm.dll")]static extern int waveOutUnprepareHeader(IntPtr h,IntPtr hdr,int size);
   [DllImport("winmm.dll")]static extern int waveOutWrite(IntPtr h,IntPtr hdr,int size);
   [DllImport("winmm.dll")]static extern int waveOutPause(IntPtr h);
   [DllImport("winmm.dll")]static extern int waveOutRestart(IntPtr h);
   [DllImport("winmm.dll")]static extern int waveOutReset(IntPtr h);
   [DllImport("winmm.dll")]static extern int waveOutClose(IntPtr h);
   IntPtr handle,header,data;bool disposed;
   public bool Done {get{if(disposed)return true;var h=(WaveHeader)Marshal.PtrToStructure(header,typeof(WaveHeader));return (h.Flags&1)!=0;}}
   public static Voice Play(PcmClip clip,float gain){
    var f=new WaveFormat{Tag=1,Channels=(short)clip.Channels,Rate=clip.Rate,Bits=16,Align=(short)(clip.Channels*2),Bytes=clip.Rate*clip.Channels*2};
    var v=new Voice();if(waveOutOpen(out v.handle,-1,ref f,IntPtr.Zero,IntPtr.Zero,0)!=0)return null;
    int bytes=clip.Samples.Length*2;v.data=Marshal.AllocHGlobal(bytes);var scaled=new short[clip.Samples.Length];float g=Math.Max(0,gain);for(int i=0;i<scaled.Length;i++){float x=clip.Samples[i]*g;scaled[i]=(short)(x>32767?32767:x< -32768?-32768:x);}Marshal.Copy(scaled,0,v.data,scaled.Length);
    v.header=Marshal.AllocHGlobal(Marshal.SizeOf(typeof(WaveHeader)));Marshal.StructureToPtr(new WaveHeader{Data=v.data,Length=bytes},v.header,false);
    waveOutPrepareHeader(v.handle,v.header,Marshal.SizeOf(typeof(WaveHeader)));waveOutWrite(v.handle,v.header,Marshal.SizeOf(typeof(WaveHeader)));return v;
   }
   public void Pause(){if(!disposed)waveOutPause(handle);}
   public void Resume(){if(!disposed)waveOutRestart(handle);}
   public void Dispose(){if(disposed)return;disposed=true;waveOutReset(handle);waveOutUnprepareHeader(handle,header,Marshal.SizeOf(typeof(WaveHeader)));waveOutClose(handle);Marshal.FreeHGlobal(header);Marshal.FreeHGlobal(data);}
  }
 }
}
