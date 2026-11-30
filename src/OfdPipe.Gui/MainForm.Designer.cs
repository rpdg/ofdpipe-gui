using System;
using System.Drawing;
using System.Windows.Forms;

namespace OfdPipe.Gui
{
    public partial class MainForm
    {
        private System.ComponentModel.IContainer _components;
        private ToolTip _toolTip;

        private Button _btnAddFiles;
        private Button _btnAddFolder;
        private Button _btnRemove;
        private Button _btnClear;

        private Label _lblOutputMode;
        private RadioButton _radSidecar;
        private RadioButton _radFlatten;
        private TextBox _txtFlatten;
        private Button _btnBrowse;
        private CheckBox _chkSkip;

        private Button _btnStart;
        private Button _btnCancel;
        private Button _btnRetry;
        private Label _lblVersion;

        private SplitContainer _splitMain;
        private DataGridView _grid;
        private ContextMenuStrip _gridMenu;

        private TableLayoutPanel _detailLayout;
        private Label _lblErrorTitle;
        private TextBox _txtError;
        private Label _lblWarnTitle;
        private TextBox _txtWarnSummary;
        private Label _lblFontsTitle;
        private TextBox _txtFonts;
        private Label _lblDetailEmpty;

        private Label _lblFooter;
        private ProgressBar _progress;
        private Label _lblProgressPct;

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
            _toolTip = new ToolTip(_components);

            SuspendLayout();

            // 统一现代 UI 字体（必须先于子控件创建，确保按同一基准布局）
            Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular, GraphicsUnit.Point);

            var root = new TableLayoutPanel();
            var topBar = new TableLayoutPanel();
            var toolbar = new FlowLayoutPanel();
            var sepTop = new Panel();
            var sepBottomAction = new Panel();
            var outRow = new TableLayoutPanel();
            var runRow = new TableLayoutPanel();
            var runButtons = new FlowLayoutPanel();
            var sepFooter = new Panel();
            var footer = new TableLayoutPanel();
            _gridMenu = new ContextMenuStrip(_components);

            // ——— 顶部栏：文件操作（左） + CLI 版本（右） ———
            _btnAddFiles = new Button { Text = "添加文件", AutoSize = false, Size = new Size(96, 28), Margin = new Padding(0, 0, 6, 0) };
            _btnAddFolder = new Button { Text = "添加文件夹", AutoSize = false, Size = new Size(112, 28), Margin = new Padding(0, 0, 6, 0) };
            _btnRemove = new Button { Text = "移除", AutoSize = false, Size = new Size(68, 28), Margin = new Padding(0, 0, 6, 0) };
            _btnClear = new Button { Text = "清空", AutoSize = false, Size = new Size(68, 28), Margin = Padding.Empty };
            _btnAddFiles.Click += OnAddFilesClick;
            _btnAddFolder.Click += OnAddFolderClick;
            _btnRemove.Click += OnRemoveClick;
            _btnClear.Click += OnClearClick;

            toolbar.AutoSize = true;
            toolbar.FlowDirection = FlowDirection.LeftToRight;
            toolbar.WrapContents = false;
            toolbar.Anchor = AnchorStyles.Left;
            toolbar.Margin = Padding.Empty;
            toolbar.Controls.Add(_btnAddFiles);
            toolbar.Controls.Add(_btnAddFolder);
            toolbar.Controls.Add(_btnRemove);
            toolbar.Controls.Add(_btnClear);

            _lblVersion = new Label
            {
                Text = "",
                AutoSize = true,
                Anchor = AnchorStyles.Right,
                TextAlign = ContentAlignment.MiddleRight,
                ForeColor = Color.FromArgb(72, 78, 86),
                Margin = new Padding(12, 0, 0, 0)
            };

            topBar.Dock = DockStyle.Fill;
            topBar.ColumnCount = 2;
            topBar.RowCount = 1;
            topBar.Padding = new Padding(10, 6, 10, 6);
            topBar.Margin = Padding.Empty;
            topBar.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            topBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            topBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            topBar.Controls.Add(toolbar, 0, 0);
            topBar.Controls.Add(_lblVersion, 1, 0);

            sepTop.Dock = DockStyle.Fill;
            sepTop.Margin = Padding.Empty;
            sepTop.BackColor = Color.FromArgb(224, 228, 234);

            // ——— 网格 ———
            _grid = new DataGridView
            {
                Dock = DockStyle.Fill,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                ReadOnly = true,
                BorderStyle = BorderStyle.None,
                BackgroundColor = SystemColors.Window,
                Margin = Padding.Empty
            };
            _grid.ContextMenuStrip = _gridMenu;
            ConfigureContextMenu();

