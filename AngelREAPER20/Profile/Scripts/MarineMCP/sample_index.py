"""安格尔采样库。由 angel_analysis 调用，在 Profile/AngelDesk 维护派生缓存。

AngelSamples.idx 是本版掌机拥有的来源。首次查询导入；后续对照大小、修改时间、路径增量同步。
不递归扫描根目录，不修改原 TSV 和采样。元数据搜索不读取任何音频内容。
只有用户允许分析采样时，特征提取才解码命中的短片段。测试见 test_audio.py。
"""
import array
import json
import math
import os
import re
import sqlite3
import statistics
import subprocess
import sys
import time
import unicodedata
import uuid
from pathlib import Path

from audio_lab import AnalysisError, EXTENSIONS, HIDDEN, executable, local_audio, stamp

# 数据库版本和特征版本独立。调换打分公式不必让整个目录重新导入。
FEATURE_VERSION = 2
DB_NAME = 'SampleCatalog-v1.sqlite3'
FREQ = 8000
SECONDS = 24
NOTE = ['C','C#','D','D#','E','F','F#','G','G#','A','A#','B']
_ESCAPE = {'r':'\r', 'n':'\n', 't':'\t', '\\':'\\'}


def _norm(text):
    """兼容全角字母、Unicode 大小写和不同文件名归一化。"""
    return unicodedata.normalize('NFKC', text).casefold()


def _unesc(text):
    # Pocket.lua 的 ESC_MAP 对反斜线、制表符和换行逐字节转义。
    return re.sub(r'\\([rnt\\])', lambda m:_ESCAPE[m[1]], text)


def _number(v):
    try:
        x = float(v)
        return round(x, 3) if math.isfinite(x) and x>0 else None
    except (ValueError, TypeError):
        return None


def _pitch(value):
    """音名只用于推荐排序，不强行判定大小调。保留原始字符串用于展示。"""
    m = re.fullmatch(r'\s*([a-g])([#b]?)(?:\s*(?:m|maj|min|major|minor))?\s*', value.lower())
    if not m:
        return None
    return (NOTE.index(m[1].upper())+{'':0,'#':1,'b':-1}[m[2]])%12


def _workspace_rows(file,pulse):
    """读取 2.0 掌机自己的 QL16 索引。根目录由掌机配置决定，不对盘符做递归扫描。

    有效的空索引会清理旧缓存。条数不一致或非法根目录时回滚当前同步，客户端明确收到错误。
    每次返回结果前，现有 local_audio 仍会核对实际路径。只解析文件名不会解码音频。
    """
    with file.open(encoding="utf-8-sig",errors="strict") as source:
        signature=source.readline().rstrip("\r\n")
        count=source.readline().strip()
        if not signature.startswith("QL16|") or not count.isdecimal() or not 0<=int(count)<=100000:
            raise AnalysisError("SAMPLE_INDEX_INCOMPLETE")
        roots=[]
        for location in signature.split("|")[1:]:
            if not location:
                continue
            root=Path(location)
            if not root.is_absolute() or str(root).startswith(("\\\\","//")) or len(root.parts)<2 or ".." in root.parts:
                raise AnalysisError("SAMPLE_ROOT_UNAVAILABLE")
            roots.append(root)
        roots.sort(key=lambda r:-len(r.parts))
        for index in range(int(count)):
            line=source.readline()
            if not line:
                raise AnalysisError("SAMPLE_INDEX_INCOMPLETE")
            p=Path(line.rstrip("\r\n"))
            if index%2048==0:
                pulse(index/max(1,int(count)))
            root=next((r for r in roots if p.is_relative_to(r)),None)
            if root is None or p.suffix.lower() not in EXTENSIONS or ".." in p.parts or "\x00" in line:
                continue
            tempo=re.search(r"(?i)(?<!\d)(\d{2,3})[ _-]*bpm|bpm[ _-]*(\d{2,3})(?!\d)",p.name)
            pitch=re.search(r"(?i)(?:^|[ _-])([A-G][#b]?(?:maj|min|m)?)(?=[ _.-])",p.name)
            bars=re.search(r"(?i)(\d+)[ _-]*bars?\b",p.name)
            bpm=_number(tempo[1] or tempo[2]) if tempo else None
            key=pitch[1] if pitch else ""
            yield (str(root),str(p),p.name,_norm(str(p.relative_to(root))),"","",bpm,key,_number(bars[1]) if bars else None)
        if source.readline():
            raise AnalysisError("SAMPLE_INDEX_INCOMPLETE")


