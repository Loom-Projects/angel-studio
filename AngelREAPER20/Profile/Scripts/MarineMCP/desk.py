"""Angel-specific operations, accessible only through the main stdio bridge."""
import json,os,re,time,uuid,threading,contextlib
from pathlib import Path
from collections import OrderedDict
from mcp import types
from sonic import measure,compare
import workflow
import manifest
import studio25
import electronic
import angel_analysis as analysis
from jsonschema import Draft202012Validator
KEY={'type':'string','pattern':'^p_[a-f0-9]{32}$'}
TEXT={'type':'string','maxLength':700}
TRACK={'type':'string','pattern':'^t_[a-f0-9]{12}_[A-Fa-f0-9]{32}$'}
NUM={'type':'integer','minimum':1,'maximum':18}
def tool(s,doc,props={},required=(),write=False):
    return types.Tool(name='angel_'+s,description=doc,inputSchema={'type':'object','properties':props,'required':list(required),'additionalProperties':False},
        annotations=types.ToolAnnotations(readOnlyHint=not write,openWorldHint=False,destructiveHint=write))
def choices(*vs):return dict(type='string',enum=list(vs))
def tools():
    # 两个预览工具共用同一套字段定义，参数枚举不能与宿主闭包脱节。
    catalog=[
      tool('status','Actual service catalog, version, active authority and recent Angel tool outcomes. Compare catalog.names with the client list. No project text.'),
      tool('workspace','Read active project only. Overview includes A/B/C slots, pinned tracks and project notes. Tracks returns SWS notes, roles and macros. Use parameters with track_ref, fx (one-based), optional param (zero-based), normalized (value to display) or target (sample approximate matching text without writing). Render gives preflight. Envelopes lists existing lanes.',dict(project_ref=KEY,fx=dict(type='integer',minimum=1,maximum=1024),param=dict(type='integer',minimum=0,maximum=65535),target=dict(type='string',maxLength=96),normalized=dict(type='number',minimum=0,maximum=1),view=choices('overview','tracks','health','library','rack','parameters','envelopes','render','transport'),offset={'type':'integer','minimum':0,'maximum':9999},track_ref=TRACK),['project_ref']),
      analysis.samples_tool(tool),
      tool('stage_preview','Prepare ONE Angel-only edit. Append project or track note, classify, pin (1–5), replace/clear a basket slot (1–18), set automation mode, track color, envelope visibility, mute, solo or send_mute with slot starting at 1, value on/off. memory appends user-approved production context. memory_clear removes it. archive uses the report_id of a fresh diagnose result as value. Never writes. Use stage_apply after review.',dict(project_ref=KEY,operation=choices('project_note','track_note','role','favorite','basket','basket_clear','color','automation','volume_visible','pan_visible','mute','solo','send_mute','memory','memory_clear','archive'),track_ref=TRACK,slot=NUM,value=TEXT,sample_id=dict(type='string',pattern='^s_[0-9a-f]{16}$')),['project_ref','operation']),
      tool('stage_apply','Confirm one fresh stage, workflow, undo or electronic preview inside REAPER, including in automatic mode. Explicitly save the RPP afterwards. Not for normal changes_apply plans.',dict(ticket=dict(type='string',pattern='^a_[0-9a-f]{32}$')),['ticket'],True),
      tool('clip_analysis','Summarize or compare up to 2 already approved listen clips by analysis_id. Without ID list available metrics. Short-window LUFS/peak, bands, stereo, transients. No file inputs.',dict(first=TEXT,second=TEXT)),
      tool('batch','Read a list of up to 20 project queries in one request. Each query uses the named Angel tool schema. No changes, audio delivery or write requests.',dict(project_ref=KEY,queries=dict(type='array',minItems=1,maxItems=20,items=dict(type='object',properties=dict(tool=choices('tracks_list','timeline_get','routing_get','fx_list','audio_measure','envelope_get'),arguments=dict(type='object')),required=['tool','arguments'],additionalProperties=False))),['project_ref','queries'])
    ]
    # 2.0 的写操作也走原有字段事务。延迟以毫秒为单位，所有 sheet 指定目标空间。
    spec=next(t for t in catalog if t.name=='angel_stage_preview')
    fields=spec.inputSchema['properties']
    fields["operation"]["enum"]+=["track_todo","sheet_append","workspace_default","offset_ms","task_done"]
    spec.description+=(" Workspace edits: workspace_default value is one of "+", ".join(studio25.SPACES)+
        ". sheet_append value uses that workspace id followed by | and text. "
        "task_done takes value id|on or id|off from angel_studio tasks. track_todo (on/off) or offset_ms (-500 to +500 as a string, enabled seconds mode, stopped) require track_ref.")
    catalog+=studio25.tools(tool,KEY,TRACK)
    catalog+=electronic.tools(tool,KEY)
    return catalog+workflow.tools(tool,KEY,TRACK,fields)+analysis.tools(tool)