            // ——— 详情区（放在 SplitContainer.Panel2 内，可上下拖拽、自适应且支持纵向滚动） ———
            var detailTitleColor = Color.FromArgb(64, 70, 78);

            _lblErrorTitle = new Label
            {
                Text = "错误 / 消息",
                AutoSize = true,
                ForeColor = detailTitleColor,
                Margin = new Padding(0, 0, 0, 3)
            };
            _txtError = new TextBox
            {
                Font = new Font("Consolas", 9F),
                Multiline = true,
                ReadOnly = true,
                WordWrap = true,
                ScrollBars = ScrollBars.Vertical,
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = SystemColors.Window,
                Dock = DockStyle.Fill,
                Margin = Padding.Empty
            };

            _lblWarnTitle = new Label
            {
                Text = "警告明细",
                AutoSize = true,
                ForeColor = detailTitleColor,
                Margin = new Padding(0, 6, 0, 3)
            };
            _txtWarnSummary = new TextBox
            {
                Multiline = true,
                ReadOnly = true,
                WordWrap = true,
                ScrollBars = ScrollBars.Vertical,
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = SystemColors.Window,
                Dock = DockStyle.Fill,
                Margin = Padding.Empty
            };

            _lblFontsTitle = new Label
            {
                Text = "字体",
                AutoSize = true,
                ForeColor = detailTitleColor,
                Margin = new Padding(0, 6, 0, 3)
            };
            _txtFonts = new TextBox
            {
                Multiline = true,
                ReadOnly = true,
                WordWrap = true,
                ScrollBars = ScrollBars.Vertical,
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = SystemColors.Window,
                Dock = DockStyle.Fill,
                Margin = Padding.Empty
            };

            _lblDetailEmpty = new Label
            {
                Text = "未选中文件",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                ForeColor = Color.FromArgb(132, 138, 146),
                Margin = Padding.Empty
            };

