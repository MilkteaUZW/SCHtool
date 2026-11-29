using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BrawlLib.SSBB.ResourceNodes;
namespace SCHtool {
 public sealed class MotTrack {
  public int BoneId,Kind;public float[] Times;public float[][] Values;
  public float[] Sample(float time){int i=Array.BinarySearch(Times,time);if(i>=0)return Values[i];i=~i;if(i==0)return Values[0];if(i==Times.Length)return Values[i-1];float t=(time-Times[i-1])/(Times[i]-Times[i-1]);var v=new float[4];for(int j=0;j<4;j++)v[j]=Values[i-1][j]+t*(Values[i][j]-Values[i-1][j]);return v;}
 }
 public sealed class MotClip {
  public int Id;public MotionGame Game=MotionGame.SuperClimaxHeroes;public float Duration;public readonly List<MotTrack> Tracks=new List<MotTrack>();
  public override string ToString(){return "0x"+Id.ToString("X4")+"  ("+Duration.ToString("0.00")+" s / "+Tracks.Count+" tracks)";}
 }
 public sealed class MotMotion {
  public readonly List<MotClip> Clips=new List<MotClip>();
  static void Range(byte[] b,long p,long n){if(p<0||n<0||p+n>b.Length)throw new InvalidDataException("MOTのデータ範囲が不正です。offset="+p+" size="+n+" file="+b.Length);}
  static int U16(byte[] b,int p){Range(b,p,2);return b[p]<<8|b[p+1];}
  static int I32(byte[] b,int p){Range(b,p,4);uint v=(uint)b[p]<<24|(uint)b[p+1]<<16|(uint)b[p+2]<<8|b[p+3];if(v>int.MaxValue)throw new InvalidDataException("MOTのオフセットが不正です。");return (int)v;}
  static float Float(byte[] b,int p,bool shortFloat){Range(b,p,shortFloat?2:4);uint v=shortFloat?(uint)U16(b,p)<<16:(uint)b[p]<<24|(uint)b[p+1]<<16|(uint)b[p+2]<<8|b[p+3];float f=BitConverter.ToSingle(BitConverter.GetBytes(v),0);if(float.IsNaN(f)||float.IsInfinity(f))throw new InvalidDataException("MOTに不正な数値が含まれています。");return f;}
  public static MotMotion Parse(byte[] b,MotionGame game=MotionGame.Unknown){
   if(game==MotionGame.Unknown)game=MotProfiles.Detect(b);
   if(b.Length==0)throw new InvalidDataException("空のMOTです。この項目にはモーションが格納されていません。");
   Range(b,0,16);if(I32(b,8)!=16||I32(b,12)!=b.Length)throw new InvalidDataException("対応するWii版MOTではありません。");
   int count=U16(b,6),baseId=U16(b,4);Range(b,16,count*4L);var motion=new MotMotion();
   for(int id=0;id<count;id++){
    int start=I32(b,16+id*4);if(start==0)continue;Range(b,start,16);if(I32(b,start+4)!=16)throw new InvalidDataException("MOT内のモーションヘッダーが不正です。");
    var clip=new MotClip{Id=baseId+id,Game=game,Duration=Float(b,start+12,false)};if(clip.Duration<0||clip.Duration>600)throw new InvalidDataException("MOTの再生時間が範囲外です。");int tracks=U16(b,start+2);Range(b,start+16,tracks*32L);
    for(int i=0;i<tracks;i++){
     int p=start+16+i*32,format=U16(b,p),kind=U16(b,p+2),bone=U16(b,p+4),keys=U16(b,p+6);
     if((kind&0x40)!=0||(kind&0x20)==0||keys==0||bone==0xFFFF)continue;
     bool small=(format&2)!=0;if(!small&&(format&4)==0)throw new InvalidDataException("未対応のMOT座標形式: 0x"+format.ToString("X4"));
     int time=checked(start+I32(b,p+16)),values=checked(start+I32(b,p+20));Range(b,time,keys*4L);Range(b,values,keys*(small?8L:16L));
     var track=new MotTrack{BoneId=bone,Kind=kind&15,Times=new float[keys],Values=new float[keys][]};
     for(int k=0;k<keys;k++){track.Times[k]=Float(b,time+k*4,false);if(track.Times[k]<0||(k>0&&track.Times[k]<track.Times[k-1]))throw new InvalidDataException("MOTのキー時刻が不正です。");track.Values[k]=new float[4];for(int a=0;a<4;a++)track.Values[k][a]=Float(b,values+(k*4+a)*(small?2:4),small);}
     clip.Tracks.Add(track);
    }
    motion.Clips.Add(clip);
   }
   if(motion.Clips.Count==0)throw new InvalidDataException("MOT内に再生できるモーションがありません。");return motion;
  }
 }
}
