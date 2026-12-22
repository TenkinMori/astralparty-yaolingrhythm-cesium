using System;
using System.IO;
namespace YaolingRhythm {
 internal static class TrackLength {
  static readonly int[] High={0,32,40,48,56,64,80,96,112,128,160,192,224,256,320};
  static readonly int[] Low={0,8,16,24,32,40,48,56,64,80,96,112,128,144,160};
  static readonly int[] Rates={44100,48000,32000};
  static int Ms(double seconds)=>seconds>0&&seconds<86400?(int)Math.Ceiling(seconds*1000):0;
  internal static int Read(string path){
   using(var f=File.OpenRead(path))using(var r=new BinaryReader(f)){
    if(f.Length<12)return 0;
    if(r.ReadUInt32()==0x46464952){
     f.Position=8;if(r.ReadUInt32()!=0x45564157)return 0;
     uint rate=0;long bytes=0;
     while(f.Position+8<=f.Length){
      uint id=r.ReadUInt32(),len=r.ReadUInt32();long pos=f.Position;
      if(id==0x20746D66&&len>=12&&pos+12<=f.Length){f.Position+=8;rate=r.ReadUInt32();}
      if(id==0x61746164)bytes+=Math.Min((long)len,f.Length-pos);
      f.Position=pos+len+(len&1);
     }
     return rate==0?0:Ms((double)bytes/rate);
    }
    f.Position=0;
    if(r.ReadByte()==73&&r.ReadByte()==68&&r.ReadByte()==51){
     f.Position=6;int size=0;
     for(int i=0;i<4;i++)size=(size<<7)|(r.ReadByte()&127);
     f.Position=10+size;
    }else f.Position=0;
    int frames=0,skip=0;double seconds=0;
    while(f.Position+4<=f.Length&&skip<65536){
     long pos=f.Position;
     int a=r.ReadByte(),b=r.ReadByte(),c=r.ReadByte();r.ReadByte();
     int ver=(b>>3)&3,idx=c>>4,sr=(c>>2)&3;
     if(a!=255||(b&0xe6)!=0xe2||ver==1||idx==0||idx==15||sr==3){
      if(frames>0)break;
      skip++;f.Position=pos+1;continue;
     }
     int hz=Rates[sr]/(ver==3?1:ver==2?2:4);
     int length=(ver==3?144000*High[idx]:72000*Low[idx])/hz+((c>>1)&1);
     if(pos+length>f.Length)break;
     seconds+=(ver==3?1152d:576d)/hz;frames++;f.Position=pos+length;
    }
    return frames>=2?Ms(seconds):0;
   }
  }
 }
}
