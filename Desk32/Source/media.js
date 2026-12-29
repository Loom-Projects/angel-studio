/* 媒体结果只留在当前弹窗。按钮显式触发，关闭时发停止信号并移除缩略图与波形节点。 */
'use strict';
const materialMedia=(()=>{
 let current;
 function start(paths,compare){
  if(!desktop)return;
  if(compare&&(paths.length<2||paths.length>16))return notify('每批请选择 2 至 16 个文件，总量不超过 512 MiB');
  if(paths.some(p=>!p))return notify('请仅勾选有效文件，排除网址、笔记和文件夹');
  const token=crypto.randomUUID();
  current={token,paths};
  const command=compare?'compare':'preview';
  show(compare?'核对重复内容':'按需预览',`<div id="mmPanel">
   <p>${compare?'先按大小分组，再逐块比较字节。每次最多 16 份、合计 512 MiB，不删除文件。':'只预览静态 PNG（8 MiB，419 万像素以内）或 16 位 PCM WAV（64 MiB 以内）。不播放音频。'}</p>
   <div id="mmOutput" aria-live="polite">正在读取… ${btn('matMediaStop','取消','','outline')}</div>
   ${compare?'':`<small>${esc(paths[0])}</small>`}</div>`);
  sendHost({action:'materialMedia',token,command,paths});
 }
 function stop(){
  if(current)sendHost({action:'materialMedia',command:'cancel',token:current.token});
  current=null;$('#mmPanel')?.remove();
 }
 function receive({token,error,data}){
  const el=$('#mmOutput');
  if(!modal.open||!el||!current||current.token!==token)return;
  const {paths}=current;current=null;
  if(error){el.textContent=error;return}
  if(data.image){el.innerHTML=`<img alt="PNG 缩略图" src="data:image/png;base64,${data.image}">`;return}
  if(data.peaks){
   const d=data.peaks.map((p,x)=>`M${x+.5} ${64-p/512}V${64+p/512}`).join('');
   el.innerHTML=`<svg role="img" aria-label="WAV 峰值波形" viewBox="0 0 ${data.peaks.length} 128" preserveAspectRatio="none"><path stroke="var(--line)" d="M0 64H${data.peaks.length}"/><path stroke="var(--red)" d="${d}"/></svg>`;return;
  }
  el.innerHTML=data.groups.map((g,n)=>`<section><b>相同内容 · 第 ${n+1} 组</b>${g.map(i=>`<small>${esc(paths[i])}</small>`).join('')}</section>`).join('')||'所选文件中未发现内容完全相同的文件。';
 }
 const wire=()=>modal.addEventListener('close',()=>{if(!modal.open)stop()});
 if(document.readyState==='loading')document.addEventListener('DOMContentLoaded',wire,{once:true});else wire();
 return {start,receive};
})();
