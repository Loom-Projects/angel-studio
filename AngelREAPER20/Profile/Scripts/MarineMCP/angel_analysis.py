"""统一入口，连接掌机 CLI、Codex MCP、SQLite 和离线全曲分析。

外部工具只能选择 A/B 档位或采样临时 ID，不能传入路径和程序名。
后台进程从当前 Profile 的本机授权文件取绝对路径。长任务使用原子进度文件，
避免阻塞 REAPER 主线程或让 Codex 在 150 秒工具超时后重试同一测量。
安装位置为 Profile/Scripts/MarineMCP。本地合成信号测试见 test_audio.py。
"""
import argparse
import datetime as dt
import hashlib
import json
import os
import re
import sqlite3
import subprocess
import sys
import time
import uuid
from pathlib import Path

import audio_lab as lab
import sample_index
from audio_lab import AnalysisError

PROFILE = Path(__file__).resolve().parents[2]
ID = r'^[0-9a-f]{32}$'
PROJECT = {'type':'string','pattern':'^p_[a-f0-9]{32}$'}
RUNNING = ('queued','running','cancelling')
FAILURES = {
    'NO_AUDIO':'音频为空','AUDIO_OFFLINE':'授权的文件已离线',
    'DECODE_FAILED':'音频解码失败，请检查文件和 FFmpeg',
    'MONO_OR_STEREO_REQUIRED':'请提供单声道或立体声文件',
    'AUDIO_SLOT_REQUIRED':'请先在掌机选择对应音频',
    'AUDIO_PROBE_FAILED':'无法读取音频格式',
    'FFMPEG_UNAVAILABLE':'未找到 FFmpeg 及 ffprobe',
    'AUDIO_CHANGED':'测量时文件已被更换，请重新分析',
    'SAMPLE_INDEX_INCOMPLETE':'采样索引不完整，请重新扫描采样库',
    'AUTH_CHANGED':'本机已撤销或更换授权',
    'CANCELLED':'任务已取消','ANALYSIS_BUSY':'已有任务，请稍候或取消',
    'WORKER_STOPPED':'后台任务未响应，请重新分析',
}


def _choice(*values):
    return {'type':'string','enum':list(values)}


def tools(tool):
    """与 desk.tool 工厂共用结构。读写对象限本机派生缓存，不修改 RPP。"""
    return [tool('long_audio',
        'Analyze full local audio files explicitly chosen in Angel slots A/B. '
        'start with mode a/b/compare queues a background job; poll status by job_id, '
        'report returns approved metrics and one timeline page, cancel stops a running job. '
        'No file paths, uploads, mixing or project writes. Use preview clips via angel_clip_analysis instead.',
        dict(project_ref=PROJECT,action=_choice('start','status','report','cancel'),
             mode=_choice('a','b','compare'),job_id={'type':'string','pattern':ID},
             offset={'type':'integer','minimum':0,'maximum':10000},
             limit={'type':'integer','minimum':1,'maximum':120}),
        ['project_ref','action'],True)]


def samples_tool(tool):
    """兼容原调用 query / limit；仅 features 和 similar 的声学精排需要额外授权。"""
    return tool('samples',
        'Search Angel sample metadata with optional pagination. sync updates local SQLite from existing panel TSVs. '
        'features requires a fresh sample_id and local analysis permission; returns waveform, beat, dominant note, transients. '
        'similar uses metadata and optionally a short acoustic shortlist. recommend accepts bpm/key or uses project tempo. '
        'Use sample_id to preview a basket edit. No playback or file path arguments.',
        dict(project_ref=PROJECT,action=_choice('search','sync','similar','recommend','features'),
             query={'type':'string','maxLength':80},limit={'type':'integer','minimum':1,'maximum':40},
             offset={'type':'integer','minimum':0,'maximum':1000000},
             sample_id={'type':'string','pattern':'^s_[0-9a-f]{16}$'},
             bpm={'type':'number','minimum':20,'maximum':400},key={'type':'string','maxLength':12}),
        ['project_ref'])


def _json(obj):
    return json.dumps(obj,ensure_ascii=False,allow_nan=False,separators=(',',':'))


