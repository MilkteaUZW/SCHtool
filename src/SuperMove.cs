using System;using System.Collections.Generic;using System.Linq;using System.Text.RegularExpressions;
namespace SCHtool {
 // 2.7 item 7: placement and timing of a super move, derived from the character SEQ.
 //  - Attacker: the motions the super action starts, in trace order. A motion started after a
 //    "wait for motion end" begins when the previous one ends; after "wait until frame N" it begins at N.
 //  - Camera: cam/chr/<key>/0000.brsca holds one SCN0 per cut (EX_00, EX_01 ...). A cut is paired with
 //    the attacker motion of the same order when its length matches the motion's length.
 //  - Opponent: the action that plays the remaining super-bank motions. Each of its motions starts with the
 //    attacker motion of the same length (they are authored as pairs). The attacker stores its position and
 //    moves the opponent there (08010261 2A0C + 3403023F 5 <saved position>), so both share one origin.
 public sealed class SuperSegment {
  public int MotionId,Start,Duration;public string Camera;public bool StartKnown=true;public string Basis="";public CommandPath Path;public CommandEvent Event;
  public int End {get{return Start+Duration;}}
 }
 public sealed class SuperPlan {
  public int Action=-1,VictimAction=-1;public bool OpponentMovedToAttacker;
  public readonly List<SuperSegment> Attacker=new List<SuperSegment>(),Victim=new List<SuperSegment>();public readonly List<string> Notes=new List<string>();
  public int Total {get{return Math.Max(1,Attacker.Concat(Victim).Select(s=>s.End).DefaultIfEmpty(1).Max()+1);}}
  public static readonly string[] NotReproduced={
   "エフェクト（パーティクル・BREFF）の描画は再現しません。エフェクトのモデル（BRRES）は［追加モデル］で表示できます。",
   "画面効果（フラッシュ、ブラー、カットイン画像、画面の揺れ）は再現しません。",
   "ステージ・背景は表示しません。",
   "ヒットストップ・スローなど、ゲーム中の時間の変化は再現しません（60fpsで再生）。",
   "相手の向き（SEQの向き指定3404）の意味は未解析のため、攻撃側と同じ原点・同じ向きに置いています。ずれる場合は手動で調整してください。"};
 }
 public static class SuperMoveAnalysis {
  static int W(byte[] b,int p){return unchecked((int)MotArchive.U32(b,p));}
  static string Bare(string t){var m=Regex.Match(t??"","^第\\d+段 / ");return m.Success?t.Substring(m.Length):(t??"");}
  // Actions whose first motion is in the super-move bank (0030.mot).
  public static int[] CandidateActions(CommandDocument doc,ICollection<int> superIds){
   var result=new List<int>();if(doc==null)return result.ToArray();
   for(int a=0;a<512;a++){var first=doc.Trace(a).Select(p=>p.Events.FirstOrDefault(e=>e.Kind=="MOT"&&e.Id>=0)).Where(e=>e!=null).Select(e=>e.Id).ToArray();if(first.Any(superIds.Contains))result.Add(a);}
   return result.ToArray();
  }
  static List<SuperSegment> Timeline(CommandDocument doc,int action,Func<int,int> frames,Func<int,bool> keep){
   var best=doc.Trace(action).OrderByDescending(p=>p.Events.Where(e=>e.Kind=="MOT"&&e.Id>=0&&keep(e.Id)).Select(e=>e.Id).Distinct().Count()).FirstOrDefault();var list=new List<SuperSegment>();if(best==null)return list;
   CommandEvent previous=null;
   foreach(var e in best.Events.Where(x=>x.Kind=="MOT"&&x.Id>=0)){
    if(previous!=null&&previous.Id==e.Id&&previous.Wait==e.Wait)continue;
    if(list.Count>0&&list[list.Count-1].MotionId==e.Id){previous=e;continue;}// the same motion restarted right away (e.g. after a 1-frame wait): one segment
    if(list.Count==0&&!keep(e.Id)){previous=e;continue;}// lead-in motion (e.g. idle) before the super starts
    int length=Math.Max(1,frames(e.Id)-1);var seg=new SuperSegment{MotionId=e.Id,Duration=length,Path=best,Event=e};
    if(list.Count==0){seg.Start=0;seg.Basis="技の開始時";}
    else{var p=list[list.Count-1];string t=Bare(e.Timing);int plus=0;var pm=Regex.Match(t,"^(.*)（＋(\\d+)）$");if(pm.Success){t=pm.Groups[1].Value;plus=int.Parse(pm.Groups[2].Value);}var m=Regex.Match(t,"^SEQフレーム ([0-9]+)");string after=plus>0?"、さらに"+plus+"フレーム待って開始":"";
     if(previous!=null&&e.Wait==previous.Wait){seg.Start=p.Start;p.Duration=0;seg.Basis="前のモーションの直後（待ちなし）";}
     else if(t=="モーション終了待ち後"){seg.Start=p.End+plus;seg.Basis="前のモーションの終了を待って"+(plus>0?"、さらに"+plus+"フレーム後に":"")+"開始";}
     else if(m.Success){seg.Start=p.Start+Math.Min(p.Duration,int.Parse(m.Groups[1].Value))+plus;seg.Basis="前のモーションの"+m.Groups[1].Value+"フレーム目"+after+(plus>0?"":"で開始");}
     else{seg.Start=p.End;seg.StartKnown=false;seg.Basis="待ち時間を特定できないため、前のモーションの終了後と仮定";}}
    list.Add(seg);previous=e;
   }
   return list;
  }
  public static SuperPlan Analyze(CommandDocument doc,int action,ICollection<int> superIds,Func<int,int> frames,IList<KeyValuePair<string,int>> scenes){
   var plan=new SuperPlan{Action=action};if(doc==null||action<0)return plan;
   plan.Attacker.AddRange(Timeline(doc,action,frames,id=>superIds.Contains(id)));
   if(plan.Attacker.Count==0)plan.Notes.Add("この動作から超必殺技用のモーションを特定できませんでした。");
   // Camera cuts
   var used=new HashSet<string>();
   for(int k=0;k<plan.Attacker.Count;k++){var seg=plan.Attacker[k];string name="EX_"+k.ToString("00");
    Func<int,bool> fits=f=>Math.Abs(f-seg.Duration)<=1;
    var exact=scenes.FirstOrDefault(s=>s.Key==name&&fits(s.Value));
    var any=exact.Key!=null?exact:scenes.FirstOrDefault(s=>!used.Contains(s.Key)&&fits(s.Value)&&s.Key.StartsWith("EX_"));
    if(any.Key!=null){seg.Camera=any.Key;used.Add(any.Key);}else plan.Notes.Add("モーション"+seg.MotionId.ToString("X4")+"に対応するカメラ（長さ"+seg.Duration+"フレーム）が見つかりません。この区間はカメラを動かしません。");}
   // Opponent
   var attackerIds=new HashSet<int>(plan.Attacker.Select(s=>s.MotionId));var rest=new HashSet<int>(superIds.Where(id=>!attackerIds.Contains(id)));
   if(rest.Count>0){
    int bestAction=-1,bestCount=0;for(int a=0;a<512;a++){if(a==action)continue;int c=doc.Trace(a).SelectMany(p=>p.Events).Where(e=>e.Kind=="MOT"&&rest.Contains(e.Id)).Select(e=>e.Id).Distinct().Count();if(c>bestCount){bestCount=c;bestAction=a;}}
    if(bestAction>=0){plan.VictimAction=bestAction;var victim=Timeline(doc,bestAction,frames,id=>rest.Contains(id));var own=victim.Select(v=>v.Start).ToArray();
     for(int i=0;i<victim.Count;i++){var v=victim[i];var pair=plan.Attacker.Where(a=>a.Duration==v.Duration&&a.Duration>0).ToList();
      if(pair.Count==1){v.Start=pair[0].Start;v.Basis="長さが同じ攻撃側モーション"+pair[0].MotionId.ToString("X4")+"と同時に開始";v.StartKnown=true;}
      else if(i>0&&victim[i-1].StartKnown&&v.StartKnown){v.Start=victim[i-1].Start+(own[i]-own[i-1]);v.Basis="相手側の前のモーションから："+v.Basis;}
      else{v.StartKnown=false;v.Basis="攻撃側との時間の対応を特定できません（"+(pair.Count>1?"同じ長さのモーションが複数":"同じ長さのモーションなし")+"）。技の開始時に置いています";v.Start=0;}}
     plan.Victim.AddRange(victim);}
   }
   if(plan.VictimAction<0)plan.Notes.Add("相手側の動作（やられモーション）をSEQから特定できませんでした。相手は待機姿勢で表示します。");
   plan.OpponentMovedToAttacker=MovesPartnerToSelf(doc,action);
   if(plan.VictimAction>=0&&!plan.OpponentMovedToAttacker)plan.Notes.Add("相手を移動させるSEQ命令が見つからないため、相手の位置は攻撃側と同じ原点と仮定しています。");
   foreach(var s in plan.Attacker.Concat(plan.Victim).Where(s=>!s.StartKnown))plan.Notes.Add("モーション"+s.MotionId.ToString("X4")+"の開始時刻は未確定です："+s.Basis);
   return plan;
  }
  // 07016C00 var 61000000 4A4..4AC stores the own position; 08010261 2A0C selects the partner; 3403023F 5 <vars> moves it there.
  public static bool MovesPartnerToSelf(CommandDocument doc,int action){
   byte[] b=doc.Bytes;if(doc.ActionTable<0||action<0||action>=512)return false;int start=W(b,doc.ActionTable+4*action);if(start<32||start>=b.Length)return false;
   var starts=new Queue<int>(new[]{start});var seen=new HashSet<int>();
   while(starts.Count>0&&seen.Count<16){int s=starts.Dequeue();if(!seen.Add(s))continue;
    for(int p=s;p+12<=b.Length&&p<s+0x800;p+=4){int op=W(b,p);
     if((op==0x013c0000||op==0x01320000)&&p+8<=b.Length){int to=W(b,p+4);if(to>=32&&to<b.Length&&to%4==0)starts.Enqueue(to);if(op==0x01320000)break;}
     if(op==0x08010261&&W(b,p+4)==0x2a0c){for(int q=p+8;q+8<=b.Length&&q<p+64;q+=4)if(W(b,q)==0x3403023f&&W(b,q+4)==5)return true;}
     if(op==0x02000000)break;}}
   return false;
  }
 }
}
