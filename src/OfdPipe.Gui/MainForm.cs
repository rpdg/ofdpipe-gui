using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using OfdPipe.Core;

namespace OfdPipe.Gui
{
    public partial class MainForm : Form
    {
        private readonly DetectedCli _detected;
        private readonly ConversionSession _session;
        private readonly BindingList<ConversionJob> _binding = new BindingList<ConversionJob>();

        private CancellationTokenSource _cts;
        private List<Guid> _runIds = new List<Guid>();

        private bool _forceClose;
        private bool _closing;
        private bool _splitterInitialized;

        private string _lastDetailError;
        private string _lastDetailWarn;
        private string _lastDetailFonts;
        private string _lastDetailEmpty;
        private bool _detailInitialized;

        public MainForm(DetectedCli detected)
        {
            _detected = detected ?? throw new ArgumentNullException(nameof(detected));
            _session = new ConversionSession(new OfdPipeProcessRunner());

            InitializeComponent();
            ConfigureGrid();
            ConfigureDnd();
            _splitMain.SizeChanged += (s, e) => InitializeSplitterLayout();

            _lblVersion.Text = _detected.ProductName;
            _toolTip.SetToolTip(_lblVersion, "当前 CLI：" + _detected.ExePath);
            SetEngineUIFeatures();

            this.Shown += OnShown;
            this.FormClosing += OnFormClosing;

            UpdateCommands();
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            InitializeSplitterLayout();
        }

        private void InitializeSplitterLayout()
        {
            if (_splitterInitialized || _splitMain == null) return;
            if (_splitMain.Height < LogicalToDeviceUnits(260)) return;

            int p1Min = Math.Min(LogicalToDeviceUnits(140), _splitMain.Height / 3);
            int p2Min = Math.Min(LogicalToDeviceUnits(110), _splitMain.Height / 3);
            _splitMain.Panel1MinSize = p1Min;
            _splitMain.Panel2MinSize = p2Min;

            int desiredDetail = Math.Max(p2Min, Math.Min(LogicalToDeviceUnits(210), (int)Math.Round(_splitMain.Height * 0.38)));
            int maxDist = _splitMain.Height - p2Min - _splitMain.SplitterWidth;
            int dist = Math.Max(p1Min, Math.Min(maxDist, _splitMain.Height - _splitMain.SplitterWidth - desiredDetail));
            if (dist >= p1Min && dist <= maxDist)
            {
                _splitMain.SplitterDistance = dist;
                _splitMain.FixedPanel = FixedPanel.Panel2;
                _splitterInitialized = true;
            }
        }

        private void SetEngineUIFeatures()
        {
            UpdateDetail();
        }

