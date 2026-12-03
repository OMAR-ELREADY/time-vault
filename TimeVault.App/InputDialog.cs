using System;
using System.Drawing;
using System.Windows.Forms;

namespace TimeVault.App
{
    public class InputDialog : Form
    {
        public string Response { get; private set; } = "";

        private readonly TextBox _txtInput = new();
        private readonly Button _btnOk = new();
        private readonly Button _btnCancel = new();

        public InputDialog(string title, string prompt)
        {
            Text = title;
            Size = new Size(400, 150);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;

            var lblPrompt = new Label
            {
                Text = prompt,
                Location = new Point(20, 20),
                AutoSize = true,
                MaximumSize = new Size(340, 0)
            };

            _txtInput.Location = new Point(20, 50);
            _txtInput.Width = 340;
            _txtInput.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;

            _btnOk.Text = "OK";
            _btnOk.Location = new Point(180, 85);
            _btnOk.AutoSize = true;
            _btnOk.DialogResult = DialogResult.OK;
            _btnOk.Click += (s, e) => { Response = _txtInput.Text; };

            _btnCancel.Text = "Cancel";
            _btnCancel.Location = new Point(270, 85);
            _btnCancel.AutoSize = true;
            _btnCancel.DialogResult = DialogResult.Cancel;

            Controls.AddRange(new Control[] { lblPrompt, _txtInput, _btnOk, _btnCancel });

            AcceptButton = _btnOk;
            CancelButton = _btnCancel;
        }
    }
}