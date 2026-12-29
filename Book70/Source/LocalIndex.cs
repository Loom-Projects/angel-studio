using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Interop;

namespace Angel;
public partial class Study {
 // Optional, local-only Everything IPC 1.4 query. No SDK binaries or services to install.
 static class LocalIndex {
  [StructLayout(LayoutKind.Sequential)] struct CopyData { public nint Kind; public int Size; public nint Bytes; }
  [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern nint FindWindow(string name,string title);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern nint SendMessageTimeout(nint window,int msg,nint from,ref CopyData packet,uint flags,uint timeout,out nint response);
  static string TextAt(byte[] data,int from){
   if(from<28||from>=data.Length||(from&1)!=0)throw new IOException();
   for(int i=from;i+1<data.Length;i+=2)if(data[i]==0&&data[i+1]==0)return Encoding.Unicode.GetString(data,from,i-from);
   throw new IOException();
  }
  public static async Task<string[]> Find(string[] keys,CancellationToken ct){
   void Trace(string text){
#if DEBUG
    File.AppendAllText(Path.Combine(root,"index-log.txt"),DateTime.Now.ToString("HH:mm:ss.fff")+" "+text+"\n");
#endif
   }
   Trace(string.Join(" ",keys));
   var target=FindWindow("EVERYTHING_TASKBAR_NOTIFICATION",null);
   if(target==0||keys.Length==0){Trace("no target");return null;}
   if(keys.Length>32){
    var paths=new List<string>();
    foreach(var part in keys.Chunk(32)){var hits=await Find(part,ct);if(hits==null)return null;paths.AddRange(hits);}
    return paths.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
   }
   var answer=new TaskCompletionSource<string[]>(TaskCreationOptions.RunContinuationsAsynchronously);
   var token=Random.Shared.Next(50000,int.MaxValue);
   using var listener=new HwndSource(new HwndSourceParameters("AngelMediaSearch"){WindowStyle=0,ParentWindow=(nint)(-3),Width=0,Height=0});
   nint Receive(nint h,int msg,nint sender,nint arg,ref bool handled){
    if(msg!=74||arg==0)return 0;
    var packet=Marshal.PtrToStructure<CopyData>(arg);
    Trace("callback "+packet.Kind);if(packet.Kind!=token||packet.Bytes==0)return 0;
    try{
     if(packet.Size<28||packet.Size>32*1024*1024)throw new IOException();
     var data=new byte[packet.Size];Marshal.Copy(packet.Bytes,data,0,data.Length);
     int n=BitConverter.ToInt32(data,20);
     Trace("count="+n+" total="+BitConverter.ToInt32(data,8));if(n<0||n>6000||28+n*12>data.Length||BitConverter.ToInt32(data,8)>n)throw new IOException();
     var hits=new List<string>();
     for(int i=28;i<28+n*12;i+=12){
      if((BitConverter.ToInt32(data,i)&1)!=0)continue;
      var name=TextAt(data,BitConverter.ToInt32(data,i+4));
      var dir=TextAt(data,BitConverter.ToInt32(data,i+8));
      if(!LocalPath(dir)||name.IndexOfAny(Path.GetInvalidFileNameChars())>=0)continue;
      hits.Add(Path.Combine(dir,name));
     }
     answer.TrySetResult(hits.ToArray());
    }catch(Exception ex){Trace(ex.ToString());answer.TrySetResult(null);}
    handled=true;return 1;
   }
   HwndSourceHook hook=Receive;listener.AddHook(hook);
   var query="(?:"+string.Join("|",keys.Select(Regex.Escape))+@").*\.[^\\.]+$";
   using var payload=new MemoryStream();using var w=new BinaryWriter(payload);
   w.Write(unchecked((int)listener.Handle));w.Write(token);w.Write(8);w.Write(0);w.Write(6000);w.Write(Encoding.Unicode.GetBytes(query+"\0"));
   var buffer=payload.ToArray();var pin=GCHandle.Alloc(buffer,GCHandleType.Pinned);
   try{
    var packet=new CopyData{Kind=2,Size=buffer.Length,Bytes=pin.AddrOfPinnedObject()};
    var sent=SendMessageTimeout(target,74,listener.Handle,ref packet,2,1500,out var value);Trace("send="+sent+" value="+value);
    if(sent==0)return null;
   }finally{pin.Free();}
   try{return await answer.Task.WaitAsync(TimeSpan.FromSeconds(4),ct);}catch(TimeoutException){Trace("No response");return null;}finally{GC.KeepAlive(hook);}
  }
 }
}