        private void ConfigureGrid()
        {
            _grid.AutoGenerateColumns = false;
            _grid.ReadOnly = true;
            _grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            _grid.AllowUserToDeleteRows = false;
            _grid.AllowUserToAddRows = false;
            _grid.AllowUserToResizeRows = false;
            _grid.MultiSelect = true;
            _grid.RowHeadersVisible = false;
            _grid.ShowCellToolTips = true;
            _grid.EnableHeadersVisualStyles = false;
            _grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            _grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
            _grid.GridColor = Color.FromArgb(236, 239, 244);

            _grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            _grid.ColumnHeadersHeight = LogicalToDeviceUnits(30);
            _grid.RowTemplate.Height = LogicalToDeviceUnits(26);

            var headerBack = Color.FromArgb(245, 247, 250);
            var headerFore = Color.FromArgb(48, 54, 62);
            _grid.ColumnHeadersDefaultCellStyle.BackColor = headerBack;
            _grid.ColumnHeadersDefaultCellStyle.ForeColor = headerFore;
            _grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = headerBack;
            _grid.ColumnHeadersDefaultCellStyle.SelectionForeColor = headerFore;
            _grid.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.False;
            _grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(4, 0, 4, 0);

            _grid.DefaultCellStyle.ForeColor = Color.FromArgb(30, 34, 40);
            _grid.DefaultCellStyle.BackColor = SystemColors.Window;
            _grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(226, 239, 254);
            _grid.DefaultCellStyle.SelectionForeColor = Color.FromArgb(24, 24, 27);
            _grid.DefaultCellStyle.Padding = new Padding(4, 0, 4, 0);
            _grid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(250, 251, 253);

            var colStatus = new DataGridViewTextBoxColumn
            {
                Name = "colStatus", HeaderText = "状态", DataPropertyName = "Status",
                AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
                Width = LogicalToDeviceUnits(104), MinimumWidth = LogicalToDeviceUnits(92), ReadOnly = true
            };
            var colSource = new DataGridViewTextBoxColumn
            {
                Name = "colSource", HeaderText = "源 OFD", DataPropertyName = "SourcePath",
                AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                FillWeight = 35, MinimumWidth = LogicalToDeviceUnits(140), ReadOnly = true
            };
            var colOutput = new DataGridViewTextBoxColumn
            {
                Name = "colOutput", HeaderText = "输出 PDF", DataPropertyName = "OutputPath",
                AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                FillWeight = 35, MinimumWidth = LogicalToDeviceUnits(140), ReadOnly = true
            };
            var colPage = new DataGridViewTextBoxColumn
            {
                Name = "colPage", HeaderText = "页数", DataPropertyName = "PageCount",
                AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
                Width = LogicalToDeviceUnits(64), MinimumWidth = LogicalToDeviceUnits(58), ReadOnly = true
            };
            colPage.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight;
            colPage.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;

            var colElapsed = new DataGridViewTextBoxColumn
            {
                Name = "colElapsed", HeaderText = "耗时", DataPropertyName = "ElapsedMs",
                AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
                Width = LogicalToDeviceUnits(86), MinimumWidth = LogicalToDeviceUnits(72), ReadOnly = true
            };
            colElapsed.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight;
            colElapsed.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;

            var colWarn = new DataGridViewTextBoxColumn
            {
                Name = "colWarn", HeaderText = "警告", DataPropertyName = "WarningCount",
                AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
                Width = LogicalToDeviceUnits(64), MinimumWidth = LogicalToDeviceUnits(58), ReadOnly = true
            };
            colWarn.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight;
            colWarn.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;

            var colMsg = new DataGridViewTextBoxColumn
            {
                Name = "colMsg", HeaderText = "说明", DataPropertyName = "Message",
                AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                FillWeight = 30, MinimumWidth = LogicalToDeviceUnits(120), ReadOnly = true
            };

            _grid.Columns.AddRange(colStatus, colSource, colOutput, colPage, colElapsed, colWarn, colMsg);

            _grid.DataSource = _binding;
            _grid.CellFormatting += OnGridCellFormatting;
            _grid.CellPainting += OnGridCellPainting;
            _grid.CellToolTipTextNeeded += OnGridCellToolTipTextNeeded;
            _grid.Paint += OnGridPaint;
            _grid.Resize += (s, e) => { if (_binding.Count == 0) _grid.Invalidate(); };
            _grid.CurrentCellChanged += OnGridSelectionChanged;
            _grid.SelectionChanged += OnGridSelectionChanged;
            _grid.CellMouseDown += OnGridCellMouseDown;
            _grid.CellDoubleClick += OnGridCellDoubleClick;
            _grid.KeyDown += OnGridKeyDown;
        }

        private void ConfigureDnd()
        {
            AllowDrop = true;
            DragEnter += OnDragEnter;
            DragDrop += OnDragDrop;
        }

        private void ConfigureContextMenu()
        {
            var menu = _gridMenu;
            if (menu == null) return;
            menu.Items.Clear();

            var openPdf = new ToolStripMenuItem("打开 PDF", null, (s, e) => OpenSelectedPdf());
            openPdf.Name = "mnuOpenPdf";
            var openFolder = new ToolStripMenuItem("打开所在文件夹", null, (s, e) => OpenSelectedFolder());
            openFolder.Name = "mnuOpenFolder";
            var reconvert = new ToolStripMenuItem("重新转换", null, (s, e) => ReconvertSelected());
            reconvert.Name = "mnuReconvert";
            var copyError = new ToolStripMenuItem("复制错误", null, (s, e) => CopySelectedError());
            copyError.Name = "mnuCopyError";
            var copySrc = new ToolStripMenuItem("复制源路径", null, (s, e) => CopySelectedSource());
            copySrc.Name = "mnuCopySrc";

            menu.Items.Add(openPdf);
            menu.Items.Add(openFolder);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(reconvert);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(copyError);
            menu.Items.Add(copySrc);

            menu.Opening += (s, e) =>
            {
                var job = CurrentJob;
                bool running = _session.IsRunning;
                if (job == null || running) { e.Cancel = true; return; }

                openPdf.Enabled = CanOpenPdf(job);
                openFolder.Enabled = CanOpenFolder(job);
                reconvert.Enabled = IsTerminal(job.Status);
                copyError.Enabled = !string.IsNullOrEmpty(job.ErrorText);
            };
        }

