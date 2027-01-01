using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Sob7iBuddy
{
    internal sealed class ReminderSettingsDialog : Form
    {
        private readonly DataGridView table;
        private readonly Button remove;
        public List<ReminderDefinition> Result { get; private set; }

        public ReminderSettingsDialog(IEnumerable<ReminderDefinition> reminders)
        {
            Text = "Smart reminders";
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(660, 345);
            Font = new Font("Segoe UI", 9);
            AutoScaleMode = AutoScaleMode.Dpi;
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(14), ColumnCount = 1, RowCount = 5 };
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 27));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 45));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 43));
            Controls.Add(layout);

            layout.Controls.Add(new Label { Text = "Smart reminders", Font = new Font(Font, FontStyle.Bold), AutoSize = true }, 0, 0);
            layout.Controls.Add(new Label
            {
                Text = "Changing an interval turns that reminder on. Uncheck On to disable.\nIntervals count active PC time; reminders wait during games and inactivity.",
                AutoSize = true
            }, 0, 1);

            table = new DataGridView
            {
                Dock = DockStyle.Fill, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false,
                RowHeadersVisible = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false, EditMode = DataGridViewEditMode.EditOnEnter,
                BackgroundColor = SystemColors.Window, BorderStyle = BorderStyle.FixedSingle
            };
            table.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "On", FillWeight = 15 });
            table.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Type", ReadOnly = true, FillWeight = 39 });
            table.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Message", FillWeight = 150, MaxInputLength = 120 });
            table.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Every (min)", FillWeight = 40, MaxInputLength = 4 });
            foreach (var reminder in reminders) AddRow(reminder);
            // Checkbox edits are committed immediately; an interval edit is
            // an explicit opt-in, without silently enabling unchanged presets.
            table.CurrentCellDirtyStateChanged += delegate
            {
                if (table.IsCurrentCellDirty && table.CurrentCell is DataGridViewCheckBoxCell)
                    table.CommitEdit(DataGridViewDataErrorContexts.Commit);
            };
            table.CellValueChanged += delegate(object sender, DataGridViewCellEventArgs e)
            {
                if (e.RowIndex < 0 || e.ColumnIndex != 3) return;
                var row = table.Rows[e.RowIndex];
                int interval;
                if (row.Tag is ReminderDefinition &&
                    int.TryParse(Convert.ToString(row.Cells[3].Value), out interval) &&
                    interval >= 1 && interval <= 1440)
                    row.Cells[0].Value = true;
            };
            layout.Controls.Add(table, 0, 2);

            var tools = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = false };
            var add = new Button { Text = "Add custom", AutoSize = true };
            remove = new Button { Text = "Remove selected", AutoSize = true };
            add.Click += delegate
            {
                if (table.Rows.Count >= 14) { MessageBox.Show(this, "You can have up to 12 custom reminders."); return; }
                AddRow(new ReminderDefinition(Guid.NewGuid().ToString("N"), ReminderKind.Custom, "My reminder", 60, true));
                table.CurrentCell = table.Rows[table.Rows.Count - 1].Cells[2];
                table.BeginEdit(true);
            };
            remove.Click += delegate
            {
                if (table.CurrentRow != null && table.CurrentRow.Tag is ReminderDefinition && ((ReminderDefinition)table.CurrentRow.Tag).Kind == ReminderKind.Custom)
                    table.Rows.Remove(table.CurrentRow);
            };
            tools.Controls.Add(add); tools.Controls.Add(remove);
            table.SelectionChanged += delegate
            {
                remove.Enabled = table.CurrentRow != null && table.CurrentRow.Tag is ReminderDefinition && ((ReminderDefinition)table.CurrentRow.Tag).Kind == ReminderKind.Custom;
            };
            remove.Enabled = false;
            layout.Controls.Add(tools, 0, 3);

            var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
            var save = new Button { Text = "Save", Width = 87, Height = 30 };
            var cancel = new Button { Text = "Cancel", Width = 87, Height = 30, DialogResult = DialogResult.Cancel };
            save.Click += delegate
            {
                if (table.IsCurrentCellDirty &&
                    !table.CommitEdit(DataGridViewDataErrorContexts.Commit)) return;
                if (!table.EndEdit()) return;
                var result = new List<ReminderDefinition>();
                foreach (DataGridViewRow row in table.Rows)
                {
                    var original = (ReminderDefinition)row.Tag;
                    int minutes;
                    bool enabled = Convert.ToBoolean(row.Cells[0].Value);
                    string message = Convert.ToString(row.Cells[2].Value);
                    if (!int.TryParse(Convert.ToString(row.Cells[3].Value), out minutes))
                    { MessageBox.Show(this, "Enter a valid interval in minutes (1–1440)."); return; }
                    var value = new ReminderDefinition(original.Id, original.Kind, message, minutes, enabled);
                    if (!value.IsValid)
                    { MessageBox.Show(this, "Each reminder needs a message and an interval of 1–1440 minutes."); return; }
                    result.Add(value);
                }
                Result = result;
                DialogResult = DialogResult.OK;
                Close();
            };
            actions.Controls.Add(cancel); actions.Controls.Add(save);
            layout.Controls.Add(actions, 0, 4);
            AcceptButton = save; CancelButton = cancel;
        }

        private void AddRow(ReminderDefinition reminder)
        {
            int index = table.Rows.Add(reminder.Enabled, reminder.Kind.ToString(), reminder.Message, reminder.Minutes.ToString());
            table.Rows[index].Tag = reminder;
        }
    }
}
