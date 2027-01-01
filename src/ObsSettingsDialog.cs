using System;
using System.Drawing;
using System.Windows.Forms;

namespace Sob7iBuddy
{
    internal sealed class ObsSettingsDialog : Form
    {
        public ObsOptions Result { get; private set; }
        public ObsSettingsDialog(ObsOptions options, ObsState state)
        {
            Text = "Streamer mode"; StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog; ShowInTaskbar = false;
            MinimizeBox = MaximizeBox = false; ClientSize = new Size(470, 323); Font = new Font("Segoe UI", 9);
            var panel = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(15), ColumnCount = 2, RowCount = 8 };
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 116)); panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            for (int i = 0; i < 7; i++) panel.RowStyles.Add(new RowStyle(SizeType.Absolute, i == 1 ? 49 : 31));
            panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            Controls.Add(panel);
            var enabled = new CheckBox { Text = "Connect to OBS", Checked = options.Enabled, AutoSize = true };
            panel.Controls.Add(enabled, 0, 0); panel.SetColumnSpan(enabled, 2);
            var info = new Label { Text = "OBS > Tools > WebSocket Server Settings. Enable the server and authentication. Enter the streaming PC's local IPv4 address.", AutoSize = true, Dock = DockStyle.Fill };
            panel.Controls.Add(info, 0, 1); panel.SetColumnSpan(info, 2);
            var host = new TextBox { Text = options.Host, Dock = DockStyle.Fill, MaxLength = 15 };
            var port = new NumericUpDown { Minimum = 1, Maximum = 65535, Value = options.Port, Dock = DockStyle.Fill };
            var password = new TextBox { Text = options.Password, Dock = DockStyle.Fill, MaxLength = 512, UseSystemPasswordChar = true };
            var scene = new TextBox { Text = options.BreakScene, Dock = DockStyle.Fill, MaxLength = 120 };
            Add(panel, "OBS IP address", host, 2); Add(panel, "Port", port, 3);
            Add(panel, "Password", password, 4); Add(panel, "BRB scene (optional)", scene, 5);
            var status = new Label { AutoSize = true, Text = "Connection: " + StatusText(state) };
            panel.Controls.Add(status, 0, 6); panel.SetColumnSpan(status, 2);
            var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill };
            var save = new Button { Text = "Save", Width = 85, Height = 30 };
            var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Width = 85, Height = 30 };
            save.Click += delegate
            {
                var candidate = new ObsOptions(enabled.Checked, host.Text, (int)port.Value, password.Text, scene.Text);
                if (!candidate.Valid) { MessageBox.Show(this, "Enter a local IPv4 address and, when enabled, your OBS WebSocket password."); return; }
                Result = candidate; DialogResult = DialogResult.OK; Close();
            };
            buttons.Controls.Add(cancel); buttons.Controls.Add(save);
            panel.Controls.Add(buttons, 0, 7); panel.SetColumnSpan(buttons, 2);
            AcceptButton = save; CancelButton = cancel;
        }

        private static void Add(TableLayoutPanel panel, string label, Control input, int row)
        {
            panel.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left }, 0, row);
            panel.Controls.Add(input, 1, row);
        }

        private static string StatusText(ObsState state)
        {
            if (state == ObsState.Unavailable) return "Offline / check IP, port and password";
            if (state == ObsState.Idle) return "Connected, not live";
            if (state == ObsState.Break) return "Live, BRB scene";
            if (state == ObsState.Live) return "Live";
            if (state == ObsState.Connecting) return "Connecting";
            return "Disabled";
        }
    }
}
