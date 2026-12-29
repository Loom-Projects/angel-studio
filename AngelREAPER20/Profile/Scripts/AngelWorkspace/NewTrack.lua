local M=dofile(reaper.GetResourcePath()..'/Scripts/AngelWorkspace/model.lua')
M.addTrack(M.current(reaper.EnumProjects(-1,'')))
