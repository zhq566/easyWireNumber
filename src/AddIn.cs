using System;
using System.Windows.Forms;
using Eplan.EplApi.ApplicationFramework;
using EplanMenu = Eplan.EplApi.Gui.Menu;

namespace EasyWireNumber
{
    public sealed class AddIn : IEplAddIn
    {
        private static EplanMenu menu;
        private const string Caption = "线号管理器";
        public bool OnRegister(ref bool loadOnStart) { loadOnStart = true; return true; }
        public bool OnInit() { return true; }
        public bool OnExit() { OpenWireManager.CloseWindow(); return true; }
        public bool OnInitGui()
        {
            if (menu == null) menu = new EplanMenu();
            RemoveMenu();
            menu.AddMenuItem(Caption, OpenWireManager.Name);
            return true;
        }
        public bool OnUnregister() { OpenWireManager.CloseWindow(); RemoveMenu(); return true; }
        private static void RemoveMenu()
        {
            if (menu == null) return;
            try { menu.RemoveMenuItem(Caption, OpenWireManager.Name); }
            catch (Exception ex) { System.Diagnostics.Trace.WriteLine(ex.Message); }
        }
    }

    public sealed class OpenWireManager : IEplAction
    {
        public const string Name = "Action_EasyWireNumberManager";
        private static WireManagerForm window;
        internal static void CloseWindow()
        {
            var current=window;
            window=null;
            if(current!=null && !current.IsDisposed) current.Dispose();
        }
        public bool OnRegister(ref string name, ref int ordinal) { name = Name; ordinal = 20; return true; }
        public void GetActionProperties(ref ActionProperties properties) { }
        public bool Execute(ActionCallingContext context)
        {
            try {
                if(window!=null && !window.IsDisposed){
                    if(window.WindowState==FormWindowState.Minimized)window.WindowState=FormWindowState.Normal;
                    window.Activate(); return true;
                }
                var form=new WireManagerForm(); window=form;
                form.Disposed+=(sender,args)=>{if(ReferenceEquals(window,form))window=null;};
                try { form.Show(); } catch { form.Dispose(); throw; }
                return true;
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "线号管理器", MessageBoxButtons.OK, MessageBoxIcon.Error); return false; }
        }
    }
}
