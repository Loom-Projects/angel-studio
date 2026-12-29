"""安格尔 MCP 的发行身份与目录核对。setup、server 和 probe 共用，不连接宿主。

预期表独立于工具注册代码。若发送端混入旧版 desk.py，仍可准确列出缺少的工具。
客户端连接只展示服务端实际目录。是否授权、工作台是否运行另行检查。
"""
from collections import Counter

NAME = "angel-studio-2"
VERSION = "3.4.0"
EXPECTED = frozenset("angel_" + key for key in """
status project_get tracks_list timeline_get routing_get fx_list envelope_get
workspace studio health orchestra sync_plan batch diagnose parameters snapshot
song patterns arrange finish electronic_preview
samples audio_measure audio_listen clip_analysis long_audio
changes_preview changes_apply changes_status
stage_preview workflow_preview stage_apply history undo_preview
""".split())


def describe(names, on_demand):
    """接受本次握手列出的未加客户端前缀的工具名，保留重名诊断，避免仅比较总数。"""
    items = Counter(names)
    return dict(mode="on_demand" if on_demand else "full", count=sum(items.values()),
                names=sorted(items), missing=sorted(EXPECTED-items.keys()),
                unexpected=sorted(items.keys()-EXPECTED),
                duplicates=sorted(k for k,v in items.items() if v>1))