        private async void OnShown(object sender, EventArgs e)
        {
            var runner = new OfdPipeProcessRunner();
            string version = null;
            try
            {
                version = await runner.TryGetVersionAsync(
                    _detected.ExePath, TimeSpan.FromSeconds(3), CancellationToken.None);
            }
            catch
            {
                version = null;
            }

            if (_closing || IsDisposed) return;

            var expected = _detected.ProductName + " " + OfdPipeLocator.ExpectedCliVersion;
            if (string.Equals(version, expected, StringComparison.Ordinal))
            {
                _lblVersion.Text = version;
                _lblVersion.ForeColor = Color.FromArgb(56, 118, 72);
                _toolTip.SetToolTip(_lblVersion, "当前 CLI：" + _detected.ExePath + Environment.NewLine + "版本：" + version);
            }
            else if (!string.IsNullOrEmpty(version))
            {
                _lblVersion.Text = version + "（版本不匹配）"; // 软警告，不阻止
                _lblVersion.ForeColor = Color.FromArgb(180, 95, 6);
                _toolTip.SetToolTip(
                    _lblVersion,
                    string.Format(
                        "当前 CLI：{0}{1}检测到版本：{2}{1}预期版本：{3}{1}仅作提示，不影响正常转换。",
                        _detected.ExePath, Environment.NewLine, version, expected));
            }
            else
            {
                _lblVersion.Text = _detected.ProductName + "（版本未知）";
                _lblVersion.ForeColor = Color.FromArgb(115, 120, 128);
                _toolTip.SetToolTip(_lblVersion, "当前 CLI：" + _detected.ExePath + Environment.NewLine + "未能获取 -V 版本输出。");
            }
        }

        // ——— 命令 ———

        private void OnAddFilesClick(object sender, EventArgs e)
        {
            using (var dlg = new OpenFileDialog
            {
                Multiselect = true,
                Filter = "OFD 文件 (*.ofd)|*.ofd",
                Title = "添加 OFD 文件"
            })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                AddFiles(dlg.FileNames);
            }
        }

