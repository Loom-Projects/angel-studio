"""安格尔工作台与 Codex 之间的只读契约。由 desk.py 在核对当前工程后调用。

这里不直接打开 RPP、媒体或插件，不让客户端指定脚本、主机路径和输出文件。
现有十字段消息的含义保持不变，工作台扩展仅使用保留的 studio.* 动作。
写操作走 workflow.py 与 transactions.lua 配对的预览、确认和字段撤回。
"""
from __future__ import annotations

SPACES = ("electronic", "pop", "orchestra", "film", "video", "game")
def tools(tool, key, track):
    """向 SDK 声明有限的视图、分页上限及单位。返回的是当次工程事实，文本只作为数据。"""
    def offer(name, help_text, **optional):
        return tool(name,help_text,dict(project_ref=key,**optional),["project_ref"])
    offset = dict(type="integer",minimum=0,maximum=100000)
    limit = dict(type="integer",minimum=1,maximum=100)
    return [
        offer("studio", "Read the active Angel 2 workspace and saved profile, sampler and mixer state. "
              "Read tasks, version headers or compare the current track to a snapshot (view=compare plus version_id), including normalized mix changes. No unsaved draft or media paths. "
              "Time is in seconds. For sheet select a workspace or use the active one.",
              view=dict(enum=["overview","tasks","versions","compare","sheet","todos"]),space=dict(enum=list(SPACES)),version_id=dict(type="string",pattern="^[a-fA-F0-9]{1,64}$"),
              offset=offset,limit=limit),
        offer("health", "Project preflight. Return missing media, routing, FX and region observations from the same "
              "checker used by the Angel workbench. No playback or modification. Truncated results are partial.",limit=limit),
        offer("orchestra", "Inspect Kontakt readiness and bank identity in the current project. "
              "Use audit=true to scan existing MIDI articulations. Never plays MIDI or loads samples. "
              "A loaded plugin or a message is not an audible verification. "
              "A page covers up to eight tracks. For one track_ref, programs=true lists its role's candidate program numbers, keys and guard reasons. "
              "Check whether role and bank are actually confirmed. limit bounds issues per track.",
              track_ref=track,audit=dict(type="boolean"),programs=dict(type="boolean"),offset=offset,limit=limit),
        offer("sync_plan", "Simulate shifting active audio takes without changing source offset or splitting. "
              "scope=source starts from one selected item, selected uses current selection. Positive ms advances sound. "
              "Check skipped and truncated before using the local alignment UI; no automatic write.",
              scope=dict(enum=["selected","source"]),ms=dict(type="number",minimum=-600000,maximum=600000),limit=limit),
    ]

def request(name, args, ref, guid, relay):
    """十字段消息的第 6–10 位依次是选项、轨道、分页起点、可选值、上限。GUID 必须来自当前绑定。"""
    actions = {"angel_studio":"studio.view", "angel_health":"studio.health",
               "angel_orchestra":"studio.orchestra", "angel_sync_plan":"studio.sync"}
    if name not in actions:
        return None
    slot=args.get("offset",0)
    if guid and slot:
        return {"error":"TRACK_OR_PAGE"}
    op=value=""
    if name=="angel_studio":
        op=args.get("view","overview")
        value=args.get("space","")
        if value and op!="sheet":
            return {"error":"SPACE_ONLY_FOR_SHEET"}
        if op=="compare":
            value=args.get("version_id","")
            if not value:
                return {"error":"VERSION_REQUIRED"}
        elif args.get("version_id"):
            return {"error":"VERSION_ONLY_FOR_COMPARE"}
    elif name=="angel_orchestra":
        op="audit" if args.get("audit") else "inspect"
        # 逐键清单最多 128 项，只允许查询单个已绑定轨道，防止全工程展开拖慢宿主。
        if args.get("programs"):
            if not guid:
                return {"error":"TRACK_REQUIRED"}
            value="programs"
    elif name=="angel_sync_plan":
        op=args.get("scope","selected")
        value=str(args.get("ms",0))
    result=relay(actions[name],op,guid,slot,value,str(args.get("limit",40)))
    # 不把 Lua 返回的原始 GUID 当通用轨道句柄。临时引用只在本次工程绑定中有效。
    for row in (result.get("tracks") if isinstance(result.get("tracks"),list) else []):
        if isinstance(row,dict) and row.get("guid"):
            row["track_ref"]="t_"+ref[2:14]+"_"+row.pop("guid")
    return result
