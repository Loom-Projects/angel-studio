"""Angel MCP 3 工作流。Desk.command 完成工程绑定后调用本模块。

预览、诊断和快照不改 RPP。实际写入仍由 REAPER 本机确认。
除用户显式批准归档的诊断外，快照只在当前连接中保存。切换工程清空。
"""
from collections import OrderedDict, Counter
import hashlib
import time
import json
import uuid
import re

def tools(tool,key,track,stage_fields):
    """保持统一的参数定义，批处理只接收单项字段，禁止嵌套批处理。"""
    fields={k:v for k,v in stage_fields.items() if k!='project_ref'}
    op=dict(type='object',properties=fields,additionalProperties=False,required=['operation'])
    def spec(name,doc,extra=None,req=()):
        return tool(name,doc,dict(project_ref=key,**(extra or {})),['project_ref',*req])
    return [
        spec('workflow_preview','Preview 1–16 Angel edits, one change per property. One local confirmation via angel_stage_apply. Use memory to append user-approved production preferences.',
             dict(operations=dict(type='array',items=op,minItems=1,maxItems=16)),['operations']),
        spec('history','Read recent Angel field transactions in this open project, including IDs and before/after values. Native operations use changes_status.'),
        spec('undo_preview','Check one Angel action by action_id. Requires unchanged affected fields. Use angel_stage_apply with returned ticket. Never pops a manual REAPER action.',
             dict(action_id=dict(type='string',pattern='^[0-9a-f]{32}$')),['action_id']),
        spec('snapshot','Capture the bound project structure or compare to a snapshot_id. Snapshots stay in this server session. Returns paged track differences.',
             dict(snapshot_id=dict(type='string',pattern='^snap_[a-f0-9]{16}$'),offset=dict(type='integer',minimum=0))),
        spec('diagnose','Inspect active media, sends, offline FX, current peak and routing cycles. Suggestions are observations, not edits. For a local report use stage_preview(operation="archive", value=report_id).'),
        spec('parameters','Describe plugin parameters by text, observed display and inferred role. FX slot is 1-based, param index is 0-based. Use the native fx_list for writable references.',
             dict(track_ref=track,fx=dict(type='integer',minimum=1,maximum=1024),query=dict(type='string',maxLength=80),
                  offset=dict(type='integer',minimum=0,maximum=65535)),['track_ref','fx'])
    ]

# 语义仅用于检索与解释。不能由名字推断真实参数范围，也不自动调参。
FAMILIES=[
 ('输入输出',r'\b(?:level|volume|gain|trim|input|output)\b|增益|音量'),
 ('时间',r'attack|release|decay|hold|delay|look.?ahead|启动|释放|延时'),
 ('动态',r'compress|threshold|ratio|knee|range|阈值|压缩比'),
 ('频率',r'freq|hpf|lpf|cutoff|high.?pass|low.?pass|频率|高通|低通'),
 ('声像',r'pan|width|stereo|balance|声像|宽度'),
 ('混合',r'wet|dry|mix|blend|湿声|混合'),
 ('带宽',r'^q$|bandwidth|resonance|带宽|共振'),
 ('开关',r'enable|bypass|mute|solo|旁路|启用')]

def parameters(data,query):
    """保留厂商给出的显示值及原索引，只有明示单位才返回单位。"""
    if 'error' in data:return data
    found=[]
    for row in data['parameters']:
        name=row['name'].casefold()
        family=next((k for k,pat in FAMILIES if re.search(pat,name)),'未分类')
        u=re.search(r'(?i)(?:[0-9]|\s)\s*(k?hz|d[bB](?:fs)?|ms|s|%|°)\s*$',row['display'])
        if query.casefold() in ' '.join([name,family,row['display'].casefold()]):
            row.update(inferred_role=family,unit=u[1] if u else None)
            found.append(row)
    data['parameters']=found
    return data

def inspect_graph(tracks):
    """以显式发送构建有向图。反馈环可用于创作，标为复查项，不做自动修复。"""
    problems=[]
    graph={k:[v['target'] for v in t['routes'] if not v['mute']] for k,t in tracks.items()}
    for guid,t in tracks.items():
        def warn(what,advice):
            problems.append(dict(track=t['name'],guid=guid,kind=what,check=advice))
        if t['missing_active_media']:warn('media','检查当前 take 的离线媒体与重定位。')
        if t['offline_fx']:warn('fx','核对离线插件是否为节省资源而主动关闭。')
        if t['disconnected']:warn('route','检查主发送和硬件输出。控制轨可能无需输出。')
        if t['peak']>=1:warn('peak','本帧表值达到 0 dBFS，请结合全曲报告复核。')
        if t['automation']>=2:warn('automation','正在使用可写自动化模式，播放前检查写入意图。')
        if t['routes'] and not graph[guid] and not t['main'] and not t['hardware']:
            warn('sends','全部发送已静音且没有直接输出。')
        if any(n>1 for n in Counter(graph[guid]).values()):
            warn('parallel','同一轨道有多条发送，核对通道对和并行增益。')
    # 显式栈避免大型模板中长链超过 Python 递归上限。
    seen=set();active=set()
    for k in graph:
        if k in seen:continue
        stack=[(k,False)]
        while stack:
            node,leave=stack.pop()
            if leave:active.discard(node);continue
            if node in active:
                problems.append(dict(track=tracks[node]['name'],kind='feedback',guid=node,check='发送形成回路，请核对是否有意设计。'))
            if node in seen or node not in graph:continue
            seen.add(node);active.add(node);stack.append((node,True))
            stack.extend((v,False) for v in graph[node])
    return problems

