using System;
using System.Drawing;
using System.Windows.Forms;

namespace CleanerWindows
{
    public sealed class KasperskyAuthDialog : Form
    {
        private readonly Label _lblTitle;
        private readonly TextBox _txtLogin;
        private readonly TextBox _txtPassword;
        private readonly CheckBox _chkShowPassword;
        private readonly Button _btnContinue;
        private readonly Button _btnCancel;

        public string KasperskyLogin { get; private set; }
        public string KasperskyPassword { get; private set; }

        internal Label TitleLabel
        {
            get { return _lblTitle; }
        }

        public KasperskyAuthDialog() : this(string.Empty, Theme.Light)
        {
        }

        public KasperskyAuthDialog(string appName, ThemePalette palette = null)
        {
            KasperskyLogin = string.Empty;
            KasperskyPassword = string.Empty;

            SuspendLayout();

            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.AutoSize = true;
            root.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            root.Padding = new Padding(16);
            root.ColumnCount = 1;
            root.RowCount = 5;
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            _lblTitle = new Label();
            _lblTitle.AutoSize = true;
            _lblTitle.UseMnemonic = false;
            _lblTitle.Font = Theme.UiSubheadingFont;
            _lblTitle.MaximumSize = new Size(450, 0);
            _lblTitle.Text = string.IsNullOrWhiteSpace(appName)
                ? "Kredensial Uninstall Kaspersky (Opsional)"
                : ("Uninstall: " + appName);
            _lblTitle.Margin = new Padding(0, 0, 0, 4);

            Label lblDesc = new Label();
            lblDesc.AutoSize = true;
            lblDesc.MaximumSize = new Size(450, 0);
            lblDesc.Text = "Produk Kaspersky mungkin dilindungi kata sandi administrator (KLLOGIN / KLPASSWD). Isi jika tersedia, atau kosongkan untuk melanjutkan tanpa kata sandi.";
            lblDesc.Margin = new Padding(0, 0, 0, 12);
            Theme.SetRole(lblDesc, ThemeRole.MutedText);

            root.SizeChanged += delegate
            {
                int wrapWidth = Math.Max(240, root.ClientSize.Width - root.Padding.Horizontal - 4);
                _lblTitle.MaximumSize = new Size(wrapWidth, 0);
                lblDesc.MaximumSize = new Size(wrapWidth, 0);
            };

            Label lblLogin = new Label();
            lblLogin.AutoSize = true;
            lblLogin.Text = "Username (KLLOGIN, opsional):";
            lblLogin.Margin = new Padding(0, 0, 0, 4);

            _txtLogin = new TextBox();
            _txtLogin.BorderStyle = BorderStyle.None;
            _txtLogin.Font = Theme.UiFont;
            _txtLogin.TabIndex = 0;
            Panel loginBox = Theme.WrapWithBorder(_txtLogin, true);
            loginBox.Dock = DockStyle.Top;
            loginBox.Margin = new Padding(0, 0, 0, 10);

            Label lblPassword = new Label();
            lblPassword.AutoSize = true;
            lblPassword.Text = "Password (KLPASSWD, opsional):";
            lblPassword.Margin = new Padding(0, 0, 0, 4);

            _txtPassword = new TextBox();
            _txtPassword.BorderStyle = BorderStyle.None;
            _txtPassword.Font = Theme.UiFont;
            _txtPassword.UseSystemPasswordChar = true;
            _txtPassword.TabIndex = 1;
            Panel passwordBox = Theme.WrapWithBorder(_txtPassword, true);
            passwordBox.Dock = DockStyle.Top;
            passwordBox.Margin = new Padding(0, 0, 0, 6);

            _chkShowPassword = new CheckBox();
            _chkShowPassword.AutoSize = true;
            _chkShowPassword.Text = "Tampilkan password";
            _chkShowPassword.Cursor = Cursors.Hand;
            _chkShowPassword.TabIndex = 2;
            _chkShowPassword.Margin = new Padding(0, 0, 0, 10);
            _chkShowPassword.CheckedChanged += delegate
            {
                _txtPassword.UseSystemPasswordChar = !_chkShowPassword.Checked;
            };

            TableLayoutPanel fieldsPanel = new TableLayoutPanel();
            fieldsPanel.Dock = DockStyle.Top;
            fieldsPanel.AutoSize = true;
            fieldsPanel.ColumnCount = 1;
            fieldsPanel.RowCount = 5;
            fieldsPanel.Margin = Padding.Empty;
            fieldsPanel.Controls.Add(lblLogin, 0, 0);
            fieldsPanel.Controls.Add(loginBox, 0, 1);
            fieldsPanel.Controls.Add(lblPassword, 0, 2);
            fieldsPanel.Controls.Add(passwordBox, 0, 3);
            fieldsPanel.Controls.Add(_chkShowPassword, 0, 4);

            Panel spacer = new Panel();
            spacer.Dock = DockStyle.Fill;
            spacer.Size = new Size(10, 6);

            FlowLayoutPanel actions = new FlowLayoutPanel();
            actions.Dock = DockStyle.Fill;
            actions.FlowDirection = FlowDirection.RightToLeft;
            actions.AutoSize = true;
            actions.WrapContents = false;
            actions.Margin = new Padding(0, 10, 0, 0);

            _btnCancel = new Button();
            _btnCancel.Text = "Batal";
            _btnCancel.UseMnemonic = false;
            _btnCancel.DialogResult = DialogResult.Cancel;
            _btnCancel.AutoSize = true;
            _btnCancel.MinimumSize = new Size(92, 32);
            _btnCancel.Padding = new Padding(12, 4, 12, 4);
            _btnCancel.TabIndex = 4;
            _btnCancel.Margin = new Padding(0);
            Theme.SetRole(_btnCancel, ThemeRole.SecondaryButton);

            _btnContinue = new Button();
            _btnContinue.Text = "Lanjutkan";
            _btnContinue.UseMnemonic = false;
            _btnContinue.AutoSize = true;
            _btnContinue.MinimumSize = new Size(110, 32);
            _btnContinue.Padding = new Padding(14, 4, 14, 4);
            _btnContinue.TabIndex = 3;
            _btnContinue.Margin = new Padding(0, 0, 8, 0);
            Theme.SetRole(_btnContinue, ThemeRole.PrimaryButton);
            _btnContinue.Click += delegate
            {
                KasperskyLogin = (_txtLogin.Text ?? string.Empty).Trim();
                KasperskyPassword = _txtPassword.Text ?? string.Empty;
                DialogResult = DialogResult.OK;
                Close();
            };

            actions.Controls.Add(_btnCancel);
            actions.Controls.Add(_btnContinue);

            root.Controls.Add(_lblTitle, 0, 0);
            root.Controls.Add(lblDesc, 0, 1);
            root.Controls.Add(fieldsPanel, 0, 2);
            root.Controls.Add(spacer, 0, 3);
            root.Controls.Add(actions, 0, 4);

            Controls.Add(root);

            AutoScaleDimensions = new SizeF(96f, 96f);
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Font = Theme.UiFont;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            MinimumSize = new Size(490, 340);
            Text = "Autentikasi Uninstall Kaspersky";

            AcceptButton = _btnContinue;
            CancelButton = _btnCancel;

            ResumeLayout(false);
            PerformLayout();

            Theme.Apply(this, palette ?? Theme.Light);
        }
    }
}
