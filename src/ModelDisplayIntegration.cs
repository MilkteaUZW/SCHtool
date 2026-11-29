using System;using System.Collections.Generic;using System.Linq;using System.Windows.Forms;using BrawlLib.Internal;using BrawlLib.SSBB.ResourceNodes;
using Editor=BrawlCrate.UI.Model_Previewer.ModelEditControl.ModelEditControl;
namespace SCHtool {
 public static class ModelDisplayIntegration {
  static Timer timer;static readonly Dictionary<Editor,MDL0Node> models=new Dictionary<Editor,MDL0Node>();
  public static void Start(){timer=new Timer{Interval=200};timer.Tick+=(s,a)=>{foreach(var editor in Editor.Instances.ToArray())if(!editor.IsDisposed&&editor.FindForm()!=null){var model=editor.TargetModel as MDL0Node;if(!models.ContainsKey(editor)){models[editor]=null;editor.ModelPanel.SizeChanged+=(o,b)=>SyncViewport(editor);var toolbar=new ToolStrip{Dock=DockStyle.Top,Name="SCHtoolModelDisplayToolbar",GripStyle=ToolStripGripStyle.Hidden};var button=new ToolStripButton("モデル全体を表示");button.Click+=(o,b)=>{ScnCameraIntegration.FreeCamera(editor);Fit(editor);};toolbar.Items.Add(button);editor.Controls.Add(toolbar);editor.Controls.SetChildIndex(toolbar,editor.Controls.Count-1);editor.Disposed+=(o,b)=>models.Remove(editor);}if(model!=null&&models[editor]!=model&&editor.ModelPanel.ClientSize.Width>10&&editor.ModelPanel.ClientSize.Height>10){models[editor]=model;if(!ScnCameraIntegration.IsFollowing(editor))Fit(editor);}}};timer.Start();}
  static bool Finite(float value){return !float.IsNaN(value)&&!float.IsInfinity(value);}
  static void SyncViewport(Editor editor){var viewport=editor.ModelPanel.CurrentViewport;if(viewport!=null&&editor.ModelPanel.ClientSize.Width>0&&editor.ModelPanel.ClientSize.Height>0)viewport.Resize(editor.ModelPanel.ClientSize.Width,editor.ModelPanel.ClientSize.Height);}
  public static void Fit(Editor editor){SyncViewport(editor);var model=editor.TargetModel as MDL0Node;if(model==null)return;var min=model.BoxMin;var max=model.BoxMax;var size=max-min;if(!Finite(size._x)||!Finite(size._y)||!Finite(size._z)||size._x<0||size._y<0||size._z<0||Math.Max(size._x,Math.Max(size._y,size._z))<.00001f){var points=MotConverter.Bones(model).Select(b=>b.Matrix.GetPoint()).Where(p=>Finite(p._x)&&Finite(p._y)&&Finite(p._z)).ToArray();if(points.Length==0)return;min=new Vector3(points.Min(p=>p._x),points.Min(p=>p._y),points.Min(p=>p._z));max=new Vector3(points.Max(p=>p._x),points.Max(p=>p._y),points.Max(p=>p._z));size=max-min;}
   float extent=Math.Max(.01f,Math.Max(size._x,Math.Max(size._y,size._z)));float aspect=Math.Max(.1f,(float)editor.ModelPanel.ClientSize.Width/Math.Max(1,editor.ModelPanel.ClientSize.Height));float halfTan=(float)Math.Tan(Math.PI/8);float distance=Math.Max(size._y/2/halfTan,size._x/2/(halfTan*aspect))*1.2f+size._z/2+extent*.05f;distance=Math.Max(distance,extent*.6f);var center=(min+max)*.5f;
   var camera=editor.ModelPanel.CurrentViewport.Camera;editor.FirstPersonCamera=false;camera._ortho=false;camera._defaultTranslate=new Vector3(center._x,center._y,center._z+distance);camera._defaultRotate=new Vector3();camera._defaultScale=new Vector3(1,1,1);camera.VerticalFieldOfView=45;camera.NearDepth=Math.Max(.0001f,extent/1000);camera.FarDepth=Math.Max(100, distance+extent*20);camera.Reset();camera.CalculateProjection();editor.RenderPolygons=true;editor.ModelPanel.Invalidate();
  }
 }
}



