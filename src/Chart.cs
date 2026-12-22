using System;
using System.IO;
using System.Collections.Generic;
using System.Globalization;
using CesiumLoader.SDK.Configuration;
namespace YaolingRhythm {
internal class Note {
 public int t,k,end,state,value;
 public Note(int time,int lane,int stop=0){t=time;k=lane;end=stop;}
}
internal class Chart {
 public string title,artist,diff,audio="",path;
 public int keys,bpm=120,skips;
 public List<Note> notes=new List<Note>();
 public bool guide;
 public int finish,holds;

 public string Id {
  get {uint h=2166136261;unchecked{foreach(char c in title+artist+diff+keys)h=(h^c)*16777619;
   foreach(var n in notes)h=(h^(uint)n.t^(uint)(n.k<<23)^(uint)n.end)*16777619;}return h.ToString("X8");}
 }
 static void Check(bool b,string msg){if(!b)throw new Exception(msg);}
 static double Num(string n){return double.Parse(n,CultureInfo.InvariantCulture);}
 static int I(string n){return int.Parse(n,CultureInfo.InvariantCulture);}
 public static Chart Read(string file,int stdKeys){
  var text=File.ReadAllText(file);Check(text.Length<=10000000,"谱面过大");
  var c=new Chart();
  if(file.EndsWith(".osu",StringComparison.OrdinalIgnoreCase))c.Osu(text,stdKeys);else c.Json(text);
  Check(c.keys==4||c.keys==7,"仅支持 4K 和 7K");
  Check(c.notes.Count>0&&c.notes.Count<=60000,"音符数量不正确");
  Check(c.bpm>0&&c.bpm<=1000,"BPM 超出范围");
  Check(!string.IsNullOrEmpty(c.title),"缺少曲名");
  c.notes.Sort((a,b)=>a.t!=b.t?a.t.CompareTo(b.t):a.k.CompareTo(b.k));
  var prev=new Note[c.keys];
  foreach(var n in c.notes){
   Check(n.k>=0&&n.k<c.keys&&n.t>=0&&n.t<3600000&&(n.end==0||(n.end>n.t&&n.end<3600000)),"音符时间或轨道错误");
   var p=prev[n.k];Check(p==null||(p.t<n.t&&p.end<=n.t),"同轨重叠 "+n.t+"ms");
   prev[n.k]=n;c.finish=Math.Max(c.finish,Math.Max(n.end,n.t));if(n.end>0)c.holds++;
  }
  return c;
 }
 static int IntVal(object o){
  double d=Convert.ToDouble(o,CultureInfo.InvariantCulture);
  Check(o!=null&&d>=0&&d<=3600000&&d==Math.Floor(d),"需要整数毫秒和轨道编号");return (int)d;
 }
 void Json(string text){
  var d=CesiumJson.Deserialize(text) as Dictionary<string,object>;Check(d!=null,"需要 JSON 对象");
  title=CesiumJson.GetString(d,"title","未命名");artist=CesiumJson.GetString(d,"artist","自制谱");diff=CesiumJson.GetString(d,"difficulty","Custom");
  audio=CesiumJson.GetString(d,"audio","");keys=CesiumJson.GetInt(d,"keys",4);bpm=(int)Math.Round(CesiumJson.GetDouble(d,"bpm",120));
  var list=d["notes"] as List<object>;Check(list!=null,"notes 必须是数组");
  foreach(var item in list){
   var row=item as List<object>;Check(row!=null&&(row.Count==2||row.Count==3),"音符格式错误");
   int stop=row.Count==3?IntVal(row[2]):0;Check(row.Count==2||stop>0,"长按结束时间错误");
   notes.Add(new Note(IntVal(row[0]),IntVal(row[1]),stop));
  }
 }
 void Osu(string text,int stdKeys){
  var d=new Dictionary<string,string>();var points=new List<string[]>();var hits=new List<string[]>();
  string sec="";
  foreach(var raw in text.Split('\n')){
   string l=raw.Trim();if(l.Length==0||l.StartsWith("//"))continue;
   if(l[0]=='['){sec=l;continue;}
   if(sec=="[TimingPoints]")points.Add(l.Split(','));
   else if(sec=="[HitObjects]")hits.Add(l.Split(','));
   else if(sec=="[General]"||sec=="[Metadata]"||sec=="[Difficulty]"){
    int i=l.IndexOf(':');if(i>0)d[l.Substring(0,i).Trim()]=l.Substring(i+1).Trim();
   }
  }
  string Get(string key,string fallback=""){return d.TryGetValue(key,out var v)&&v.Length>0?v:fallback;}
  int mode=I(Get("Mode","0"));Check(mode==3||mode==0,"仅支持 mania 或标准模式");
  keys=mode==3?(int)Num(Get("CircleSize","0")):stdKeys;Check(keys==4||keys==7,"仅支持 4K 和 7K");
  title=Get("TitleUnicode",Get("Title"));artist=Get("ArtistUnicode",Get("Artist"));diff=Get("Version","osu!");
  audio=Get("AudioFilename");double mul=Num(Get("SliderMultiplier","1.4")),beat=500,sv=1;
  int j=0;var ends=new int[keys];bool first=true;
  foreach(var h in hits){
   int t=I(h[2]),typ=I(h[3]),lane=Math.Min(keys-1,Math.Max(0,(int)Math.Floor(Num(h[0])*keys/512))),end=0;
   while(j<points.Count&&Num(points[j][0])<=t){
    double b=Num(points[j++][1]);if(b>0){beat=b;sv=1;if(first){bpm=(int)Math.Round(60000/b);first=false;}}
    else if(b<0)sv=Math.Min(10,Math.Max(.1,-100/b));
   }
   if((typ&128)!=0)end=I(h[5].Split(':')[0]);
   else if((typ&8)!=0)end=I(h[5]);
   else if((typ&2)!=0)end=checked(t+(int)Math.Round(beat*Num(h[6])*Num(h[7])/(100*mul*sv)));
   else Check((typ&1)!=0,"不支持的音符");
   if((typ&138)!=0)Check(end>t,"长按时间错误");
   if(mode==0){
    int best=-1;
    for(int k=0;k<keys;k++)if(ends[k]<=t&&(best<0||Math.Abs(k-lane)<Math.Abs(best-lane)))best=k;
    if(best<0){skips++;continue;}
    lane=best;ends[lane]=Math.Max(t,end)+1;
   }
   notes.Add(new Note(t,lane,end));
  }
  if(mode==0)diff+=" · STD";
 }
 public string Export(){
  var a=new List<object>();
  foreach(var n in notes){var row=new List<object>{n.t,n.k};if(n.end>0)row.Add(n.end);a.Add(row);}
  return CesiumJson.Serialize(new Dictionary<string,object>{{"format","Yaoling/1"},{"keys",keys},{"title",title},{"artist",artist},{"difficulty",diff},{"bpm",bpm},{"audio",audio},{"notes",a}});
 }
}
}
