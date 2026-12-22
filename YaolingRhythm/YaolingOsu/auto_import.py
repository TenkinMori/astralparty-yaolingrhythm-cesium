"""Scan osu!stable song folders and downloaded archives. Never edit the sources."""
import argparse,json,os,re,time
from pathlib import Path
from import_osu import HERE,DEFAULT,convert,identity

def discover(roots):
    results={}
    for root in roots:
        if root.is_file():
            if root.suffix.lower() in (".osu",".osz"):results[root]=[root]
            continue
        if not root.is_dir():continue
        for folder,subs,names in os.walk(root):
            directory=Path(folder)
            if directory==DEFAULT:subs.clear();continue
            if any(n.lower().endswith(".osu") for n in names):
                results[directory]=[directory/n for n in sorted(names) if n.lower().endswith((".osu",".wav",".mp3",".ogg",".flac",".m4a",".aac",".opus"))]
            for n in names:
                if n.lower().endswith(".osz"):results[directory/n]=[directory/n]
    snapshot={}
    for src,files in results.items():
        try:snapshot[src]=tuple((f.name,(st:=f.stat()).st_size,st.st_mtime_ns) for f in files)
        except OSError:continue
    return snapshot

def installed(dest):
    known=set()
    for f in dest.glob("*/*.json"):
        try:
            c=json.loads(f.read_text("utf-8-sig"))
            if c.get("keys")==4 and (f.parent/c["audio"]).is_file():known.add(identity(c))
        except (OSError,ValueError,KeyError,TypeError,AttributeError):continue
    return known

def scan(sources,dest):
    known=installed(dest)
    count=errors=0
    batches={}
    for src in sources:
        if src.is_file() and src.suffix.lower()==".osu":
            if src.parent not in sources:
                batches.setdefault(src.parent,[]).append(src)
        else:batches[src]=None
    for src,selection in batches.items():
        # A hand-picked set named osu_<title>_<beatmapset ID> takes precedence.
        match=re.match(r"(\d{4,})(?:\s|\.|$)",src.name)
        if match and any(dest.glob("osu_*_"+match[1])):
            print("保留手选难度",src.name);continue
        try:
            print("检查",src.name)
            count+=convert(tuple(selection) if selection else src,dest,known=known)
        except Exception as exc:
            errors+=1;print("导入失败",src,exc)
    print(f"检查 {len(sources)} 个来源，新增 {count} 张 4K 谱面，失败 {errors} 个。选曲页按 R 刷新。",flush=True)
    return errors

def main():
    parser=argparse.ArgumentParser()
    parser.add_argument("roots",type=Path,nargs="*")
    parser.add_argument("--out",type=Path,default=DEFAULT)
    parser.add_argument("--drop",type=Path)
    parser.add_argument("--watch",action="store_true")
    args=parser.parse_args()
    if args.drop:
        args.roots=[Path(line) for line in args.drop.read_text("utf-8-sig").splitlines() if line]
        if not args.roots:parser.error("未选择文件")
    roots=args.roots or [Path(os.path.expandvars(s.strip())) for s in (HERE/"sources.txt").read_text("utf-8-sig").splitlines() if s.strip() and not s.startswith("#")]
    roots=[r.resolve() for r in roots if r.exists()]
    if not roots:parser.error("未找到谱面来源，请编辑 sources.txt")
    dest=args.out.resolve()
    if not dest.parent.is_dir():parser.error("找不到 Mod，请将工具放在 YaolingRhythm 下或指定 --out")
    print("扫描目录",*roots,sep="\n");print("曲库",dest)
    last=discover(roots)
    if not args.watch:return int(bool(scan(last,dest)))
    print("正在监听，文件稳定 5 秒后自动导入。关闭窗口或 Ctrl+C 停止。",flush=True)
    done={}
    while True:
        time.sleep(5)
        current=discover(roots)
        done={s:v for s,v in done.items() if current.get(s)==v}
        batch={s:v for s,v in current.items() if last.get(s)==v and done.get(s)!=v}
        if batch:
            scan(batch,dest);done.update(batch)
        last=current

if __name__=="__main__":
    try:raise SystemExit(main())
    except KeyboardInterrupt:print("监听已停止")