def _atomic(path,text):
    """同一目录内替换。读进度时不会看到被截断的 JSON。"""
    tmp=path.with_name(path.name+'.'+uuid.uuid4().hex+'.tmp')
    try:
        tmp.write_text(text,encoding='utf8')
        # Windows 上查看器可能短时持有旧文件的共享锁。只重试这一次替换。
        for n in range(6):
            try:
                os.replace(tmp,path)
                return
            except PermissionError:
                if n==5:
                    raise
                time.sleep(.035)
    finally:
        tmp.unlink(missing_ok=True)


def _read(path):
    try:
        return json.loads(path.read_text(encoding='utf-8-sig'))
    except (OSError,ValueError):
        return {}


def _digest(text):
    # 书房和任务队列均使用规范化路径的不可逆标签，不在报告中暴露原始工程路径。
    return hashlib.sha256(text.encode('utf8')).hexdigest()


def _project(path):
    return _digest(str(Path(path).resolve()).replace('\\','/').lower()) if path else ''


def _utc():
    return dt.datetime.now(dt.timezone.utc).isoformat(timespec='seconds')


def _error(code):
    return dict(error=code,summary=FAILURES.get(code,'任务未完成，请检查本机配置和授权'))


class Jobs:
    """磁盘队列。CLI 本地操作能查看当前任务；MCP 任务另以当前工程绑定隔离。"""
    def __init__(self,profile):
        self.profile=Path(profile)
        self.home=self.profile/'AngelDesk'
        self.jobs=self.home/'analysis-jobs'
        self.reports=self.home/'reports'
        self.jobs.mkdir(parents=True,exist_ok=True)
        self.reports.mkdir(parents=True,exist_ok=True)
        self.latest=self.jobs/'latest.json'

    def _publish(self,path,row):
        """任务 JSON 为权威。掌机只取简短 UTF-8 TSV，锁定时跳过这一次进度刷新。"""
        _atomic(path,_json(row))
        try:
            text=re.sub(r'[\n\t\r]',' ',row['summary'])
            _atomic(self.home/'progress.tsv',f"{row['progress']}\t{text}\n")
        except OSError:
            pass

    def _slot(self,slot):
        """只读本机手选档位。移除授权文件、替换路径、修改文件均使旧任务失效。"""
        p=self.home/f'audio-{slot}.path'
        try:
            file=lab.local_audio(p.read_text('utf-8-sig').strip())
        except (OSError,ValueError):
            raise AnalysisError('AUDIO_SLOT_REQUIRED') from None
        return file,_digest(str(file)+_json([lab.stamp(p),lab.stamp(file)]))

    def _status(self,job_id):
        if not isinstance(job_id,str) or not re.fullmatch(ID,job_id):
            raise AnalysisError('JOB_NOT_FOUND')
        return self.jobs/(job_id+'.json')

    def status(self,job_id=None,owner=None):
        """超过 120 秒无心跳的任务显示失败，避免异常关机后永久占用队列。"""
        if not job_id:
            job_id=_read(self.latest).get('job_id')
        path=self._status(job_id)
        row=_read(path)
        if not row or (owner and row.get('owner')!=owner):
            raise AnalysisError('JOB_NOT_FOUND')
        if row['state'] in RUNNING and time.time()-path.stat().st_mtime>120:
            row.update(state='failed',**_error('WORKER_STOPPED'))
        return {k:v for k,v in row.items() if k not in ('owner','project_key','slots')}

    def start(self,mode,project='',owner='local'):
        """仅允许一个持续计量任务。启动时冻结档位签名；下次用户选择不会重定向旧任务。"""
        names={'a':['a'],'b':['b'],'compare':['a','b'],'index':[]}[mode]
        slots={s:self._slot(s)[1] for s in names}
        gate=self.jobs/'starting'
        # 仅串行化队列登记，工作进程无需长期持有锁。短锁文件在崩溃后可回收。
        if gate.exists() and time.time()-gate.stat().st_mtime>60:
            gate.unlink(missing_ok=True)
        try:
            gate.touch(exist_ok=False)
        except FileExistsError:
            raise AnalysisError('ANALYSIS_BUSY') from None
        try:
            try:
                if self.status()['state'] in RUNNING:
                    raise AnalysisError('ANALYSIS_BUSY')
            except AnalysisError as exc:
                if str(exc)!='JOB_NOT_FOUND':
                    raise
            jid=uuid.uuid4().hex
            row=dict(job_id=jid,mode=mode,state='queued',progress=0,summary='已加入任务队列',
                     created_utc=_utc(),owner=owner,project_key=_project(project),slots=slots)
            path=self._status(jid)
            self._publish(path,row)
            _atomic(self.latest,_json(dict(job_id=jid)))
            try:
                subprocess.Popen([sys.executable,'-E','-s','-B','-X','utf8',str(Path(__file__).resolve()),'_run',jid,
                                  '--profile',str(self.profile.resolve())],
                                  creationflags=lab.HIDDEN,stdin=subprocess.DEVNULL,
                                  stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL,close_fds=True)
            except OSError:
                row.update(state='failed',**_error('WORKER_FAILED'))
                self._publish(path,row)
            return self.status(jid,owner)
        finally:
            gate.unlink(missing_ok=True)

    def cancel(self,jid=None,owner=None):
        row=self.status(jid,owner)
        if row['state'] in RUNNING:
            self._status(row['job_id']).with_suffix('.cancel').touch()
            row.update(state='cancelling',summary='正在取消')
        return row

    def report(self,jid,owner,offset,limit):
        """报告由固定 UUID 确定。读回时重新检查当前手选授权，返回有限长度曲线。"""
        state=self.status(jid,owner)
        if state['state']!='done':
            return state
        row=_read(self._status(jid))
        self._check(row)
        data=_read(self.reports/f'analysis-{jid}.json')
        if not data or data.get('report_id')!=jid:
            raise AnalysisError('REPORT_NOT_FOUND')
        total=0
        for slot in row['slots']:
            points=data[slot]['timeline']
            total=max(total,len(points))
            data[slot]['timeline']=points[offset:offset+limit]
        data.update(offset=offset,next_offset=offset+limit if offset+limit<total else None)
        return data

    def _check(self,row):
        """取消必须在报告发布前生效。离线档位变为撤销态时丢弃未完成数据。"""
        if self._status(row['job_id']).with_suffix('.cancel').exists():
            raise AnalysisError('CANCELLED')
        for key,signature in row['slots'].items():
            try:
                if self._slot(key)[1]!=signature:
                    raise AnalysisError('AUTH_CHANGED')
            except (AnalysisError,OSError):
                raise AnalysisError('AUTH_CHANGED') from None

    def run(self,jid):
        """后台进程入口。在每个回调检查授权，完成后才发布完整的 HTML 和 JSON。"""
        status=self._status(jid)
        row=_read(status)
        if row.get('job_id')!=jid or row.get('state')!='queued':
            raise AnalysisError('JOB_NOT_FOUND')
        label='准备分析'
        published=[]
        def pulse(fraction):
            self._check(row)
            row.update(state='running',progress=min(99,int(100*fraction)),summary=label)
            self._publish(status,row)
        try:
            pulse(0)
            mode=row['mode']
            if mode=='index':
                label='正在同步采样索引'
                with sample_index.Catalog(self.profile) as db:
                    stat=db.sync(lambda value:pulse(.8*value))
                    stat.update(db.folder_check(lambda value:pulse(.8+.2*value)))
                suffix='　目录有变化，建议回掌机重扫' if stat['needs_panel_rescan'] else ''
                row.update(index=stat,summary=f"已同步 {stat['rows']} 个采样条目"+suffix)
            else:
                report=dict(mode=mode,created_utc=_utc(),report_id=jid,project_key=row['project_key'])
                for i,k in enumerate(row['slots']):
                    label='正在测量音频 '+k.upper()
                    pulse(i/len(row['slots']))
                    path,sig=self._slot(k)
                    if sig!=row['slots'][k]:
                        raise AnalysisError('AUTH_CHANGED')
                    report[k]=lab.measure(path,self.jobs,lambda value:pulse((i+value)/len(row['slots'])))
                if mode=='compare':
                    report['comparison']=lab.compare(report['a'],report['b'])
                self._check(row)
                for ext,text in [('html',lab.report_html(report)),('json',_json(report))]:
                    dest=self.reports/f'analysis-{jid}.{ext}'
                    _atomic(dest,text)
                    published.append(dest)
                self._check(row)
                summary='　'.join(k.upper()+' '+lab._value(report[k]['integrated_lufs'],'LUFS') for k in row['slots'])
                row.update(report_id=jid,summary='分析完成　'+summary)
            row.update(state='done',progress=100)
        except Exception as exc:
            # 工作进程内部诊断可能包含路径，仅把稳定的错误代码送给 Codex。
            code=str(exc) if isinstance(exc,AnalysisError) else 'ANALYSIS_FAILED'
            row.update(state='cancelled' if code=='CANCELLED' else 'failed',**_error(code))
            for p in published:
                p.unlink(missing_ok=True)
        finally:
            self._publish(status,row)
            status.with_suffix('.cancel').unlink(missing_ok=True)
        return self.status(jid)