        private void OnAddFolderClick(object sender, EventArgs e)
        {
            using (var dlg = new FolderBrowserDialog { Description = "选择包含 .ofd 文件的文件夹（递归子目录）" })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                AddFolder(dlg.SelectedPath);
            }
        }

        private void OnRemoveClick(object sender, EventArgs e)
        {
            if (_session.IsRunning) return;
            var toRemove = _grid.SelectedRows
                .Cast<DataGridViewRow>()
                .Select(r => r.DataBoundItem as ConversionJob)
                .Where(j => j != null && j.Status != JobStatus.Running)
                .ToList();
            if (toRemove.Count == 0) return;
            foreach (var j in toRemove) _binding.Remove(j);
            UpdateCommands();
        }

        private void OnClearClick(object sender, EventArgs e)
        {
            if (_session.IsRunning) return;
            _binding.Clear();
            _runIds = new List<Guid>(); // 清空后进度条/页脚不得残留旧批次
            UpdateCommands();
        }

        private void OnBrowseClick(object sender, EventArgs e)
        {
            using (var dlg = new FolderBrowserDialog { Description = "选择输出目录（Flatten）" })
            {
                if (dlg.ShowDialog(this) == DialogResult.OK)
                    _txtFlatten.Text = dlg.SelectedPath;
            }
        }

        private void OnStartClick(object sender, EventArgs e)
        {
            UpdateCommands(true);

            var options = new ConversionOptions
            {
                OfdPipeExePath = _detected.ExePath,
                Engine = _detected.Engine,
                OutputMode = _radSidecar.Checked ? OutputMode.Sidecar : OutputMode.Flatten,
                FlattenDirectory = _txtFlatten.Text,
                SkipExisting = _chkSkip.Checked
            };

            try
            {
                if (options.OutputMode == OutputMode.Flatten)
                {
                    var dir = options.FlattenDirectory?.Trim();
                    if (string.IsNullOrEmpty(dir))
                    {
                        MessageBox.Show(this, "请先选择输出目录。", "OfdPipe.Gui");
                        UpdateCommands(false); // 恢复被 runningHint 禁用的控件
                        return;
                    }
                    options.FlattenDirectory = Path.GetFullPath(dir);
                    Directory.CreateDirectory(options.FlattenDirectory);
                }

                OutputPathResolver.Apply(_binding.ToList(), options);

                // 本轮快照
                _runIds = _binding.Where(j => j.Status == JobStatus.Pending).Select(j => j.Id).ToList();

                _cts = new CancellationTokenSource();
                var progress = new Progress<ConversionJob>(OnJobUpdated); // 必须在 UI 线程构造

                _ = RunAsyncCore(options, progress);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "OfdPipe.Gui");
                UpdateCommands(false);
            }
        }

        private async Task RunAsyncCore(ConversionOptions options, IProgress<ConversionJob> progress)
        {
            try
            {
                await _session.RunAsync(_binding.ToList(), options, progress, _cts.Token);
            }
            catch (Exception ex) when (!_closing)
            {
                MessageBox.Show(this, ex.Message, "OfdPipe.Gui");
            }
            finally
            {
                if (_cts != null) { _cts.Dispose(); _cts = null; }
                UpdateCommands();
            }
        }

        private void OnCancelClick(object sender, EventArgs e)
        {
            var r = MessageBox.Show(this,
                "正在转换。取消将中止当前文件。若正在覆盖已有 PDF，原文件可能已损坏且无法恢复。确定取消？",
                "OfdPipe.Gui", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (r != DialogResult.Yes) return;

            _cts?.Cancel();
        }

        private void OnRetryClick(object sender, EventArgs e)
        {
            if (_session.IsRunning) return;
            ResetJobs(j => j.Status == JobStatus.Failed || j.Status == JobStatus.Cancelled);
        }

        private void ReconvertSelected()
        {
            var selected = _grid.SelectedRows
                .Cast<DataGridViewRow>()
                .Select(r => r.DataBoundItem as ConversionJob)
                .Where(j => j != null);
            ResetJobs(j => IsTerminal(j.Status), selected);
        }

        /// <summary>
        /// 批量重置作业为 Pending（清结果字段）。挂起 BindingList 事件，一次 ResetBindings，
        /// 避免对多行连发 ClearResultFields 造成网格刷新生效（J9 事件风暴抑制）。
        /// </summary>
        private void ResetJobs(Func<ConversionJob, bool> predicate, IEnumerable<ConversionJob> source = null)
        {
            var jobs = source ?? _binding.Where(predicate);
            _binding.RaiseListChangedEvents = false;
            try
            {
                foreach (var j in jobs)
                {
                    if (!predicate(j)) continue;
                    j.ClearResultFields();
                    j.Status = JobStatus.Pending;
                }
            }
            finally
            {
                _binding.RaiseListChangedEvents = true;
                _binding.ResetBindings();
            }
            UpdateCommands();
        }

        // ——— 添加 / 拖放 / 去重 ———

        private void AddFiles(IEnumerable<string> fullPaths)
        {
            if (_session.IsRunning) return;
            var existing = new HashSet<string>(_binding.Select(j => j.SourcePath), StringComparer.OrdinalIgnoreCase);
            foreach (var p in fullPaths)
            {
                string full;
                try { full = Path.GetFullPath(p); }
                catch { continue; }

                if (!string.Equals(Path.GetExtension(full), ".ofd", StringComparison.OrdinalIgnoreCase)) continue;
                if (!existing.Add(full)) continue;
                _binding.Add(new ConversionJob(Guid.NewGuid(), full));
            }
            UpdateCommands();
        }

        private void AddFolder(string dir)
        {
            if (_session.IsRunning) return;
            var files = CollectOfdFiles(dir);
            if (files.Count == 0)
            {
                _lblFooter.Text = "该文件夹（含子目录）中没有 .ofd 文件";
                return;
            }
            if (files.Count > 5000)
            {
                // 防误点盘符根目录：超大目录给确认，避免一次性灌入几千行
                var r = MessageBox.Show(this,
                    string.Format("该文件夹（含子目录）共找到 {0} 个 .ofd 文件。仍要全部添加吗？", files.Count),
                    "OfdPipe.Gui", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (r != DialogResult.Yes) return;
            }
            AddFiles(files);
        }

        /// <summary>
        /// 递归收集目录树下的全部 .ofd（含子目录）。单个子目录不可访问时跳过、不中断整棵遍历；
        /// 不跟进符号链接/目录联接（防环形死循环）。
        /// </summary>
        private static List<string> CollectOfdFiles(string root)
        {
            var result = new List<string>();
            var stack = new Stack<string>();
            stack.Push(root);
            while (stack.Count > 0)
            {
                string dir = stack.Pop();

                try
                {
                    var attr = File.GetAttributes(dir);
                    if ((attr & FileAttributes.ReparsePoint) != 0) continue; // 不跟进联接/符号链接
                }
                catch { continue; }

                try
                {
                    foreach (var f in Directory.EnumerateFiles(dir, "*.ofd", SearchOption.TopDirectoryOnly))
                        result.Add(f);
                }
                catch { /* 该目录不可枚举：跳过 */ }

                try
                {
                    foreach (var d in Directory.EnumerateDirectories(dir))
                        stack.Push(d);
                }
                catch { /* 该目录不可枚举：跳过 */ }
            }
            return result;
        }

        private void OnDragEnter(object sender, DragEventArgs e)
        {
            e.Effect = _session.IsRunning
                ? DragDropEffects.None
                : (e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None);
        }

        private void OnDragDrop(object sender, DragEventArgs e)
        {
            if (_session.IsRunning) return;
            if (!(e.Data.GetData(DataFormats.FileDrop) is string[] paths)) return;

            foreach (var path in paths)
            {
                try
                {
                    if (Directory.Exists(path)) AddFolder(path);
                    else AddFiles(new[] { path });
                }
                catch { /* 单条失败不中断 */ }
            }
        }

        // ——— 打开 / 复制 ———

        private void OpenSelectedPdf()
        {
            var job = CurrentJob;
            if (job == null || !CanOpenPdf(job)) return;
            TryOpenPdf(job.OutputPath);
        }

        private void OpenSelectedFolder()
        {
            var job = CurrentJob;
            if (job == null || !CanOpenFolder(job)) return; // 门已保证父目录存在
            var output = job.OutputPath;

            try
            {
                Process.Start("explorer.exe", "/select,\"" + output + "\"");
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "OfdPipe.Gui");
            }
        }

        private void CopySelectedError()
        {
            var job = CurrentJob;
            if (job == null || string.IsNullOrEmpty(job.ErrorText)) return;
            try { Clipboard.SetText(job.ErrorText); } catch { }
        }

        private void CopySelectedSource()
        {
            var job = CurrentJob;
            if (job == null || string.IsNullOrEmpty(job.SourcePath)) return;
            try { Clipboard.SetText(job.SourcePath); } catch { }
        }

        private void TryOpenPdf(string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            if (!string.Equals(Path.GetExtension(path), ".pdf", StringComparison.OrdinalIgnoreCase)) return;
            if (!File.Exists(path)) return;
            try
            {
                Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "OfdPipe.Gui");
            }
        }

        // ——— 事件：网格 ———

        private void OnGridCellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
            var col = _grid.Columns[e.ColumnIndex];
            if (col == null) return;
            switch (col.Name)
            {
                case "colStatus":
                    if (e.Value is JobStatus st)
                    {
                        var color = GetStatusColor(st);
                        e.CellStyle.ForeColor = color;
                        e.CellStyle.SelectionForeColor = color;
                        e.Value = JobStatusMapper.ToDisplayName(st);
                        e.FormattingApplied = true;
                    }
                    break;
                case "colElapsed":
                    if (e.Value is int ms)
                    {
                        e.Value = ms + " ms";
                        e.FormattingApplied = true;
                    }
                    else
                    {
                        e.Value = string.Empty;
                        e.FormattingApplied = true;
                    }
                    break;
                case "colPage":
                    if (e.Value == null)
                    {
                        e.Value = string.Empty;
                        e.FormattingApplied = true;
                    }
                    break;
            }
        }

        private void OnGridCellPainting(object sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
            var col = _grid.Columns[e.ColumnIndex];
            if (col == null || (col.Name != "colSource" && col.Name != "colOutput")) return;

            var text = e.FormattedValue as string;
            if (string.IsNullOrEmpty(text)) return;

            e.Paint(e.ClipBounds, DataGridViewPaintParts.All & ~DataGridViewPaintParts.ContentForeground);
            var bounds = e.CellBounds;
            bounds.Inflate(-6, -2);
            if (bounds.Width > 0 && bounds.Height > 0)
            {
                bool selected = (e.State & DataGridViewElementStates.Selected) != 0;
                var foreColor = selected ? e.CellStyle.SelectionForeColor : e.CellStyle.ForeColor;
                TextRenderer.DrawText(
                    e.Graphics,
                    text,
                    e.CellStyle.Font ?? _grid.Font,
                    bounds,
                    foreColor,
                    TextFormatFlags.PathEllipsis |
                    TextFormatFlags.VerticalCenter |
                    TextFormatFlags.Left |
                    TextFormatFlags.SingleLine |
                    TextFormatFlags.NoPrefix |
                    TextFormatFlags.PreserveGraphicsClipping);
            }
            e.Handled = true;
        }

        private void OnGridCellToolTipTextNeeded(object sender, DataGridViewCellToolTipTextNeededEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
            if (!(_grid.Rows[e.RowIndex].DataBoundItem is ConversionJob job)) return;
            var col = _grid.Columns[e.ColumnIndex];
            switch (col?.Name)
            {
                case "colSource":
                    e.ToolTipText = job.SourcePath ?? string.Empty;
                    break;
                case "colOutput":
                    e.ToolTipText = job.OutputPath ?? string.Empty;
                    break;
                case "colMsg":
                    e.ToolTipText = job.Message ?? string.Empty;
                    break;
            }
        }

        private void OnGridPaint(object sender, PaintEventArgs e)
        {
            if (_binding.Count > 0) return;

            var rect = _grid.ClientRectangle;
            int headerH = _grid.ColumnHeadersVisible ? _grid.ColumnHeadersHeight : 0;
            var area = new Rectangle(
                rect.Left + 16,
                rect.Top + headerH + 16,
                Math.Max(0, rect.Width - 32),
                Math.Max(0, rect.Height - headerH - 32));
            if (area.Width <= 40 || area.Height <= 40) return;

            const string hint =
                "将 .ofd 文件或文件夹拖放至此，或点击上方「添加文件」/「添加文件夹」\r\n\r\n" +
                "支持递归添加子目录；完成后可双击行打开 PDF，或右键查看操作菜单";

            TextRenderer.DrawText(
                e.Graphics,
                hint,
                _grid.Font,
                area,
                Color.FromArgb(132, 138, 146),
                TextFormatFlags.HorizontalCenter |
                TextFormatFlags.VerticalCenter |
                TextFormatFlags.WordBreak |
                TextFormatFlags.NoPrefix);
        }

        private void OnGridSelectionChanged(object sender, EventArgs e)
        {
            if (_closing || IsDisposed) return;
            UpdateDetail();
            _btnRemove.Enabled = !_session.IsRunning && HasRemovableSelection();
        }

        private void OnGridKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Delete && !_session.IsRunning && HasRemovableSelection())
            {
                OnRemoveClick(sender, EventArgs.Empty);
                e.Handled = true;
            }
        }

        private void OnGridCellMouseDown(object sender, DataGridViewCellMouseEventArgs e)
        {
            if (e.Button != MouseButtons.Right || e.RowIndex < 0) return;
            var col = e.ColumnIndex >= 0 ? e.ColumnIndex : 0;
            if (col >= _grid.Columns.Count) col = 0;
            var cell = _grid.Rows[e.RowIndex].Cells[col];
            if (cell.Visible)
                _grid.CurrentCell = cell;
            // 仅当右键命中的行不在当前选中集合内才重置选择；否则保留 Shift/Ctrl 多选，
            // 供菜单的「重新转换」（遍历 SelectedRows）批量处理（多选右键）。
            if (!_grid.Rows[e.RowIndex].Selected)
            {
                _grid.ClearSelection();
                _grid.Rows[e.RowIndex].Selected = true;
            }
        }

        private void OnGridCellDoubleClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0) return;
            if (!(_grid.Rows[e.RowIndex].DataBoundItem is ConversionJob job)) return;
            if (CanOpenPdf(job)) TryOpenPdf(job.OutputPath);
        }

        // ——— UI 状态 ———

        private static Color GetStatusColor(JobStatus status)
        {
            switch (status)
            {
                case JobStatus.Succeeded:
                    return Color.FromArgb(22, 128, 57);
                case JobStatus.SucceededWithWarnings:
                    return Color.FromArgb(180, 95, 6);
                case JobStatus.Failed:
                    return Color.FromArgb(196, 43, 28);
                case JobStatus.Running:
                    return Color.FromArgb(0, 102, 204);
                case JobStatus.Skipped:
                case JobStatus.Cancelled:
                    return Color.FromArgb(115, 120, 128);
                default:
                    return Color.FromArgb(48, 54, 62);
            }
        }

        private bool HasRemovableSelection()
        {
            return _grid.SelectedRows
                .Cast<DataGridViewRow>()
                .Select(r => r.DataBoundItem as ConversionJob)
                .Any(j => j != null && j.Status != JobStatus.Running);
        }

        private ConversionJob CurrentJob
        {
            get
            {
                if (_grid.CurrentRow == null) return null;
                return _grid.CurrentRow.DataBoundItem as ConversionJob;
            }
        }

        private static bool CanOpenPdf(ConversionJob job)
        {
            if (job == null) return false;
            switch (job.Status)
            {
                case JobStatus.Succeeded:
                case JobStatus.SucceededWithWarnings:
                case JobStatus.Skipped:
                    break;
                default:
                    return false;
            }
            var path = job.OutputPath;
            if (string.IsNullOrEmpty(path)) return false;
            if (!string.Equals(Path.GetExtension(path), ".pdf", StringComparison.OrdinalIgnoreCase)) return false;
            return File.Exists(path);
        }

        private static bool CanOpenFolder(ConversionJob job)
        {
            if (job == null || string.IsNullOrEmpty(job.OutputPath)) return false;
            var parent = Path.GetDirectoryName(job.OutputPath);
            return !string.IsNullOrEmpty(parent) && Directory.Exists(parent);
        }

        private static bool IsTerminal(JobStatus st) =>
            st == JobStatus.Succeeded || st == JobStatus.SucceededWithWarnings || st == JobStatus.Skipped;

        private void UpdateCommands(bool runningHint = false)
        {
            bool running = runningHint || _session.IsRunning;
            bool hasPending = _binding.Any(j => j.Status == JobStatus.Pending);
            bool hasRetryable = _binding.Any(j => j.Status == JobStatus.Failed || j.Status == JobStatus.Cancelled);
            bool flatten = _radFlatten.Checked;
            bool flattenDirSet = !string.IsNullOrWhiteSpace(_txtFlatten.Text);

            _btnAddFiles.Enabled = !running;
            _btnAddFolder.Enabled = !running;
            _btnRemove.Enabled = !running && HasRemovableSelection();
            _btnClear.Enabled = !running && _binding.Count > 0;
            _radSidecar.Enabled = !running;
            _radFlatten.Enabled = !running;
            _btnBrowse.Enabled = !running && flatten;
            _chkSkip.Enabled = !running;
            _txtFlatten.Enabled = !running && flatten;

            _btnStart.Enabled = !running && hasPending && (flatten ? flattenDirSet : true);
            _btnCancel.Enabled = running;
            _btnRetry.Enabled = !running && hasRetryable;

            _gridMenu.Enabled = !running;

            if (_binding.Count == 0)
                _grid.Invalidate();

            // 列表操作（增/删/清空/重试/重新转换）只走 UpdateCommands，
            // 必须在同一处刷新页脚与进度条，否则结束后仍显示旧批次统计（List ops UI 漂移）。
            UpdateProgress();
            UpdateFooter();
            UpdateDetail();
        }

        private void OnJobUpdated(ConversionJob job)
        {
            if (_closing || IsDisposed) return;
            UpdateCommands();
        }

        private void UpdateProgress()
        {
            if (_runIds.Count == 0)
            {
                _progress.Maximum = 1;
                _progress.Value = 0;
                _lblProgressPct.Text = string.Empty;
                return;
            }
            var terminalIds = _binding
                .Where(j => _runIds.Contains(j.Id) && IsTerminalState(j.Status))
                .Select(j => j.Id)
                .ToHashSet();
            int done = _runIds.Count(id => terminalIds.Contains(id));
            _progress.Maximum = _runIds.Count;
            _progress.Value = done;
            _lblProgressPct.Text = (done * 100 / _runIds.Count) + "%";
        }

        private static bool IsTerminalState(JobStatus st) =>
            st == JobStatus.Succeeded || st == JobStatus.SucceededWithWarnings ||
            st == JobStatus.Skipped || st == JobStatus.Failed || st == JobStatus.Cancelled;

        private void UpdateFooter()
        {
            var success = _binding.Count(j => j.Status == JobStatus.Succeeded);
            var warn = _binding.Count(j => j.Status == JobStatus.SucceededWithWarnings);
            var failed = _binding.Count(j => j.Status == JobStatus.Failed);
            var skipped = _binding.Count(j => j.Status == JobStatus.Skipped);
            var pending = _binding.Count(j => j.Status == JobStatus.Pending);
            var cancelled = _binding.Count(j => j.Status == JobStatus.Cancelled);

            var completed = _runIds.Count(id => _binding.Any(j => j.Id == id && IsTerminalState(j.Status)));
            var text = string.Format(
                "{0}/{1}  成功 {2}  成功(警告) {3}  失败 {4}  跳过 {5}",
                completed, _runIds.Count, success, warn, failed, skipped);
            if (pending > 0) text += string.Format("  待处理 {0}", pending);
            if (cancelled > 0) text += string.Format("  已取消 {0}", cancelled);

            // 运行中显示当前文件名
            var running = _binding.FirstOrDefault(j => j.Status == JobStatus.Running);
            if (running != null)
                text += "  ── " + Path.GetFileName(running.SourcePath);

            _lblFooter.Text = text;
        }

        private void UpdateDetail()
        {
            var job = CurrentJob;
            string errorText = job?.ErrorText ?? string.Empty;
            string warnText = FormatWarningDetail(job?.WarningGroups);
            string fontsText = FormatFontsDetail(job);

            bool showError = !string.IsNullOrEmpty(errorText);
            bool showWarn = !string.IsNullOrEmpty(warnText);
            bool showFonts = _detected.Engine == CliEngine.Standard && !string.IsNullOrEmpty(fontsText);
            bool showEmpty = !showError && !showWarn && !showFonts;

            string emptyText = !showEmpty
                ? string.Empty
                : (job == null
                    ? "未选中文件"
                    : (job.Status == JobStatus.Pending ? "等待转换，暂无详情" : "当前文件无错误或警告详情"));

            if (_detailInitialized &&
                string.Equals(_lastDetailError, errorText, StringComparison.Ordinal) &&
                string.Equals(_lastDetailWarn, warnText, StringComparison.Ordinal) &&
                string.Equals(_lastDetailFonts, fontsText, StringComparison.Ordinal) &&
                string.Equals(_lastDetailEmpty, emptyText, StringComparison.Ordinal))
            {
                return;
            }

            _detailInitialized = true;
            _lastDetailError = errorText;
            _lastDetailWarn = warnText;
            _lastDetailFonts = fontsText;
            _lastDetailEmpty = emptyText;

            if (_txtError.Text != errorText)
                _txtError.Text = errorText;
            if (_txtWarnSummary.Text != warnText)
                _txtWarnSummary.Text = warnText;
            if (_txtFonts.Text != fontsText)
                _txtFonts.Text = fontsText;
            if (_lblDetailEmpty.Text != emptyText)
                _lblDetailEmpty.Text = emptyText;

            _detailLayout.SuspendLayout();
            try
            {
                _lblErrorTitle.Visible = showError;
                _txtError.Visible = showError;
                _lblWarnTitle.Visible = showWarn;
                _txtWarnSummary.Visible = showWarn;
                _lblFontsTitle.Visible = showFonts;
                _txtFonts.Visible = showFonts;
                _lblDetailEmpty.Visible = showEmpty;

                _lblWarnTitle.Margin = showError ? new Padding(0, 6, 0, 3) : new Padding(0, 0, 0, 3);
                _lblFontsTitle.Margin = (showError || showWarn) ? new Padding(0, 6, 0, 3) : new Padding(0, 0, 0, 3);

                SetDetailRow(0, showError, SizeType.AutoSize, 0F);
                SetDetailRow(1, showError, SizeType.Percent, showWarn ? 50F : 100F);

                SetDetailRow(2, showWarn, SizeType.AutoSize, 0F);
                SetDetailRow(3, showWarn, SizeType.Percent, showError ? 50F : 100F);

                SetDetailRow(4, showFonts, SizeType.AutoSize, 0F);
                if (!showFonts)
                    SetDetailRow(5, false, SizeType.Absolute, 0F);
                else if (!showError && !showWarn)
                    SetDetailRow(5, true, SizeType.Percent, 100F);
                else
                    SetDetailRow(5, true, SizeType.Absolute, LogicalToDeviceUnits(48));

                SetDetailRow(6, showEmpty, SizeType.Percent, 100F);
            }
            finally
            {
                _detailLayout.ResumeLayout(true);
            }
        }

        private void SetDetailRow(int row, bool visible, SizeType sizeType, float value)
        {
            var style = _detailLayout.RowStyles[row];
            if (!visible)
            {
                style.SizeType = SizeType.Absolute;
                style.Height = 0F;
            }
            else
            {
                style.SizeType = sizeType;
                style.Height = value;
            }
        }

        private static string FormatWarningDetail(IList<WarningGroup> groups)
        {
            if (groups == null || groups.Count == 0) return string.Empty;
            var byKind = groups.GroupBy(g => g.Kind ?? string.Empty);
            var lines = new List<string>();
            foreach (var gk in byKind)
                lines.Add(string.Format("{0}  {1}", gk.Key, gk.Sum(x => x.Count)));
            foreach (var g in groups)
                lines.Add(string.Format("  {0} × {1}", g.Message, g.Count));
            return string.Join(Environment.NewLine, lines);
        }

        private string FormatFontsDetail(ConversionJob job)
        {
            if (_detected.Engine != CliEngine.Standard || job?.Fonts == null || job.Fonts.Count == 0)
                return string.Empty;
            return string.Join(", ", job.Fonts.Select(f => f.Name + (f.Missing ? "（缺失）" : "")));
        }

        private async void OnFormClosing(object sender, FormClosingEventArgs e)
        {
            if (_forceClose) return;
            if (_closing) { e.Cancel = true; return; }
            if (!_session.IsRunning) return;

            var r = MessageBox.Show(this,
                "正在转换。关闭将取消当前文件。若正在覆盖已有 PDF，原文件可能已损坏且无法恢复。确定退出？",
                "OfdPipe.Gui", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (r != DialogResult.Yes) { e.Cancel = true; return; }

            e.Cancel = true;
            this.Enabled = false;
            _closing = true;
            _cts?.Cancel();

            while (_session.IsRunning)
                await Task.Delay(50);

            _forceClose = true;
            Close();
        }
    }
}
