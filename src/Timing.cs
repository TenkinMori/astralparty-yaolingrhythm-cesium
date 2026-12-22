using System;
using System.Collections.Generic;
namespace YaolingRhythm {
 internal static class Timing {
  internal static int SpeedFromTravel(int ms)=>Math.Max(1,Math.Min(10,(int)Math.Round(3600.0/Math.Max(400,Math.Min(3000,ms)))));
  internal static int NextSpeed(int current)=>current>=10?1:current+1;
  internal static float DepthPerMs(int level,int bpm){
   // Legacy SingleNoteController uses beatBegin - CurrentBeat, not elapsed seconds.
   if(bpm<1||bpm>1000)bpm=120;
   return level*5f*bpm/60000f;
  }
  // Same order as the original pass, AC and AP sprites.
  internal static int ClearRank(bool success,int[] hits){
   if(!success||hits[0]+hits[1]+hits[2]+hits[3]+hits[4]==0)return 0;
   if(hits[0]!=0)return 1;
   return hits[1]+hits[2]>0?2:3;
  }
  internal const int Window=300, Release=50, FullHealth=1000;
  static readonly int[] Points={0,2,5,8,10}, Health={-50,0,1,3,4};
  // Audio follows the unshifted playback clock, independently of input calibration.
  internal static bool CanFinish(int playbackMs,int chartMs,int lastNoteMs,int audioMs)=>
   chartMs>=lastNoteMs && (audioMs>0?playbackMs>=audioMs+200:chartMs>=lastNoteMs+850);
  internal static int LoopEnd(float progress)=>Math.Max(1,(int)Math.Ceiling(progress));
  internal static bool ShowHold(Note n,bool down,int now)=>down&&n!=null&&n.state==1&&now<n.end;
  internal static int Grade(int delta){
   long d=Math.Abs((long)delta);
   return d<=20?4:d<=50?3:d<=200?2:d<=Window?1:0;
  }
  internal static int Value(int grade)=>Points[grade];
  internal static int Apply(int hp,int grade)=>Math.Max(0,Math.Min(FullHealth,hp+Health[grade]));
  internal static Note Nearest(List<Note> notes,int start,int lane,int now){
   Note result=null;int best=Window+1;
   for(int i=start;i<notes.Count;i++){
    var n=notes[i]; if(n.t>now+Window)break;
    if(n.k!=lane||n.state!=0)continue;
    int gap=Math.Abs(now-n.t);
    if(gap<best){result=n;best=gap;}
   }
   return result;
  }
 }
}