def handle(desk,ref,name,args,relay):
    """desk.py 的入口。先核对本次工程和共享权限，再访问档位、索引或任务号。"""
    try:
        share=relay('sharing')
        if share.get('error'):
            return share
        if name=='angel_samples':
            if not share.get('samples'):
                raise AnalysisError('ENABLE_SAMPLE_INDEX_IN_ANGEL')
            if args.get('action')=='recommend' and not args.get('bpm'):
                transport=relay('transport')
                if transport.get('error'):
                    return transport
                if transport.get('bpm'):
                    args=dict(args,bpm=transport['bpm'])
            if args.get('action') in ('similar','recommend') and args.get('offset',0)>1999:
                raise AnalysisError('RANKED_OFFSET_LIMIT')
            return sample_index.request(desk,ref,args,allow_analysis=share.get('sample_analysis') is True)
        if name!='angel_long_audio':
            raise AnalysisError('UNKNOWN_TOOL')
        if not share.get('audio'):
            raise AnalysisError('ENABLE_AUDIO_IN_ANGEL')
        jobs=Jobs(desk.profile)
        owner=_digest(ref)
        action=args['action']
        if action=='start':
            return jobs.start(args.get('mode','a'),share.get('project_file'),owner)
        jid=args.get('job_id')
        if not jid:
            raise AnalysisError('JOB_NOT_FOUND')
        if action=='cancel':
            return jobs.cancel(jid,owner)
        if action=='status':
            return jobs.status(jid,owner)
        return jobs.report(jid,owner,args.get('offset',0),args.get('limit',60))
    except AnalysisError as exc:
        return _error(str(exc))
    except (ValueError,RuntimeError,OSError,sqlite3.Error):
        return _error('LOCAL_ANALYSIS_IO_ERROR')


