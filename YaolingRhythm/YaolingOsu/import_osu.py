"""Import native osu!mania 4K into YaolingRhythm, Python 3.9+."""
import argparse, hashlib, json, os, re, shutil, subprocess, sys, tempfile, wave, zipfile
from collections import Counter, defaultdict
from pathlib import Path, PurePosixPath

HERE = Path(__file__).resolve().parent
DEFAULT = HERE.parent / "Songs"
if HERE.parent.name.lower() == "yaolingrhythm":
    DEFAULT = HERE.parent / "Songs"

def parse(data):
    d, timing, notes, sec = {}, [], [], ""
    for line in data.decode("utf-8-sig").splitlines():
        line = line.strip()
        if not line or line.startswith("//"): continue
        if line.startswith("["): sec = line; continue
        if sec in ("[General]", "[Metadata]", "[Difficulty]") and ":" in line:
            k,v = line.split(":",1); d[k.strip()] = v.strip()
        elif sec == "[TimingPoints]":
            fields = line.split(",")
            if float(fields[1]) > 0: timing.append(float(fields[1]))
        elif sec == "[HitObjects]": notes.append(line)
    if d.get("Mode","0") != "3": return "非 osu!mania"
    keys = float(d["CircleSize"])
    if keys != 4: return f"{keys:g}K"
    result = []
    for line in notes:
        f = line.split(",")
        x,t,kind = int(f[0]),int(f[2]),int(f[3])
        if not (0 <= x <= 512 and 0 <= t < 3600000): raise ValueError("坐标或时间越界")
        row = [t,min(x//128,3)]
        if kind & 128:
            end = int(f[5].split(":")[0])
            if not t < end < 3600000: raise ValueError("长按时间无效")
            row.append(end)
        elif not kind & 1: raise ValueError("不支持的音符类型")
        result.append(row)
    result.sort()
    if not 0 < len(result) <= 60000: raise ValueError("音符数量超出 Mod 限制")
    until = [-1]*4
    for row in result:
        t,k = row[:2]
        if t < until[k]: raise ValueError(f"同轨重叠 {t}ms，未自动删音符")
        until[k] = row[2] if len(row)==3 else t+1
    bpm = round(60000/timing[0]) if timing else 120
    if not 1 <= bpm <= 1000: raise ValueError("BPM 超出 Mod 限制")
    if not d.get("Title"): raise ValueError("曲名为空")
    return dict(title=d["Title"],artist=d.get("Artist","Unknown"),charter=d.get("Creator",""),
                sourceDifficulty=d.get("Version","Custom"),bpm=bpm,keys=4,notes=result,
                sourceAudio=d["AudioFilename"].strip('"'),previewMs=int(d.get("PreviewTime","-1")))

def safe(name):
    p = PurePosixPath(name.replace("\\","/"))
    if p.is_absolute() or ".." in p.parts or ":" in name or not p.name:
        raise ValueError("不安全的资源路径")
    return p

def read_maps(src):
    skipped=Counter()
    def read_one(name,data,read):
        try:
            chart=parse(data)
            if isinstance(chart,str): skipped[chart]+=1; return
            audio=safe(chart.pop("sourceAudio"))
            yield chart,read(audio),audio.suffix.lower()
        except (KeyError,IndexError,ValueError,OSError) as e:
            skipped["无效谱面"]+=1;print(f"跳过 {name}：{e}")
    if isinstance(src,tuple):
        for f in src:yield from read_maps(f)
        return
    if src.is_dir():
        for f in sorted(src.glob("*.osu")):
            yield from read_maps(f)
        return
    if src.suffix.lower()==".osz":
        with zipfile.ZipFile(src) as z:
            files={i.filename.replace("\\","/").casefold():i for i in z.infolist() if not i.is_dir()}
            if len(files)>10000: raise ValueError("压缩包条目过多")
            cache={}
            def get(key,limit):
                item=files[key]
                if item.file_size>limit: raise ValueError("文件过大")
                return z.read(item)
            for name in files:
                if not name.endswith(".osu"):continue
                def audio(p):
                    key=str(safe(name).parent/p).casefold()
                    if key not in cache:
                        if sum(map(len,cache.values()))+files[key].file_size>300_000_000: raise ValueError("音频总量过大")
                        cache[key]=get(key,200_000_000)
                    return cache[key]
                yield from read_one(name,get(name,10_000_000),audio)
    elif src.suffix.lower()==".osu":
        def audio(p):
            path=(src.parent/p).resolve()
            if not path.is_relative_to(src.parent.resolve()) or path.stat().st_size>200_000_000:raise ValueError("音频路径或大小不合法")
            return path.read_bytes()
        yield from read_one(src.name,src.read_bytes(),audio)
    else: raise ValueError("请选择 .osz 或 .osu")
    for kind,num in skipped.items():print(f"跳过 {num} 张 {kind}")

def transcode(data,output,ms=None):
    ff=HERE/"ffmpeg.exe"
    ff=str(ff) if ff.exists() else shutil.which("ffmpeg")
    if not ff and (HERE/"ffmpeg.path").exists():
        candidate=Path((HERE/"ffmpeg.path").read_text("utf-8-sig").strip())
        if candidate.is_file():ff=str(candidate)
    if not ff:
        if ms is None:raise ValueError("此音频需要 FFmpeg，请放到脚本旁或加入 PATH")
        print("未找到 FFmpeg，试听使用完整音频");return
    args=[ff,"-nostdin","-v","error","-protocol_whitelist","pipe","-i","pipe:0"]
    if ms is not None:args+=["-ss",str(ms/1000),"-t","15"]
    args+=["-vn","-af","asetpts=N/SR/TB","-ac","2","-ar","44100","-f","s16le","pipe:1"]
    pcm=subprocess.run(args,input=data,stdout=subprocess.PIPE,check=True,timeout=180).stdout
    if not pcm:
        if ms is not None:return
        raise ValueError("音频解码为空")
    with wave.open(str(output),"wb") as w:
        w.setparams((2,2,44100,0,"NONE","not compressed"));w.writeframes(pcm)

def identity(chart):
    return (chart["artist"],hashlib.sha256(json.dumps(chart["notes"],separators=(",",":")).encode()).digest())

def convert(src,dest,check=False,known=None):
    groups=defaultdict(list)
    pending=set()
    for d,audio,ext in read_maps(src):
        key=identity(d)
        if known is not None and (key in known or key in pending):continue
        pending.add(key)
        groups[d["title"],d["artist"],hashlib.sha256(audio).hexdigest()].append((d,audio,ext))
    count=0
    for (title,artist,sha),maps in groups.items():
        maps.sort(key=lambda m:len(m[0]["notes"]))
        if len(maps)>2:
            print("超过两个难度，按音符数相邻配对，每组一行")
        for first in range(0,len(maps),2):
            pair=maps[first:first+2]
            label=title if len(maps)<=2 else f"{title} [{first//2+1}]"
            print(label," / ".join(f"{c['sourceDifficulty']} ({len(c['notes'])})" for c,_,_ in pair))
            if check:continue
            audio,ext=pair[0][1:]
            if ext not in (".mp3",".wav",".ogg",".flac",".m4a",".aac",".opus"):raise ValueError("不支持的音频扩展名")
            stamp=hashlib.sha256((sha+json.dumps([m[0] for m in pair],sort_keys=True)).encode()).hexdigest()[:12]
            folder=dest/("osu_"+re.sub(r'[<>:"/\\|?*\x00-\x1f]',"_",title)[:48]+"_"+stamp)
            if folder.exists():print("已存在，跳过",folder);continue
            dest.mkdir(parents=True,exist_ok=True)
            with tempfile.TemporaryDirectory(dir=dest.parent) as tmp:
                root=Path(tmp)/"ready";root.mkdir()
                filename="audio"+(ext if ext in (".mp3",".wav") else ".wav")
                if ext in (".mp3",".wav"):(root/filename).write_bytes(audio)
                else:transcode(audio,root/filename)
                for diff,(chart,_,_) in zip(("EZ","HD"),pair):
                    chart.update(title=label,difficulty=diff,audio=filename)
                    (root/(diff+".json")).write_text(json.dumps(chart,ensure_ascii=False,separators=(",",":")),encoding="utf8")
                    if chart["previewMs"]>=0:transcode(audio,root/("audio."+diff+".preview.wav"),chart["previewMs"])
                root.rename(folder)
            if known is not None:known.update(identity(c) for c,_,_ in pair)
            count+=len(pair);print("已安装",folder)
    if not groups and known is None:print("没有原生 4K 谱面，未写入曲库")
    return count

if __name__=="__main__":
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("files",nargs="+",type=Path)
    parser.add_argument("--out",type=Path,default=DEFAULT)
    parser.add_argument("--check",action="store_true")
    args=parser.parse_args()
    failed=False
    for src in args.files:
        try:
            if args.out==DEFAULT and not DEFAULT.parent.is_dir() and not args.check: raise ValueError("未找到 Mod，请用 --out 指定 Songs 目录")
            print(src.name);convert(src,args.out.resolve(),args.check)
        except Exception as e:
            print("导入失败",e);failed=True
    if not args.check:print("已完成。回到音游选曲页按 R 刷新。")
    sys.exit(int(failed))



