using System.Windows.Forms;

namespace OfdPipe.Gui
{
    public partial class MainForm
    {
        private System.ComponentModel.IContainer _components;

        private Button _btnAddFiles;
        private Button _btnAddFolder;
        private Button _btnRemove;
        private Button _btnClear;

        private RadioButton _radSidecar;
        private RadioButton _radFlatten;
        private TextBox _txtFlatten;
        private Button _btnBrowse;
        private CheckBox _chkSkip;

        private Button _btnStart;
        private Button _btnCancel;
        private Button _btnRetry;
        private Label _lblVersion;

        private DataGridView _grid;
        private ContextMenuStrip _gridMenu;

        private Label _lblErrorTitle;
        private TextBox _txtError;
        private Label _lblWarnSummary;
        private Label _lblFontsTitle;
        private Label _lblFonts;

        private Label _lblFooter;
        private ProgressBar _progress;

        protected override void Dispose(bool disposing)
        {
            if (disposing && (_components != null))
            {
                _components.Dispose();
            }
            base.Dispose(disposing);
        }

        private void InitializeComponent()
        {
            _components = new System.ComponentModel.Container();

            var root = new TableLayoutPanel();
            var toolbar = new FlowLayoutPanel();
            var outRow = new FlowLayoutPanel();
            var runRow = new FlowLayoutPanel();
            var footer = new TableLayoutPanel();
            _gridMenu = new ContextMenuStrip(_components);

            // ——— 工具栏 ———
            _btnAddFiles = new Button { Text = "添加文件", AutoSize = false, Size = new System.Drawing.Size(90, 28) };
            _btnAddFolder = new Button { Text = "添加文件夹", AutoSize = false, Size = new System.Drawing.Size(105, 28) };
            _btnRemove = new Button { Text = "移除", AutoSize = false, Size = new System.Drawing.Size(60, 28) };
            _btnClear = new Button { Text = "清空", AutoSize = false, Size = new System.Drawing.Size(60, 28) };
            _btnAddFiles.Click += OnAddFilesClick;
            _btnAddFolder.Click += OnAddFolderClick;
            _btnRemove.Click += OnRemoveClick;
            _btnClear.Click += OnClearClick;

            toolbar.Dock = DockStyle.Fill;
            toolbar.FlowDirection = FlowDirection.LeftToRight;
            toolbar.Padding = new Padding(6, 4, 6, 2);
            toolbar.Controls.Add(_btnAddFiles);
            toolbar.Controls.Add(_btnAddFolder);
            toolbar.Controls.Add(_btnRemove);
            toolbar.Controls.Add(_btnClear);

            // ——— 输出策略行 ———
            _radSidecar = new RadioButton { Text = "与源文件同目录", AutoSize = true, Checked = true, Margin = new Padding(6, 6, 18, 6) };
            _radFlatten = new RadioButton { Text = "指定目录", AutoSize = true, Margin = new Padding(0, 6, 4, 6) };
            _txtFlatten = new TextBox { Width = 320, Margin = new Padding(0, 6, 4, 6), AutoSize = false, Height = 24 };
            _btnBrowse = new Button { Text = "浏览…", AutoSize = false, Size = new System.Drawing.Size(70, 26), Margin = new Padding(0, 5, 18, 5) };
            _chkSkip = new CheckBox { Text = "跳过已存在 PDF", AutoSize = true, Margin = new Padding(0, 6, 6, 6) };

            _radSidecar.CheckedChanged += (s, e) => UpdateCommands();
            _radFlatten.CheckedChanged += (s, e) => UpdateCommands();
            _txtFlatten.TextChanged += (s, e) => UpdateCommands();
            _btnBrowse.Click += OnBrowseClick;

            outRow.Dock = DockStyle.Fill;
            outRow.FlowDirection = FlowDirection.LeftToRight;
            outRow.Padding = new Padding(6, 4, 6, 2);
            outRow.Controls.Add(_radSidecar);
            outRow.Controls.Add(_radFlatten);
            outRow.Controls.Add(_txtFlatten);
            outRow.Controls.Add(_btnBrowse);
            outRow.Controls.Add(_chkSkip);

            // ——— 运行行 ———
            _btnStart = new Button { Text = "开始", AutoSize = false, Size = new System.Drawing.Size(90, 30) };
            _btnCancel = new Button { Text = "取消", AutoSize = false, Size = new System.Drawing.Size(90, 30) };
            _btnRetry = new Button { Text = "重试失败", AutoSize = false, Size = new System.Drawing.Size(90, 30) };
            _btnStart.Click += OnStartClick;
            _btnCancel.Click += OnCancelClick;
            _btnRetry.Click += OnRetryClick;

            _lblVersion = new Label { Text = "", AutoSize = true, Anchor = AnchorStyles.Right, Margin = new Padding(30, 10, 6, 6) };

            runRow.Dock = DockStyle.Fill;
            runRow.FlowDirection = FlowDirection.LeftToRight;
            runRow.Padding = new Padding(6, 4, 6, 4);
            runRow.Controls.Add(_btnStart);
            runRow.Controls.Add(_btnCancel);
            runRow.Controls.Add(_btnRetry);
            runRow.Controls.Add(_lblVersion);

            // ——— 网格 ———
            _grid = new DataGridView
            {
                Dock = DockStyle.Fill,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                ReadOnly = true
            };
            _grid.ContextMenuStrip = _gridMenu;
            ConfigureContextMenu();

            // ——— 详情（Dock=Top 逆序添加：先加最底层的字体区） ———
            _lblErrorTitle = new Label { Text = "错误 / 消息", AutoSize = true, Dock = DockStyle.Top, Margin = new Padding(6, 6, 0, 2) };
            _txtError = new TextBox
            {
                Font = new System.Drawing.Font("Consolas", 9F),
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Both,
                Dock = DockStyle.Top,
                Height = 64,
                WordWrap = false
            };
            _lblWarnSummary = new Label { AutoSize = true, Dock = DockStyle.Top, Margin = new Padding(6, 6, 0, 2) };
            _lblFontsTitle = new Label { Text = "字体", AutoSize = true, Dock = DockStyle.Top, Margin = new Padding(6, 4, 0, 2) };
            _lblFonts = new Label { AutoSize = true, Dock = DockStyle.Top, Margin = new Padding(6, 0, 0, 2) };

            var detailPanel = new Panel { Dock = DockStyle.Fill };
            // 逆序：先加字体区（最下面），最后加错误标题（最上面）
            detailPanel.Controls.Add(_lblFonts);
            detailPanel.Controls.Add(_lblFontsTitle);
            detailPanel.Controls.Add(_lblWarnSummary);
            detailPanel.Controls.Add(_txtError);
            detailPanel.Controls.Add(_lblErrorTitle);

            // ——— 页脚 ———
            _lblFooter = new Label { AutoSize = true, Text = "", Margin = new Padding(6, 6, 6, 2) };
            _progress = new ProgressBar { Height = 16, Minimum = 0, Maximum = 1, Value = 0 };
            footer.Dock = DockStyle.Fill;
            footer.AutoSize = true;
            footer.ColumnCount = 2;
            footer.RowCount = 1;
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 220F));
            footer.Controls.Add(_lblFooter, 0, 0);
            footer.Controls.Add(_progress, 1, 0);

            // ——— 根布局 ———
            root.Dock = DockStyle.Fill;
            root.ColumnCount = 1;
            root.RowCount = 6;
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 44F));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 34F));
            root.Controls.Add(toolbar, 0, 0);
            root.Controls.Add(outRow, 0, 1);
            root.Controls.Add(runRow, 0, 2);
            root.Controls.Add(_grid, 0, 3);
            root.Controls.Add(detailPanel, 0, 4);
            root.Controls.Add(footer, 0, 5);

            Controls.Add(root);

            AutoScaleDimensions = new System.Drawing.SizeF(7F, 17F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new System.Drawing.Size(980, 620);
            StartPosition = FormStartPosition.CenterScreen;
            MinimumSize = new System.Drawing.Size(720, 480);
            Text = "OfdPipe GUI — OFD 批量转 PDF";
        }
    }
}
