using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;
namespace YaolingRhythm {
sealed class Stage {
 readonly Dictionary<string,AssetBundle> bundles=new Dictionary<string,AssetBundle>();
 readonly Dictionary<string,GameObject> nodes=new Dictionary<string,GameObject>();
 readonly List<GameObject> pool=new List<GameObject>();
 Scene scene;AsyncOperation loading;string path;GameObject prefab;
 int used,count;float[] x;GameObject[] press,glow;
 TMP_Text score,combo;
 UnityEngine.UI.Text liveScore;

 string clicked="";
 public string Click(){var c=clicked;clicked="";return c;}
 void Bind(GameObject obj,string id){
  var button=obj.GetComponent<UnityEngine.UI.Button>();
  if(button)button.onClick.AddListener(()=>clicked=id);
 }
 readonly Dictionary<string,Sprite> sprites=new Dictionary<string,Sprite>();
 SpriteRenderer judge;
 string[] grades={"miss","good","great","perfect","sperfect"};
 Animator[] buttons;
 bool[] pressed;
 GameObject anchor,ribbon,tapFx,holdFx;
 GameObject[,] effects;
 float[] tapUntil;
 bool[] holdActive;
 int[] finishLoop;
 Animator[] holdAnimator;
 Mesh strip;
 Material normalLine,scrollMaterial;
 Vector4 initialOffset;
 readonly List<Animator> lights=new List<Animator>();
 readonly List<Animator> ribbons=new List<Animator>();
 readonly List<int> ribbonStates=new List<int>();
 float motionSeconds;
 int lastHalfBeat=-1;
 void SetupMotion(){
  var bg=nodes["bg2"].GetComponent<UnityEngine.UI.Image>();
  if(bg&&bg.material&&bg.material.HasProperty("_Offset")){
   scrollMaterial=new Material(bg.material);
   initialOffset=scrollMaterial.GetVector("_Offset");
   bg.material=scrollMaterial;
  }
  var panel=nodes[count==4?"PanelPc":"PanelMobile"].transform.Find(count==4?"panel_bg":"panel_bg_mobile");
  foreach(string id in new[]{"panel_light1_l","panel_light1_r","jud_line_light2"}){
   var tr=panel?panel.Find(id):null;
   lights.Add(tr?tr.GetComponent<Animator>():null);
  }
  lastHalfBeat=-1;motionSeconds=0;
 }
 public void Motion(float ms,int bpm){
  motionSeconds=ms*.001f;
  if(scrollMaterial){
   var offset=initialOffset;
   offset.x-=motionSeconds*.03f;offset.y+=motionSeconds*.10f;
   scrollMaterial.SetVector("_Offset",offset);
  }
  if(ms<0)return;
  int halfBeat=(int)Math.Floor(ms*bpm/30000d);
  if(halfBeat==lastHalfBeat)return;
  bool full=lastHalfBeat<0||halfBeat/2!=lastHalfBeat/2;
  lastHalfBeat=halfBeat;
  for(int i=0;i<lights.Count;i++){
   var a=lights[i];if(!a||(i!=2&&!full))continue;
   a.speed=bpm*(i==2?2f:1f)/60f;
   a.Play("panelLineLight",0,0f);
  }
 }
 void FreezeMotion(bool freeze){
  foreach(var a in lights)if(a)a.speed=freeze?0f:1f;
  foreach(var a in ribbons)if(a)a.speed=freeze?0f:1f;
  if(!freeze)lastHalfBeat=-1;
 }
 readonly List<GameObject> ends=new List<GameObject>(),linesPool=new List<GameObject>();
 int endCount,lineCount;
 static readonly string[] states={"Miss","Good","Great","Perfect","Sperfect"};
 public void Judge(int grade,int lane,bool tap){
  var obj=nodes["JudgementText"];
  obj.SetActive(true);
  if(judge&&sprites.TryGetValue(grades[grade],out var s))judge.sprite=s;
  obj.GetComponent<Animator>().Play(states[grade],0,0f);
  if(grade==0||!tap)return;
  Activate(lane,false);
  tapUntil[lane]=Time.unscaledTime+.35f;
 }
 public void SetHold(int lane,bool active){
  if(holdActive[lane]==active)return;
  holdActive[lane]=active;
  if(active){
   finishLoop[lane]=0;
   Activate(lane,true);
  }else if(holdAnimator[lane]){
   var state=holdAnimator[lane].GetCurrentAnimatorStateInfo(0);
   finishLoop[lane]=Timing.LoopEnd(state.normalizedTime);
   if(state.normalizedTime>=finishLoop[lane])HideHold(lane);
  }
 }
 void HideHold(int lane){
  finishLoop[lane]=0;holdActive[lane]=false;
  if(effects[lane,1])effects[lane,1].SetActive(false);
 }
 void Activate(int lane,bool hold){
  int type=hold?1:0;
  var effect=effects[lane,type];
  if(!effect){
   effect=Clone(hold?holdFx:tapFx);
   effect.transform.position=new Vector3(x[lane],.12f,0);
   effects[lane,type]=effect;
  }
  effect.SetActive(false);effect.SetActive(true);
  var animator=effect.GetComponent<Animator>();
  if(hold)holdAnimator[lane]=animator;
  animator.Play("Effect",0,0f);
 }
 public void TickEffects(bool clear=false){
  if(effects==null)return;
  float now=Time.unscaledTime;
  for(int k=0;k<count;k++){
   if(clear)HideHold(k);
   else if(finishLoop[k]>0&&!holdActive[k]){
    var animator=holdAnimator[k];
    if(!animator)HideHold(k);
    else{
     var state=animator.GetCurrentAnimatorStateInfo(0);
     if(!state.IsName("Effect")||state.normalizedTime>=finishLoop[k])HideHold(k);
    }
   }
   if(tapUntil[k]==0||(!clear&&now<tapUntil[k]))continue;
   tapUntil[k]=0;
   if(effects[k,0])effects[k,0].SetActive(false);
  }
 }
 GameObject Clone(GameObject original){
  var obj=(GameObject)UnityEngine.Object.Instantiate(original);
  obj.transform.SetParent(nodes["VisualElementManager"].transform,false);
  return obj;
 }
 GameObject Asset(string dir,string baseDir,string id,string key){
  var files=File.ReadAllLines(Path.Combine(dir,id+".txt"));
  for(int i=1;i<files.Length;i++)Bundle(baseDir,files[i]);
  var a=(GameObject)Bundle(baseDir,files[0]).LoadAsset(key,typeof(GameObject));
  if(!a)throw new Exception(id);
  return a;
 }
 public void HideJudge(){if(judge)nodes["JudgementText"].SetActive(false);}
 public void Countdown(int n){if(combo)combo.text=n==0?"":n.ToString();}
 bool select;
 GameObject[] items;
 static string ResourceDirectory(string dir){
  string local=Path.Combine(dir,"Bundles");
  if(Directory.Exists(local))return local;
  string legacy=Path.Combine(dir,"Depot.txt");
  if(File.Exists(legacy))return File.ReadAllText(legacy).Trim();
  throw new DirectoryNotFoundException("缺少妖灵音律资源，请解压完整发布包到 "+dir);
 }
 public void MenuLoad(string dir){
  select=true;
  var lines=File.ReadAllLines(Path.Combine(dir,"SelectMusic.txt"));
  string baseDir=ResourceDirectory(dir);
  for(int i=1;i<lines.Length;i++)Bundle(baseDir,lines[i]);
  path=Bundle(baseDir,lines[0]).GetAllScenePaths()[0];
  loading=SceneManager.LoadSceneAsync(path,LoadSceneMode.Additive);
  if(loading==null)throw new Exception("无法打开 SelectMusic 场景");
 }
 static void TextAt(Transform tr,string field,string value){
  var t=tr.Find(field);if(!t)return;
  var label=t.GetComponent<TMP_Text>();if(label)label.text=value;
 }
 TMP_Text offsetLabel;
 static void PlaceSetting(GameObject obj,float x){
  var rt=obj.GetComponent<RectTransform>();
  rt.anchoredPosition=new Vector2(x,rt.anchoredPosition.y);
  rt.localScale=new Vector3(.78f,.78f,1);
 }
 void AddOffset(){
  var speed=nodes["GameSpeed"];
  var panel=(GameObject)UnityEngine.Object.Instantiate(speed);
  panel.name="ChartOffset";
  panel.transform.SetParent(speed.transform.parent,false);
  PlaceSetting(nodes["Difficulty"],196);
  PlaceSetting(speed,496);
  PlaceSetting(panel,847);
  panel.GetComponent<RectTransform>().sizeDelta=new Vector2(490,120);
  var title=panel.transform.Find("Title").GetComponent<RectTransform>();
  title.anchoredPosition=Vector2.zero;
  title.sizeDelta=new Vector2(-238,0);
  offsetLabel=title.GetComponent<TMP_Text>();
  offsetLabel.enableAutoSizing=false;
  offsetLabel.fontSize=37;
  offsetLabel.alignment=TextAlignmentOptions.Center;
  var plus=panel.transform.Find("BtnSpeedUp").gameObject;
  var minus=(GameObject)UnityEngine.Object.Instantiate(plus);
  minus.transform.SetParent(panel.transform,false);
  foreach(var obj in new[]{minus,plus}){
   bool add=obj==plus;
   var rt=obj.GetComponent<RectTransform>();
   rt.anchorMin=rt.anchorMax=new Vector2(.5f,.5f);
   rt.anchoredPosition=new Vector2(add?172:-172,0);
   rt.sizeDelta=new Vector2(106,81);
   var txt=rt.Find("TxtSpeed").GetComponent<TMP_Text>();
   txt.rectTransform.anchoredPosition=Vector2.zero;
   txt.rectTransform.sizeDelta=new Vector2(100,90);
   txt.alignment=TextAlignmentOptions.Center;
   txt.text=add?"+":"-";
   var image=obj.GetComponent<UnityEngine.UI.Image>();
   image.raycastTarget=true;
   var button=obj.AddComponent<UnityEngine.UI.Button>();
   button.targetGraphic=image;
   Bind(obj,add?"OffsetPlus":"OffsetMinus");
  }
  Bind(panel,"OffsetReset");
 }
 public void ShowOffset(int ms){
  var font=offsetLabel.font;
  string label=font.HasCharacter((int)'谱')&&font.HasCharacter((int)'偏')?"谱面偏移":"时间调节";
  offsetLabel.text=label+"\n"+(ms>0?"+":"")+ms+" ms";
 }
 public void ListSongs(List<Chart> charts,int index,Dictionary<string,int> records,Dictionary<string,int> ranks,int offset,int speed){
  ShowOffset(offset);
  var item=nodes["Content"].transform.Find("Item");
  if(items==null||items.Length!=charts.Count){
   if(items!=null)foreach(var old in items)UnityEngine.Object.Destroy(old);
   items=new GameObject[charts.Count];
   for(int i=0;i<items.Length;i++){
    var g=(GameObject)UnityEngine.Object.Instantiate(item.gameObject);
    g.transform.SetParent(item.parent,false);items[i]=g;Bind(g.transform.Find("BtnSong").gameObject,"row"+i);
   }
  }
  for(int i=0;i<items.Length;i++){
   int j=i;
   var row=items[i];row.SetActive(j<charts.Count);if(j>=charts.Count)continue;
   var t=row.transform;var c=charts[j];
   var label=t.Find("TextSongName").GetComponent<TMP_Text>();
   string title=c.title=="灯火回廊"?"Lantern Walk":c.title;
   label.text=title;
   label.fontSize=Math.Min(40f,670f/Math.Max(1,label.text.Length));
   int rank=ranks[c.Id];
   var badge=t.Find("StateInfo/txtStageState").GetComponent<UnityEngine.UI.Image>();
   badge.gameObject.SetActive(rank>0);
   string key=rank==3?"ap":rank==2?"ac":"pass";
   if(sprites.TryGetValue(key,out var art))badge.sprite=art;
   if(sprites.TryGetValue(key+"l",out var line))t.Find("StateInfo/Line").GetComponent<UnityEngine.UI.Image>().sprite=line;
   TextAt(t,"StateInfo/TextTopScore",records[c.Id].ToString());
   t.Find("SelectedLight").gameObject.SetActive(j==index);
   t.Find("iconStageState").gameObject.SetActive(false);
  }
  if(charts.Count==0)return;
  var scroll=nodes["ScrollViewSongList"].GetComponent<UnityEngine.UI.ScrollRect>();
  Canvas.ForceUpdateCanvases();
  scroll.verticalNormalizedPosition=1f-Math.Max(0,Math.Min(1,(index-1f)/Math.Max(1,charts.Count-3)));
  bool hard=SongList.Hard(charts[index]);
  nodes["Hard"].SetActive(hard);nodes["Easy"].SetActive(!hard);
  TextAt(nodes["BtnSpeedUp"].transform,"TxtSpeed","x"+speed);
 }
 public void Pause(bool value){FreezeMotion(value);if(value){TickEffects(true);HideJudge();}nodes["PausePanel"].SetActive(value);}
 public void Result(int pts,int[] hits,int maxCombo,bool success){
  TickEffects(true);HideJudge();
  FreezeMotion(true);
  nodes["Result"].SetActive(true);
  nodes["succes"].SetActive(success);nodes["failed"].SetActive(!success);
  // Labels (including the separately animated S·PERFECT) are authored in the original scene.
  var t=nodes["ScorePanel"].transform;
  TextAt(t,"TextScoreValue",pts.ToString());
  TextAt(t,"TextJudValue",hits[4]+"\n"+hits[3]+"\n"+hits[2]+"\n"+hits[1]+"\n"+hits[0]+"\n"+maxCombo);
  int rank=Timing.ClearRank(success,hits);
  nodes["AC"].GetComponent<UnityEngine.UI.Toggle>().isOn=rank>=2;
  nodes["AP"].GetComponent<UnityEngine.UI.Toggle>().isOn=rank==3;
 }
 public void Load(string dir,int lanes){
  select=false;count=lanes;
  var lines=File.ReadAllLines(Path.Combine(dir,"Music.txt"));
  string baseDir=ResourceDirectory(dir);
  for(int i=1;i<lines.Length;i++)Bundle(baseDir,lines[i]);
  prefab=lanes==4?Asset(dir,baseDir,"SingleNoteSp_PC","5"):Asset(dir,baseDir,"SingleNoteSp_Mobile","e");
  anchor=Asset(dir,baseDir,"LongNoteAnchor","5");
  ribbon=Asset(dir,baseDir,"LongMesh","7");
  foreach(var asset in Resources.FindObjectsOfTypeAll(typeof(Material))){
   if(asset is Material mat && mat.name=="LongNoteLineNormal"){normalLine=mat;break;}
  }
  tapFx=Asset(dir,baseDir,"SingleNoteBomb","8");
  holdFx=Asset(dir,baseDir,"LongNoteBomb","f");
  if(!prefab)throw new Exception("未找到原版音符");
  path=Bundle(baseDir,lines[0]).GetAllScenePaths()[0];
  loading=SceneManager.LoadSceneAsync(path,LoadSceneMode.Additive);
  if(loading==null)throw new Exception("无法打开 Music 场景");
 }
 AssetBundle Bundle(string dir,string f){
  if(!bundles.TryGetValue(f,out var a)){
   a=AssetBundle.LoadFromFile(Path.Combine(dir,f));
   if(!a)throw new Exception("无法加载 "+f);
   bundles.Add(f,a);
  }
  return a;
 }
 void Add(Transform t){
  nodes[t.name]=t.gameObject;
  for(int i=0;i<t.childCount;i++)Add(t.GetChild(i));
 }
 public bool Ready(){
  if(!loading.isDone)return false;
  scene=SceneManager.GetSceneByPath(path);
  foreach(var g in scene.GetRootGameObjects())Add(g.transform);
  var main=nodes["Main Camera"].GetComponent<Camera>();
  main.clearFlags=CameraClearFlags.SolidColor;main.backgroundColor=Color.black;
  if(select){
   foreach(var o in Resources.FindObjectsOfTypeAll(typeof(Sprite))){
    if(!(o is Sprite sprite))continue;
    switch(sprite.name){
     case "pass": case "ac": case "ap": case "passl": case "acl": case "apl":
      sprites[sprite.name]=sprite;break;
    }
   }
   AddOffset();foreach(string id in new[]{"Close","BtnGameStart","GameSpeed","Difficulty"})Bind(nodes[id],id);nodes["Main Camera"].GetComponent<Camera>().depth=500;return true;}
  nodes["PanelMobile"].SetActive(count==7);nodes["PanelPc"].SetActive(count==4);
  SetupMotion();
  nodes["SliderPosDisplay"].SetActive(false);nodes["JudgementText"].SetActive(false);
  nodes["Main Camera"].GetComponent<Camera>().depth=500;
  nodes["UICamera"].GetComponent<Camera>().depth=501;
  buttons=new Animator[count];pressed=new bool[count];effects=new GameObject[count,2];tapUntil=new float[count];holdActive=new bool[count];finishLoop=new int[count];holdAnimator=new Animator[count];
  x=new float[count];press=new GameObject[count];glow=new GameObject[count];
  var track=nodes[count==4?"PanelPc":"PanelMobile"].transform.Find("4KTrackLine");
  for(int k=0;k<count;k++){
   var key=track.Find("panel_key_up"+(k+1));x[k]=key.position.x;
   press[k]=key.Find("panel_key_down").gameObject;glow[k]=key.Find("track_light").gameObject;
   buttons[k]=key.GetComponent<Animator>();pressed[k]=true;Key(k,false);
  }
  score=nodes["Score"].GetComponent<TMP_Text>();combo=nodes["Text_ComboNumber"].GetComponent<TMP_Text>();
  if(combo){
   comboAnimator=combo.GetComponent<Animator>();
   combo.richText=true;
   var sheet=combo.spriteAsset;
   spriteDigits=sheet && sheet.spriteCharacterTable!=null && sheet.spriteCharacterTable.Count>=10;
  }
  liveScore=nodes["TextValueScore"].GetComponent<UnityEngine.UI.Text>();
  foreach(string id in new[]{"BtnPause","SelectMusic","Resume","PlayAgain","BtnBack","BtnReplay"})Bind(nodes[id],id);
  judge=nodes["JudgementText"].transform.Find("Obj").GetComponent<SpriteRenderer>();
  foreach(var o in Resources.FindObjectsOfTypeAll(typeof(Sprite))){
   if(o is Sprite sprite && Array.IndexOf(grades,sprite.name)>=0)sprites[sprite.name]=sprite;
  }
  hpBar=nodes["hp"].GetComponent<UnityEngine.UI.Slider>();
  progress=nodes["progress"].GetComponent<UnityEngine.UI.Slider>();
  Update(0,0,Timing.FullHealth);Progress(0,1);
  return true;
 }
 UnityEngine.UI.Slider hpBar,progress;
 public void Progress(int now,int duration){
  if(progress)progress.normalizedValue=Math.Max(0f,Math.Min(1f,(float)now/Math.Max(1,duration)));
 }
 public void Update(int pts,int chain,int hp){
  if(hpBar)hpBar.normalizedValue=(float)hp/Timing.FullHealth;
  if(liveScore)liveScore.text=pts.ToString();
  ShowCombo(chain);
 }
 // The current client retains TMP and the old sprite sheet but not ECicada.ComboNumber.
 static readonly string[] digits={"<sprite=0>","<sprite=1>","<sprite=2>","<sprite=3>","<sprite=4>","<sprite=5>","<sprite=6>","<sprite=7>","<sprite=8>","<sprite=9>"};
 readonly System.Text.StringBuilder number=new System.Text.StringBuilder(64);
 Animator comboAnimator;
 bool spriteDigits;
 void ShowCombo(int chain){
  if(!combo)return;
  if(chain<=0){combo.text="";return;}
  string value=chain.ToString();
  if(spriteDigits){
   number.Clear();
   foreach(char c in value)number.Append(digits[c-'0']);
   combo.text=number.ToString();
  }else combo.text=value;
  if(comboAnimator)comboAnimator.Play("Display",0,0f);
 }
 public void Key(int k,bool down){
  if(pressed[k]==down)return;
  pressed[k]=down;press[k].SetActive(down);glow[k].SetActive(down);
  if(buttons[k])buttons[k].Play(down?"keyPress":"keyExit",0,0f);
 }
 public string EntryProjection(){
  var camera=nodes["Main Camera"].GetComponent<Camera>();
  return camera.WorldToViewportPoint(new Vector3(0,.08f,90f)).y.ToString("F3");
 }
 public void Prepare(List<Note> notes,int window){
  int left=0,taps=0,holds=0,maxTaps=0,maxHolds=0;
  foreach(var note in notes){
   if(note.end>0)holds++;else taps++;
   while(left<notes.Count&&notes[left].t<note.t-window-Timing.Window){
    if(notes[left++].end>0)holds--;else taps--;
   }
   maxTaps=Math.Max(maxTaps,taps);maxHolds=Math.Max(maxHolds,holds);
  }
  StartFrame();
  for(int i=0;i<Math.Min(maxTaps,128);i++)Draw(0,95f);
  for(int i=0;i<Math.Min(maxHolds+count,48);i++)Hold(0,95f,1f,false);
  StartFrame();EndFrame();
 }
 public void StartFrame(){used=endCount=lineCount=0;}
 GameObject Rent(List<GameObject> list,ref int index,GameObject source,int lane,float z){
  if(index==list.Count)list.Add(Clone(source));
  var obj=list[index++];
  obj.transform.position=new Vector3(x[lane],.08f,z);
  if(!obj.activeSelf)obj.SetActive(true);
  return obj;
 }
 public void Draw(int k,float z){Rent(pool,ref used,prefab,k,z);}
 public void Hold(int k,float z,float length,bool held,bool missed=false){
  Rent(ends,ref endCount,anchor,k,z);Rent(ends,ref endCount,anchor,k,z+length);
  // LongMesh contains the renderer, material and Animator. The original chart controller supplied its vertices at runtime.
  if(!strip){
   strip=new Mesh();
   const int segments=16;
   var verts=new Vector3[2*(segments+1)];
   var uv=new Vector2[verts.Length];
   var faces=new int[segments*6];
   for(int i=0;i<=segments;i++){
    int v=i*2, f=i*6;
    float depth=(float)i/segments;
    verts[v]=new Vector3(-.5f,0,depth);verts[v+1]=new Vector3(.5f,0,depth);
    uv[v]=new Vector2(0,i);uv[v+1]=new Vector2(1,i+.5f);
    if(i==segments)break;
    faces[f]=v;faces[f+1]=v+2;faces[f+2]=v+1;
    faces[f+3]=v+1;faces[f+4]=v+2;faces[f+5]=v+3;
   }
   var colors=new Color[verts.Length];
   for(int i=0;i<colors.Length;i++)colors[i]=Color.white;
   strip.vertices=verts;strip.uv=uv;strip.colors=colors;strip.triangles=faces;strip.RecalculateBounds();
  }
  bool fresh=lineCount==linesPool.Count;
  var line=Rent(linesPool,ref lineCount,ribbon,k,z);
  if(fresh){
   line.GetComponent<MeshFilter>().sharedMesh=strip;
   var renderer=line.GetComponent<MeshRenderer>();
   line.layer=anchor.layer;
   if(normalLine)renderer.sharedMaterial=normalLine;
   ribbons.Add(line.GetComponent<Animator>());
   ribbonStates.Add(-1);
   renderer.enabled=true;
   renderer.sortingOrder=anchor.GetComponent<SpriteRenderer>().sortingOrder;
  }
  int slot=lineCount-1;
  int state=missed?2:held?1:0;
  if(ribbonStates[slot]!=state){
   var anim=ribbons[slot];
   anim.SetBool("isPlaying",true);
   anim.SetBool("isPress",held);
   anim.SetBool("isMiss",missed);
   anim.Play(missed?"Miss":held?"Press":"Normal",0,motionSeconds-(float)Math.Floor(motionSeconds));
   ribbonStates[slot]=state;
  }
  line.transform.localScale=new Vector3(1,1,length);
  line.transform.position=new Vector3(x[k],.065f,z);
 }
 public string RenderInfo()=> "bg="+(scrollMaterial?scrollMaterial.name:"static")+", lights="+lights.Count+", Hold=Animator"+", combo="+(spriteDigits?"sprites":"text");
 static void Trim(List<GameObject> list,int count){for(int i=count;i<list.Count;i++)list[i].SetActive(false);}
 public void EndFrame(){for(int i=lineCount;i<ribbonStates.Count;i++)ribbonStates[i]=-1;Trim(pool,used);Trim(ends,endCount);Trim(linesPool,lineCount);}
 public void Clear(){
  if(loading!=null&&!loading.isDone){
   string pending=path;var op=loading;loading=null;
   op.completed+=_=>{var tmp=SceneManager.GetSceneByPath(pending);if(tmp.IsValid())SceneManager.UnloadSceneAsync(tmp);};return;
  }
  if(loading!=null){scene=SceneManager.GetSceneByPath(path);loading=null;
   if(scene.IsValid()){foreach(var g in scene.GetRootGameObjects())g.SetActive(false);SceneManager.UnloadSceneAsync(scene);}
  }
  if(scrollMaterial)UnityEngine.Object.Destroy(scrollMaterial);scrollMaterial=null;
  lights.Clear();ribbons.Clear();ribbonStates.Clear();
  ends.Clear();linesPool.Clear();effects=null;tapUntil=null;holdActive=null;finishLoop=null;holdAnimator=null;if(strip)UnityEngine.Object.Destroy(strip);strip=null;
  clicked="";judge=null;sprites.Clear();items=null;pool.Clear();nodes.Clear();score=combo=null;comboAnimator=null;spriteDigits=false;
 }
}
}
