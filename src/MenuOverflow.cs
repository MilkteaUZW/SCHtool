using System;using System.Collections.Generic;using System.Linq;using System.Reflection;using System.Windows.Forms;
namespace SCHtool {
 // The main menu sits in BrawlCrate's narrow tree pane, so menus that do not fit are hidden.
 // A "»" button at the left end appears only then; it lists the hidden menus and opens them in place.
 public static class MenuOverflow {
  public const string Name="SCHtoolMenuOverflow";
  public static ToolStripMenuItem Install(MenuStrip menu){
   var chevron=new ToolStripMenuItem("»"){Name=Name,ToolTipText="表示しきれないメニュー",Visible=false};
   chevron.Font=new System.Drawing.Font(menu.Font,System.Drawing.FontStyle.Bold);
   chevron.DropDownItems.Add(new ToolStripMenuItem("…"));
   chevron.DropDownOpening+=(s,e)=>Fill(menu,chevron);
   menu.Items.Insert(0,chevron);
   bool updating=false;
   EventHandler update=(s,e)=>{if(updating)return;updating=true;try{Update(menu,chevron);}finally{updating=false;}};
   menu.Layout+=(s,e)=>update(s,e);menu.SizeChanged+=update;menu.ItemAdded+=(s,e)=>update(s,e);
   update(null,EventArgs.Empty);return chevron;
  }
  // Items that should be shown but have no room.
  public static List<ToolStripItem> Hidden(MenuStrip menu){return menu.Items.Cast<ToolStripItem>().Where(i=>i.Name!=Name&&i.Available&&i.Placement==ToolStripItemPlacement.None).ToList();}
  static void Update(MenuStrip menu,ToolStripMenuItem chevron){
   bool need=Hidden(menu).Count>0;
   if(!need&&chevron.Visible){
    // Hide only if everything fits without the button.
    chevron.Visible=false;menu.PerformLayout();if(Hidden(menu).Count>0)chevron.Visible=true;
   }else if(need&&!chevron.Visible){chevron.Visible=true;}
  }
  static void Fill(MenuStrip menu,ToolStripMenuItem chevron){
   chevron.DropDownItems.Clear();
   foreach(var item in Hidden(menu)){
    var original=item as ToolStripMenuItem;var proxy=new ToolStripMenuItem(item.Text,item.Image){ToolTipText=item.ToolTipText,Enabled=item.Enabled};
    if(original!=null&&original.HasDropDownItems){
     // Borrow the original's submenu while the proxy is open, then give it back.
     proxy.DropDownItems.Add(new ToolStripMenuItem("…"));
     proxy.DropDownOpening+=(s,e)=>{RaiseOpening(original);proxy.DropDownItems.Clear();proxy.DropDownItems.AddRange(original.DropDownItems.Cast<ToolStripItem>().ToArray());};
     proxy.DropDownClosed+=(s,e)=>{var moved=proxy.DropDownItems.Cast<ToolStripItem>().ToArray();if(moved.Length==0)return;original.DropDownItems.AddRange(moved);proxy.DropDownItems.Add(new ToolStripMenuItem("…"));};
    }
    else proxy.Click+=(s,e)=>item.PerformClick();
    chevron.DropDownItems.Add(proxy);
   }
   if(chevron.DropDownItems.Count==0)chevron.DropDownItems.Add(new ToolStripMenuItem("…"){Enabled=false});
  }
  // Menus such as "recent files" are filled by their DropDownOpening handlers.
  static void RaiseOpening(ToolStripMenuItem item){var m=typeof(ToolStripDropDownItem).GetMethod("OnDropDownShow",BindingFlags.Instance|BindingFlags.NonPublic);if(m!=null)try{m.Invoke(item,new object[]{EventArgs.Empty});}catch(TargetInvocationException ex){Host.ReportError(ex.InnerException??ex);}}
 }
}
