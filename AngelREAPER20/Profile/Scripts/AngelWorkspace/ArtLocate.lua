-- 分享版没有预绑定的音源目录。保留配器面板接口，未设置映射时不探测磁盘。
local L={entries={}}
function L.find(root,n) return nil,'请先配置本地音源映射。' end
function L.draw(I,c,btn,same,msg,n) I.TextWrapped(c,'请在乐器插件中选择音色并核听。') end
return L
