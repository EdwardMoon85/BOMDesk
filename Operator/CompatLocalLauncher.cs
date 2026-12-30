using System;
using System.Windows.Forms;
internal static class CompatLocalLauncher {
 [STAThread] static int Main(){MessageBox.Show("BOMDesk: use BOMDesk.exe in the installation folder. This retired compatibility entry does not start a server.","BOMDesk",MessageBoxButtons.OK,MessageBoxIcon.Information);return 12;}
}
