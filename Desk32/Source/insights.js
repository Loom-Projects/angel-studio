/* 20 · 仅在打开回顾时请求前台统计。阶段和交付记录复用当前快照，
 * 不把统计复制到用户存档，不根据旧版的会话跨度推断前台时长。 */
'use strict';
let insView;
const insDayDelta=(a,b)=>(Date.parse(b)-Date.parse(a))/86400000;
function insRange(which){
 const end=new Date(),start=new Date(end);
 if(which==='week')start.setDate(end.getDate()-6);
 if(which==='month')start.setDate(1);
 if(which==='year')start.setMonth(0,1);
 return {begin:day(start),end:day(end)};
}
function insCancel(){
 if(insView?.loading)sendHost({action:'insights',cancel:true});
 insView=null;
}
function insOpen(project){
 insCancel();
 const current=project||(page==='timeline'?tlQuery.project:db.projectFocus)||'';
 insView={...insRange('month'),project:current,limit:{},preset:'month'};
 show('创作回顾',`<div id="insDialog">
 <div class="actions">${[['week','近 7 天'],['month','本月'],['year','今年']].map(([k,v])=>btn('insRange',v,k,'plain')).join('')}
 <span class="tip">本地日期 · 含首尾两天</span></div>
 <div class="insFields">
 <label>起始<input id="insBegin" type="date" value="${insView.begin}"></label>
 <label>结束<input id="insEnd" type="date" value="${insView.end}"></label>
 <label>企划与下级<select id="insProject">${options([['','全部企划'],...targets()],current)}</select></label>
 ${btn('insApply','查看','','outline')}</div>
 <div id="insResult" aria-live="polite"></div></div>`);
 for(const input of modal.querySelectorAll('.insFields input,.insFields select'))
  input.onchange=()=>{
   if(insView.loading)sendHost({action:'insights',cancel:true});
   insMark('');$('#insResult').innerHTML=empty('范围已修改，点「查看」更新');
   insView.token='';insView.loading=false;
  };
 insRequest('month');
}
function insMark(which){
 modal.querySelectorAll('[data-act=insRange]').forEach(b=>b.classList.toggle('red',b.dataset.id===which));
}
function insRequest(preset){
 const a=$('#insBegin'),b=$('#insEnd');
 if(preset){
  const range=insRange(preset);a.value=range.begin;b.value=range.end;
 }
 if(!a.value||!b.value||a.value>b.value)return notify('请填写有效的起止日期');
 insMark(preset);
 const request={begin:a.value,end:b.value,project:$('#insProject').value,token:crypto.randomUUID()};
 Object.assign(insView,request,{preset,loading:true,limit:{},result:null});
 $('#insResult').innerHTML=empty('正在汇总本地记录…');
 sendHost({action:'insights',...request});
}
function insReceive(data){
 if(!insView||!modal.open||!$('#insResult')||data.token!==insView.token)return;
 insView.loading=false;
 if(data.error){$('#insResult').innerHTML=empty(esc(data.error));return}
 insView.result=data.result;insView.notes=insNotes(insView);
 insPaint();
}
function insNotes(q){
 const latest=new Map(Object.entries(q.result.latest)),steps=[],outputs=new Set(),forgotten=[];
 let milestones=0;
 const include=k=>Object.hasOwn(projects,k)&&(!q.project||inProject({project:k},q.project));
 // 当前进度的快照与历史轨迹分别统计。改过完成日期、撤回完成时，下次打开就会反映。
 for(const [k,p] of Object.entries(db.stagePlans||{})){
  if(!include(k))continue;
  for(const x of p.steps){
   if(!x.finished||x.finished>q.end)continue;
   if((latest.get(k)||'')<x.finished)latest.set(k,x.finished);
   if(x.finished<q.begin)continue;
   if(x.mark)milestones++;
   x.outputs.forEach(id=>outputs.add(id));
   steps.push({id:k,x});
  }
 }
 // 企划与下级都没有活动才提醒。排除从未记录的企划与已完成计划，避免误报。
 for(const [k,date] of [...latest]){
  if(!include(k))continue;
  for(const parent of wsChain(k))if(include(parent)&&(latest.get(parent)||'')<date)latest.set(parent,date);
 }
 for(const [k,date] of latest){
  const gap=insDayDelta(date,q.end);
  if(!include(k)||gap<14)continue;
  const v=stageSummary(k);
  if(v&&v.done===v.total)continue;
  forgotten.push({id:k,date,gap});
 }
 return {milestones,outputs:outputs.size,steps:steps.sort((a,b)=>b.x.finished.localeCompare(a.x.finished)),forgotten:forgotten.sort((a,b)=>b.gap-a.gap)};
}
function insBars(entries,total,project){
 return entries.map(([key,value])=>{
  const known=project&&key&&Object.hasOwn(projects,key);
  const label=project?(known?wsName(key):key?'历史企划':'未归类'):(tlMediumNames[key]||'归属冲突');
  const text=known?go('projects/'+key,esc(label)):esc(label);
  const pc=Math.min(100,100*value/Math.max(1,total));
  return `<div class="insBar"><div>${text}</div><b>${tlSpan(value)}</b>
  <svg viewBox="0 0 300 3" preserveAspectRatio="none" aria-hidden="true"><path d="M0 1.5H300" stroke="var(--line)" stroke-width="1"/><path d="M0 1.5H${3*pc}" stroke="currentColor" stroke-width="2"/></svg></div>`;
 }).join('')||'<p class="tip">暂无已记录的前台时段</p>';
}
function insHours(hours){
 const peak=Math.max(...hours),high=hours.indexOf(peak);
 const label=peak?`最多 · ${pad(high)} 时，累计 ${tlSpan(peak)}`:'暂无前台时段';
 return `<div class="insTitle">活跃时段　<span class="tip">${label}</span></div>
 <svg class="insHours" viewBox="0 0 600 104" role="img" aria-label="每小时累计前台时间。${label}">
 <path d="M0 80H600 M0 46H600 M0 12H600" stroke="var(--line)" fill="none"/>
 ${hours.map((value,i)=>{
  const h=peak?value*68/peak:0;
  return `<g><title>${i} 时 · ${tlSpan(value)}</title><rect x="${i*25+4}" width="17" y="${80-h}" height="${h}" fill="currentColor" opacity="${i===high?1:.53}"/>
  ${i%3?'':`<text x="${i*25+4}" y="99" fill="var(--muted)">${pad(i)}</text>`}</g>`
 }).join('')}</svg>`;
}
function insSlice(key,rows,paint){
 const limit=insView.limit[key]||0,start=limit*8,n=rows.length;
 return paint(rows.slice(start,start+8))+(n>8?`<div class="actions insPager">
 ${limit?btn('insPrev','上一页',key,'plain'):''}<span class="tip">${limit+1} / ${Math.ceil(n/8)}</span>${start+8<n?btn('insNext','下一页',key,'plain'):''}</div>`:'');
}
function insPaint(){
 const {result:r,notes:n}=insView;
 const sorted=items=>Object.entries(items).sort((a,b)=>b[1]-a[1]);
 const emptyHours=!r.active&&r.unknown>0;
 $('#insResult').innerHTML=`<div class="insNumbers">
 <div>已知前台投入<strong>${emptyHours?'未记录':tlSpan(r.active)}</strong></div>
 <div>活跃天数<strong>${emptyHours?'—':r.dated}</strong></div>
 <div>企划切换<strong>${emptyHours?'—':r.switches}</strong></div>
 <div>完成阶段<strong>${n.steps.length}</strong></div></div>
 ${r.unknown?`<p class="tip">另有 ${r.unknown} 条记录缺少前台时段，未计入时长、活跃天数及切换。</p>`:''}
 ${r.overlap?`<p class="tip">重叠部分 ${tlSpan(r.overlap)} 已按时间去重。归属冲突部分单列。</p>`:''}
 <div class="insPair"><section><div class="insTitle">企划投入</div>
 ${insSlice('projects',sorted(r.projects),rows=>insBars(rows,r.active,true))}</section>
 <section><div class="insTitle">创作媒介</div>${insBars(sorted(r.media),r.active,false)}</section></div>
 ${insHours(r.hours)}
 <p class="tip">每段时间仅归入一个企划。切换只统计同日相接、归属明确且均在筛选范围内的前台时段。</p>
 <div class="insPair"><section><div class="insTitle">阶段与交付</div>
 <p class="tip">${n.milestones} 个里程碑 · ${n.outputs} 份不重复成果</p>
 ${insSlice('steps',n.steps,rows=>rows.map(({id,x})=>btn('stgOpen',`<span>${x.mark?'◇ ':''}${esc(x.name)} · ${esc(title(id))}</span><small>${esc(x.finished)}</small>`,id,'insItem')).join('')||'<p class="tip">没有已完成的阶段</p>')}</section>
 <section><div class="insTitle">近期未推进</div>
 <p class="tip">截至 ${esc(insView.end)}，至少 14 天没有时间轴记录或完成阶段。</p>
 ${insSlice('idle',n.forgotten,rows=>rows.map(v=>go('projects/'+v.id,`<span>${esc(wsName(v.id))}</span><small>${v.gap} 天</small>`,'insItem')).join('')||'<p class="tip">没有需要提醒的企划</p>')}</section></div>`;
}
function insAction(act,id){
 if(!desktop)return;
 if(act==='insOpen')return insOpen(id);
 if(!insView||!$('#insDialog'))return;
 if(act==='insRange'||act==='insApply')return insRequest(id);
 if(insView.result&&(act==='insPrev'||act==='insNext')){
  insView.limit[id]=(insView.limit[id]||0)+(act==='insNext'?1:-1);insPaint();
 }
}