def cli():
    """只在本机启动或查询。--project 用于关联书房，仅取规范化路径标签。"""
    parser=argparse.ArgumentParser(allow_abbrev=False)
    sub=parser.add_subparsers(dest='cmd',required=True)
    start=sub.add_parser('start')
    start.add_argument('mode',choices=('a','b','compare','index'))
    start.add_argument('--project',default='')
    sub.add_parser('latest')
    sub.add_parser('summary')
    sub.add_parser('cancel').add_argument('job_id',nargs='?')
    sub.add_parser('status').add_argument('job_id')
    # 调试实例可以配置独立 Profile，子进程必须继承该目录。MCP schema 不提供此参数。
    worker=sub.add_parser('_run')
    worker.add_argument('job_id')
    worker.add_argument('--profile',type=Path,default=PROFILE)
    opts=parser.parse_args()
    try:
        jobs=Jobs(getattr(opts,"profile",PROFILE))
        if opts.cmd=='start':
            result=jobs.start(opts.mode,opts.project)
        elif opts.cmd=='_run':
            result=jobs.run(opts.job_id)
        elif opts.cmd=='cancel':
            result=jobs.cancel(opts.job_id)
        else:
            result=jobs.status(getattr(opts,'job_id',None))
    except AnalysisError as exc:
        result=_error(str(exc))
        if str(exc)=='JOB_NOT_FOUND':
            result['summary']='暂无分析任务'
    except OSError:
        result=_error('LOCAL_ANALYSIS_IO_ERROR')
    if opts.cmd=='summary':
        print(str(result.get('progress',0))+'%　'+result['summary'])
    else:
        print(_json(result))


if __name__=='__main__':
    cli()
