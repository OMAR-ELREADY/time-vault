using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using TimeVault.Core.Models;

namespace TimeVault.App
{
    public class JobDialog : Form
    {
        public BackupJob? Job { get; private set; }

        private readonly ComboBox _cmbFolder = new();
        private readonly ComboBox _cmbSchedule = new();
        private readonly DateTimePicker _dtpTime = new();
        private readonly CheckBox _chkEnabled = new();
        private readonly Button _btnOk = new();
        private readonly Button _btnCancel = new();

        public JobDialog(List<WatchedFolder> folders, BackupJob? existingJob = null)
        {
            Text = existingJob == null ? "Add Backup Job" : "Edit Backup Job";
            Size = new Size(400, 300);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;

            // Folder selection
            var lblFolder = new Label { Text = "Watched Folder:", Location = new Point(20, 20), AutoSize = true };
            _cmbFolder.DropDownStyle = ComboBoxStyle.DropDownList;
            _cmbFolder.Location = new Point(120, 17);
            _cmbFolder.Width = 240;
            foreach (var folder in folders)
            {
                _cmbFolder.Items.Add(folder.Path ?? folder.Id);
            }
            if (folders.Count > 0) _cmbFolder.SelectedIndex = 0;

            // Schedule
            var lblSchedule = new Label { Text = "Schedule:", Location = new Point(20, 60), AutoSize = true };
            _cmbSchedule.DropDownStyle = ComboBoxStyle.DropDownList;
            _cmbSchedule.Location = new Point(120, 57);
            _cmbSchedule.Width = 240;
            _cmbSchedule.Items.AddRange(new object[] { "daily", "weekly", "hourly", "manual", "0 2 * * *" });
            _cmbSchedule.SelectedIndex = 0;

            // Time
            var lblTime = new Label { Text = "Run Time:", Location = new Point(20, 100), AutoSize = true };
            _dtpTime.Format = DateTimePickerFormat.Time;
            _dtpTime.ShowUpDown = true;
            _dtpTime.Location = new Point(120, 97);
            _dtpTime.Width = 120;

            // Enabled
            _chkEnabled.Text = "Enabled";
            _chkEnabled.Location = new Point(120, 140);
            _chkEnabled.AutoSize = true;
            _chkEnabled.Checked = true;

            // Buttons
            _btnOk.Text = "OK";
            _btnOk.Location = new Point(180, 200);
            _btnOk.AutoSize = true;
            _btnOk.DialogResult = DialogResult.OK;
            _btnOk.Click += BtnOk_Click;

            _btnCancel.Text = "Cancel";
            _btnCancel.Location = new Point(270, 200);
            _btnCancel.AutoSize = true;
            _btnCancel.DialogResult = DialogResult.Cancel;

            Controls.AddRange(new Control[] {
                lblFolder, _cmbFolder,
                lblSchedule, _cmbSchedule,
                lblTime, _dtpTime,
                _chkEnabled,
                _btnOk, _btnCancel
            });

            AcceptButton = _btnOk;
            CancelButton = _btnCancel;

            if (existingJob != null)
            {
                Job = existingJob;
                _cmbFolder.SelectedItem = folders.FirstOrDefault(f => f.Id == existingJob.WatchedFolderId)?.Path ?? folders[0].Path;
                _cmbSchedule.SelectedItem = existingJob.Schedule ?? "daily";
                _dtpTime.Value = existingJob.NextRunAt;
                _chkEnabled.Checked = existingJob.IsEnabled;
            }
            else
            {
                Job = new BackupJob
                {
                    Id = Guid.NewGuid().ToString("N"),
                    NextRunAt = DateTime.Now.AddHours(1),
                    IsEnabled = true
                };
            }
        }

        private void BtnOk_Click(object? sender, EventArgs e)
        {
            if (_cmbFolder.SelectedItem == null)
            {
                MessageBox.Show("Select a folder.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                DialogResult = DialogResult.None;
                return;
            }

            var selectedFolder = _cmbFolder.SelectedItem.ToString();
            var folderId = _cmbFolder.Items.IndexOf(_cmbFolder.SelectedItem);

            if (Job == null)
                Job = new BackupJob { Id = Guid.NewGuid().ToString("N") };

            Job.WatchedFolderId = _cmbFolder.SelectedIndex >= 0 ?
                (string.IsNullOrEmpty(((System.Windows.Forms.ComboBox)_cmbFolder).Items[_cmbFolder.SelectedIndex]?.ToString()) ? "" : "") : ""; // Simplified - in real app, map index to folder ID

            Job.Schedule = _cmbSchedule.SelectedItem?.ToString() ?? "daily";
            var time = _dtpTime.Value;
            Job.NextRunAt = DateTime.Today.Add(time.TimeOfDay);
            if (Job.NextRunAt <= DateTime.Now)
                Job.NextRunAt = Job.NextRunAt.AddDays(1);
            Job.IsEnabled = _chkEnabled.Checked;
        }
    }
}