            _detailLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 7,
                Padding = new Padding(10, 6, 10, 8),
                Margin = Padding.Empty,
                BackColor = Color.FromArgb(248, 249, 251)
            };
            _detailLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            for (int i = 0; i < 7; i++)
                _detailLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 0F));

            _detailLayout.Controls.Add(_lblErrorTitle, 0, 0);
            _detailLayout.Controls.Add(_txtError, 0, 1);
            _detailLayout.Controls.Add(_lblWarnTitle, 0, 2);
            _detailLayout.Controls.Add(_txtWarnSummary, 0, 3);
            _detailLayout.Controls.Add(_lblFontsTitle, 0, 4);
            _detailLayout.Controls.Add(_txtFonts, 0, 5);
            _detailLayout.Controls.Add(_lblDetailEmpty, 0, 6);

            _splitMain = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Horizontal,
                FixedPanel = FixedPanel.None,
                SplitterWidth = 5,
                BackColor = Color.FromArgb(232, 236, 241),
                Margin = Padding.Empty
            };
            _splitMain.Panel1.BackColor = SystemColors.Window;
            _splitMain.Panel2.BackColor = Color.FromArgb(248, 249, 251);
            _splitMain.Panel1.Controls.Add(_grid);
            _splitMain.Panel2.Controls.Add(_detailLayout);

            // ——— 底部操作区分隔线（区分详情区与输出/执行区） ———
            sepBottomAction.Dock = DockStyle.Fill;
            sepBottomAction.Margin = Padding.Empty;
            sepBottomAction.BackColor = Color.FromArgb(216, 221, 228);

            // ——— 输出策略行（底部状态栏上方） ———
            _lblOutputMode = new Label
            {
                Text = "输出：",
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                ForeColor = Color.FromArgb(72, 78, 86),
                Margin = new Padding(0, 0, 4, 0)
            };
            _radSidecar = new RadioButton { Text = "与源文件同目录", AutoSize = true, Checked = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 14, 0) };
            _radFlatten = new RadioButton { Text = "指定目录", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 6, 0) };
            _txtFlatten = new TextBox { Anchor = AnchorStyles.Left | AnchorStyles.Right, Margin = new Padding(0, 0, 6, 0) };
            _btnBrowse = new Button { Text = "浏览…", AutoSize = false, Size = new Size(76, 26), Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 16, 0) };
            _chkSkip = new CheckBox { Text = "跳过已存在 PDF", AutoSize = true, Anchor = AnchorStyles.Left, Margin = Padding.Empty };

            _radSidecar.CheckedChanged += (s, e) => UpdateCommands();
            _radFlatten.CheckedChanged += (s, e) => UpdateCommands();
            _txtFlatten.TextChanged += (s, e) => UpdateCommands();
            _btnBrowse.Click += OnBrowseClick;

            outRow.Dock = DockStyle.Fill;
            outRow.ColumnCount = 6;
            outRow.RowCount = 1;
            outRow.Padding = new Padding(10, 4, 10, 2);
            outRow.Margin = Padding.Empty;
            outRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            outRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            outRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            outRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            outRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            outRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            outRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            outRow.Controls.Add(_lblOutputMode, 0, 0);
            outRow.Controls.Add(_radSidecar, 1, 0);
            outRow.Controls.Add(_radFlatten, 2, 0);
            outRow.Controls.Add(_txtFlatten, 3, 0);
            outRow.Controls.Add(_btnBrowse, 4, 0);
            outRow.Controls.Add(_chkSkip, 5, 0);

            // ——— 运行控制行（靠右对齐） ———
            _btnRetry = new Button { Text = "重试失败", AutoSize = false, Size = new Size(96, 28), Margin = new Padding(0, 0, 8, 0) };
            _btnCancel = new Button { Text = "取消", AutoSize = false, Size = new Size(88, 28), Margin = new Padding(0, 0, 8, 0) };
            _btnStart = new Button { Text = "开始", AutoSize = false, Size = new Size(96, 28), Margin = Padding.Empty };
            _btnRetry.Click += OnRetryClick;
            _btnCancel.Click += OnCancelClick;
            _btnStart.Click += OnStartClick;

            runButtons.AutoSize = true;
            runButtons.FlowDirection = FlowDirection.LeftToRight;
            runButtons.WrapContents = false;
            runButtons.Anchor = AnchorStyles.Right;
            runButtons.Margin = Padding.Empty;
            runButtons.Controls.Add(_btnRetry);
            runButtons.Controls.Add(_btnCancel);
            runButtons.Controls.Add(_btnStart);

            runRow.Dock = DockStyle.Fill;
            runRow.ColumnCount = 2;
            runRow.RowCount = 1;
            runRow.Padding = new Padding(10, 2, 10, 6);
            runRow.Margin = Padding.Empty;
            runRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            runRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            runRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            runRow.Controls.Add(runButtons, 1, 0);

            sepFooter.Dock = DockStyle.Fill;
            sepFooter.Margin = Padding.Empty;
            sepFooter.BackColor = Color.FromArgb(224, 228, 234);

            // ——— 页脚 ———
            _lblFooter = new Label
            {
                AutoSize = false,
                Dock = DockStyle.Fill,
                Text = "",
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true,
                Margin = Padding.Empty
            };
            _progress = new ProgressBar
            {
                Dock = DockStyle.Fill,
                Minimum = 0,
                Maximum = 1,
                Value = 0,
                Margin = new Padding(8, 5, 6, 5)
            };
            _lblProgressPct = new Label
            {
                AutoSize = false,
                Dock = DockStyle.Fill,
                Text = "",
                TextAlign = ContentAlignment.MiddleRight,
                ForeColor = Color.FromArgb(88, 94, 102),
                Margin = Padding.Empty
            };

            footer.Dock = DockStyle.Fill;
            footer.ColumnCount = 3;
            footer.RowCount = 1;
            footer.Padding = new Padding(10, 4, 10, 4);
            footer.Margin = Padding.Empty;
            footer.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 210F));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 48F));
            footer.Controls.Add(_lblFooter, 0, 0);
            footer.Controls.Add(_progress, 1, 0);
            footer.Controls.Add(_lblProgressPct, 2, 0);

            // ——— 根布局 ———
            root.Dock = DockStyle.Fill;
            root.ColumnCount = 1;
            root.RowCount = 8;
            root.Margin = Padding.Empty;
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 42F));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 1F));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 1F));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 38F));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 1F));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 34F));
            root.Controls.Add(topBar, 0, 0);
            root.Controls.Add(sepTop, 0, 1);
            root.Controls.Add(_splitMain, 0, 2);
            root.Controls.Add(sepBottomAction, 0, 3);
            root.Controls.Add(outRow, 0, 4);
            root.Controls.Add(runRow, 0, 5);
            root.Controls.Add(sepFooter, 0, 6);
            root.Controls.Add(footer, 0, 7);

            Controls.Add(root);

            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(1040, 680);
            MinimumSize = new Size(760, 520);
            StartPosition = FormStartPosition.CenterScreen;
            Text = "OfdPipe GUI — OFD 批量转 PDF";

            ResumeLayout(false);
        }
    }
}
