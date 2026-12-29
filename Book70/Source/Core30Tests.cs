#if DEBUG
// 集成窗口与四页设置均在产品的 WPF 消息循环里渲染，截图仅保存在调试夹具目录。
using System.IO;
using System.Windows;
using System.Diagnostics;
namespace Angel;
public partial class Study {
 async Task TestSettings30(Action<bool,string> verify){
  data=new ShelfData{Motion="静止"};night=true;Paint();UpdateMotion();
  for(section30=0;section30<4;section30++){
   SettingsPage(null,null);await Task.Delay(200);Shot("30-设置-"+section30);
   verify(SettingsRoot.IsVisible&&activePage==SettingsRoot,"设置 "+settingsTabs30[section30]);
  }
  await DataChecks30(verify);
  await TestMigration301(verify);
 }
}
#endif
