-- 安格尔钢琴窗 · 仅处理当前 MIDI 编辑器中选中的音符。音符读写和撤销由公共模块统一管理。
dofile(reaper.GetResourcePath()..'/Scripts/AngelPiano/Panel.lua')('Quantize')