def _rows(file, pulse):
    """把历史相对目录格式和测试用绝对文件格式归一，不逐文件检查磁盘。

    真正返回结果时再核对物理根目录，避免百万级目录导入产生海量 stat 调用。
    遇到未写完的带 counts 表头的 TSV 时保留数据库内上一份完整快照。
    """
    if file.name=="AngelSamples.idx":
        yield from _workspace_rows(file,pulse)
        return
    root = None
    expected = None
    seen = 0
    with file.open(encoding='utf-8-sig',errors='replace') as source:
        for line in source:
            f = line.rstrip('\r\n').split('\t')
            if f[0]=='root' and len(f)>1:
                path = Path(_unesc(f[1]))
                if path.is_absolute() and not str(path).startswith(('\\\\','//')):
                    root = path.resolve()
                else:
                    raise AnalysisError('SAMPLE_ROOT_UNAVAILABLE')
            if f[0]=='counts':
                expected = next((int(x[6:]) for x in f if re.fullmatch(r'files=\d+',x)),None)
            if f[0]!='F':
                continue
            seen += 1
            if seen%2048==0:
                pulse(seen/max(seen+1,expected or 100000))
            if root is None or len(f)<3:
                raise AnalysisError('SAMPLE_INDEX_INCOMPLETE')
            f += ['']*max(0,9-len(f))
            directory, name = _unesc(f[1]),_unesc(f[2])
            p = Path(directory)
            if not (p.is_absolute() and p.name==name):
                p = p/name
            if not p.is_absolute():
                p = root/p
            if (p.suffix.lower() not in EXTENSIONS or p.name!=name or '..' in p.parts
                    or not p.is_relative_to(root) or '\x00' in str(p)):
                continue
            # TSV 的音乐标签优先。文件名规范可靠时补足未写入的 BPM 和调号。
            bpm = _number(f[6])
            if not bpm:
                m = re.search(r'(?<!\d)(\d{2,3})[ _-]*bpm', name, re.I)
                if m:
                    bpm = _number(m[1])
            pitch = _unesc(f[7])
            if not pitch:
                m = re.search(r'(?:^|[ _-])([A-G][#b]?(?:maj|min|m))(?=[ _.-])',name)
                pitch = m[1] if m else ''
            category, kind = f[4],f[5]
            text = _norm(' '.join([str(p.relative_to(root)),category,kind,pitch]))
            yield (str(root),str(p),name,text,category,kind,bpm,pitch,_number(f[8]))
    if root is None or (expected is not None and seen!=expected):
        raise AnalysisError('SAMPLE_INDEX_INCOMPLETE')


