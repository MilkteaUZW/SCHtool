using System;using System.Collections.Generic;using System.Runtime.InteropServices;
namespace SCHtool {
 // Test helper: when SCHTOOL_DESKTOP holds a virtual-desktop GUID, every top-level window of this
 // process is moved to that desktop as soon as it is created or shown. Does nothing otherwise.
 static class DesktopPin {
  [ComImport,Guid("a5cd92ff-29be-454c-8d04-d82879fb3f1b"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface IVirtualDesktopManager {[PreserveSig]int IsWindowOnCurrentVirtualDesktop(IntPtr hwnd,out int onCurrent);[PreserveSig]int GetWindowDesktopId(IntPtr hwnd,out Guid id);[PreserveSig]int MoveWindowToDesktop(IntPtr hwnd,ref Guid id);}
  delegate void WinEventProc(IntPtr hook,uint ev,IntPtr hwnd,int obj,int child,uint thread,uint time);
  [DllImport("user32.dll")]static extern IntPtr SetWinEventHook(uint min,uint max,IntPtr module,WinEventProc proc,uint pid,uint tid,uint flags);
  [DllImport("user32.dll")]static extern IntPtr GetAncestor(IntPtr hwnd,uint flags);
  static IVirtualDesktopManager manager;static Guid desktop;static WinEventProc keep;
  public static void Install(){
   string value=Environment.GetEnvironmentVariable("SCHTOOL_DESKTOP");Guid id;if(string.IsNullOrEmpty(value)||!Guid.TryParse(value,out id))return;
   try{manager=(IVirtualDesktopManager)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("aa509086-5ca9-4c25-8f95-589d3c07b48a")));}catch(Exception){return;}
   desktop=id;keep=(h,ev,hwnd,obj,child,thread,time)=>{if(obj!=0||hwnd==IntPtr.Zero||GetAncestor(hwnd,2)!=hwnd)return;try{var d=desktop;manager.MoveWindowToDesktop(hwnd,ref d);}catch(Exception){}};
   // EVENT_OBJECT_CREATE (0x8000) .. EVENT_OBJECT_SHOW (0x8002), out of context, this process only.
   SetWinEventHook(0x8000,0x8002,IntPtr.Zero,keep,(uint)System.Diagnostics.Process.GetCurrentProcess().Id,0,0);
  }
 }
}
