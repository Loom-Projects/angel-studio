"""彼岸书房库存只读摘要，经 Desk.library 或本机菜单调用。
仅匹配手动关联且工程全路径一致的档案。回听批注、续写落点的授权由 BookLink 单独管理。
"""
import json,sys
from pathlib import Path
import re, stat


def final_state(entry):
    """与 Review.cs 的 PrintStamp 对齐，不解码音频，不回传路径、大小或时间戳。

    Windows 文件修改时间可保留到 100 ns。用整数从 Unix 纪元换算到 DateTime.UtcTicks，
    禁止经浮点秒或 datetime 微秒中转，否则会把未变化的版本误判成已覆盖。
    """
    path=entry.get('Approved')
    if not path:return 'none'
    saved=entry.get('ApprovedStamp')
    if (not isinstance(path,str) or not re.fullmatch(r'[A-Za-z]:[\\/][^:\x00]+',path)
            or Path(path).suffix.lower() not in ('.wav','.flac','.mp3') or not saved):
        return 'unverified'
    try:
        info=Path(path).stat()
    except (OSError,ValueError):
        return 'offline'
    if not stat.S_ISREG(info.st_mode):return 'offline'
    ticks=621355968000000000+info.st_mtime_ns//100
    return 'current' if saved==f'{info.st_size}@{ticks}' else 'changed'


def library(base,meta):
    try:
        file=(base/'book.path').read_text('utf-8-sig').strip()
        if not file or not meta.get('file'):raise ValueError
        p=Path(file)
        if p.name.lower()!='projects.json' or not p.is_file() or p.stat().st_size>16000000:raise ValueError
        entries=json.loads(p.read_text('utf-8-sig'))['Items']
        path=Path(meta['file']).resolve()
        for entry in entries:
            if not isinstance(entry,dict) or not entry.get('FileName'):continue
            if (p.parent/entry['FileName']).resolve()==path:
                # 只在原有精确路径授权内给出同一首作品的库存概览。回听正文、附件和路径
                # 不穿过旧的书房查询接口，最新回执与共享权限统一由 angel_finish 查询。
                result=dict(linked=True,**{k:str(entry.get(k) or '')[:3000] for k in ['Group','Status','Note','Pinned']})
                # 手工登记只说明曾做过选择。文件失效时向 Agent 区分未标记、离线和已更改。
                result['final_state']=final_state(entry)
                result['has_final']=result['final_state']=='current'
                for key,label in [('Prints','linked_mixes'),('References','candidates'),('Bundle','bundle_count')]:
                    value=entry.get(key)
                    result[label]=len(value) if isinstance(value,list) else 0
                return result
        return dict(linked=False,reason='This project has no exact entry in the linked library.')
    except (KeyError,ValueError,TypeError,OSError,RuntimeError):
        return dict(linked=False,reason='Save the project and link the library projects.json from Angel MCP.')
if __name__=='__main__':
    base=Path(__file__).resolve().parents[2]/'AngelDesk'
    data=library(base,{'file':sys.argv[1]})
    if not data['linked']:sys.exit(2)
    print('彼岸书房  ·  '+(data['Group'] or '未分组')+'  /  '+(data['Status'] or '未分类')+('  ★' if data['Pinned'] else ''))
    print(data['Note'] or '暂无书房备注')
