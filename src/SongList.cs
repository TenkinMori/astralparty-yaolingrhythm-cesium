using System;
using System.Collections.Generic;
namespace YaolingRhythm {
 internal sealed class SongList {
  readonly List<List<Chart>> groups=new List<List<Chart>>();
  internal readonly List<Chart> Rows=new List<Chart>();
  internal static bool Hard(Chart c){
   string d=(c.diff??"").ToLowerInvariant();
   return d=="hd"||d=="hard"||d=="困难"||d=="expert"||d=="insane";
  }
  internal void Reset(){groups.Clear();Rows.Clear();}
  internal void Add(Chart c){
   if(c.keys!=4)return;
   for(int i=0;i<groups.Count;i++){
    var row=groups[i];var first=row[0];
    if(first.title!=c.title||first.artist!=c.artist||first.path!=c.path)continue;
    foreach(var x in row)if(x.Id==c.Id)return;
    row.Add(c);if(!Hard(c)&&Hard(Rows[i]))Rows[i]=c;return;
   }
   groups.Add(new List<Chart>{c});Rows.Add(c);
  }
  internal void Switch(int i){
   if(i<0||i>=Rows.Count)return;
   var row=groups[i];if(row.Count<2)return;
   var next=row[(row.IndexOf(Rows[i])+1)%row.Count];
   if(row.Count==2&&Hard(row[0])!=Hard(row[1])){
    for(int j=0;j<groups.Count;j++)foreach(var c in groups[j])
     if(Hard(c)==Hard(next)){Rows[j]=c;break;}
   }
   Rows[i]=next;
  }
 }
}
