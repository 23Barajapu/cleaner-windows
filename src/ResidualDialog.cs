using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace CleanerWindows
{
    public sealed class ResidualDialog : Form
    {
        private enum ResidualCategory
        {
            Services,
            Folders,
            Files,
            RegistryKeys,
            RegistryValues,
            Shortcuts
        }

        private sealed class ResidualNodeTag
        {
            public ResidualCategory Category;
            public string TextValue;
            public RegistryValueItem RegValueItem;
        }

        private readonly TreeView _treeView;
        private readonly Label _lblSubtitle;
        private readonly Button _btnSelectAll;
        private readonly Button _btnClearAll;
        private readonly Label _lblSelectionCount;
        private readonly CheckBox _chkPermanentDelete;
        private readonly Button _btnClean;
        private readonly Button _btnSkip;

        private bool _updatingChecks;
        private int _totalItems;

        public ResidualReport SelectedReport { get; private set; }
        public bool PermanentDelete { get; private set; }

        public TreeView ResidualTree
        {
            get { return _treeView; }
        }

        internal Label SubtitleLabel
        {
            get { return _lblSubtitle; }
        }

        public ResidualDialog(
            AppEntry app,
            ResidualReport report,
            ResidualPolicy policy,
            int uninstallerExitCode = 0,
            ThemePalette palette = null)
        {
            SelectedReport = new ResidualReport();
            PermanentDelete = false;

            AppEntry targetApp = app ?? new AppEntry();
            ResidualReport source = report ?? new ResidualReport();

            SuspendLayout();

            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.Padding = new Padding(16);
            root.ColumnCount = 1;
            root.RowCount = 6;
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            // 1. Header
            TableLayoutPanel headerPanel = new TableLayoutPanel();
            headerPanel.Dock = DockStyle.Top;
            headerPanel.AutoSize = true;
            headerPanel.ColumnCount = 1;
            headerPanel.RowCount = 2;
            headerPanel.Margin = new Padding(0, 0, 0, 8);

            Label lblTitle = new Label();
            lblTitle.AutoSize = true;
            lblTitle.Font = Theme.UiHeadingFont;
            lblTitle.Text = "Pratinjau Item Sisa Aplikasi";
            lblTitle.Margin = new Padding(0, 0, 0, 2);
            Theme.SetRole(lblTitle, ThemeRole.HeadingText);

            _lblSubtitle = new Label();
            _lblSubtitle.AutoSize = true;
            _lblSubtitle.UseMnemonic = false;
            _lblSubtitle.Text = string.IsNullOrWhiteSpace(targetApp.DisplayName)
                ? "Periksa daftar item yang akan dibersihkan."
                : ("Aplikasi: " + targetApp.DisplayName);
            Theme.SetRole(_lblSubtitle, ThemeRole.MutedText);

            headerPanel.Controls.Add(lblTitle, 0, 0);
            headerPanel.Controls.Add(_lblSubtitle, 0, 1);

            // 2. Policy warning or exit code notice
            Panel noticePanel = BuildPolicyNoticePanel(targetApp, policy, uninstallerExitCode, root);

            // 3. Selection toolbar
            TableLayoutPanel toolbar = new TableLayoutPanel();
            toolbar.Dock = DockStyle.Top;
            toolbar.AutoSize = true;
            toolbar.ColumnCount = 3;
            toolbar.RowCount = 1;
            toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            toolbar.Margin = new Padding(0, 0, 0, 8);

            _btnSelectAll = new Button();
            _btnSelectAll.Text = "Pilih Semua";
            _btnSelectAll.AutoSize = true;
            _btnSelectAll.MinimumSize = new Size(96, 30);
            _btnSelectAll.Padding = new Padding(10, 4, 10, 4);
            _btnSelectAll.TabIndex = 0;
            _btnSelectAll.Margin = new Padding(0, 0, 8, 0);
            Theme.SetRole(_btnSelectAll, ThemeRole.SecondaryButton);
            _btnSelectAll.Click += delegate { SetAllChecked(true); };

            _btnClearAll = new Button();
            _btnClearAll.Text = "Kosongkan";
            _btnClearAll.AutoSize = true;
            _btnClearAll.MinimumSize = new Size(96, 30);
            _btnClearAll.Padding = new Padding(10, 4, 10, 4);
            _btnClearAll.TabIndex = 1;
            _btnClearAll.Margin = new Padding(0, 0, 12, 0);
            Theme.SetRole(_btnClearAll, ThemeRole.SecondaryButton);
            _btnClearAll.Click += delegate { SetAllChecked(false); };

            _lblSelectionCount = new Label();
            _lblSelectionCount.AutoSize = true;
            _lblSelectionCount.Anchor = AnchorStyles.Left;
            _lblSelectionCount.Margin = new Padding(0, 6, 0, 0);
            Theme.SetRole(_lblSelectionCount, ThemeRole.MutedText);

            toolbar.Controls.Add(_btnSelectAll, 0, 0);
            toolbar.Controls.Add(_btnClearAll, 1, 0);
            toolbar.Controls.Add(_lblSelectionCount, 2, 0);

            // 4. Grouped TreeView
            _treeView = new TreeView();
            _treeView.BorderStyle = BorderStyle.None;
            _treeView.CheckBoxes = true;
            _treeView.Font = Theme.MonoFont;
            _treeView.HideSelection = false;
            _treeView.ShowLines = true;
            _treeView.ShowPlusMinus = true;
            _treeView.ShowRootLines = true;
            _treeView.TabIndex = 2;
            _treeView.AfterCheck += TreeView_AfterCheck;

            Panel treeWrapper = Theme.WrapWithBorder(_treeView, false);
            treeWrapper.Dock = DockStyle.Fill;
            treeWrapper.Margin = new Padding(0, 0, 0, 10);

            // 5. Backup preview + Recycle Bin option
            TableLayoutPanel safetyPanel = new TableLayoutPanel();
            safetyPanel.Dock = DockStyle.Fill;
            safetyPanel.AutoSize = true;
            safetyPanel.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            safetyPanel.ColumnCount = 1;
            safetyPanel.RowCount = 4;
            safetyPanel.Padding = new Padding(10);
            safetyPanel.Margin = Padding.Empty;
            Theme.SetRole(safetyPanel, ThemeRole.Surface);

            Label lblBackupTitle = new Label();
            lblBackupTitle.AutoSize = true;
            lblBackupTitle.Font = Theme.UiBoldFont;
            lblBackupTitle.Text = "Backup registry otomatis (.reg) sebelum penghapusan:";
            lblBackupTitle.Margin = new Padding(0, 0, 0, 3);

            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string backupRootPreview = Path.Combine(Path.Combine(localAppData, "CleanerWindows"), "Backups") + "\\";

            TextBox txtBackupPath = new TextBox();
            txtBackupPath.ReadOnly = true;
            txtBackupPath.BorderStyle = BorderStyle.None;
            txtBackupPath.Font = Theme.MonoFont;
            txtBackupPath.TabStop = false;
            txtBackupPath.Dock = DockStyle.Top;
            txtBackupPath.Text = backupRootPreview;
            txtBackupPath.Margin = new Padding(0, 0, 0, 8);
            Theme.SetRole(txtBackupPath, ThemeRole.MonoReadOnly);

            _chkPermanentDelete = new CheckBox();
            _chkPermanentDelete.AutoSize = true;
            _chkPermanentDelete.Checked = false;
            _chkPermanentDelete.Text = "Hapus permanen tanpa Recycle Bin";
            _chkPermanentDelete.Cursor = Cursors.Hand;
            _chkPermanentDelete.TabIndex = 3;
            _chkPermanentDelete.Margin = new Padding(0, 2, 0, 2);
            _chkPermanentDelete.CheckedChanged += delegate
            {
                PermanentDelete = _chkPermanentDelete.Checked;
            };

            Label lblRecycleHint = new Label();
            lblRecycleHint.AutoSize = true;
            lblRecycleHint.Text = "Default: direktori, file, dan shortcut dipindahkan ke Recycle Bin agar dapat dipulihkan.";
            lblRecycleHint.Margin = new Padding(18, 0, 0, 0);
            Theme.SetRole(lblRecycleHint, ThemeRole.MutedText);

            root.SizeChanged += delegate
            {
                int wrapW = Math.Max(300, root.ClientSize.Width - root.Padding.Horizontal - 48);
                lblRecycleHint.MaximumSize = new Size(wrapW, 0);
            };

            safetyPanel.Controls.Add(lblBackupTitle, 0, 0);
            safetyPanel.Controls.Add(txtBackupPath, 0, 1);
            safetyPanel.Controls.Add(_chkPermanentDelete, 0, 2);
            safetyPanel.Controls.Add(lblRecycleHint, 0, 3);

            Panel safetyBorder = new Panel();
            safetyBorder.Dock = DockStyle.Top;
            safetyBorder.AutoSize = true;
            safetyBorder.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            safetyBorder.Size = new Size(10, 10);
            safetyBorder.Padding = new Padding(1);
            safetyBorder.Margin = new Padding(0, 0, 0, 10);
            Theme.SetRole(safetyBorder, ThemeRole.Divider);
            safetyBorder.Controls.Add(safetyPanel);

            // 6. Action buttons
            FlowLayoutPanel actions = new FlowLayoutPanel();
            actions.Dock = DockStyle.Fill;
            actions.FlowDirection = FlowDirection.RightToLeft;
            actions.AutoSize = true;
            actions.WrapContents = false;
            actions.Margin = Padding.Empty;

            _btnSkip = new Button();
            _btnSkip.Text = "Lewati";
            _btnSkip.DialogResult = DialogResult.Cancel;
            _btnSkip.AutoSize = true;
            _btnSkip.MinimumSize = new Size(96, 34);
            _btnSkip.Padding = new Padding(14, 5, 14, 5);
            _btnSkip.TabIndex = 5;
            _btnSkip.Margin = new Padding(0);
            Theme.SetRole(_btnSkip, ThemeRole.SecondaryButton);

            _btnClean = new Button();
            _btnClean.Text = "Bersihkan Item Terpilih";
            _btnClean.AutoSize = true;
            _btnClean.MinimumSize = new Size(176, 34);
            _btnClean.Padding = new Padding(14, 5, 14, 5);
            _btnClean.TabIndex = 4;
            _btnClean.Margin = new Padding(0, 0, 8, 0);
            Theme.SetRole(_btnClean, ThemeRole.DangerButton);
            _btnClean.Click += delegate
            {
                SyncSelectedReportAndSummary();
                PermanentDelete = _chkPermanentDelete.Checked;
                DialogResult = DialogResult.OK;
                Close();
            };

            actions.Controls.Add(_btnSkip);
            actions.Controls.Add(_btnClean);

            root.Controls.Add(headerPanel, 0, 0);
            root.Controls.Add(noticePanel, 0, 1);
            root.Controls.Add(toolbar, 0, 2);
            root.Controls.Add(treeWrapper, 0, 3);
            root.Controls.Add(safetyBorder, 0, 4);
            root.Controls.Add(actions, 0, 5);

            Controls.Add(root);

            AutoScaleDimensions = new SizeF(96f, 96f);
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = Theme.UiFont;
            MinimumSize = new Size(700, 520);
            ClientSize = new Size(784, 581);
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false;
            ShowInTaskbar = false;
            Text = "Pratinjau Sisa Aplikasi";
            CancelButton = _btnSkip;

            ResumeLayout(false);
            PerformLayout();

            PopulateTree(source, policy == ResidualPolicy.PreCheckAll);
            SyncSelectedReportAndSummary();

            Theme.Apply(this, palette ?? Theme.Light);
        }

        public void SetAllChecked(bool isChecked)
        {
            _updatingChecks = true;
            try
            {
                foreach (TreeNode groupNode in _treeView.Nodes)
                {
                    if (groupNode.Tag != null && !(groupNode.Tag is ResidualCategory))
                    {
                        continue;
                    }
                    if (groupNode.Nodes.Count == 0)
                    {
                        continue;
                    }
                    groupNode.Checked = isChecked;
                    foreach (TreeNode leafNode in groupNode.Nodes)
                    {
                        leafNode.Checked = isChecked;
                    }
                }
            }
            finally
            {
                _updatingChecks = false;
            }
            SyncSelectedReportAndSummary();
        }

        private Panel BuildPolicyNoticePanel(AppEntry app, ResidualPolicy policy, int exitCode, Control widthHost)
        {
            Panel outer = new Panel();
            outer.Dock = DockStyle.Top;
            outer.AutoSize = true;
            outer.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            outer.Size = new Size(10, 10);
            outer.Padding = new Padding(1);
            outer.Margin = new Padding(0, 0, 0, 10);

            string hint = UninstallRunner.GetExitCodeHint(app.Vendor, exitCode);

            if (policy == ResidualPolicy.WarnAndUnchecked)
            {
                Theme.SetRole(outer, ThemeRole.WarningBanner);
                Panel inner = new Panel();
                inner.Dock = DockStyle.Fill;
                inner.AutoSize = true;
                inner.AutoSizeMode = AutoSizeMode.GrowAndShrink;
                inner.Size = new Size(10, 10);
                inner.Padding = new Padding(10, 8, 10, 8);

                Label lblWarn = new Label();
                lblWarn.AutoSize = true;
                lblWarn.UseMnemonic = false;
                lblWarn.Font = Theme.UiFont;
                Theme.SetRole(lblWarn, ThemeRole.WarningText);

                string message = "Peringatan: Uninstaller resmi selesai dengan kode " + exitCode +
                    ". Semua item di bawah sengaja tidak dicentang demi keamanan. Periksa secara teliti sebelum mencentang item yang akan dihapus.";
                if (!string.IsNullOrEmpty(hint))
                {
                    message += "\n" + hint;
                }
                lblWarn.Text = message;

                widthHost.SizeChanged += delegate
                {
                    int w = Math.Max(300, widthHost.ClientSize.Width - widthHost.Padding.Horizontal - 28);
                    lblWarn.MaximumSize = new Size(w, 0);
                };

                inner.Controls.Add(lblWarn);
                outer.Controls.Add(inner);
                return outer;
            }

            if (!string.IsNullOrEmpty(hint))
            {
                Theme.SetRole(outer, ThemeRole.Divider);
                Panel inner = new Panel();
                inner.Dock = DockStyle.Fill;
                inner.AutoSize = true;
                inner.AutoSizeMode = AutoSizeMode.GrowAndShrink;
                inner.Size = new Size(10, 10);
                inner.Padding = new Padding(10, 8, 10, 8);
                Theme.SetRole(inner, ThemeRole.SurfaceAlt);

                Label lblHint = new Label();
                lblHint.AutoSize = true;
                lblHint.UseMnemonic = false;
                lblHint.Text = hint;

                widthHost.SizeChanged += delegate
                {
                    int w = Math.Max(300, widthHost.ClientSize.Width - widthHost.Padding.Horizontal - 28);
                    lblHint.MaximumSize = new Size(w, 0);
                };

                inner.Controls.Add(lblHint);
                outer.Controls.Add(inner);
                return outer;
            }

            outer.Visible = false;
            outer.Margin = Padding.Empty;
            return outer;
        }

        private void PopulateTree(ResidualReport source, bool preCheckAll)
        {
            _updatingChecks = true;
            _treeView.BeginUpdate();
            try
            {
                _treeView.Nodes.Clear();
                _totalItems = 0;

                AddStringGroup("Services", ResidualCategory.Services, source.Services, preCheckAll);
                AddStringGroup("Direktori", ResidualCategory.Folders, source.Folders, preCheckAll);
                AddStringGroup("File", ResidualCategory.Files, source.Files, preCheckAll);
                AddStringGroup("Registry Key", ResidualCategory.RegistryKeys, source.RegistryKeys, preCheckAll);
                AddRegValueGroup("Registry Value", source.RegistryValues, preCheckAll);
                AddStringGroup("Shortcut", ResidualCategory.Shortcuts, source.Shortcuts, preCheckAll);

                if (_treeView.Nodes.Count == 0)
                {
                    TreeNode emptyNode = new TreeNode("Tidak ada item sisa yang ditemukan.");
                    emptyNode.Checked = false;
                    emptyNode.Tag = "empty";
                    _treeView.Nodes.Add(emptyNode);
                }
                else
                {
                    _treeView.ExpandAll();
                    _treeView.SelectedNode = _treeView.Nodes[0];
                }
            }
            finally
            {
                _treeView.EndUpdate();
                _updatingChecks = false;
            }
        }

        private void AddStringGroup(string title, ResidualCategory category, List<string> items, bool preCheckAll)
        {
            if (items == null || items.Count == 0)
            {
                return;
            }

            TreeNode groupNode = new TreeNode(title);
            groupNode.Tag = category;
            groupNode.Checked = preCheckAll;

            foreach (string item in items)
            {
                if (string.IsNullOrWhiteSpace(item))
                {
                    continue;
                }
                TreeNode leaf = new TreeNode(item);
                leaf.Checked = preCheckAll;
                leaf.Tag = new ResidualNodeTag
                {
                    Category = category,
                    TextValue = item
                };
                groupNode.Nodes.Add(leaf);
                _totalItems++;
            }

            if (groupNode.Nodes.Count > 0)
            {
                groupNode.Text = title + " (" + groupNode.Nodes.Count + ")";
                _treeView.Nodes.Add(groupNode);
            }
        }

        private void AddRegValueGroup(string title, List<RegistryValueItem> items, bool preCheckAll)
        {
            if (items == null || items.Count == 0)
            {
                return;
            }

            TreeNode groupNode = new TreeNode(title);
            groupNode.Tag = ResidualCategory.RegistryValues;
            groupNode.Checked = preCheckAll;

            foreach (RegistryValueItem item in items)
            {
                if (item == null || string.IsNullOrWhiteSpace(item.Path))
                {
                    continue;
                }
                string label = item.Path + " -> " + item.Name;
                TreeNode leaf = new TreeNode(label);
                leaf.Checked = preCheckAll;
                leaf.Tag = new ResidualNodeTag
                {
                    Category = ResidualCategory.RegistryValues,
                    RegValueItem = item
                };
                groupNode.Nodes.Add(leaf);
                _totalItems++;
            }

            if (groupNode.Nodes.Count > 0)
            {
                groupNode.Text = title + " (" + groupNode.Nodes.Count + ")";
                _treeView.Nodes.Add(groupNode);
            }
        }

        private void TreeView_AfterCheck(object sender, TreeViewEventArgs e)
        {
            if (_updatingChecks || e.Action == TreeViewAction.Unknown || e.Node == null)
            {
                return;
            }

            if (e.Node.Tag is string)
            {
                _updatingChecks = true;
                try
                {
                    e.Node.Checked = false;
                }
                finally
                {
                    _updatingChecks = false;
                }
                return;
            }

            _updatingChecks = true;
            try
            {
                if (e.Node.Nodes.Count > 0)
                {
                    foreach (TreeNode child in e.Node.Nodes)
                    {
                        child.Checked = e.Node.Checked;
                    }
                }
                else if (e.Node.Parent != null)
                {
                    bool allChecked = true;
                    foreach (TreeNode sibling in e.Node.Parent.Nodes)
                    {
                        if (!sibling.Checked)
                        {
                            allChecked = false;
                            break;
                        }
                    }
                    e.Node.Parent.Checked = allChecked;
                }
            }
            finally
            {
                _updatingChecks = false;
            }

            SyncSelectedReportAndSummary();
        }

        private void SyncSelectedReportAndSummary()
        {
            ResidualReport selected = new ResidualReport();
            int checkedCount = 0;

            foreach (TreeNode groupNode in _treeView.Nodes)
            {
                foreach (TreeNode leafNode in groupNode.Nodes)
                {
                    if (!leafNode.Checked)
                    {
                        continue;
                    }

                    ResidualNodeTag tag = leafNode.Tag as ResidualNodeTag;
                    if (tag == null)
                    {
                        continue;
                    }

                    checkedCount++;
                    switch (tag.Category)
                    {
                        case ResidualCategory.Services:
                            selected.Services.Add(tag.TextValue);
                            break;
                        case ResidualCategory.Folders:
                            selected.Folders.Add(tag.TextValue);
                            break;
                        case ResidualCategory.Files:
                            selected.Files.Add(tag.TextValue);
                            break;
                        case ResidualCategory.RegistryKeys:
                            selected.RegistryKeys.Add(tag.TextValue);
                            break;
                        case ResidualCategory.RegistryValues:
                            if (tag.RegValueItem != null)
                            {
                                selected.RegistryValues.Add(tag.RegValueItem);
                            }
                            break;
                        case ResidualCategory.Shortcuts:
                            selected.Shortcuts.Add(tag.TextValue);
                            break;
                    }
                }
            }

            SelectedReport = selected;
            _lblSelectionCount.Text = "Terpilih: " + checkedCount + " dari " + _totalItems + " item";
            _btnClean.Enabled = checkedCount > 0;
            _btnSelectAll.Enabled = _totalItems > 0 && checkedCount < _totalItems;
            _btnClearAll.Enabled = checkedCount > 0;
        }
    }
}