class Catalog:
    """每次请求持有自己线程的短连接。WAL 允许后台更新时继续读取快照。"""
    def __init__(self, profile):
        self.profile = Path(profile)
        folder = self.profile/'AngelDesk'
        folder.mkdir(exist_ok=True, parents=True)
        self.db = sqlite3.connect(folder/DB_NAME,timeout=5)
        self.db.row_factory = sqlite3.Row
        self.db.execute('pragma journal_mode=WAL')
        self.db.executescript('''
         create table if not exists src(file text primary key, stamp text not null);
         create table if not exists samples(
          id integer primary key, source text not null, root text not null, path text not null,
          name text not null, txt text not null, category text, kind text, bpm real, pitch text,
          bars real, feature_stamp text, features text, unique(source,path));
         create index if not exists by_path on samples(path);
         create index if not exists tempo on samples(bpm);
        ''')
        # Windows 官方 Python 带 FTS5。精简发行版缺失 trigram 时保留精确子串查询。
        try:
            self.db.execute("create virtual table if not exists words using fts5(txt, tokenize='trigram')")
            self.fts = True
        except sqlite3.OperationalError:
            self.fts = False

    def __enter__(self):
        return self

    def __exit__(self,*args):
        self.db.close()

    def sync(self,pulse=lambda x:None):
        """变更的来源按行 upsert。删除缺失来源或行时同步清理 FTS，异常自动回滚。"""
        # 2.0 仅采用当前 Profile 掌机索引，避免剪贴旧 1.0 目录后误返回过期素材。
        index=self.profile/'AngelSamples.idx'
        files=[index] if index.is_file() else []
        stamps = {str(f):json.dumps(stamp(f)) for f in files}
        old = dict(self.db.execute('select file,stamp from src'))
        changed = [f for f in files if stamps[str(f)]!=old.get(str(f))]
        removed = set(old)-set(stamps)
        if changed or removed:
            with self.db:
                self.db.execute('begin immediate')
                self.db.execute('create temp table if not exists incoming(root,path primary key,name,txt,category,kind,bpm,pitch,bars)')
                for f in removed:
                    self.db.execute('delete from samples where source=?',(f,))
                    self.db.execute('delete from src where file=?',(f,))
                for idx,f in enumerate(changed):
                    name = str(f)
                    self.db.execute('delete from incoming')
                    def tick(value):
                        pulse(.8*(idx+value)/len(changed))
                    self.db.executemany('insert or replace into incoming values(?,?,?,?,?,?,?,?,?)', _rows(f,tick))
                    if json.dumps(stamp(f))!=stamps[name]:
                        raise AnalysisError('SAMPLE_INDEX_CHANGING')
                    self.db.execute('delete from samples where source=? and path not in (select path from incoming)',(name,))
                    # 相同路径的分析缓存依赖源文件大小、时间与算法版本，不依赖 TSV 行序。
                    self.db.execute('''insert into samples(source,root,path,name,txt,category,kind,bpm,pitch,bars)
                       select ?,* from incoming where 1
                       on conflict(source,path) do update set
                         root=excluded.root,name=excluded.name,txt=excluded.txt,category=excluded.category,
                         kind=excluded.kind,bpm=excluded.bpm,pitch=excluded.pitch,bars=excluded.bars
                       where (root,name,txt,category,kind,bpm,pitch,bars) is not
                         (excluded.root,excluded.name,excluded.txt,excluded.category,excluded.kind,
                          excluded.bpm,excluded.pitch,excluded.bars)''',(name,))
                    self.db.execute('insert or replace into src values(?,?)',(name,stamps[name]))
                pulse(.83)
                if self.fts:
                    self.db.execute('delete from words where rowid not in (select id from samples)')
                    self.db.execute('''insert or replace into words(rowid,txt)
                      select s.id,s.txt from samples s left join words w on w.rowid=s.id where w.txt is not s.txt''')
        pulse(1.)
        return dict(files=len(files),updated=len(changed),removed=len(removed),
                    rows=self.db.execute('select count(*) from samples').fetchone()[0],
                    engine='SQLite FTS5 trigram' if self.fts else 'SQLite substring')

    def folder_check(self, pulse=lambda x:None):
        """仅比较 TSV 声明的所在目录时间，提示回掌机重扫，不递归枚举文件。

        只有 CLI 主动索引时运行。目录时间用于提示，不能据此授权新文件。
        """
        roots={t[0]:json.loads(t[1])[1] for t in self.db.execute('select file,stamp from src')}
        folders={}
        for file,root,path in self.db.execute('select source,root,path from samples'):
            folders[(root,root)]=roots[file]
            folders[(root,os.path.dirname(path))]=roots[file]
        stale=0
        for i,((root,folder),ts) in enumerate(folders.items()):
            if i%100==0:
                pulse(i/max(1,len(folders)))
            try:
                p=Path(folder)
                if not p.resolve().is_relative_to(Path(root)) or p.stat().st_mtime_ns>ts:
                    stale+=1
            except (OSError,RuntimeError,ValueError):
                stale+=1
        return dict(folders_checked=len(folders),folders_changed_or_offline=stale,
                    needs_panel_rescan=bool(stale))

    def find(self,query):
        """保留原有 AND 子串语义，避免把路径、引号、星号解释为全文查询语法。"""
        terms = list(dict.fromkeys(_norm(query).split()))
        words = [t for t in terms if self.fts and len(t)>=3]
        params, parts = [],[]
        if words:
            params.append(' AND '.join('"'+t.replace('"','""')+'"' for t in words))
            parts.append('s.id in (select rowid from words where words match ?)')
        for t in terms:
            if t not in words:
                parts.append('instr(s.txt,?)>0')
                params.append(t)
        where = ' and '.join(parts) or '1'
        # 热门词有大量结果。普通搜索按文件导入顺序惰性读取，推荐另行评分。
        return self.db.execute('select s.* from samples s where '+where+' order by s.id',params)

    def resolve(self,row):
        """搜索、预览、特征提取时重新验证实际文件。跳过离线盘、失效链接与越界引用。"""
        try:
            path = Path(row['path'])
            if path.is_file() and path.resolve().is_relative_to(Path(row['root'])):
                return path
        except (OSError,RuntimeError,ValueError):
            pass
        return None

    def lookup(self, sample_path):
        """临时 ID 来自同一会话；TSV 撤销的条目不沿用旧缓存。"""
        row=self.db.execute('select * from samples where path=? limit 1',(str(sample_path),)).fetchone()
        if row is None or not self.resolve(row):
            raise AnalysisError('SEARCH_SAMPLE_AGAIN')
        return row

    def describe(self,row):
        """只为指定文件解码前 24 秒，缓存受文件签名与算法版本约束。"""
        path=self.resolve(row)
        if not path:
            raise AnalysisError('AUDIO_OFFLINE')
        sig=json.dumps([FEATURE_VERSION,*stamp(path)])
        if row['feature_stamp']==sig and row['features']:
            return json.loads(row['features'])
        data=features(path)
        if json.dumps([FEATURE_VERSION,*stamp(path)])!=sig:
            raise AnalysisError('AUDIO_CHANGED')
        with self.db:
            self.db.execute('update samples set features=?,feature_stamp=? where path=?',
                            (json.dumps(data),sig,str(path)))
        return data


