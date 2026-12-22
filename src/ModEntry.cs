using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using FairyGUI;
using CesiumLoader.SDK;
using CesiumLoader.SDK.Mods;
using CesiumLoader.SDK.Manifests;
using CesiumLoader.SDK.Inputs;
using CesiumLoader.SDK.Audio;

[assembly:ModManifest("妖灵音律","0.5.11","TenkinMori","按 / 打开游戏内音游 · 4K，支持自制谱、osu!mania 与标准转谱。",Permissions=ModPermission.ReadGameState|ModPermission.FileWrite|ModPermission.Input|ModPermission.UI|ModPermission.FileSystem,SdkVersion="4.5.1",Platforms=ModPlatform.Windows)]
namespace YaolingRhythm {
 public static class ModEntry {public static void Main()=>ModBase.Run(new RhythmMod(),10000,"YaolingRhythm");}
 public sealed partial class RhythmMod:ModBase {
  public override string Name=>"妖灵音律";
  public override string Version=>"0.5.11";
  public override string Author=>"TenkinMori";
  public override string Description=>"按 / 打开游戏内音游 · 4K，支持自制谱、osu!mania 与标准转谱。";
  string root,songs,library,key4,key7,status="";
  KeyCode hotkey;
  int offset,speed,std,volume,index,mode;
  bool open,ownAudio,ready;
  readonly SongList catalog=new SongList();
  List<Chart> charts=>catalog.Rows;
  readonly Dictionary<string,int> ranks=new Dictionary<string,int>();
  readonly Dictionary<string,int> records=new Dictionary<string,int>();
  Chart song=>charts[index];
  static int Clamp(int v,int lo,int hi)=>Math.Min(hi,Math.Max(lo,v));
  static bool Press(KeyCode k)=>InputService.IsKeyDown(k);
  static KeyCode Code(char c)=>c=='_'?KeyCode.Space:(KeyCode)(int)char.ToLowerInvariant(c);
  string Layout(string name,string fallback){
   var s=Config.GetString(name,fallback).ToUpperInvariant();
   if(s.Length!=fallback.Length||s.IndexOf('P')>=0)return fallback;
   for(int i=0;i<s.Length;i++)if(s.IndexOf(s[i])!=i||Allowed.IndexOf(s[i])<0)return fallback;
   return s;
  }
  public override void OnLoad(){
   root=SdkPath.GetModDirectory("YaolingRhythm");songs=Path.Combine(root,"Songs");library=Path.Combine(root,"Builtin");
   Directory.CreateDirectory(songs);
   Config.SetDefault("hotkey","Slash");Config.SetDefault("keys4","DFJK");Config.SetDefault("keys7","SDF_JKL");
   Config.SetDefault("offsetMs",0);Config.SetDefault("gameSpeed",Timing.SpeedFromTravel(Config.GetInt("travelMs",1250)));Config.SetDefault("volume",75);Config.SetDefault("standardKeys",4);Config.SaveIfDirty();
   key4=Layout("keys4","DFJK");key7=Layout("keys7","SDF_JKL");
   offset=Clamp(Config.GetInt("offsetMs",0),-500,500);speed=Clamp(Config.GetInt("gameSpeed",6),1,10);volume=Clamp(Config.GetInt("volume",75),0,100);
   std=Config.GetInt("standardKeys",4)==7?7:4;
   try{var key=Config.GetString("hotkey","Slash");hotkey=key=="/"?KeyCode.Slash:(KeyCode)Enum.Parse(typeof(KeyCode),key,true);}catch{hotkey=KeyCode.Slash;}
   ready=true;Log.Info("妖灵音律已就绪，按 "+hotkey+" 打开");
  }
  string AudioPath(string dir,string name){
   if(string.IsNullOrEmpty(name)||name.IndexOfAny(new[]{'/','\\',':','\r','\n','\0'})>=0)return null;
   string ext=Path.GetExtension(name).ToLowerInvariant();
   if(ext!=".wav"&&ext!=".mp3")return null;
   string path=Path.Combine(dir,name);
   return File.Exists(path)?path:null;
  }
  int failures;
  void Scan(string dir,bool built){
   if(!Directory.Exists(dir))return;
   var files=Directory.GetFiles(dir);Array.Sort(files);
   foreach(string file in files){
    string ext=Path.GetExtension(file).ToLowerInvariant();if(ext!=".json"&&ext!=".osu")continue;
    try{
     if(new FileInfo(file).Length>10000000)throw new Exception("文件过大");
     if(built&&(Path.GetFileName(file)=="00.json"||Path.GetFileName(file)=="01.json"))continue;
     var c=Chart.Read(file,std);
     c.path=AudioPath(dir,c.audio)??AudioPath(songs,c.audio);
     if(c.path==null&&c.audio.Length>0){
      var stem=Path.GetFileNameWithoutExtension(c.audio);
      c.path=AudioPath(dir,stem+".mp3")??AudioPath(dir,stem+".wav")??AudioPath(songs,stem+".mp3")??AudioPath(songs,stem+".wav");
     }
     if(c.path==null&&built){c.guide=true;c.path=AudioPath(library,"Guide"+c.bpm+".wav");}
     if(ext==".osu"){
      var outdir=Path.Combine(root,"Converted");Directory.CreateDirectory(outdir);
      File.WriteAllText(Path.Combine(outdir,c.Id+".json"),c.Export());
     }
     if(c.keys!=4)continue;
     catalog.Add(c);
     int n=0;var path=Path.Combine(root,"BestLegacy_"+c.Id+".txt");
     if(File.Exists(path))int.TryParse(File.ReadAllText(path),out n);
     records[c.Id]=n;
     ranks[c.Id]=n>0?1:0;
     try{
      var fileRank=Path.Combine(root,"ClearRank_"+c.Id+".txt");
      if(File.Exists(fileRank)&&int.TryParse(File.ReadAllText(fileRank),out int rank)&&rank>=1&&rank<=3)ranks[c.Id]=rank;
     }catch(Exception e){Log.Warn(e.Message);}
    }catch(Exception ex){if(failures++<5)Log.Warn("跳过 "+Path.GetFileName(file)+" "+ex.Message);}
   }
  }
  void Reload(){
   catalog.Reset();records.Clear();ranks.Clear();failures=0;index=0;
   Scan(songs,false);foreach(string folder in Directory.GetDirectories(songs))Scan(folder,false);Scan(library,true);
   status="共 "+charts.Count+" 首 4K 曲目"+(failures>0?"  ·  "+failures+" 张读取失败，详见日志":"  ·  导入目录  Songs   /   转谱输出  Converted");
   Log.Info(status);Menu();
  }
  bool wasVisible,wasTouchable,hidden;
  string previewPath;
  float previewDue;
  void Silence(){
   previewPath=null;previewDue=0;clip=null;
   if(!ownAudio&&AudioService.IsBgmOverrideActive)return;
   AudioService.MuteGameBgm(0f);ownAudio=true;
  }
  void SchedulePreview(){
   string path=charts.Count==0?null:song.path;
   if(path!=null&&Path.GetDirectoryName(path)==library){
    var sample=Path.Combine(Path.Combine(library,"Previews"),Path.GetFileName(path));
    if(File.Exists(sample))path=sample;
   }
   if(path!=null&&Path.GetDirectoryName(path)!=library){
    string preview=Path.ChangeExtension(path,SongList.Hard(song)?"HD.preview.wav":"EZ.preview.wav");
    if(File.Exists(preview))path=preview;
   }
   if(path==previewPath)return;
   Silence();if(path==null||!ownAudio)return;
   previewPath=path;previewDue=Time.unscaledTime+.15f;
  }
  void PlayPreview(){
   if(previewDue==0||Time.unscaledTime<previewDue||!ownAudio)return;
   previewDue=0;
   try{
    AudioService.SetBgmOverride(previewPath,true,volume*.01f,0f);
    Log.Info("试听 "+Path.GetFileName(previewPath));
   }catch(Exception e){Log.Warn("试听失败 "+e.Message);}
  }
  void HideHome(){
   var r=GRoot.inst;
   if(!hidden){wasVisible=r.visible;wasTouchable=r.touchable;hidden=true;}
   if(r.touchable)r.touchable=false;
   if(r.visible)r.visible=false;
  }
  void Menu(){
   if(!hidden){HideHome();Silence();}
   if(mode!=1){mode=6;stage.MenuLoad(root);return;}
   stage.ListSongs(charts,index,records,ranks,offset,speed);SchedulePreview();
  }
  void SetOffset(int value){
   offset=Clamp(value,-500,500);
   stage.ShowOffset(offset);
   Config.Set("offsetMs",offset);Config.SaveIfDirty();
  }
  void Choose(int i){if(charts.Count>0){index=(i%charts.Count+charts.Count)%charts.Count;Menu();}}
  readonly Stage stage=new Stage();
  int hp,cursor,maxCombo,streak,earned,hitTime;
  int[] hits=new int[5];
  Note[] held;KeyCode[] keys;bool[] previous;
  float origin,frozen,depthPerMs;
  int lookAhead;
  object clip;bool began;int audioMs;
  void Begin(){
   if(charts.Count==0)return;
   if(AudioService.IsBgmOverrideActive&&!ownAudio){status="其他 Mod 正在接管音乐，请先关闭该功能";Menu();return;}
   Silence();stage.Clear();mode=5;stage.Load(root,song.keys);
  }
  void Play(){
   Log.Info(stage.RenderInfo());
   mode=2;
   clip=null;
   if(song.path!=null){
    try{clip=AudioService.LoadAudioFile(song.path,AudioChannel.Bgm);}catch(Exception e){Log.Warn("加载音乐失败 "+e.Message);}
   }
   audioMs=0;
   if(clip!=null){
    try{
     if(clip is AudioClipHandle handle&&handle.Duration>0)audioMs=(int)Math.Ceiling(handle.Duration*1000d);
     if(audioMs<=0)audioMs=TrackLength.Read(song.path);
    }catch(Exception e){Log.Warn("读取音频时长失败 "+e.Message);}
    if(audioMs<=0)Log.Warn("音频时长未知，使用谱面结束时间");
   }
   Log.Info("音频时长 "+audioMs+"ms，末音 "+song.finish+"ms");
   foreach(var n in song.notes){n.state=0;n.value=0;}
   int count=song.keys;
   keys=new KeyCode[count];previous=new bool[count];held=new Note[count];
   string map=count==4?key4:key7;
   for(int i=0;i<count;i++)keys[i]=Code(map[i]);
   missedHolds.Clear();
   hp=Timing.FullHealth;cursor=streak=maxCombo=earned=0;hits=new int[5];began=false;hitTime=-3000;
   depthPerMs=Timing.DepthPerMs(speed,song.bpm);
   lookAhead=(int)Math.Ceiling(90f/depthPerMs)+100;
   stage.Prepare(song.notes,lookAhead);
   origin=Time.realtimeSinceStartup+3f;
   Log.Info("游戏速度 x"+speed+"，BPM "+song.bpm+"，轨道预载 "+lookAhead+"ms，远端投影 "+stage.EntryProjection());
   Log.Info("开始演奏 "+song.keys+"K，音符 "+song.notes.Count+"，本地音乐 "+(clip!=null));
  }
  void StopSound(){
   previewDue=0;previewPath=null;
   if(ownAudio){ownAudio=false;try{AudioService.ClearBgmOverride(0f);}catch(Exception e){Log.Warn(e.Message);}}
   clip=null;
  }
  void Pause(){
   if(mode!=2)return;
   frozen=Time.realtimeSinceStartup;mode=3;stage.Pause(true);
   if(ownAudio&&began&&clip!=null)AudioService.PauseBgm();
  }
  void Resume(){
   if(mode!=3)return;
   if(ownAudio&&began&&clip!=null)AudioService.ResumeBgm();
   origin+=Time.realtimeSinceStartup-frozen;mode=2;stage.Pause(false);
  }
  readonly List<Note> missedHolds=new List<Note>();
  int Score()=> earned;
  void Judge(Note n,int val,int now){
   if(n.state==2)return;
   bool wasHeld=held[n.k]==n;
   if(n.end>0&&val==0&&now<n.end)missedHolds.Add(n);
   if(wasHeld){held[n.k]=null;stage.SetHold(n.k,false);}
   n.state=2;
   hits[val]++;earned+=Timing.Value(val);hp=Timing.Apply(hp,val);
   streak=val==0?0:streak+1;maxCombo=Math.Max(maxCombo,streak);
   stage.Update(Score(),streak,hp);
   if(!wasHeld||val==0){stage.Judge(val,n.k,n.end==0);hitTime=now;}
  }
  void Finish(){
   Silence();int pts=Score();string id=song.Id;bool improved=hp>0&&pts>records[id];
   if(improved){records[id]=pts;try{File.WriteAllText(Path.Combine(root,"BestLegacy_"+id+".txt"),pts.ToString());}catch(Exception e){Log.Warn(e.Message);}}
   int rank=Timing.ClearRank(hp>0,hits);
   if(rank>ranks[id]){
    ranks[id]=rank;
    try{File.WriteAllText(Path.Combine(root,"ClearRank_"+id+".txt"),rank.ToString());}catch(Exception e){Log.Warn(e.Message);}
   }
   mode=4;stage.Result(pts,hits,maxCombo,hp>0);
   Log.Info("结算 "+pts+" SP/P/GR/GD/M "+hits[4]+"/"+hits[3]+"/"+hits[2]+"/"+hits[1]+"/"+hits[0]+" MAX "+maxCombo);
  }
  void Tick(){
   float clockMs=(Time.realtimeSinceStartup-origin)*1000f;
   int now=(int)Math.Floor(clockMs);
   if(!began&&now>=0){
    began=true;stage.Countdown(0);
    if(clip!=null){ownAudio=true;AudioService.SetBgmOverride(clip,false,volume*.01f,0f);Log.Info("开始播放 "+Path.GetFileName(song.path));}
    origin=Time.realtimeSinceStartup;now=0;clockMs=0;
   }
   if(!began)stage.Countdown(1+(-now)/1000);
   now-=offset;
   for(int i=cursor;i<song.notes.Count;i++){
    var n=song.notes[i];if(n.t>now)break;
    if(n.state==0&&now>n.t+Timing.Window)Judge(n,0,now);
    else if(n.state==1&&now>=n.end)Judge(n,n.value,now);
   }
   while(cursor<song.notes.Count&&song.notes[cursor].state==2)cursor++;
   for(int k=0;k<keys.Length;k++){
    bool down=InputService.IsKeyHeld(keys[k]);bool edge=Press(keys[k])||(down&&!previous[k]);
    stage.Key(k,down);
    if(held[k]!=null&&!down)Judge(held[k],now>=held[k].end-Timing.Release?held[k].value:0,now);
    if(edge&&held[k]==null){
     var n=Timing.Nearest(song.notes,cursor,k,now);
     if(n!=null){
      int val=Timing.Grade(now-n.t);
      if(n.end>0){held[k]=n;n.state=1;n.value=val;stage.Judge(val,k,false);hitTime=now;}
      else Judge(n,val,now);
     }
    }
    stage.SetHold(k,Timing.ShowHold(held[k],down,now));
    previous[k]=down;
   }
   if(now-hitTime>400)stage.HideJudge();
   stage.Motion(clockMs,song.bpm);
   stage.Progress((int)clockMs,Math.Max(audioMs,song.finish+offset));
   stage.StartFrame();
   for(int i=cursor;i<song.notes.Count;i++){
    var n=song.notes[i];if(n.t>now+lookAhead)break;if(n.state==2)continue;
    float z=n.state==1?0:(n.t-clockMs+offset)*depthPerMs;
    if(n.end>0)stage.Hold(n.k,z,Math.Max(.05f,(n.end-clockMs+offset)*depthPerMs-z),n.state==1);
    else stage.Draw(n.k,z);
   }
   for(int i=missedHolds.Count-1;i>=0;i--){
    var n=missedHolds[i];
    if(now>=n.end){missedHolds.RemoveAt(i);continue;}
    stage.Hold(n.k,0,Math.Max(.05f,(n.end-clockMs+offset)*depthPerMs),false,true);
   }
   stage.EndFrame();
   if(began&&cursor==song.notes.Count&&Timing.CanFinish((int)clockMs,now,song.finish,audioMs))Finish();
  }
  void Back(){Silence();stage.Clear();mode=0;Menu();}
  void Close(){
   if(hidden){var r=GRoot.inst;r.visible=wasVisible;r.touchable=wasTouchable;hidden=false;}
   open=false;mode=0;StopSound();stage.Clear();
  }
  void Fail(Exception e){Log.Warn("妖灵音律异常 "+e);Close();}
  public override void OnUpdate(){
   if(!ready)return;
   try{
    if(!open&&SettingsTick())return;
    if(open){stage.TickEffects();HideHome();}
    if(!Application.isFocused){if(mode==2)Pause();return;}
    if(Press(hotkey)){if(open)Close();else{open=true;Reload();}return;}
    if(!open)return;
    if(mode==6){if(stage.Ready()){mode=1;Menu();Log.Info("原版选曲场景就绪");}return;}
    if(mode==5){if(stage.Ready())Play();return;}
    string click=stage.Click();if(click=="Close"){Close();return;}
    if(mode==1){
     PlayPreview();
     if(click.StartsWith("row")){int row=int.Parse(click.Substring(3));if(row==index)previewPath=null;Choose(row);return;}
     if(click=="BtnGameStart"){Begin();return;}
     if(click=="Difficulty"){catalog.Switch(index);Menu();return;}
     if(click=="GameSpeed"){speed=Timing.NextSpeed(speed);Config.Set("gameSpeed",speed);Config.SaveIfDirty();Menu();return;}
     if(click=="OffsetReset"){SetOffset(0);return;}
     if(click=="OffsetMinus"||Press(KeyCode.LeftBracket)){SetOffset(offset-5);return;}
     if(click=="OffsetPlus"||Press(KeyCode.RightBracket)){SetOffset(offset+5);return;}
     if(Press(KeyCode.R)){Reload();return;}
     if(charts.Count==0)return;
     if(Press(KeyCode.UpArrow))Choose(index-1);
     else if(Press(KeyCode.DownArrow))Choose(index+1);
     else if(Press(KeyCode.LeftArrow))Choose(index-5);
     else if(Press(KeyCode.RightArrow))Choose(index+5);
     else if(Press(KeyCode.Return))Begin();
    }else if(mode==4){if(click=="BtnReplay"||Press(KeyCode.Return))Begin();else if(click=="BtnBack"||Press(KeyCode.Backspace))Back();}
    else if(click=="SelectMusic"||Press(KeyCode.Backspace))Back();
    else if(click=="PlayAgain")Begin();
    else if(click=="Resume"||click=="BtnPause"||Press(KeyCode.P)){if(mode==2)Pause();else Resume();}
    else if(mode==2)Tick();
   }catch(Exception e){Fail(e);}
  }
  public override void OnUnload(){ready=false;RemoveBindings();Close();}
 }
}