def capture(desk,ref,relay,info,args,diagnose):
    """按 32 轨一页读取。宿主核对每页修订号，工程在读取中变动时丢弃整批。"""
    tracks={};offset=0
    while True:
        data=relay('inspection' if diagnose else 'structure','', '',offset)
        if 'error' in data:return data
        for row in data['tracks']:tracks[row.pop('guid')]=row
        if 'next_offset' not in data:break
        offset=data['next_offset']
    head=relay('outline')
    if 'error' in head:return head
    if diagnose:
        issues=inspect_graph(tracks)
        ident='diag_'+uuid.uuid4().hex[:16]
        out=dict(title='安格尔 · 工程诊断',report_id=ident,revision=info['revision'],track_count=len(tracks),
                 issues=issues[:160],total_issues=len(issues),created=int(time.time()),
                 coverage='Active takes, top-level FX, explicit sends and current peak. Not an offline loudness measurement.')
        desk.reports[ident]=(ref,out)
        if len(desk.reports)>8:desk.reports.popitem(last=False)
        return out
    # 快照不包含音频、插件状态块或不可恢复的指针。以稳定 GUID 比较，轨道重排会作为 position 变化单列。
    key=args.get('snapshot_id')
    delta=[]
    if key:
        prev=desk.snapshots.get(key)
        if not prev or prev[0]!=ref:return dict(error='SNAPSHOT_NOT_FOUND')
        before,oldhead=prev[1:]
        entries=[('project',oldhead,head)]+[(g,before.get(g),tracks.get(g)) for g in sorted(set(before)|set(tracks))]
        for g,b,a in entries:
            if b==a:continue
            if not b or not a:delta.append(dict(guid=g,kind='added' if a else 'removed',name=(a or b)['name']))
            else:
                changes={f:dict(before=b.get(f),after=a.get(f)) for f in sorted(set(a)|set(b)) if b.get(f)!=a.get(f)}
                delta.append(dict(guid=g,kind='changed',name=a.get('name','工程'),fields=changes))
    stamp='snap_'+uuid.uuid4().hex[:16]
    desk.snapshots[stamp]=(ref,tracks,head)
    if len(desk.snapshots)>16:desk.snapshots.popitem(last=False)
    start=args.get('offset',0)
    return dict(snapshot_id=stamp,revision=info['revision'],outline=head,track_count=len(tracks),total_differences=len(delta),
                differences=delta[start:start+16],next_offset=start+16 if len(delta)>start+16 else None)

def plan(desk,ref,info,relay,name,args,trim):
    """把预览限定到当前客户端和当前工程。样本 ID 只能来自本机已授权搜索结果。"""
    if name=='angel_undo_preview':
        preview=relay('preview','undo','',0,args['action_id'])
    else:
        edits=args.get('operations',[args])
        rows=[]
        for item in edits:
            op=item['operation'];tr=item.get('track_ref','')
            if tr and not tr.startswith('t_'+ref[2:14]+'_'):return dict(error='TRACK_CHANGED')
            v=trim(item.get('value',''))
            if op=='basket':
                match=desk.ids.get(item.get('sample_id'))
                if not match or match[0]!=ref or time.time()-match[2]>600:return dict(error='SEARCH_SAMPLE_AGAIN')
                v=str(match[1])
            if op=='archive':
                if len(edits)!=1:return dict(error='ARCHIVE_SEPARATELY')
                report=desk.reports.get(v)
                if not report or report[0]!=ref or info['revision']!=report[1]['revision']:return dict(error='REPEAT_DIAGNOSIS')
                # 只有本服务生成的当次报告数据能传给宿主。文件名、目录和工程关联由宿主决定。
                v=json.dumps(report[1],ensure_ascii=False,separators=(',',':'))
                preview=relay('report_preview','', '',0,v)
                break
            rows.append('|'.join([op,tr.split('_')[-1],str(item.get('slot',0)),v.encode().hex()]))
        else:preview=relay('preview','bundle','',0,'\n'.join(rows))
    if 'error' in preview:return preview
    action='report_commit' if preview.pop('archive',False) else 'commit'
    return desk.stage_ticket(ref,info,action,preview)

def run(desk,name,args,ref,info,relay,trim):
    """返回 None 表示保留 Desk.command 中既有查询路径。"""
    if name in ('angel_stage_preview','angel_workflow_preview','angel_undo_preview'):
        return plan(desk,ref,info,relay,name,args,trim)
    if name=='angel_stage_apply':
        if info.get('read_only') is not False:return dict(error='READ_ONLY')
        item=desk.tickets.pop(args['ticket'],None)
        if not item or item[0]!=ref or item[1]!=info['revision'] or item[-1]<time.time():return dict(error='STALE_PREVIEW')
        return relay(item[2],'','',0,'',item[3])
    if name=='angel_history':return relay('history')
    if name in ('angel_snapshot','angel_diagnose'):return capture(desk,ref,relay,info,args,name=='angel_diagnose')
    if name=='angel_parameters':
        guid=args['track_ref'].split('_')[-1]
        return parameters(relay('parameters',str(args['fx']),guid,-1,'',str(args.get('offset',0))),args.get('query',''))
    return None
