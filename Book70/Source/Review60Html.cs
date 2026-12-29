// 离线页面模板。客户直接在本地双击 index.html。无网络、播放器依赖、存储权限或用户脚本。
// 仅插入本地生成的批次、槽位、摘要、数值波形与确认过的公开说明。评论使用 textContent 渲染，始终由用户下载返回。
namespace Angel;
public partial class Study {
 const string ClientPage60="""
<!doctype html><html lang="zh-CN"><head><meta charset="utf-8">
<meta http-equiv="Content-Security-Policy" content="default-src 'none'; media-src 'self' file:; script-src 'unsafe-inline'; style-src 'unsafe-inline'; base-uri 'none'; form-action 'none'; connect-src 'none'">
<meta name="viewport" content="width=device-width,initial-scale=1"><meta name="referrer" content="no-referrer">
<title>彼岸书房 · 离线审听</title>
<style>
*{box-sizing:border-box}html{color-scheme:dark}body{margin:0;background:#241f26;color:#f7eae3;font:15px/1.6 'Microsoft YaHei UI',sans-serif}
main{width:min(900px,92%);margin:5vh auto}h1,h2{margin:0;font-family:Georgia,SimSun,serif}h1{font-size:30px}h2{font-size:20px}
header,footer,.row,.line{display:flex;flex-wrap:wrap;align-items:center;justify-content:space-between;gap:10px}small,.hint,footer{color:#c8b3bb;font-size:13px}
header small,output{letter-spacing:.14em;color:#ecbb85}article{margin-top:22px;background:#352d38;border:1px solid #50414e;border-radius:18px;padding:clamp(14px,3vw,28px)}
button,textarea,select{font:inherit;color:inherit;background:#493b49;border:none;border-radius:9px;padding:9px 17px}button,select{cursor:pointer}
button:hover{background:#5b4758}button:focus-visible,textarea:focus,select:focus,canvas:focus-visible{outline:2px solid #eebf8b}
button[aria-pressed=true],.primary{color:#fff;background:#b91d38}button:disabled{opacity:.48;cursor:default}
canvas{height:144px;display:block;width:100%;background:#2c252f;border-radius:10px;margin:20px 0 10px;cursor:crosshair;touch-action:none}
audio{width:100%;height:44px;margin-bottom:6px}textarea{display:block;background:#28222a;width:100%;resize:vertical;min-height:84px;margin:12px 0}
.line{padding:15px 0;border-bottom:1px solid #574551}.line span{white-space:pre-wrap;overflow-wrap:anywhere;flex:1;min-width:126px}#status{color:#edb17c}
#count{color:#e8b980}.row small{flex:1}footer{margin:20px 0}
</style></head><body><main>
<header><div><small>ANGEL　/　OFFLINE REVIEW</small><h1>彼岸书房　·　审听</h1></div><span class="hint" id="serial"></span></header>
<article><div class="row"><div id="tabs"></div><output id="cursor">0:00.000</output></div>
<canvas id="wave" role="slider" tabindex="0" aria-label="定位到当前版本时间，左右键移动一秒" aria-valuemin="0"></canvas>
<audio id="audio" controls preload="metadata"></audio>
<div class="hint">点波形定位，或用左右键移动一秒。切换版本会保持文件内时间，超出范围时停在结尾。</div>
</article>
<article id="revision" hidden><h2>本轮修改说明</h2><div id="recap" style="white-space:pre-wrap;overflow-wrap:anywhere"></div></article>
<article><div class="row"><h2>留下反馈</h2><button id="pin">固定当前时刻</button><select id="priority" aria-label="优先级"><option>一般</option><option>优先</option><option>建议</option></select></div>
<textarea id="words" aria-label="反馈" placeholder="写下建议。输入第一字时锁定当前版本与时刻。" maxlength="800"></textarea>
<div class="row"><small id="point">尚未固定</small><button id="reset">清空草稿</button><button class="primary" id="save">添加反馈</button></div>
<div role="status" id="status"></div><div id="list"></div>
</article>
<footer><span>共 <span id="count">0</span> 条　·　下载后将 JSON 文件交回制作人。关闭页面前请先下载。</span><button id="export" disabled>下载反馈</button></footer>
</main><script>
"use strict";
const book=__REVIEW_DATA__, $=id=>document.getElementById(id), player=$("audio"), wave=$("wave"), words=$("words");
const fmt=t=>Math.floor(t/60)+":"+String(Math.floor(t%60)).padStart(2,"0")+"."+String(Math.floor(1000*t)%1000).padStart(3,"0");
let active=null,request=0,anchor=null,dirty=false;
const notes=[],commands=[];
if(book.recap){$("recap").textContent=book.recap;$("revision").hidden=false}
$("serial").textContent="本地审听　/　"+book.id.slice(0,8);
function button(label,fn){const el=document.createElement("button");el.textContent=label;el.onclick=fn;return el}
function time(){return Math.max(0,Math.min(player.currentTime||0,active.duration))}
function redraw(){
 if(!active)return;
 const dpr=Math.min(devicePixelRatio||1,2),w=Math.max(1,wave.clientWidth*dpr|0),h=wave.clientHeight*dpr|0;
 if(wave.width!==w||wave.height!==h){wave.width=w;wave.height=h}
 const ctx=wave.getContext("2d"),now=time(),x=w*now/active.duration;
 ctx.clearRect(0,0,w,h);const bar=w/active.peaks.length;
 active.peaks.forEach((v,i)=>{let dh=Math.max(1,v*h/106);ctx.fillStyle=i*bar<x?"#ffc790":active.slot==="A"?"#d07486":"#94849f";ctx.fillRect(i*bar,(h-dh)/2,Math.max(1,bar-.8),dh)});
 ctx.fillStyle="#fbf0e9";ctx.fillRect(x,0,2,h);
 $("cursor").textContent=fmt(now)+"　/　"+fmt(active.duration);
 wave.setAttribute("aria-valuemax",active.duration);wave.setAttribute("aria-valuenow",now);wave.setAttribute("aria-valuetext",fmt(now))
}
function seek(at){if(player.readyState>0)player.currentTime=Math.max(0,Math.min(active.duration,at));redraw()}
function openClip(clip,at=active?time():0,resume=!player.paused){
 const seq=++request;player.pause();active=clip;$("status").textContent="";
 commands.forEach((b,i)=>b.setAttribute("aria-pressed",book.clips[i]===clip));
 player.onloadedmetadata=()=>{if(request!==seq)return;seek(at);if(resume&&at<clip.duration)player.play().catch(()=>$("status").textContent="请按播放键继续。")};
 player.src=clip.slot+".wav";redraw();
}
book.clips.forEach(clip=>{const tab=button("版本 "+clip.slot,()=>openClip(clip));commands.push(tab);$("tabs").append(tab," ")});
player.onerror=()=>{$("status").textContent="未能读取音频，请保留整个目录并使用本地浏览器打开。"};
player.ontimeupdate=redraw;player.onseeked=redraw;window.onresize=redraw;
wave.onclick=e=>{const r=wave.getBoundingClientRect();seek((e.clientX-r.left)/r.width*active.duration)};
wave.onkeydown=e=>{if(["ArrowLeft","ArrowRight"].includes(e.key)){e.preventDefault();seek(time()+(e.key==="ArrowRight"?1:-1))}};
// 锁定槽位、试听摘要和毫秒，不因切到另一版而改变未提交的批注。
function capture(){
 anchor={Slot:active.slot,Preview:active.preview,At:Math.floor(time()*1000)};
 $("point").textContent="已固定　"+anchor.Slot+"　"+fmt(anchor.At/1000)
}
function discard(){anchor=null;words.value="";$("point").textContent="尚未固定"}
words.oninput=()=>{if(!anchor&&words.value)capture()};
$("pin").onclick=capture;$("reset").onclick=discard;
function update(){
 $("list").replaceChildren();$("count").textContent=notes.length;$("export").disabled=notes.length===0;
 notes.forEach((n,i)=>{
  const row=document.createElement("div"),text=document.createElement("span");row.className="line";text.textContent=n.Priority+"　"+n.Text;
  row.append(button(n.Slot+" · "+fmt(n.At/1000),()=>openClip(book.clips.find(c=>c.slot===n.Slot),n.At/1000,false)),text,
   button("移除",()=>{notes.splice(i,1);dirty=true;update()}));$("list").append(row)
 })
}
$("save").onclick=()=>{
 if(!words.value.trim()){$("status").textContent="请先填写反馈。";return}
 if(notes.length>=200){$("status").textContent="单次最多 200 条，请先下载。";return}
 if(!anchor)capture();
 notes.push({...anchor,Priority:$("priority").value,Text:words.value.trim()});
 dirty=true;discard();update();$("status").textContent="已加入反馈清单。下载后交回制作人。"
};
$("export").onclick=()=>{
 if(words.value.trim()){$("status").textContent="请先添加反馈或清空草稿。";return}
 const blob=new Blob([JSON.stringify({Version:1,Packet:book.id,Comments:notes})],{type:"application/json"});
 const url=URL.createObjectURL(blob),a=document.createElement("a");
 a.href=url;a.download="反馈-"+book.id.slice(0,8)+".json";a.click();setTimeout(()=>URL.revokeObjectURL(url),10000);dirty=false
};
window.onbeforeunload=e=>{if((dirty&&notes.length)||words.value.trim()){e.preventDefault();e.returnValue=true}};
openClip(book.clips[0]);
</script></body></html>
""";
}
