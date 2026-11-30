using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace CleanerWindows
{
    internal sealed class ThemedListView : ListView
    {
        public ThemedListView()
        {
            DoubleBuffered = true;
        }
    }

    internal sealed class CleanupSummaryDialog : Form
    {
        private readonly string _backupDir;

        public CleanupSummaryDialog(AppEntry app, CleanupResult result, int uninstallerExitCode, ThemePalette palette)
        {
            CleanupResult safeResult = result ?? new CleanupResult();
            _backupDir = safeResult.BackupDirectory ?? string.Empty;

            SuspendLayout();

            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.Padding = new Padding(16);
            root.ColumnCount = 1;
            root.RowCount = 5;
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            Label lblTitle = new Label();
            lblTitle.AutoSize = true;
            lblTitle.Font = Theme.UiHeadingFont;
            lblTitle.Text = safeResult.Failures.Count == 0
                ? "Pembersihan Selesai"
                : "Pembersihan Selesai dengan Catatan";
            lblTitle.Margin = new Padding(0, 0, 0, 4);
            Theme.SetRole(lblTitle, ThemeRole.HeadingText);

            string appName = app != null ? app.DisplayName : "Aplikasi";
            Label lblStats = new Label();
            lblStats.AutoSize = true;
            lblStats.UseMnemonic = false;
            lblStats.Text = appName + " | Berhasil: " + safeResult.Succeeded.Count + " item, Gagal: " + safeResult.Failures.Count + " item.";
            lblStats.Margin = new Padding(0, 0, 0, 10);
            Theme.SetRole(lblStats, ThemeRole.MutedText);

            TextBox txtLog = new TextBox();
            txtLog.Multiline = true;
            txtLog.ReadOnly = true;
            txtLog.ScrollBars = ScrollBars.Vertical;
            txtLog.BorderStyle = BorderStyle.None;
            txtLog.Font = Theme.MonoFont;
            txtLog.TabIndex = 0;
            txtLog.Text = BuildLogText(app, safeResult, uninstallerExitCode);
            Theme.SetRole(txtLog, ThemeRole.MonoReadOnly);

            Panel logWrapper = Theme.WrapWithBorder(txtLog, false);
            logWrapper.Dock = DockStyle.Fill;
            logWrapper.Margin = new Padding(0, 0, 0, 10);

            Panel backupPanel = BuildBackupInfoPanel(_backupDir);

            FlowLayoutPanel actions = new FlowLayoutPanel();
            actions.Dock = DockStyle.Fill;
            actions.FlowDirection = FlowDirection.RightToLeft;
            actions.AutoSize = true;
            actions.WrapContents = false;
            actions.Margin = Padding.Empty;

            Button btnClose = new Button();
            btnClose.Text = "Tutup";
            btnClose.DialogResult = DialogResult.OK;
            btnClose.AutoSize = true;
            btnClose.MinimumSize = new Size(96, 32);
            btnClose.Padding = new Padding(14, 4, 14, 4);
            btnClose.TabIndex = 2;
            btnClose.Margin = new Padding(0);
            Theme.SetRole(btnClose, ThemeRole.PrimaryButton);

            actions.Controls.Add(btnClose);

            if (!string.IsNullOrEmpty(_backupDir))
            {
                Button btnOpenBackup = new Button();
                btnOpenBackup.Text = "Buka Folder Backup";
                btnOpenBackup.AutoSize = true;
                btnOpenBackup.MinimumSize = new Size(150, 32);
                btnOpenBackup.Padding = new Padding(12, 4, 12, 4);
                btnOpenBackup.TabIndex = 1;
                btnOpenBackup.Margin = new Padding(0, 0, 8, 0);
                Theme.SetRole(btnOpenBackup, ThemeRole.SecondaryButton);
                btnOpenBackup.Click += delegate { OpenBackupDirectory(_backupDir); };
                actions.Controls.Add(btnOpenBackup);
            }

            root.Controls.Add(lblTitle, 0, 0);
            root.Controls.Add(lblStats, 0, 1);
            root.Controls.Add(logWrapper, 0, 2);
            root.Controls.Add(backupPanel, 0, 3);
            root.Controls.Add(actions, 0, 4);

            Controls.Add(root);

            AutoScaleDimensions = new SizeF(96f, 96f);
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = Theme.UiFont;
            MinimumSize = new Size(560, 400);
            ClientSize = new Size(624, 421);
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false;
            ShowInTaskbar = false;
            Text = "Ringkasan Pembersihan";
            AcceptButton = btnClose;
            CancelButton = btnClose;

            ResumeLayout(false);
            PerformLayout();

            Theme.Apply(this, palette ?? Theme.Light);
        }

        private static Panel BuildBackupInfoPanel(string backupDir)
        {
            Panel outer = new Panel();
            outer.Dock = DockStyle.Top;
            outer.AutoSize = true;
            outer.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            outer.Size = new Size(10, 10);
            outer.Padding = new Padding(1);
            outer.Margin = new Padding(0, 0, 0, 10);
            Theme.SetRole(outer, ThemeRole.Divider);

            if (string.IsNullOrEmpty(backupDir))
            {
                outer.Visible = false;
                outer.Margin = Padding.Empty;
                return outer;
            }

            TableLayoutPanel inner = new TableLayoutPanel();
            inner.Dock = DockStyle.Fill;
            inner.AutoSize = true;
            inner.ColumnCount = 1;
            inner.RowCount = 2;
            inner.Padding = new Padding(10, 8, 10, 8);
            Theme.SetRole(inner, ThemeRole.Surface);

            bool regBackupExists = File.Exists(Path.Combine(backupDir, "backup.reg"));

            Label lblHeader = new Label();
            lblHeader.AutoSize = true;
            lblHeader.Font = Theme.UiBoldFont;
            lblHeader.Text = regBackupExists
                ? "Cadangan registry (.reg) berhasil disimpan di:"
                : "Folder cadangan registry (tidak dibuat karena tidak ada item registry yang dipilih):";
            lblHeader.Margin = new Padding(0, 0, 0, 3);

            TextBox txtPath = new TextBox();
            txtPath.ReadOnly = true;
            txtPath.BorderStyle = BorderStyle.None;
            txtPath.Font = Theme.MonoFont;
            txtPath.TabStop = false;
            txtPath.Dock = DockStyle.Top;
            txtPath.Text = backupDir;
            Theme.SetRole(txtPath, ThemeRole.MonoReadOnly);

            inner.Controls.Add(lblHeader, 0, 0);
            inner.Controls.Add(txtPath, 0, 1);
            outer.Controls.Add(inner);
            return outer;
        }

        private static string BuildLogText(AppEntry app, CleanupResult result, int exitCode)
        {
            StringBuilder sb = new StringBuilder();
            if (app != null && (exitCode == 3010 || exitCode == 1641))
            {
                string hint = UninstallRunner.GetExitCodeHint(app.Vendor, exitCode);
                if (!string.IsNullOrEmpty(hint))
                {
                    sb.AppendLine("[CATATAN] " + hint);
                    sb.AppendLine();
                }
            }

            if (result.Failures.Count > 0)
            {
                sb.AppendLine("=== GAGAL (" + result.Failures.Count + ") ===");
                foreach (string fail in result.Failures)
                {
                    sb.AppendLine("[GAGAL] " + fail);
                }
                sb.AppendLine();
            }

            sb.AppendLine("=== BERHASIL (" + result.Succeeded.Count + ") ===");
            if (result.Succeeded.Count == 0)
            {
                sb.AppendLine("(Tidak ada item yang dihapus)");
            }
            else
            {
                foreach (string ok in result.Succeeded)
                {
                    sb.AppendLine("[TERHAPUS] " + ok);
                }
            }

            return sb.ToString();
        }

        private void OpenBackupDirectory(string backupDir)
        {
            string target = backupDir;
            if (!Directory.Exists(target))
            {
                string parent = Path.GetDirectoryName(target);
                if (!string.IsNullOrEmpty(parent) && Directory.Exists(parent))
                {
                    target = parent;
                }
                else
                {
                    MessageBox.Show(
                        this,
                        "Folder cadangan belum dibuat karena tidak ada item registry yang dihapus.",
                        "Folder Backup",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information
                    );
                    return;
                }
            }

            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = "explorer.exe";
                psi.Arguments = "\"" + target + "\"";
                psi.UseShellExecute = true;
                using (Process proc = Process.Start(psi))
                {
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    this,
                    "Gagal membuka Explorer: " + ex.Message,
                    "Folder Backup",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning
                );
            }
        }
    }

    public sealed class MainForm : Form
    {
        private readonly bool _autoLoad;
        private bool _isBusy;
        private bool _isLoadingApps;
        private bool _hasLoadedOnce;
        private ThemePalette _currentPalette;
        private List<AppEntry> _allApps;
        private List<AppEntry> _filteredApps;

        private Label _lblTitle;
        private Label _lblSubtitle;
        private Button _btnRefresh;
        private Button _btnTheme;

        private Label _lblSearch;
        private TextBox _txtSearch;
        private Button _btnClearSearch;
        private Label _lblCount;

        private Panel _pnlErrorBanner;
        private Label _lblErrorBanner;
        private Button _btnCloseError;

        private Panel _listWrapper;
        private Panel _listHost;
        private ThemedListView _listView;
        private Panel _pnlLoading;
        private Label _lblLoadingText;
        private Panel _pnlEmpty;
        private Label _lblEmptyMessage;
        private Button _btnResetEmpty;
        private Button _btnRefreshEmpty;

        private Label _lblDetailName;
        private Label _lblDetailMeta;
        private TextBox _txtDetailLocation;
        private TextBox _txtDetailCommand;
        private ToolTip _toolTip;
        private ProgressBar _progressOperation;
        private Label _lblOperationStatus;
        private Button _btnUninstall;

        internal Button UninstallButton
        {
            get { return _btnUninstall; }
        }

        internal Label DetailNameLabel
        {
            get { return _lblDetailName; }
        }

        internal Label DetailMetaLabel
        {
            get { return _lblDetailMeta; }
        }

        internal ListView AppListView
        {
            get { return _listView; }
        }

        internal Panel LoadingPanel
        {
            get { return _pnlLoading; }
        }

        internal Panel EmptyPanel
        {
            get { return _pnlEmpty; }
        }

        internal Button RefreshEmptyButton
        {
            get { return _btnRefreshEmpty; }
        }

        internal Panel ErrorBannerPanel
        {
            get { return _pnlErrorBanner; }
        }

        public MainForm() : this(true)
        {
        }

        public MainForm(bool autoLoad)
        {
            _autoLoad = autoLoad;
            _currentPalette = Theme.Light;
            _allApps = new List<AppEntry>();
            _filteredApps = new List<AppEntry>();

            InitializeUi();
            Theme.Apply(this, _currentPalette);
            UpdateThemeToggleText();
            UpdateSelectionDetails();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _toolTip != null)
            {
                _toolTip.Dispose();
                _toolTip = null;
            }
            base.Dispose(disposing);
        }

        public static bool MatchesFilter(AppEntry app, string query)
        {
            if (app == null)
            {
                return false;
            }
            if (string.IsNullOrWhiteSpace(query))
            {
                return true;
            }
            string q = query.Trim();
            if (!string.IsNullOrEmpty(app.DisplayName) &&
                app.DisplayName.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }
            if (!string.IsNullOrEmpty(app.Publisher) &&
                app.Publisher.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }
            if (!string.IsNullOrEmpty(app.DisplayVersion) &&
                app.DisplayVersion.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }
            return false;
        }

        public static string GetPrimaryCommand(AppEntry app)
        {
            if (app == null || app.IsOrphan)
            {
                return string.Empty;
            }
            string raw = !string.IsNullOrWhiteSpace(app.QuietUninstallString)
                ? app.QuietUninstallString
                : app.UninstallString;
            return UninstallRunner.ResolveUninstallCommand(raw);
        }

        public static bool ShouldPromptKasperskyAuth(AppEntry app)
        {
            if (app == null || app.IsOrphan)
            {
                return false;
            }
            if (app.Vendor != VendorKind.Kaspersky && app.Vendor != VendorKind.KasperskyAgent)
            {
                return false;
            }
            string cmd = GetPrimaryCommand(app);
            return !string.IsNullOrEmpty(cmd) &&
                   cmd.IndexOf("msiexec", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public static int CountResiduals(ResidualReport report)
        {
            if (report == null)
            {
                return 0;
            }
            int total = 0;
            if (report.Services != null) total += report.Services.Count;
            if (report.Folders != null) total += report.Folders.Count;
            if (report.Files != null) total += report.Files.Count;
            if (report.RegistryKeys != null) total += report.RegistryKeys.Count;
            if (report.RegistryValues != null) total += report.RegistryValues.Count;
            if (report.Shortcuts != null) total += report.Shortcuts.Count;
            return total;
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            ResizeListColumns();
            if (_autoLoad && !_hasLoadedOnce)
            {
                _hasLoadedOnce = true;
                RefreshAppsAsync();
            }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.F))
            {
                if (_txtSearch.Enabled)
                {
                    _txtSearch.Focus();
                    _txtSearch.SelectAll();
                }
                return true;
            }

            if (keyData == Keys.F5)
            {
                if (!_isBusy)
                {
                    RefreshAppsAsync();
                }
                return true;
            }

            if (keyData == Keys.Enter && !_isBusy)
            {
                if (_txtSearch.Focused)
                {
                    if (_listView.Visible && _listView.Items.Count > 0)
                    {
                        _listView.Focus();
                        if (_listView.SelectedItems.Count == 0)
                        {
                            _listView.Items[0].Selected = true;
                            _listView.Items[0].Focused = true;
                            _listView.EnsureVisible(0);
                        }
                        return true;
                    }
                }
                else if (IsActionButtonFocused())
                {
                    return base.ProcessCmdKey(ref msg, keyData);
                }
                else if (_listView.SelectedItems.Count == 1 && _btnUninstall.Enabled)
                {
                    StartSelectedUninstall();
                    return true;
                }
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }

        private bool IsActionButtonFocused()
        {
            return _btnRefresh.Focused ||
                   _btnTheme.Focused ||
                   _btnClearSearch.Focused ||
                   _btnResetEmpty.Focused ||
                   _btnRefreshEmpty.Focused ||
                   _btnCloseError.Focused;
        }

        private void InitializeUi()
        {
            SuspendLayout();

            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.Padding = new Padding(14);
            root.ColumnCount = 1;
            root.RowCount = 5;
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            // Row 0: Header + Theme/Refresh controls
            TableLayoutPanel headerPanel = BuildHeaderPanel();

            // Row 1: Search bar + count
            TableLayoutPanel searchPanel = BuildSearchPanel();

            // Row 2: Error banner (hidden by default)
            _pnlErrorBanner = BuildErrorBanner(root);

            // Row 3: Application list + Loading/Empty state overlays
            _listWrapper = BuildListArea();

            // Row 4: Details + Uninstall & Clean button
            Panel detailsBorder = BuildDetailsPanel();

            root.Controls.Add(headerPanel, 0, 0);
            root.Controls.Add(searchPanel, 0, 1);
            root.Controls.Add(_pnlErrorBanner, 0, 2);
            root.Controls.Add(_listWrapper, 0, 3);
            root.Controls.Add(detailsBorder, 0, 4);

            Controls.Add(root);

            AutoScaleDimensions = new SizeF(96f, 96f);
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = Theme.UiFont;
            MinimumSize = new Size(760, 520);
            ClientSize = new Size(944, 641);
            StartPosition = FormStartPosition.CenterScreen;
            Text = "Cleaner Windows";

            ResumeLayout(false);
            PerformLayout();
        }

        private TableLayoutPanel BuildHeaderPanel()
        {
            TableLayoutPanel header = new TableLayoutPanel();
            header.Dock = DockStyle.Top;
            header.AutoSize = true;
            header.ColumnCount = 2;
            header.RowCount = 1;
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            header.Margin = new Padding(0, 0, 0, 10);

            TableLayoutPanel titleStack = new TableLayoutPanel();
            titleStack.Dock = DockStyle.Fill;
            titleStack.AutoSize = true;
            titleStack.ColumnCount = 1;
            titleStack.RowCount = 2;
            titleStack.Margin = Padding.Empty;

            _lblTitle = new Label();
            _lblTitle.AutoSize = true;
            _lblTitle.Font = Theme.UiHeadingFont;
            _lblTitle.Text = "Cleaner Windows";
            _lblTitle.Margin = new Padding(0, 0, 0, 2);
            Theme.SetRole(_lblTitle, ThemeRole.HeadingText);

            _lblSubtitle = new Label();
            _lblSubtitle.AutoSize = true;
            _lblSubtitle.Text = "Jalankan uninstaller resmi lalu tinjau sisa file, shortcut, service, dan registry sebelum dihapus.";
            _lblSubtitle.Margin = Padding.Empty;
            Theme.SetRole(_lblSubtitle, ThemeRole.MutedText);

            titleStack.Controls.Add(_lblTitle, 0, 0);
            titleStack.Controls.Add(_lblSubtitle, 0, 1);

            FlowLayoutPanel topActions = new FlowLayoutPanel();
            topActions.AutoSize = true;
            topActions.WrapContents = false;
            topActions.FlowDirection = FlowDirection.LeftToRight;
            topActions.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            topActions.Margin = new Padding(12, 0, 0, 0);

            header.SizeChanged += delegate
            {
                int avail = Math.Max(240, header.ClientSize.Width - topActions.Width - 24);
                _lblSubtitle.MaximumSize = new Size(avail, 0);
            };

            _btnRefresh = new Button();
            _btnRefresh.Text = "Muat Ulang (F5)";
            _btnRefresh.AutoSize = true;
            _btnRefresh.MinimumSize = new Size(122, 32);
            _btnRefresh.Padding = new Padding(12, 4, 12, 4);
            _btnRefresh.TabIndex = 1;
            _btnRefresh.Margin = new Padding(0, 0, 8, 0);
            Theme.SetRole(_btnRefresh, ThemeRole.SecondaryButton);
            _btnRefresh.Click += delegate { RefreshAppsAsync(); };

            _btnTheme = new Button();
            _btnTheme.Text = "Mode Gelap";
            _btnTheme.AutoSize = true;
            _btnTheme.MinimumSize = new Size(106, 32);
            _btnTheme.Padding = new Padding(12, 4, 12, 4);
            _btnTheme.TabIndex = 2;
            _btnTheme.Margin = Padding.Empty;
            Theme.SetRole(_btnTheme, ThemeRole.SecondaryButton);
            _btnTheme.Click += delegate { ToggleTheme(); };

            topActions.Controls.Add(_btnRefresh);
            topActions.Controls.Add(_btnTheme);

            header.Controls.Add(titleStack, 0, 0);
            header.Controls.Add(topActions, 1, 0);
            return header;
        }

        private TableLayoutPanel BuildSearchPanel()
        {
            TableLayoutPanel searchPanel = new TableLayoutPanel();
            searchPanel.Dock = DockStyle.Top;
            searchPanel.AutoSize = true;
            searchPanel.ColumnCount = 4;
            searchPanel.RowCount = 1;
            searchPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            searchPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            searchPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            searchPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            searchPanel.Margin = new Padding(0, 0, 0, 10);

            _lblSearch = new Label();
            _lblSearch.AutoSize = true;
            _lblSearch.Anchor = AnchorStyles.Left;
            _lblSearch.Text = "Cari (Ctrl+F):";
            _lblSearch.Margin = new Padding(0, 0, 8, 0);

            _txtSearch = new TextBox();
            _txtSearch.BorderStyle = BorderStyle.None;
            _txtSearch.Font = Theme.UiFont;
            _txtSearch.TabIndex = 0;
            _txtSearch.TextChanged += delegate { ApplyFilter(); };
            _txtSearch.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Down && _listView.Visible && _listView.Items.Count > 0)
                {
                    e.Handled = true;
                    _listView.Focus();
                    if (_listView.SelectedItems.Count == 0)
                    {
                        _listView.Items[0].Selected = true;
                        _listView.Items[0].Focused = true;
                        _listView.EnsureVisible(0);
                    }
                }
            };

            Panel searchBoxWrapper = Theme.WrapWithBorder(_txtSearch, true);
            searchBoxWrapper.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            searchBoxWrapper.Margin = new Padding(0, 0, 8, 0);

            _btnClearSearch = new Button();
            _btnClearSearch.Text = "Reset";
            _btnClearSearch.AutoSize = true;
            _btnClearSearch.MinimumSize = new Size(72, 28);
            _btnClearSearch.Padding = new Padding(10, 3, 10, 3);
            _btnClearSearch.TabIndex = 3;
            _btnClearSearch.Enabled = false;
            _btnClearSearch.Margin = new Padding(0, 0, 12, 0);
            Theme.SetRole(_btnClearSearch, ThemeRole.SecondaryButton);
            _btnClearSearch.Click += delegate { ResetSearch(); };

            _lblCount = new Label();
            _lblCount.AutoSize = true;
            _lblCount.Anchor = AnchorStyles.Right;
            _lblCount.Text = "0 aplikasi";
            _lblCount.Margin = Padding.Empty;
            Theme.SetRole(_lblCount, ThemeRole.MutedText);

            searchPanel.Controls.Add(_lblSearch, 0, 0);
            searchPanel.Controls.Add(searchBoxWrapper, 1, 0);
            searchPanel.Controls.Add(_btnClearSearch, 2, 0);
            searchPanel.Controls.Add(_lblCount, 3, 0);
            return searchPanel;
        }

        private Panel BuildErrorBanner(Control widthHost)
        {
            Panel outer = new Panel();
            outer.Dock = DockStyle.Top;
            outer.AutoSize = true;
            outer.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            outer.Size = new Size(10, 10);
            outer.Padding = new Padding(1);
            outer.Margin = new Padding(0, 0, 0, 10);
            outer.Visible = false;
            Theme.SetRole(outer, ThemeRole.ErrorBanner);

            TableLayoutPanel inner = new TableLayoutPanel();
            inner.Dock = DockStyle.Fill;
            inner.AutoSize = true;
            inner.ColumnCount = 2;
            inner.RowCount = 1;
            inner.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            inner.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            inner.Padding = new Padding(10, 7, 10, 7);

            _lblErrorBanner = new Label();
            _lblErrorBanner.AutoSize = true;
            _lblErrorBanner.UseMnemonic = false;
            _lblErrorBanner.Anchor = AnchorStyles.Left;
            _lblErrorBanner.Margin = new Padding(0, 3, 12, 3);
            Theme.SetRole(_lblErrorBanner, ThemeRole.ErrorText);

            _btnCloseError = new Button();
            _btnCloseError.Text = "Tutup";
            _btnCloseError.AutoSize = true;
            _btnCloseError.MinimumSize = new Size(72, 26);
            _btnCloseError.Padding = new Padding(10, 2, 10, 2);
            _btnCloseError.Anchor = AnchorStyles.Right;
            _btnCloseError.TabIndex = 8;
            Theme.SetRole(_btnCloseError, ThemeRole.SecondaryButton);
            _btnCloseError.Click += delegate { HideErrorBanner(); };

            widthHost.SizeChanged += delegate
            {
                int w = Math.Max(300, widthHost.ClientSize.Width - 150);
                _lblErrorBanner.MaximumSize = new Size(w, 0);
            };

            inner.Controls.Add(_lblErrorBanner, 0, 0);
            inner.Controls.Add(_btnCloseError, 1, 0);
            outer.Controls.Add(inner);
            return outer;
        }

        private Panel BuildListArea()
        {
            _listHost = new Panel();
            _listHost.Dock = DockStyle.Fill;
            Theme.SetRole(_listHost, ThemeRole.Surface);

            _listView = new ThemedListView();
            _listView.Dock = DockStyle.Fill;
            _listView.BorderStyle = BorderStyle.None;
            _listView.View = View.Details;
            _listView.FullRowSelect = true;
            _listView.MultiSelect = false;
            _listView.HideSelection = false;
            _listView.OwnerDraw = true;
            _listView.HeaderStyle = ColumnHeaderStyle.Nonclickable;
            _listView.TabIndex = 4;

            _listView.Columns.Add("Nama Aplikasi", 340);
            _listView.Columns.Add("Versi", 110);
            _listView.Columns.Add("Publisher", 210);
            _listView.Columns.Add("Status", 140);

            _listView.DrawColumnHeader += ListView_DrawColumnHeader;
            _listView.DrawItem += ListView_DrawItem;
            _listView.DrawSubItem += ListView_DrawSubItem;
            _listView.SelectedIndexChanged += delegate { UpdateSelectionDetails(); };
            _listView.ClientSizeChanged += delegate { ResizeListColumns(); };
            _listView.MouseDoubleClick += delegate(object sender, MouseEventArgs e)
            {
                ListViewHitTestInfo hit = _listView.HitTest(e.Location);
                if (hit.Item != null && !_isBusy && _listView.SelectedItems.Count == 1)
                {
                    StartSelectedUninstall();
                }
            };

            _pnlLoading = BuildLoadingOverlay();
            _pnlEmpty = BuildEmptyOverlay();

            _listHost.Controls.Add(_listView);
            _listHost.Controls.Add(_pnlLoading);
            _listHost.Controls.Add(_pnlEmpty);

            Panel wrapper = Theme.WrapWithBorder(_listHost, false);
            wrapper.Dock = DockStyle.Fill;
            wrapper.Margin = new Padding(0, 0, 0, 10);

            _listView.Enter += delegate { wrapper.BackColor = _currentPalette.FocusBorder; };
            _listView.Leave += delegate { wrapper.BackColor = _currentPalette.ControlBorder; };

            return wrapper;
        }

        private Panel BuildLoadingOverlay()
        {
            Panel overlay = new Panel();
            overlay.Dock = DockStyle.Fill;
            overlay.Visible = false;
            Theme.SetRole(overlay, ThemeRole.Surface);

            TableLayoutPanel center = new TableLayoutPanel();
            center.Dock = DockStyle.Fill;
            center.ColumnCount = 1;
            center.RowCount = 4;
            center.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));
            center.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            center.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            center.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));
            Theme.SetRole(center, ThemeRole.Surface);

            ProgressBar bar = new ProgressBar();
            bar.Style = ProgressBarStyle.Marquee;
            bar.MarqueeAnimationSpeed = 28;
            bar.Size = new Size(240, 18);
            bar.Anchor = AnchorStyles.None;
            bar.Margin = new Padding(0, 0, 0, 10);

            _lblLoadingText = new Label();
            _lblLoadingText.AutoSize = true;
            _lblLoadingText.UseMnemonic = false;
            _lblLoadingText.Anchor = AnchorStyles.None;
            _lblLoadingText.Font = Theme.UiSubheadingFont;
            _lblLoadingText.Text = "Memindai aplikasi terpasang...";
            Theme.SetRole(_lblLoadingText, ThemeRole.MutedText);

            center.Controls.Add(bar, 0, 1);
            center.Controls.Add(_lblLoadingText, 0, 2);
            overlay.Controls.Add(center);
            return overlay;
        }

        private Panel BuildEmptyOverlay()
        {
            Panel overlay = new Panel();
            overlay.Dock = DockStyle.Fill;
            overlay.Visible = false;
            Theme.SetRole(overlay, ThemeRole.Surface);

            TableLayoutPanel center = new TableLayoutPanel();
            center.Dock = DockStyle.Fill;
            center.ColumnCount = 1;
            center.RowCount = 4;
            center.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));
            center.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            center.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            center.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));
            Theme.SetRole(center, ThemeRole.Surface);

            _lblEmptyMessage = new Label();
            _lblEmptyMessage.AutoSize = true;
            _lblEmptyMessage.UseMnemonic = false;
            _lblEmptyMessage.Anchor = AnchorStyles.None;
            _lblEmptyMessage.Font = Theme.UiSubheadingFont;
            _lblEmptyMessage.Text = "Tidak ada aplikasi yang cocok dengan pencarian.";
            _lblEmptyMessage.Margin = new Padding(0, 0, 0, 12);

            FlowLayoutPanel emptyActions = new FlowLayoutPanel();
            emptyActions.AutoSize = true;
            emptyActions.Anchor = AnchorStyles.None;
            emptyActions.WrapContents = false;
            Theme.SetRole(emptyActions, ThemeRole.Surface);

            _btnResetEmpty = new Button();
            _btnResetEmpty.Text = "Reset Pencarian";
            _btnResetEmpty.AutoSize = true;
            _btnResetEmpty.MinimumSize = new Size(132, 32);
            _btnResetEmpty.Padding = new Padding(12, 4, 12, 4);
            _btnResetEmpty.TabIndex = 6;
            Theme.SetRole(_btnResetEmpty, ThemeRole.PrimaryButton);
            _btnResetEmpty.Click += delegate { ResetSearch(); };

            _btnRefreshEmpty = new Button();
            _btnRefreshEmpty.Text = "Muat Ulang";
            _btnRefreshEmpty.AutoSize = true;
            _btnRefreshEmpty.MinimumSize = new Size(106, 32);
            _btnRefreshEmpty.Padding = new Padding(12, 4, 12, 4);
            _btnRefreshEmpty.TabIndex = 7;
            _btnRefreshEmpty.Visible = false;
            Theme.SetRole(_btnRefreshEmpty, ThemeRole.SecondaryButton);
            _btnRefreshEmpty.Click += delegate { RefreshAppsAsync(); };

            emptyActions.Controls.Add(_btnResetEmpty);
            emptyActions.Controls.Add(_btnRefreshEmpty);

            center.Controls.Add(_lblEmptyMessage, 0, 1);
            center.Controls.Add(emptyActions, 0, 2);
            overlay.Controls.Add(center);
            return overlay;
        }

        private Panel BuildDetailsPanel()
        {
            _toolTip = new ToolTip();

            Panel border = new Panel();
            border.Dock = DockStyle.Bottom;
            border.AutoSize = true;
            border.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            border.Size = new Size(10, 10);
            border.Padding = new Padding(1);
            border.Margin = Padding.Empty;
            Theme.SetRole(border, ThemeRole.Divider);

            TableLayoutPanel surface = new TableLayoutPanel();
            surface.Dock = DockStyle.Fill;
            surface.AutoSize = true;
            surface.ColumnCount = 1;
            surface.RowCount = 3;
            surface.Padding = new Padding(12, 10, 12, 10);
            Theme.SetRole(surface, ThemeRole.Surface);

            TableLayoutPanel topMeta = new TableLayoutPanel();
            topMeta.Dock = DockStyle.Top;
            topMeta.AutoSize = true;
            topMeta.ColumnCount = 2;
            topMeta.RowCount = 1;
            topMeta.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 65f));
            topMeta.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 35f));
            topMeta.Margin = new Padding(0, 0, 0, 6);
            Theme.SetRole(topMeta, ThemeRole.Surface);

            _lblDetailName = new Label();
            _lblDetailName.AutoSize = false;
            _lblDetailName.Dock = DockStyle.Fill;
            _lblDetailName.AutoEllipsis = true;
            _lblDetailName.UseMnemonic = false;
            _lblDetailName.Font = Theme.UiSubheadingFont;
            _lblDetailName.TextAlign = ContentAlignment.MiddleLeft;
            _lblDetailName.MinimumSize = new Size(0, Math.Max(20, _lblDetailName.PreferredHeight));
            _lblDetailName.Height = _lblDetailName.MinimumSize.Height;
            _lblDetailName.Text = "Belum ada aplikasi dipilih";

            _lblDetailMeta = new Label();
            _lblDetailMeta.AutoSize = false;
            _lblDetailMeta.Dock = DockStyle.Fill;
            _lblDetailMeta.AutoEllipsis = true;
            _lblDetailMeta.UseMnemonic = false;
            _lblDetailMeta.TextAlign = ContentAlignment.MiddleRight;
            _lblDetailMeta.MinimumSize = new Size(0, Math.Max(20, _lblDetailMeta.PreferredHeight));
            _lblDetailMeta.Height = _lblDetailMeta.MinimumSize.Height;
            _lblDetailMeta.Text = string.Empty;
            Theme.SetRole(_lblDetailMeta, ThemeRole.MutedText);

            topMeta.Controls.Add(_lblDetailName, 0, 0);
            topMeta.Controls.Add(_lblDetailMeta, 1, 0);

            TableLayoutPanel pathsGrid = new TableLayoutPanel();
            pathsGrid.Dock = DockStyle.Top;
            pathsGrid.AutoSize = true;
            pathsGrid.ColumnCount = 2;
            pathsGrid.RowCount = 2;
            pathsGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            pathsGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            pathsGrid.Margin = new Padding(0, 0, 0, 8);
            Theme.SetRole(pathsGrid, ThemeRole.Surface);

            Label lblLocKey = new Label();
            lblLocKey.AutoSize = true;
            lblLocKey.Text = "Lokasi:";
            lblLocKey.Margin = new Padding(0, 1, 8, 3);
            Theme.SetRole(lblLocKey, ThemeRole.MutedText);

            _txtDetailLocation = new TextBox();
            _txtDetailLocation.ReadOnly = true;
            _txtDetailLocation.BorderStyle = BorderStyle.None;
            _txtDetailLocation.Font = Theme.MonoFont;
            _txtDetailLocation.Dock = DockStyle.Top;
            _txtDetailLocation.TabStop = false;
            _txtDetailLocation.Margin = new Padding(0, 1, 0, 3);
            Theme.SetRole(_txtDetailLocation, ThemeRole.MonoReadOnly);

            Label lblCmdKey = new Label();
            lblCmdKey.AutoSize = true;
            lblCmdKey.Text = "Perintah:";
            lblCmdKey.Margin = new Padding(0, 1, 8, 0);
            Theme.SetRole(lblCmdKey, ThemeRole.MutedText);

            _txtDetailCommand = new TextBox();
            _txtDetailCommand.ReadOnly = true;
            _txtDetailCommand.BorderStyle = BorderStyle.None;
            _txtDetailCommand.Font = Theme.MonoFont;
            _txtDetailCommand.Dock = DockStyle.Top;
            _txtDetailCommand.TabStop = false;
            _txtDetailCommand.Margin = Padding.Empty;
            Theme.SetRole(_txtDetailCommand, ThemeRole.MonoReadOnly);

            pathsGrid.Controls.Add(lblLocKey, 0, 0);
            pathsGrid.Controls.Add(_txtDetailLocation, 1, 0);
            pathsGrid.Controls.Add(lblCmdKey, 0, 1);
            pathsGrid.Controls.Add(_txtDetailCommand, 1, 1);

            TableLayoutPanel actionRow = new TableLayoutPanel();
            actionRow.Dock = DockStyle.Top;
            actionRow.AutoSize = true;
            actionRow.ColumnCount = 3;
            actionRow.RowCount = 1;
            actionRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            actionRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            actionRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            actionRow.Margin = Padding.Empty;
            Theme.SetRole(actionRow, ThemeRole.Surface);

            _progressOperation = new ProgressBar();
            _progressOperation.Style = ProgressBarStyle.Marquee;
            _progressOperation.MarqueeAnimationSpeed = 28;
            _progressOperation.Size = new Size(140, 16);
            _progressOperation.Anchor = AnchorStyles.Left;
            _progressOperation.Visible = false;
            _progressOperation.Margin = new Padding(0, 0, 10, 0);

            _lblOperationStatus = new Label();
            _lblOperationStatus.AutoSize = true;
            _lblOperationStatus.UseMnemonic = false;
            _lblOperationStatus.Anchor = AnchorStyles.Left;
            _lblOperationStatus.Text = "Siap.";
            Theme.SetRole(_lblOperationStatus, ThemeRole.MutedText);

            _btnUninstall = new Button();
            _btnUninstall.Text = "Uninstall & Clean";
            _btnUninstall.UseMnemonic = false;
            _btnUninstall.AutoSize = true;
            _btnUninstall.MinimumSize = new Size(156, 36);
            _btnUninstall.Padding = new Padding(16, 6, 16, 6);
            _btnUninstall.Font = Theme.UiBoldFont;
            _btnUninstall.Enabled = false;
            _btnUninstall.TabIndex = 5;
            _btnUninstall.Margin = Padding.Empty;
            Theme.SetRole(_btnUninstall, ThemeRole.PrimaryButton);
            _btnUninstall.Click += delegate { StartSelectedUninstall(); };

            actionRow.Controls.Add(_progressOperation, 0, 0);
            actionRow.Controls.Add(_lblOperationStatus, 1, 0);
            actionRow.Controls.Add(_btnUninstall, 2, 0);

            surface.Controls.Add(topMeta, 0, 0);
            surface.Controls.Add(pathsGrid, 0, 1);
            surface.Controls.Add(actionRow, 0, 2);

            border.Controls.Add(surface);
            return border;
        }

        private void ToggleTheme()
        {
            _currentPalette = _currentPalette.IsDark ? Theme.Light : Theme.Dark;
            Theme.Apply(this, _currentPalette);
            UpdateThemeToggleText();
            Invalidate(true);
        }

        private void UpdateThemeToggleText()
        {
            _btnTheme.Text = _currentPalette.IsDark ? "Mode Terang" : "Mode Gelap";
        }

        private void ResetSearch()
        {
            _txtSearch.Text = string.Empty;
            _txtSearch.Focus();
        }

        private void ShowErrorBanner(string message)
        {
            _lblErrorBanner.Text = message ?? string.Empty;
            _pnlErrorBanner.Visible = !string.IsNullOrWhiteSpace(message);
        }

        private void HideErrorBanner()
        {
            _pnlErrorBanner.Visible = false;
            _lblErrorBanner.Text = string.Empty;
        }

        private void SetStatusText(string text)
        {
            _lblOperationStatus.Text = text ?? string.Empty;
        }

        private void SetBusyState(bool busy, string statusText, bool showListLoading = false)
        {
            _isBusy = busy;
            UseWaitCursor = busy;
            _progressOperation.Visible = busy && !showListLoading;
            _lblOperationStatus.Text = statusText ?? (busy ? "Memproses..." : "Siap.");

            _txtSearch.Enabled = !busy;
            _btnRefresh.Enabled = !busy;
            _btnTheme.Enabled = !busy;
            _btnClearSearch.Enabled = !busy && _txtSearch.Text.Length > 0;
            _listView.Enabled = !busy;

            if (showListLoading)
            {
                _lblLoadingText.Text = statusText ?? "Memindai aplikasi terpasang...";
                _pnlLoading.Visible = true;
                _pnlEmpty.Visible = false;
                _listView.Visible = false;
            }
            else if (!busy)
            {
                _pnlLoading.Visible = false;
            }

            UpdateActionButtonState();
        }

        private void UpdateActionButtonState()
        {
            _btnUninstall.Enabled = !_isBusy && _listView.Visible && _listView.SelectedItems.Count == 1;
        }

        internal void BeginListLoading(bool preserveErrorBanner = false)
        {
            if (!preserveErrorBanner)
            {
                HideErrorBanner();
            }
            _isLoadingApps = true;
            SetBusyState(true, "Memindai aplikasi terpasang...", true);
        }

        internal void CompleteRefreshApps(List<AppEntry> scanned, Exception scanError)
        {
            _isLoadingApps = false;
            if (scanError != null)
            {
                _allApps = new List<AppEntry>();
                SetBusyState(false, "Gagal memindai daftar aplikasi.");
                ApplyFilter();
                ShowErrorBanner("Gagal memindai aplikasi terpasang: " + scanError.Message);
                return;
            }

            _allApps = scanned ?? new List<AppEntry>();
            SetBusyState(false, "Siap. Ditemukan " + _allApps.Count + " aplikasi.");
            ApplyFilter();
        }

        private void RefreshAppsAsync(bool preserveErrorBanner = false)
        {
            if (_isBusy)
            {
                return;
            }

            BeginListLoading(preserveErrorBanner);

            Task.Run(delegate
            {
                List<AppEntry> scanned = null;
                Exception scanError = null;
                try
                {
                    scanned = AppScanner.GetInstalledApps();
                }
                catch (Exception ex)
                {
                    scanError = ex;
                }

                RunOnUiThread(delegate
                {
                    CompleteRefreshApps(scanned, scanError);
                });
            });
        }

        private void ApplyFilter()
        {
            string query = _txtSearch.Text ?? string.Empty;
            _btnClearSearch.Enabled = !_isBusy && query.Length > 0;

            _filteredApps = new List<AppEntry>();
            foreach (AppEntry app in _allApps)
            {
                if (MatchesFilter(app, query))
                {
                    _filteredApps.Add(app);
                }
            }

            _listView.BeginUpdate();
            try
            {
                _listView.Items.Clear();
                foreach (AppEntry app in _filteredApps)
                {
                    string version = string.IsNullOrWhiteSpace(app.DisplayVersion) ? "-" : app.DisplayVersion;
                    string publisher = string.IsNullOrWhiteSpace(app.Publisher) ? "-" : app.Publisher;
                    string status = app.IsOrphan ? "Sisa Terdeteksi" : "Terpasang";

                    ListViewItem lvi = new ListViewItem(app.DisplayName);
                    lvi.SubItems.Add(version);
                    lvi.SubItems.Add(publisher);
                    lvi.SubItems.Add(status);
                    lvi.Tag = app;
                    _listView.Items.Add(lvi);
                }
            }
            finally
            {
                _listView.EndUpdate();
            }

            if (string.IsNullOrWhiteSpace(query))
            {
                _lblCount.Text = _allApps.Count + " aplikasi";
            }
            else
            {
                _lblCount.Text = _filteredApps.Count + " dari " + _allApps.Count + " aplikasi";
            }

            if (_isLoadingApps)
            {
                return;
            }

            if (_filteredApps.Count == 0)
            {
                _listView.Visible = false;
                _pnlEmpty.Visible = true;

                if (_allApps.Count > 0)
                {
                    _lblEmptyMessage.Text = "Tidak ada aplikasi yang cocok dengan pencarian.";
                    _btnResetEmpty.Visible = true;
                    _btnRefreshEmpty.Visible = false;
                }
                else
                {
                    _lblEmptyMessage.Text = "Tidak ada aplikasi terpasang yang ditemukan.";
                    _btnResetEmpty.Visible = false;
                    _btnRefreshEmpty.Visible = true;
                }
            }
            else
            {
                _pnlEmpty.Visible = false;
                _listView.Visible = true;
                if (_listView.SelectedItems.Count == 0 && _listView.Items.Count > 0)
                {
                    _listView.Items[0].Selected = true;
                    _listView.Items[0].Focused = true;
                }
            }

            ResizeListColumns();
            UpdateSelectionDetails();
        }

        private void UpdateSelectionDetails()
        {
            UpdateActionButtonState();

            if (_listView.SelectedItems.Count != 1)
            {
                _lblDetailName.Text = "Belum ada aplikasi dipilih";
                _lblDetailMeta.Text = string.Empty;
                _txtDetailLocation.Text = "-";
                _txtDetailCommand.Text = "-";
                if (_toolTip != null)
                {
                    _toolTip.SetToolTip(_lblDetailName, string.Empty);
                    _toolTip.SetToolTip(_lblDetailMeta, string.Empty);
                    _toolTip.SetToolTip(_txtDetailLocation, string.Empty);
                    _toolTip.SetToolTip(_txtDetailCommand, string.Empty);
                }
                return;
            }

            AppEntry app = _listView.SelectedItems[0].Tag as AppEntry;
            if (app == null)
            {
                return;
            }

            _lblDetailName.Text = app.DisplayName;

            string sizeText = app.EstimatedSizeKB > 0
                ? string.Format("{0:N1} MB", app.EstimatedSizeKB / 1024.0)
                : "-";
            string pubText = string.IsNullOrWhiteSpace(app.Publisher) ? "-" : app.Publisher;
            _lblDetailMeta.Text = "Publisher: " + pubText + "  |  Ukuran: " + sizeText;

            _txtDetailLocation.Text = string.IsNullOrWhiteSpace(app.InstallLocation) ? "-" : app.InstallLocation;

            if (app.IsOrphan)
            {
                _txtDetailCommand.Text = "(Sisa terdeteksi tanpa uninstaller resmi; langsung pindai residual)";
            }
            else
            {
                string cmd = GetPrimaryCommand(app);
                _txtDetailCommand.Text = string.IsNullOrWhiteSpace(cmd) ? "-" : cmd;
            }

            if (_toolTip != null)
            {
                _toolTip.SetToolTip(_lblDetailName, _lblDetailName.Text);
                _toolTip.SetToolTip(_lblDetailMeta, _lblDetailMeta.Text);
                _toolTip.SetToolTip(_txtDetailLocation, _txtDetailLocation.Text);
                _toolTip.SetToolTip(_txtDetailCommand, _txtDetailCommand.Text);
            }
        }

        private void ResizeListColumns()
        {
            if (_listView == null || _listView.Columns.Count < 4)
            {
                return;
            }

            int totalWidth = _listView.ClientSize.Width - 4;
            if (totalWidth <= 0)
            {
                return;
            }

            int wVer = Math.Max(75, (int)(totalWidth * 0.13));
            int wStatus = Math.Max(105, (int)(totalWidth * 0.18));
            int wPub = Math.Max(130, (int)(totalWidth * 0.27));
            int wName = Math.Max(140, totalWidth - wVer - wStatus - wPub);

            _listView.Columns[0].Width = wName;
            _listView.Columns[1].Width = wVer;
            _listView.Columns[2].Width = wPub;
            _listView.Columns[3].Width = wStatus;
        }

        private void ListView_DrawColumnHeader(object sender, DrawListViewColumnHeaderEventArgs e)
        {
            using (SolidBrush bg = new SolidBrush(_currentPalette.SurfaceAlt))
            {
                e.Graphics.FillRectangle(bg, e.Bounds);
            }

            using (Pen borderPen = new Pen(_currentPalette.Border))
            {
                e.Graphics.DrawLine(borderPen, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
                e.Graphics.DrawLine(borderPen, e.Bounds.Right - 1, e.Bounds.Top + 3, e.Bounds.Right - 1, e.Bounds.Bottom - 4);
            }

            Rectangle textRect = new Rectangle(e.Bounds.X + 8, e.Bounds.Y, Math.Max(0, e.Bounds.Width - 14), e.Bounds.Height);
            TextRenderer.DrawText(
                e.Graphics,
                e.Header.Text,
                Theme.UiBoldFont,
                textRect,
                _currentPalette.Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix
            );
        }

        private void ListView_DrawItem(object sender, DrawListViewItemEventArgs e)
        {
            // SubItem drawing handles cell background, text, and selection focus cue.
        }

        private void ListView_DrawSubItem(object sender, DrawListViewSubItemEventArgs e)
        {
            AppEntry app = e.Item.Tag as AppEntry;
            bool isSelected = e.Item.Selected;

            Color backColor = isSelected
                ? _currentPalette.SelectionBackground
                : ((e.ItemIndex % 2 == 1) ? _currentPalette.Background : _currentPalette.Surface);

            Color foreColor;
            if (isSelected)
            {
                foreColor = _currentPalette.SelectionText;
            }
            else if (e.ColumnIndex == 3 && app != null && app.IsOrphan)
            {
                foreColor = _currentPalette.OrphanText;
            }
            else if (e.ColumnIndex >= 1)
            {
                foreColor = _currentPalette.MutedText;
            }
            else
            {
                foreColor = _currentPalette.Text;
            }

            using (SolidBrush bg = new SolidBrush(backColor))
            {
                e.Graphics.FillRectangle(bg, e.Bounds);
            }

            using (Pen rowBorder = new Pen(_currentPalette.Border))
            {
                e.Graphics.DrawLine(rowBorder, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
            }

            Font textFont = (e.ColumnIndex == 3 && app != null && app.IsOrphan) ? Theme.UiBoldFont : Theme.UiFont;
            Rectangle textRect = new Rectangle(e.Bounds.X + 8, e.Bounds.Y, Math.Max(0, e.Bounds.Width - 14), e.Bounds.Height);

            TextRenderer.DrawText(
                e.Graphics,
                e.SubItem.Text,
                textFont,
                textRect,
                foreColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix
            );

            if (e.ColumnIndex == 0 && isSelected && _listView.Focused)
            {
                Rectangle focusRect = new Rectangle(e.Bounds.X + 1, e.Bounds.Y + 1, Math.Max(0, e.Bounds.Width - 2), Math.Max(0, e.Bounds.Height - 3));
                ControlPaint.DrawFocusRectangle(e.Graphics, focusRect, foreColor, backColor);
            }
        }

        private void StartSelectedUninstall()
        {
            if (_isBusy || _listView.SelectedItems.Count != 1)
            {
                return;
            }

            AppEntry app = _listView.SelectedItems[0].Tag as AppEntry;
            if (app == null)
            {
                return;
            }

            HideErrorBanner();

            string klLogin = string.Empty;
            string klPassword = string.Empty;

            if (ShouldPromptKasperskyAuth(app))
            {
                using (KasperskyAuthDialog authDlg = new KasperskyAuthDialog(app.DisplayName, _currentPalette))
                {
                    if (authDlg.ShowDialog(this) != DialogResult.OK)
                    {
                        SetStatusText("Uninstall dibatalkan.");
                        return;
                    }
                    klLogin = authDlg.KasperskyLogin;
                    klPassword = authDlg.KasperskyPassword;
                }
            }
            else
            {
                string confirmMsg = app.IsOrphan
                    ? ("Aplikasi: " + app.DisplayName +
                       "\n\nEntri ini terdeteksi sebagai sisa instalasi tanpa uninstaller resmi. Pemindaian akan mencari sisa direktori, file, shortcut, service, dan registry untuk Anda tinjau sebelum dihapus.\n\nLanjutkan pemindaian sisa?")
                    : ("Aplikasi: " + app.DisplayName +
                       "\n\nLangkah yang akan dijalankan:\n1. Menjalankan uninstaller resmi aplikasi.\n2. Memindai sisa file, shortcut, service, dan registry.\n3. Menampilkan pratinjau checkbox sebelum item sisa dihapus.\n\nLanjutkan proses uninstall?");

                DialogResult confirm = MessageBox.Show(
                    this,
                    confirmMsg,
                    "Konfirmasi Uninstall & Clean",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question
                );
                if (confirm != DialogResult.Yes)
                {
                    return;
                }
            }

            RunUninstallAndScanAsync(app, klLogin, klPassword);
        }

        private void RunUninstallAndScanAsync(AppEntry app, string klLogin, string klPassword)
        {
            string busyMsg = app.IsOrphan
                ? ("Memindai sisa aplikasi untuk " + app.DisplayName + "...")
                : ("Menjalankan uninstaller resmi untuk " + app.DisplayName + "...");
            SetBusyState(true, busyMsg);

            Task.Run(delegate
            {
                int exitCode = 0;
                Exception uninstError = null;
                try
                {
                    if (!app.IsOrphan)
                    {
                        exitCode = UninstallRunner.RunUninstaller(app, klLogin, klPassword);
                    }
                }
                catch (Exception ex)
                {
                    uninstError = ex;
                }

                RunOnUiThread(delegate
                {
                    if (uninstError != null)
                    {
                        SetBusyState(false, "Gagal menjalankan uninstaller.");
                        ShowErrorBanner("Gagal menjalankan uninstaller untuk " + app.DisplayName + ": " + uninstError.Message);
                        MessageBox.Show(
                            this,
                            "Uninstaller gagal dijalankan.\n\nDetail: " + uninstError.Message,
                            "Kesalahan Uninstaller",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Error
                        );
                        return;
                    }

                    ResidualPolicy policy = UninstallRunner.GetResidualPolicy(exitCode, app.IsOrphan);
                    if (policy == ResidualPolicy.AbortScan)
                    {
                        SetBusyState(false, "Uninstall dibatalkan oleh pengguna (kode 1602).");
                        ShowErrorBanner("Proses uninstall untuk " + app.DisplayName + " dibatalkan oleh pengguna (kode 1602). Pemindaian sisa dibatalkan.");
                        return;
                    }

                    if (policy == ResidualPolicy.WarnAndUnchecked)
                    {
                        SetBusyState(false, "Uninstaller keluar dengan kode " + exitCode + ".");
                        string hint = UninstallRunner.GetExitCodeHint(app.Vendor, exitCode);
                        string bannerMsg = "Uninstaller untuk " + app.DisplayName + " keluar dengan kode " + exitCode + ".";
                        if (!string.IsNullOrEmpty(hint))
                        {
                            bannerMsg += " " + hint;
                        }
                        ShowErrorBanner(bannerMsg);

                        string promptText = "Uninstaller resmi selesai dengan kode " + exitCode + ".";
                        if (!string.IsNullOrEmpty(hint))
                        {
                            promptText += "\n\n" + hint;
                        }
                        promptText += "\n\nTetap pindai sisa aplikasi untuk diperiksa secara manual? (Semua item akan berstatus tidak dicentang demi keamanan.)";

                        DialogResult proceed = MessageBox.Show(
                            this,
                            promptText,
                            "Uninstaller Gagal (Kode " + exitCode + ")",
                            MessageBoxButtons.YesNo,
                            MessageBoxIcon.Warning
                        );
                        if (proceed != DialogResult.Yes)
                        {
                            RefreshAppsAsync(true);
                            return;
                        }
                    }

                    ScanResidualsAndPromptAsync(app, policy, exitCode);
                });
            });
        }

        private void ScanResidualsAndPromptAsync(AppEntry app, ResidualPolicy policy, int exitCode)
        {
            SetBusyState(true, "Memindai sisa file, service, shortcut, dan registry untuk " + app.DisplayName + "...");

            Task.Run(delegate
            {
                ResidualReport report = null;
                Exception scanError = null;
                try
                {
                    report = ResidualScanner.FindResiduals(app);
                }
                catch (Exception ex)
                {
                    scanError = ex;
                }

                RunOnUiThread(delegate
                {
                    if (scanError != null)
                    {
                        SetBusyState(false, "Pemindaian sisa gagal.");
                        ShowErrorBanner("Gagal memindai sisa aplikasi: " + scanError.Message);
                        RefreshAppsAsync(true);
                        return;
                    }

                    SetBusyState(false, "Pemindaian sisa selesai.");

                    if (CountResiduals(report) == 0)
                    {
                        string noResMsg = "Tidak ditemukan sisa file, shortcut, service, atau registry untuk " + app.DisplayName + ".";
                        if (!app.IsOrphan && (exitCode == 3010 || exitCode == 1641))
                        {
                            string hint = UninstallRunner.GetExitCodeHint(app.Vendor, exitCode);
                            if (!string.IsNullOrEmpty(hint))
                            {
                                noResMsg += "\n\n" + hint;
                            }
                        }
                        MessageBox.Show(
                            this,
                            noResMsg,
                            "Selesai",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Information
                        );
                        RefreshAppsAsync();
                        return;
                    }

                    using (ResidualDialog resDlg = new ResidualDialog(app, report, policy, exitCode, _currentPalette))
                    {
                        if (resDlg.ShowDialog(this) != DialogResult.OK)
                        {
                            SetStatusText("Pembersihan sisa dilewati.");
                            RefreshAppsAsync();
                            return;
                        }

                        ResidualReport selected = resDlg.SelectedReport;
                        if (CountResiduals(selected) == 0)
                        {
                            SetStatusText("Tidak ada item yang dipilih untuk dihapus.");
                            RefreshAppsAsync();
                            return;
                        }

                        ExecuteCleanupAsync(app, selected, resDlg.PermanentDelete, exitCode);
                    }
                });
            });
        }

        private void ExecuteCleanupAsync(AppEntry app, ResidualReport selected, bool permanentDelete, int exitCode)
        {
            SetBusyState(true, "Membersihkan item terpilih dan mencadangkan registry...");

            Task.Run(delegate
            {
                CleanupResult cleanupResult = null;
                Exception cleanError = null;
                try
                {
                    cleanupResult = CleanerExecutor.ExecuteCleanup(app, selected, permanentDelete);
                }
                catch (Exception ex)
                {
                    cleanError = ex;
                }

                RunOnUiThread(delegate
                {
                    if (cleanError != null)
                    {
                        SetBusyState(false, "Pembersihan gagal.");
                        ShowErrorBanner("Terjadi kesalahan saat membersihkan item: " + cleanError.Message);
                        MessageBox.Show(
                            this,
                            "Pembersihan gagal dijalankan.\n\nDetail: " + cleanError.Message,
                            "Kesalahan Pembersihan",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Error
                        );
                        RefreshAppsAsync(true);
                        return;
                    }

                    SetBusyState(false, "Pembersihan selesai.");
                    bool hasFailures = cleanupResult != null && cleanupResult.Failures.Count > 0;
                    if (hasFailures)
                    {
                        ShowErrorBanner("Pembersihan selesai dengan " + cleanupResult.Failures.Count + " item gagal dihapus. Periksa detail ringkasan.");
                    }

                    using (CleanupSummaryDialog summaryDlg = new CleanupSummaryDialog(app, cleanupResult, exitCode, _currentPalette))
                    {
                        summaryDlg.ShowDialog(this);
                    }

                    RefreshAppsAsync(hasFailures);
                });
            });
        }

        private void RunOnUiThread(Action action)
        {
            if (IsDisposed || !IsHandleCreated)
            {
                return;
            }
            if (InvokeRequired)
            {
                try
                {
                    Invoke(action);
                }
                catch (ObjectDisposedException)
                {
                }
                catch (InvalidOperationException)
                {
                }
            }
            else
            {
                action();
            }
        }
    }
}
