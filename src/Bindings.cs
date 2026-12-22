using System;
using FairyGUI;
using UnityEngine;
namespace YaolingRhythm {
 public sealed partial class RhythmMod {
  const string Allowed="ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789_;,.-=[]'\\`/";
  GComponent bindView,section;
  readonly GTextField[] captions=new GTextField[4];
  int waiting=-1;
  float nextLookup;
  bool settingsError;

  static GComponent FindBindings(GComponent node,int depth){
   if(node==null||depth>12||!node.visible)return null;
   if(node.resourceURL==UI.UISetting_Com_BindingView.URL)return node;
   for(int i=node.numChildren-1;i>=0;i--){
    var child=node.GetChildAt(i) as GComponent;
    if(child==null||child is GList||child is GButton)continue;
    var result=FindBindings(child,depth+1);
    if(result!=null)return result;
   }
   return null;
  }
  void RefreshBindings(){
   for(int i=0;i<4;i++)captions[i].text=waiting==i?"请按键":key4[i]=='_'?"空格":key4[i].ToString();
  }
  void PositionBindings(){
   float end=0,x=0;
   for(int i=0;i<bindView.numChildren;i++){
    var group=bindView.GetChildAt(i);
    if(group.name=="YaolingRhythmKeys"||!group.visible||group.resourceURL!=UI.UISetting_Com_BindingList.URL)continue;
    if(group.y+group.height>=end){end=group.y+group.height;x=group.x;}
   }
   section.SetXY(x,end+12);
  }
  void MountBindings(GComponent view){
   bindView=view;
   section=UIPackage.CreateObjectFromURL(UI.UISetting_Com_BindingList.URL).asCom;
   section.name="YaolingRhythmKeys";
   section.GetChild("lable_title").text="音游按键";
   var list=section.GetChild("binding_List").asList;
   list.RemoveChildrenToPool();
   float padding=section.height-list.height;
   for(int i=0;i<4;i++){
    int lane=i;
    var row=UIPackage.CreateObjectFromURL(UI.UISetting_Com_BindingItem.URL).asCom;
    row.GetChild("txt_option").text="轨道 "+(i+1);
    var button=row.GetChild("binding_Item").asCom;
    captions[i]=button.GetChild("title").asTextField;
    captions[i].color=new Color(1f,0.06f,0.48f,1f);
    button.opaque=true;
    button.onClick.Add((EventCallback0)(()=>{waiting=waiting==lane?-1:lane;RefreshBindings();}));
    list.AddChild(row);
   }
   list.EnsureBoundsCorrect();
   float h=list.scrollPane!=null?list.scrollPane.contentHeight:list.GetChildAt(3).y+list.GetChildAt(3).height;
   if(h>0){section.height=h+padding;list.height=h;}
   RefreshBindings();PositionBindings();view.AddChild(section);
   Log.Info("已添加音游按键分组 "+section.y+" / "+section.height);
  }
  void RemoveBindings(){
   waiting=-1;
   if(section!=null&&!section.isDisposed){section.RemoveFromParent();section.Dispose();}
   section=bindView=null;
  }
  bool SettingsTick(){
   if(settingsError)return false;
   try{
    if(waiting<0&&Time.unscaledTime<nextLookup)return false;
    nextLookup=Time.unscaledTime+0.35f;
    if(UIPackage.GetById("iy1joavt")==null){if(section!=null)RemoveBindings();return false;}
    var current=FindBindings(GRoot.inst,0);
    if(current==null||section==null||section.isDisposed||bindView.isDisposed||current.id!=bindView.id){
     RemoveBindings();
     if(current!=null)MountBindings(current);
     return false;
    }
    if(waiting<0){PositionBindings();return false;}
    if(!Application.isFocused||Press(KeyCode.Escape)){waiting=-1;RefreshBindings();return true;}
    foreach(char key in Allowed){
     if(!Press(Code(key)))continue;
     if(key=='P'||Code(key)==hotkey){captions[waiting].text="已占用";return true;}
     var next=key4.ToCharArray();
     int other=key4.IndexOf(key);
     if(other>=0)next[other]=next[waiting];
     next[waiting]=key;
     key4=new string(next);waiting=-1;RefreshBindings();
     Config.Set("keys4",key4);Config.SaveIfDirty();
     break;
    }
    return true;
   }catch(Exception e){settingsError=true;Log.Warn("按键设置加载失败 "+e);RemoveBindings();return false;}
  }
 }
}