def features(path):
    """短采样分析。双声道分开解码，以能量较强的单侧估计音高，防止反相下混抵消。"""
    cmd=[executable('ffmpeg'),'-v','error','-nostdin','-protocol_whitelist','file','-i',str(local_audio(path)),
         '-map','0:a:0','-t',str(SECONDS),'-ac','2','-ar',str(FREQ),'-f','s16le','-']
    try:
        pcm=subprocess.run(cmd,stdin=subprocess.DEVNULL,capture_output=True,timeout=12,
                           check=True,creationflags=HIDDEN).stdout
    except subprocess.SubprocessError:
        raise AnalysisError('DECODE_FAILED') from None
    buf=array.array('h')
    buf.frombytes(pcm)
    if sys.byteorder!='little':
        buf.byteswap()
    if len(buf)<8:
        raise AnalysisError('AUDIO_TOO_SHORT')
    left,right=buf[::2],buf[1::2]
    x=max((left,right),key=lambda channel:sum(v*v for v in channel))
    n=len(x)
    peak=max(map(abs,x))
    # 波形返回 96 个归一化最大绝对振幅，供掌机按逻辑宽度绘制矢量包络。
    wave=[round(max(map(abs,x[j*n//96:max(j*n//96+1,(j+1)*n//96)]))/max(1,peak),3) for j in range(96)]
    h=FREQ//100
    rms=[math.sqrt(sum(v*v for v in x[i:i+h])/len(x[i:i+h])) for i in range(0,n,h)]
    onset=[0.]+[max(0.,rms[i]-rms[i-1]) for i in range(1,len(rms))]
    if rms[0]>.04*peak:
        onset[0]=rms[0]
    hits=[]
    for i,v in enumerate(onset):
        if v>peak*.05 and v>=max(onset[max(0,i-2):i+3]) and (not hits or i-hits[-1]>=5):
            hits.append(i)
    bpm,confidence=_beat(onset,hits)
    pitch,tone=_fundamental(x,rms,h)
    env=max(range(len(rms)),key=rms.__getitem__)
    return dict(**_spectrum(x),analyzed_ms=round(1000*n/FREQ),max_seconds=SECONDS,waveform=wave,
                bpm_estimate=bpm,beat_confidence=confidence,dominant_note=pitch,periodicity=tone,
                transient_ms=[i*10 for i in hits[:80]],attack_ms=10*env,
                zero_crossings_per_s=round(sum((a<0)!=(b<0) for a,b in zip(x,x[1:]))*FREQ/n,2),
                relative_rms=round(math.sqrt(sum(v*v for v in x)/n)/max(1,peak),4))


def _beat(onset,hits):
    """10 ms 能量上升沿自相关。鼓的一击和持续音不猜 BPM，半倍速需人工复听。"""
    if len(hits)<3 or len(onset)<100:
        return None,0
    # 后半段相同节奏的倍周期次峰通常也很强，轻度偏向 120 BPM 附近。
    scores=[]
    for step in range(30,min(101,len(onset)//2+1)):
        a,b=onset[:-step],onset[step:]
        denominator=math.sqrt(sum(v*v for v in a)*sum(v*v for v in b))
        if denominator:
            v=sum(i*j for i,j in zip(a,b))/denominator
            scores.append((v*(1-.0015*abs(step-50)),v,step))
    if not scores:
        return None,0
    _,confidence,lag=max(scores)
    return (round(6000/lag,1) if confidence>=.28 else None),round(confidence,3)


def _fundamental(x,rms,h):
    """在能量最高处取一帧，找首个可信自相关峰。返回主音名，不推定和声调式。"""
    if not max(rms) or len(x)<96:
        return None,0
    start=max(0,min(len(x)-1024,h*rms.index(max(rms))-256))
    y=x[start:start+1024]
    avg=sum(y)/len(y)
    y=[v-avg for v in y]
    ac=[0.]*6
    for lag in range(6,min(242,len(y)//3)):
        a,b=y[:-lag],y[lag:]
        den=math.sqrt(sum(v*v for v in a)*sum(v*v for v in b))
        ac.append(sum(i*j for i,j in zip(a,b))/den if den else 0.)
    # 上限约 1.14 kHz，下限约 33 Hz；过弱或噪声主导时保留空值。
    picks=[j for j in range(7,len(ac)-1) if ac[j-1]<ac[j]>=ac[j+1] and ac[j]>.64]
    if not picks:
        return None,0
    lag=picks[0]
    corr=ac[lag]
    denom=ac[lag-1]-2*corr+ac[lag+1]
    period=lag+(.5*(ac[lag-1]-ac[lag+1])/denom if denom else 0)
    midi=round(69+12*math.log2(FREQ/period/440))
    return NOTE[midi%12]+str(midi//12-1),round(corr,3)


def _require_id(desk,ref,ident):
    """10 分钟内的本次绑定 ID 才能重新访问。切换工程后拒绝复用。"""
    sample=desk.ids.get(ident)
    if not sample or sample[0]!=ref or time.time()-sample[2]>600:
        raise AnalysisError('SEARCH_SAMPLE_AGAIN')
    return sample[1]


def _entry(desk,ref,path,row):
    """维持原先 desk.py 的候选篮协议和有限的 256 个临时 ID。"""
    key='s_'+uuid.uuid4().hex[:16]
    desk.ids[key]=(ref,path,time.time())
    while len(desk.ids)>256:
        desk.ids.popitem(last=False)
    return dict(sample_id=key,name=path.name,folder=path.parent.name,
                bpm=row['bpm'],key=row['pitch'],category=row['category'],kind=row['kind'],bars=row['bars'])


def _rank(row,reference,bpm,pitch):
    """元数据候选分。速度取同速、半速和双速中最接近者；缺失信息不视为匹配。"""
    score=0.
    if bpm and row['bpm']:
        d=min(abs(math.log2(row['bpm']/bpm)+j) for j in (-1,0,1))
        score+=.4*max(0.,1-4*d)
    if pitch is not None and _pitch(row['pitch']) is not None:
        distance=(_pitch(row['pitch'])-pitch)%12
        score+=.24 if distance==0 else .11 if distance in (5,7) else 0.
    if reference:
        if row['category'] and row['category']==reference['category']:
            score+=.18
        if row['kind'] and row['kind']==reference['kind']:
            score+=.12
        if Path(row['path']).parent==Path(reference['path']).parent:
            score+=.06
    return score


def _distance(x,y):
    """廉价的可解释音色粗排，混合包络、明亮度代理、动态与周期性。"""
    env=sum(abs(a-b) for a,b in zip(x['waveform'],y['waveform']))/96
    zcr=abs(math.log2((50+x['zero_crossings_per_s'])/(50+y['zero_crossings_per_s'])))
    tone=abs(x['periodicity']-y['periodicity'])
    rms=abs(x['relative_rms']-y['relative_rms'])
    duration=abs(math.log2((50+x['analyzed_ms'])/(50+y['analyzed_ms'])))
    # 以色度重叠和中低频质心补充波形包络。特征缺失时不给额外相似度。
    harmonic=1-min(1.,sum(min(a,b) for a,b in zip(x['chroma'],y['chroma'])))
    centroid=abs((x['centroid_hz'] or 0)-(y['centroid_hz'] or 0))/(FREQ/2)
    return (.29*env+.15*min(1,zcr/3)+.12*tone+.12*rms+.1*min(1,duration/3)
            +.10*harmonic+.12*centroid)


def request(desk,ref,args,allow_analysis=False):
    """执行一次已授权的采样查询，返回名称和临时 ID，不返回本机完整路径。"""
    import heapq
    mode=args.get('action','search')
    query=args.get('query','')
    offset=args.get('offset',0)
    limit=args.get('limit',20)
    with Catalog(desk.profile) as catalog:
        summary=catalog.sync()
        if mode=='sync':
            return summary
        source=None
        bpm=args.get('bpm')
        pitch=_pitch(args.get('key',''))
        if mode in ('features','similar'):
            source=catalog.lookup(_require_id(desk,ref,args.get('sample_id')))
            if mode=='features':
                if not allow_analysis:
                    raise AnalysisError('ENABLE_SAMPLE_ANALYSIS_IN_ANGEL')
                return dict(name=source['name'],features=catalog.describe(source))
            bpm=bpm or source['bpm']
            if pitch is None:
                pitch=_pitch(source['pitch'])
        rows=catalog.find(query)
        ranked=mode in ('similar','recommend')
        if ranked:
            if mode=='recommend' and not bpm and pitch is None and not query:
                raise AnalysisError('PROVIDE_BPM_KEY_OR_QUERY')
            # 有界堆保证排序内存上限。只对最佳的少量候选执行音频特征分析。
            wanted=min(2048,offset+limit+48)
            candidates=heapq.nlargest(wanted,((_rank(r,source,bpm,pitch),-r['id'],r)
                          for r in rows if not source or r['path']!=source['path']))
        else:
            candidates=((0.,-r['id'],r) for r in rows)
        eligible=[]
        used=set()
        # 分页按仍在线的去重文件计数。失效盘或移除的样本不占页面位置。
        for score,_,row in candidates:
            if row['path'] in used:
                continue
            path=catalog.resolve(row)
            if not path:
                continue
            used.add(row['path'])
            if len(used)<=offset:
                continue
            eligible.append([score,path,row,False])
            if len(eligible)>=limit+1:
                break
        limited=len(eligible)>limit
        eligible=eligible[:limit]
        if mode=='similar' and allow_analysis:
            target=catalog.describe(source)
            until=time.monotonic()+20
            # 短名单重新排序时保留原始匹配分。额外值是基于相似性的正奖励。
            for item in eligible[:8]:
                if time.monotonic()>=until:
                    break
                try:
                    item[0]+=(1-_distance(target,catalog.describe(item[2])))*.7
                    item[3]=True
                except (AnalysisError,OSError):
                    pass
            eligible.sort(key=lambda r:-r[0])
        results=[]
        for score,path,row,acoustic in eligible:
            item=_entry(desk,ref,path,row)
            if ranked:
                item.update(rank_score=round(score,4),acoustic=acoustic)
            results.append(item)
        return dict(results=results,limited=limited,next_offset=offset+limit if limited else None,
                    index=summary,ranking=('metadata+shortlist' if mode=='similar' and allow_analysis
                    else 'metadata' if ranked else 'substring'),bpm=bpm)



def _spectrum(x):
    """离线分析采样色彩，最多抽取 36 个 256 ms 窗。

    频率上限随 8 kHz 分析流限定为 4 kHz，只代表中低频色彩。高频终审要用全曲工具。
    色度向量仅在至少三个有效音级时尝试大小调，避免给底鼓单击硬分配调式。
    """
    import cmath
    size=2048
    # 迭代蝶形 FFT，旋转因子与 bit reversal 仅预计算一次。无 NumPy 依赖。
    rev=[int(f'{i:011b}'[::-1],2) for i in range(size)]
    window=[.5-.5*math.cos(2*math.pi*i/(size-1)) for i in range(size)]
    roots=[cmath.exp(-2j*math.pi*i/size) for i in range(size//2)]
    count=max(1,min(36,len(x)//(size//2)))
    step=max(0,len(x)-size)/max(1,count-1)
    sums=[0.]*(size//2)
    for j in range(count):
        offset=round(step*j)
        frame=[x[offset+i]*window[i]/32768 if offset+i<len(x) else 0. for i in rev]
        half=1
        while half<size:
            stride=size//(half*2)
            for k in range(0,size,2*half):
                for t in range(half):
                    u=k+t
                    p=frame[u]
                    q=frame[u+half]*roots[t*stride]
                    frame[u]=p+q
                    frame[u+half]=p-q
            half*=2
        for i in range(1,size//2):
            sums[i]+=abs(frame[i])**2
    freq=lambda i:i*FREQ/size
    total=sum(sums)
    if total<=0:
        return dict(centroid_hz=None,chroma=[0.]*12,key_estimate=None,key_confidence=0.)
    centroid=sum(freq(i)*v for i,v in enumerate(sums))/total
    chroma=[0.]*12
    # 只取局部谱峰，避免窗口旁瓣被误当作同一音附近的转调。
    highest=max(sums)
    for i in range(15,512):
        if sums[i-1]<sums[i]>=sums[i+1] and sums[i]>.0003*highest:
            denom=sums[i-1]-2*sums[i]+sums[i+1]
            xbin=i+.5*(sums[i-1]-sums[i+1])/denom
            note=round(69+12*math.log2(freq(xbin)/440))
            chroma[note%12]+=math.sqrt(sums[i])
    norm=sum(chroma)
    chroma=[round(v/norm,4) if norm else 0. for v in chroma]
    key,confidence=None,0.
    if sum(v>.11 for v in chroma)>=3:
        # 简单主三和弦与音阶加权，不以文件名作证据；并行大小调可能相近。
        scores=[]
        for tonic,name in enumerate(NOTE):
            for third,scale,mode in [(4,(0,2,4,5,7,9,11),'maj'),(3,(0,2,3,5,7,8,10),'min')]:
                fit=sum(chroma[(tonic+degree)%12] for degree in scale)
                triad=sum(chroma[(tonic+degree)%12] for degree in [0,third,7])
                scores.append((.45*fit+.4*triad+.15*chroma[tonic],name+mode))
        scores.sort(reverse=True)
        best,next_best=scores[:2]
        confidence=round(max(0.,min(1.,4*(best[0]-next_best[0]))),3)
        if best[0]>.65 and confidence>=.15:
            key=best[1]
    return dict(centroid_hz=round(centroid,2),chroma=chroma,key_estimate=key,key_confidence=confidence)