def parse_text(path,default=''):
    try:return path.read_text('utf-8-sig')
    except (OSError,ValueError):return default
def shortname(s):return Path(s).name[:140]
def quote(s):return str(s).encode('utf-8').hex() or '-'
def trim(q):return re.sub(r'[\x00-\x1f]',' ',str(q)).strip()
class Desk:
 """所有临时句柄在同一进程中管理，重新绑定时失效。只把名称与状态写入本地历史。"""
 def __init__(self,profile):
    self.profile=profile
    self.dir=profile/'AngelDesk'
    self.lock=threading.RLock()
    # 电子页差量只有本次 MCP 会话内可比较，不与轨道结构快照混用，也不写入日志。
    self.authority=None
    self.pages=OrderedDict()
    self.snapshots=OrderedDict();self.reports=OrderedDict()
    self.tickets={};self.ids=OrderedDict();self.audio=OrderedDict()
    self.schemas={t.name:Draft202012Validator(t.inputSchema) for t in tools()}
 def clear(self):
    self.pages.clear();self.snapshots.clear();self.reports.clear()
    self.tickets.clear();self.ids.clear();self.audio.clear()
 def stage_ticket(self,ref,info,action,reply):
    """由工作台、归档和电子预览共用。仅在 Desk.command 的锁内调用，绝不执行提交。
    宿主返回的内部 ID 留在本进程。只读预览与无变化操作不能获得升级后可复用的票据。
    """
    identifier=reply.pop("fingerprint",None)
    if (reply.get("preview_only") is not True or "ticket" in reply or reply.get("writes_performed",0)!=0
            or not isinstance(reply.get("confirmation_text"),str) or not reply["confirmation_text"].strip()):
        return dict(error="INVALID_PANEL_RESPONSE")
    if reply.get("changed") is False:
        return dict(reply,state="unchanged",writes_performed=0)
    if info.get("read_only") is not False or reply.get("read_only"):
        return dict(reply,read_only=True,requires_repreview=True,writes_performed=0,
                    next_step="Only a local user can grant writes. Read the project and preview again afterwards.")
    if not isinstance(identifier,str) or not identifier:
        return dict(error="INVALID_PANEL_RESPONSE")
    # 180 秒与宿主上限一致。提交先取出再发给宿主，拒绝复用和超时后自动重放。
    now=time.time()
    ticket="a_"+uuid.uuid4().hex
    self.tickets={k:v for k,v in self.tickets.items() if now<v[-1]}
    self.tickets[ticket]=(ref,info["revision"],action,identifier,now+180)
    return dict(reply,read_only=False,ticket=ticket,expires_seconds=180,writes_performed=0,
                next_step="Review with the user. angel_stage_apply requests in-REAPER confirmation. Never auto-retry.")
 def log(self,name,state):
    try:
        # 纯目录握手不调用 log 或 relay，无需新建 AngelDesk，也不写活动日志。
        self.dir.mkdir(exist_ok=True)
        now=int(time.time())
        val=re.sub('[^A-Za-z0-9_.-]','_',str(state))[:48]
        if name not in self.schemas and not re.fullmatch('angel_[a-z_]{1,36}',name):name='unknown'
        log=self.dir/'activity.tsv'
        if log.exists() and log.stat().st_size>400000:os.replace(log,self.dir/'activity.previous.tsv')
        with log.open('a',encoding='utf8') as out:out.write(f'{now}\t{name}\t{val}\n')
    except OSError:pass
 def metrics(self,reply,project):
    # 只保留获准试听片段的数值结果，不在分析缓存保留原始音频。整曲任务走独立文件授权。
    if not isinstance(reply,tuple):return reply
    data,clip=reply
    try:
        stats=measure(clip)
        ident='clip_'+uuid.uuid4().hex[:12]
        self.audio[ident]=(project,stats)
        if len(self.audio)>8:self.audio.popitem(last=False)
        data['analysis_id']=ident;data['analysis']=stats
    except (Exception,):data['analysis_available']=False
    return data,clip
 def relay(self,info,first,action,op='',track='',slot=0,value='',fingerprint=''):
    # 以下十字段和 hub.request 的位置严格对应。正文以 UTF-8 十六进制封装，空串用短横线。
    # 不接受外部路径或命令；写临时文件后原子发布，超时不会自动重试写入。
    self.dir.mkdir(exist_ok=True)
    ident=uuid.uuid4().hex
    req=self.dir/('event-'+ident+'.req')
    tmp=req.with_suffix('.tmp');resp=req.with_suffix('.out')
    fields=[int(time.time()),info.get('name',''),info.get('revision',''),first,action,op,track,slot,value,fingerprint]
    tmp.write_text('\t'.join(map(quote,fields)),encoding='ascii')
    os.replace(tmp,req)
    try:
        # 电子工作流同样要等人工确认。避免等候对话框时按普通只读查询的五秒超时。
        until=time.monotonic()+(115 if action in ('commit','report_commit',electronic.COMMIT) else 5)
        while time.monotonic()<until:
            if resp.is_file():
                # 响应必须是对象，拒绝把空值当作已成功写入或误判为其它工具的响应。
                payload=json.loads(resp.read_text('utf8'))
                return payload if isinstance(payload,dict) else {'error':'INVALID_PANEL_RESPONSE'}
            time.sleep(.04)
        return {'error':'ANGEL_PANEL_TIMEOUT','next_step':'Open the Angel 2 workspace. If a confirmation appeared, check project state before retrying.'}
    finally:
        for f in [tmp,req,resp]:
            with contextlib.suppress(OSError):f.unlink()
 def library(self,meta):
    from notebook import library
    return library(self.dir,meta)
 def command(self,name,args,bridge,invoke):
    # 注意未绑定时只能查询连接状态；所有工具即使已对客户端可见也在这里重新取权限。
    if not self.schemas[name].is_valid(args):return {'error':'BAD_ARGUMENTS','tool':name}
    with self.lock:
        info=bridge.query('project')
        ref=info.get('project_ref')
        # 同一个会话可能先后看到 READ、ASK 和 AUTO。切换时让预览与差量失效。
        # 原生桥短时忙碌没有身份信息，不据此误清用户手中仍有效的分析。
        if ref or info.get('error') in ('NOT_BOUND','PROJECT_CHANGED','BINDING_CHANGED'):
            authority=(ref,info.get('read_only'),info.get('auto_approve'))
            if self.authority!=authority:
                if not ref or not self.authority or ref!=self.authority[0]:
                    self.clear()
                else:
                    # 同一工程调整确认方式不应丢失只读结构快照，票据和授权相关视图必须重取。
                    self.pages.clear()
                    self.tickets.clear()
                self.authority=authority
        if name=='angel_status':
            return dict(connected=bool(ref),reason=info.get('error'),mode='off' if not ref else 'read' if info.get('read_only') else 'auto' if info.get('auto_approve') else 'ask',
                       recent=parse_text(self.dir/'activity.tsv').splitlines()[-12:],entry=manifest.NAME,version=manifest.VERSION,
                       stage_confirmation_required=True,
                       electronic={k:len(v['operations']) for k,v in electronic.SECTIONS.items()},
                       binding='Use angel_project_get after changing access or project.')
        if not ref:return dict(error=info.get('error','NOT_CONNECTED'))
        if args.get('project_ref',ref)!=ref:return dict(error='PROJECT_CHANGED')
        if name=='angel_clip_analysis':
            audio={k:v for k,(pr,v) in self.audio.items() if pr==ref}
            if not args.get('first'):return {'available':audio}
            if any(args[x] not in audio for x in args):return dict(error='CLIP_NOT_AVAILABLE')
            if 'second' not in args:return audio[args['first']]
            return compare(audio[args['first']],audio[args['second']])
        if name=='angel_batch':
            rows=[]
            for x in args['queries']:
                if x['arguments'].get('project_ref',ref)!=ref:return dict(error='PROJECT_CHANGED')
                row=invoke('marine_'+x['tool'],dict(x['arguments'],project_ref=ref))
                if row.get('error') in ('BINDING_CHANGED','PROJECT_CHANGED'):return row
                rows.append(row)
                if len(json.dumps(rows))>375000:return dict(error='BATCH_LIMIT',completed=len(rows))
            return {'results':rows}
        page=invoke('marine_tracks_list',dict(project_ref=ref,limit=1,full=True))
        if 'error' in page:return page
        first=(page['tracks'] or [{}])[0].get('track_ref','').split('_')[-1]
        tr=args.get('track_ref','')
        if tr and not tr.startswith('t_'+ref[2:14]+'_'):return dict(error='TRACK_CHANGED')
        tr=tr.split('_')[-1]
        def relay(*values):return self.relay(info,first,*values)
        result=electronic.request(self,name,args,ref,info,relay)
        if result is not None:return result
        result=studio25.request(name,args,ref,tr,relay)
        if result is not None:return result
        # 采样与整曲文件均需用户通过 REAPER 单独授权，不能仅凭工程只读权限访问。
        if name in ('angel_samples','angel_long_audio'):
            return analysis.handle(self,ref,name,args,relay)
        result=workflow.run(self,name,args,ref,info,relay,trim)
        if result is not None:return result
        if name=='angel_workspace':
            view=args.get('view','overview')
            if view=='parameters':
                if not tr or 'fx' not in args:return {'error':'SELECT_TRACK_AND_FX'}
                data=relay(view,str(args['fx']),tr,args.get('param',-1),trim(args.get('target','')),str(args.get('normalized','')))
            else:data=relay(view,'',tr,args.get('offset',0))
            if view=='library' and 'error' not in data:data={'book':self.library(data),'project_note':data.get('note','')}
            for t in data.get('tracks',[]):
                if 'guid' in t:t['track_ref']='t_'+ref[2:14]+'_'+t.pop('guid')
            return data
        return dict(error='UNKNOWN_TOOL')
